using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;

namespace Lightrealm.Net
{
    public sealed class LanTransport : INetTransport
    {
        public const int PreferredPort = 47778;
        const int MaxFrame = 64 * 1024 * 1024;

        sealed class Conn
        {
            public int Id;
            public TcpClient Client;
            public NetworkStream Stream;
            public readonly object WriteLock = new object();
            public volatile bool Alive = true;
        }

        readonly ConcurrentQueue<NetEvent> _events = new ConcurrentQueue<NetEvent>();
        readonly Dictionary<int, Conn> _conns = new Dictionary<int, Conn>();
        readonly object _connLock = new object();
        TcpListener _listener;
        Thread _acceptThread;
        int _nextPeer = 1;
        volatile bool _closing;

        public string Kind => "LAN";
        public bool IsHost { get; private set; }
        public string JoinCode { get; private set; }
        public bool IsOpen { get; private set; }
        public int Port { get; private set; }

        // hosting
        public void Host() => Host(PreferredPort);

        public void Host(int port)
        {
            IsHost = true;
            try { _listener = new TcpListener(IPAddress.Any, port); _listener.Start(); }
            catch (SocketException) { _listener = new TcpListener(IPAddress.Any, 0); _listener.Start(); } // port busy (another copy hosting)
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            JoinCode = JoinCodes.Encode(LocalLanAddress(), Port);
            IsOpen = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = Loc.En("lan_transport.lan_accept") };
            _acceptThread.Start();
        }

        void AcceptLoop()
        {
            while (!_closing)
            {
                TcpClient c;
                try { c = _listener.AcceptTcpClient(); }
                catch
                {
                    if (_closing)
                    {
                        return;
                    }
                    continue;
                }
                c.NoDelay = true;
                var conn = new Conn { Client = c, Stream = c.GetStream() };
                lock (_connLock) { conn.Id = _nextPeer++; _conns[conn.Id] = conn; }
                _events.Enqueue(new NetEvent { Kind = NetEventKind.Connected, Peer = conn.Id });
                StartReader(conn);
            }
        }

        // joining
        public void Join(string code)
        {
            IsHost = false;
            if (!JoinCodes.TryDecode(code, out var ip, out int port))
            {
                _events.Enqueue(new NetEvent { Kind = NetEventKind.Error, Message = Loc.En("multiplayer_screens.that_join_code_isn_t_valid") });
                return;
            }
            new Thread(() =>
            {
                try
                {
                    var c = new TcpClient { NoDelay = true };
                    var task = c.ConnectAsync(ip, port);
                    if (!task.Wait(5000))
                    {
                        c.Close();
                        throw new TimeoutException(Loc.En("lan_transport.no_game_answered_at_that_code"));
                    }
                    var conn = new Conn { Id = 0, Client = c, Stream = c.GetStream() };
                    lock (_connLock) _conns[0] = conn;
                    IsOpen = true;
                    _events.Enqueue(new NetEvent { Kind = NetEventKind.Connected, Peer = 0 });
                    StartReader(conn);
                }
                catch (Exception ex)
                {
                    string why = ex is AggregateException ae && ae.InnerException != null ? ae.InnerException.Message : ex.Message;
                    _events.Enqueue(new NetEvent { Kind = NetEventKind.Error, Message = (Loc.En("lan_transport.couldn_t_connect") + " ") + why });
                }
            }) { IsBackground = true, Name = Loc.En("lan_transport.lan_connect") }.Start();
        }

        // reading / writing
        void StartReader(Conn conn) =>
            new Thread(() => ReadLoop(conn)) { IsBackground = true, Name = (Loc.En("lan_transport.lan_read") + " ") + conn.Id }.Start();

        void ReadLoop(Conn conn)
        {
            var header = new byte[4];
            try
            {
                while (conn.Alive && !_closing)
                {
                    ReadExact(conn.Stream, header, 4);
                    int len = BitConverter.ToInt32(header, 0);
                    if (len < 0 || len > MaxFrame)
                    {
                        throw new IOException((Loc.En("lan_transport.bad_frame_length") + " ") + len);
                    }
                    var data = new byte[len];
                    ReadExact(conn.Stream, data, len);
                    _events.Enqueue(new NetEvent { Kind = NetEventKind.Data, Peer = conn.Id, Data = data });
                }
            }
            catch (Exception ex) { Drop(conn, ex.Message); }
        }

