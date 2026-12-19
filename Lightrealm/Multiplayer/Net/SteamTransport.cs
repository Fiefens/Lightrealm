using System;

namespace Lightrealm.Net
{
    public sealed class SteamTransport : INetTransport
    {
        public static bool Available => false;

        public string Kind => Loc.En("steam_transport.steam");
        public bool IsHost { get; private set; }
        public string JoinCode => null;
        public bool IsOpen => false;

        static string NotYet => Loc.En("steam_transport.steam_multiplayer_isn_t_set_up");

        public void Host() { IsHost = true; throw new NotSupportedException(NotYet); }
        public void Join(string code) => throw new NotSupportedException(NotYet);
        public void Send(int peer, byte[] data) => throw new NotSupportedException(NotYet);
        public void Broadcast(byte[] data, int except = -1) => throw new NotSupportedException(NotYet);
        public void Kick(int peer) => throw new NotSupportedException(NotYet);
        public bool Poll(out NetEvent e) { e = default; return false; }
        public void Close() { }
        public void Dispose() { }

        public static INetTransport CreateDefault() => Available ? new SteamTransport() : new LanTransport();
    }
}
