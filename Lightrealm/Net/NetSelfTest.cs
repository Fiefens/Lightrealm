using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace Lightrealm.Net
{
    /// <summary>
    /// LIGHTREALM_UITEST=nettest (test-only, no window): a host and three clients on this PC over the LAN transport.
    /// Checks join codes, connecting, relaying, ordering, large messages, compression, the 4th-client limit as the
    /// game will apply it, disconnect events and rejoining. Results go to LIGHTREALM_UITEST_LOG (default nettest.txt).
    /// </summary>
    public static class NetSelfTest
    {
        static readonly StringBuilder Log = new StringBuilder();
        static int _fails;

        static void Expect(bool ok, string what) { Log.AppendLine((ok ? "[PASS] " : "[FAIL] ") + what); if (!ok) _fails++; }

        public static int Run()
        {
            string path = Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "nettest.txt";
            try { Body(); }
            catch (Exception ex) { _fails++; Log.AppendLine("[FAIL] threw " + ex); }
            Log.AppendLine(_fails == 0 ? "ALL PASSED" : $"{_fails} FAILED");
            File.WriteAllText(path, Log.ToString());
            return _fails;
        }

        /// <summary>Waits until <paramref name="t"/> yields an event matching <paramref name="pred"/>, keeping the rest.</summary>
        static bool WaitFor(INetTransport t, Func<NetEvent, bool> pred, out NetEvent got, List<NetEvent> other = null, int ms = 5000)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                while (t.Poll(out var e))
                {
                    if (pred(e)) { got = e; return true; }
                    other?.Add(e);
                }
                System.Threading.Thread.Sleep(5);
            }
            got = default;
            return false;
        }

        static void Body()
        {
            // join codes
            var ip = IPAddress.Parse("192.168.1.37");
            string code = JoinCodes.Encode(ip, 47778);
            Expect(code.Length == 11 && code[5] == '-', "join code looks like XXXXX-XXXXX: " + code);
            Expect(JoinCodes.TryDecode(code.ToLowerInvariant().Replace("-", " "), out var ip2, out int port2) && ip2.Equals(ip) && port2 == 47778, "join code round-trips (case and separators ignored)");
            Expect(JoinCodes.TryDecode("127.0.0.1:5000", out var ip3, out int p3) && ip3.Equals(IPAddress.Loopback) && p3 == 5000, "plain ip:port accepted");
            Expect(!JoinCodes.TryDecode("HELLO", out _, out _), "nonsense code rejected");
            Log.AppendLine("this PC's LAN address: " + LanTransport.LocalLanAddress());

            // protocol
            var m = NetMsg.Make("chat", new { Text = "hi there", N = 3 });
            m.From = 2; m.Seq = 9;
            var back = NetProtocol.Decode(NetProtocol.Encode(m));
            Expect(back != null && back.Type == "chat" && back.From == 2 && back.Seq == 9 && (string)back.Body["Text"] == "hi there", "message survives encode/decode");
            var big = new byte[3_000_000];
            for (int i = 0; i < big.Length; i++) big[i] = (byte)(i % 7 == 0 ? i : 0);
            Expect(NetProtocol.Decompress(NetProtocol.Compress(big)).SequenceEqual(big), "compression round-trips");

            // host + clients
            using var host = new LanTransport();
            host.Host(0); // any free port, so the test never collides with a real game
            Expect(host.IsOpen && host.JoinCode != null, "host listening, code " + host.JoinCode);
            string localCode = JoinCodes.Encode(IPAddress.Loopback, host.Port);

            var clients = new List<LanTransport>();
            var hostIds = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                var c = new LanTransport();
                c.Join(localCode);
                Expect(WaitFor(c, e => e.Kind == NetEventKind.Connected, out _), $"client {i + 1} connects");
                Expect(WaitFor(host, e => e.Kind == NetEventKind.Connected, out var he), $"host sees client {i + 1}");
                hostIds.Add(he.Peer);
                clients.Add(c);
            }
            Expect(hostIds.Distinct().Count() == 3 && hostIds.All(id => id > 0), "each client gets its own peer id: " + string.Join(",", hostIds));

            // the LAN code (this PC's real address) also works
            if (!host.JoinCode.Equals(localCode))
            {
                using var viaLan = new LanTransport();
                viaLan.Join(host.JoinCode);
                bool ok = WaitFor(viaLan, e => e.Kind == NetEventKind.Connected || e.Kind == NetEventKind.Error, out var ev);
                Expect(ok && ev.Kind == NetEventKind.Connected, "joining by the LAN code works" + (ev.Message != null ? " (" + ev.Message + ")" : ""));
                if (WaitFor(host, e => e.Kind == NetEventKind.Connected, out var extra)) host.Kick(extra.Peer); // the game would turn a 5th player away like this
                Expect(WaitFor(viaLan, e => e.Kind == NetEventKind.Disconnected, out _), "kicked client is told it was dropped");
            }

            // client -> host, in order
            for (int i = 0; i < 200; i++) clients[0].Send(0, NetProtocol.Encode(new NetMsg { Type = "n", Seq = i }));
            var order = new List<long>();
            var sw = Stopwatch.StartNew();
            while (order.Count < 200 && sw.ElapsedMilliseconds < 5000)
                if (host.Poll(out var e) && e.Kind == NetEventKind.Data) order.Add(NetProtocol.Decode(e.Data).Seq); else System.Threading.Thread.Sleep(1);
            Expect(order.Count == 200 && order.SequenceEqual(Enumerable.Range(0, 200).Select(x => (long)x)), "200 messages arrive in order");

            // host broadcast reaches everyone except the excluded peer
            host.Broadcast(NetProtocol.Encode(NetMsg.Make("hello-all")), except: hostIds[2]);
            Expect(WaitFor(clients[0], e => e.Kind == NetEventKind.Data, out _) && WaitFor(clients[1], e => e.Kind == NetEventKind.Data, out _), "broadcast reaches clients 1 and 2");
            Expect(!WaitFor(clients[2], e => e.Kind == NetEventKind.Data, out _, null, 400), "broadcast skips the excluded client");

            // a big frame (a compressed world would be sent in pieces like this)
            var chunk = new byte[8_000_000];
            new Random(5).NextBytes(chunk);
            host.Send(hostIds[1], NetProtocol.Encode(new NetMsg { Type = "chunk", Chunk = chunk }));
            Expect(WaitFor(clients[1], e => e.Kind == NetEventKind.Data, out var bigE, null, 15000) && NetProtocol.Decode(bigE.Data).Chunk.SequenceEqual(chunk), "8 MB message arrives intact");

            // disconnect + rejoin
            clients[1].Close();
            Expect(WaitFor(host, e => e.Kind == NetEventKind.Disconnected, out var gone) && gone.Peer == hostIds[1], "host notices a client leaving");
            var again = new LanTransport();
            again.Join(localCode);
            Expect(WaitFor(again, e => e.Kind == NetEventKind.Connected, out _) && WaitFor(host, e => e.Kind == NetEventKind.Connected, out _), "client can reconnect with the same code");
            again.Close();

            // host leaving
            host.Close();
            Expect(WaitFor(clients[0], e => e.Kind == NetEventKind.Disconnected, out _), "clients notice the host closing");
            foreach (var c in clients) c.Close();

            // bad code
            using var lost = new LanTransport();
            lost.Join("not a code");
            Expect(WaitFor(lost, e => e.Kind == NetEventKind.Error, out var err) && err.Message.Contains("isn't valid"), "bad code gives a readable error");
        }
    }
}