        static void ReadExact(Stream s, byte[] buf, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = s.Read(buf, got, count - got);
                if (n <= 0)
                {
                    throw new IOException(Loc.En("lan_transport.connection_closed"));
                }
                got += n;
            }
        }

        void Drop(Conn conn, string why)
        {
            bool wasAlive;
            lock (_connLock)
            {
                wasAlive = conn.Alive;
                conn.Alive = false;
                if (_conns.TryGetValue(conn.Id, out var c) && c == conn)
                {
                    _conns.Remove(conn.Id);
                }
            }
            try { conn.Client.Close(); } catch { }
            if (!IsHost)
            {
                IsOpen = false;
            }
            if (wasAlive && !_closing)
            {
                _events.Enqueue(new NetEvent { Kind = NetEventKind.Disconnected, Peer = conn.Id, Message = why });
            }
        }

        public void Send(int peer, byte[] data)
        {
            Conn conn;
            lock (_connLock) _conns.TryGetValue(peer, out conn);
            if (conn == null || !conn.Alive)
            {
                return;
            }
            try
            {
                var header = BitConverter.GetBytes(data.Length);
                lock (conn.WriteLock)
                {
                    conn.Stream.Write(header, 0, 4);
                    conn.Stream.Write(data, 0, data.Length);
                }
            }
            catch (Exception ex) { Drop(conn, ex.Message); }
        }

        public void Broadcast(byte[] data, int except = -1)
        {
            List<int> ids;
            lock (_connLock) ids = _conns.Keys.ToList();
            foreach (int id in ids)
            {
                if (id != except)
                {
                    Send(id, data);
                }
            }
        }

        public void Kick(int peer)
        {
            Conn conn;
            lock (_connLock) _conns.TryGetValue(peer, out conn);
            if (conn != null)
            {
                Drop(conn, "kicked");
            }
        }

        public bool Poll(out NetEvent e) => _events.TryDequeue(out e);

        public void Close()
        {
            _closing = true;
            IsOpen = false;
            try { _listener?.Stop(); } catch { }
            List<Conn> all;
            lock (_connLock) { all = _conns.Values.ToList(); _conns.Clear(); }
            foreach (var c in all) { c.Alive = false; try { c.Client.Close(); } catch { } }
        }

        public void Dispose() => Close();

        // addresses
        public static IPAddress LocalLanAddress()
        {
            try
            {
                var candidates = new List<IPAddress>();
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up)
                    {
                        continue;
                    }
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                    {
                        continue;
                    }
                    var props = ni.GetIPProperties();
                    if (props.GatewayAddresses.Count == 0)
                    {
                        continue; // virtual adapters
                    }
                    foreach (var ua in props.UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && IsPrivate(ua.Address))
                        {
                            candidates.Add(ua.Address);
                        }
                }
                if (candidates.Count > 0)
                {
                    return candidates[0];
                }
            }
            catch { }
            return IPAddress.Loopback;
        }

        static bool IsPrivate(IPAddress a)
        {
            var b = a.GetAddressBytes();
            return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
        }
    }

    public static class JoinCodes
    {
        const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public static string Encode(IPAddress ip, int port)
        {
            var b = ip.GetAddressBytes();
            ulong v = ((ulong)b[0] << 40) | ((ulong)b[1] << 32) | ((ulong)b[2] << 24) | ((ulong)b[3] << 16) | (ulong)(port & 0xFFFF);
            var chars = new char[10];
            for (int i = 9; i >= 0; i--) { chars[i] = Alphabet[(int)(v & 31)]; v >>= 5; }
            return new string(chars, 0, 5) + "-" + new string(chars, 5, 5);
        }

        public static bool TryDecode(string code, out IPAddress ip, out int port)
        {
            ip = null; port = 0;
            if (string.IsNullOrWhiteSpace(code))
            {
                return false;
            }
            code = code.Trim();
            if (code.Contains(":") && IPEndPoint.TryParse(code, out var ep))
            {
                ip = ep.Address;
                port = ep.Port;
                return true;
            }
            var clean = new string(code.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray())
                .Replace('I', '1').Replace('L', '1').Replace('O', '0');
            if (clean.Length != 10)
            {
                return false;
            }
            ulong v = 0;
            foreach (char c in clean)
            {
                int d = Alphabet.IndexOf(c);
                if (d < 0)
                {
                    return false;
                }
                v = (v << 5) | (uint)d;
            }
            ip = new IPAddress(new[] { (byte)(v >> 40), (byte)(v >> 32), (byte)(v >> 24), (byte)(v >> 16) });
            port = (int)(v & 0xFFFF);
            return port > 0;
        }
    }

    public sealed class LanDiscovery : IDisposable
    {
        public const int Port = 47777;

        public sealed class Found { public string Code, HostName; public int Players; public bool Open; public bool Console; public DateTime Seen; }

        UdpClient _udp;
        Thread _thread;
        volatile bool _stop;
        readonly ConcurrentDictionary<string, Found> _found = new ConcurrentDictionary<string, Found>();

        // Games heard from in the last few seconds
        public List<Found> Games => _found.Values.Where(f => (DateTime.UtcNow - f.Seen).TotalSeconds < 4).OrderBy(f => f.HostName).ToList();

        public void Listen()
        {
            try
            {
                _udp = new UdpClient();
                _udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _udp.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
            }
            catch { _udp = null; return; } // no discovery; typing the code still works
            _thread = new Thread(() =>
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                while (!_stop)
                {
                    try
                    {
                        var parts = System.Text.Encoding.UTF8.GetString(_udp.Receive(ref from)).Split('|');
                        if (parts.Length < 5 || parts[0] != "LIGHTREALM")
                        {
                            continue;
                        }
                        _found[parts[1]] = new Found { Code = parts[1], HostName = parts[2], Players = int.TryParse(parts[3], out int n) ? n : 1, Open = parts[4] == "1", Console = parts.Length > 5 && parts[5] == "1", Seen = DateTime.UtcNow };
                    }
                    catch { if (_stop) return; }
                }
            }) { IsBackground = true, Name = Loc.En("lan_transport.lan_discovery") };
            _thread.Start();
        }

        public static void Announce(string code, string hostName, int players, bool open, bool console = false)
        {
            try
            {
                using var u = new UdpClient { EnableBroadcast = true };
                var msg = System.Text.Encoding.UTF8.GetBytes($"LIGHTREALM|{code}|{(hostName ?? "").Replace('|', ' ')}|{players}|{(open ? 1 : 0)}|{(console ? 1 : 0)}");
                u.Send(msg, msg.Length, new IPEndPoint(IPAddress.Broadcast, Port));
                u.Send(msg, msg.Length, new IPEndPoint(IPAddress.Loopback, Port)); // copies on this same PC
            }
            catch { }
        }

        public void Dispose()
        {
            _stop = true;
            try { _udp?.Close(); } catch { }
        }
    }
}
