using System;

namespace Lightrealm.Net
{
    public enum NetEventKind { Connected, Disconnected, Data, Error }

    /// <summary>Something that happened on the network, handed to the game thread by <see cref="INetTransport.Poll"/>.</summary>
    public struct NetEvent
    {
        public NetEventKind Kind;
        /// <summary>Who it's about. On the host: the peer's id (1, 2, 3...). On a client: always 0, the host.</summary>
        public int Peer;
        public byte[] Data;
        public string Message;
    }

    /// <summary>
    /// The game's view of a network, shaped like Steam's lobbies and peer-to-peer messages so a Steam transport can
    /// replace the LAN one without the game noticing. Star topology: clients only talk to the host; the host relays.
    /// Everything is reliable and ordered (turn-based lockstep never needs anything else).
    /// Events arrive on background threads and are queued; the game reads them with Poll() on its own thread.
    /// </summary>
    public interface INetTransport : IDisposable
    {
        /// <summary>"LAN" or "Steam", for display.</summary>
        string Kind { get; }
        bool IsHost { get; }
        /// <summary>The code other players type to join (host only, once hosting).</summary>
        string JoinCode { get; }
        /// <summary>Client: connected to the host. Host: listening.</summary>
        bool IsOpen { get; }

        /// <summary>Start hosting. JoinCode is set once this returns.</summary>
        void Host();
        /// <summary>Connect to a host by join code. A Connected (or Error) event follows.</summary>
        void Join(string code);
        /// <summary>Send to one peer (client: peer 0 is the host).</summary>
        void Send(int peer, byte[] data);
        /// <summary>Host: send to every connected peer except <paramref name="except"/>.</summary>
        void Broadcast(byte[] data, int except = -1);
        /// <summary>Host: drop a peer (e.g. joining after the game started).</summary>
        void Kick(int peer);
        bool Poll(out NetEvent e);
        void Close();
    }
}
