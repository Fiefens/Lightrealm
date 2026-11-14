using System;

namespace Lightrealm.Net
{
    /// <summary>
    /// Placeholder for the shipped version: the same <see cref="INetTransport"/> on top of Steamworks, so the game
    /// code doesn't change. To fill in once the Steamworks SDK and the app ID are set up (Facepunch.Steamworks is
    /// the easiest C# wrapper):
    ///   Host()      -> create a friends-only/public lobby (max 4); JoinCode = the lobby id (or a short code stored
    ///                  in the lobby's data, so players can type it); also enables Steam invites ("Join game").
    ///   Join(code)  -> join that lobby; the host is the lobby owner. Connected when the join succeeds.
    ///   Send        -> SteamNetworkingMessages.SendMessageToUser (reliable channel 0) to the peer's SteamID.
    ///                  Peer numbers map to SteamIDs in a small table, like LanTransport's connection ids.
    ///   Poll        -> drain ReceiveMessagesOnChannel plus lobby member joined/left callbacks.
    ///   Kick        -> remove from the lobby and close the session with that user.
    /// Steam handles NAT punch-through and relays, so players never forward ports.
    /// </summary>
    public sealed class SteamTransport : INetTransport
    {
        public static bool Available => false;

        public string Kind => "Steam";
        public bool IsHost { get; private set; }
        public string JoinCode => null;
        public bool IsOpen => false;

        const string NotYet = "Steam multiplayer isn't set up yet; use LAN.";

        public void Host() { IsHost = true; throw new NotSupportedException(NotYet); }
        public void Join(string code) => throw new NotSupportedException(NotYet);
        public void Send(int peer, byte[] data) => throw new NotSupportedException(NotYet);
        public void Broadcast(byte[] data, int except = -1) => throw new NotSupportedException(NotYet);
        public void Kick(int peer) => throw new NotSupportedException(NotYet);
        public bool Poll(out NetEvent e) { e = default; return false; }
        public void Close() { }
        public void Dispose() { }

        /// <summary>The transport the game should use: Steam when it's running and set up, otherwise LAN.</summary>
        public static INetTransport CreateDefault() => Available ? new SteamTransport() : new LanTransport();
    }
}
