using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;

namespace Lightrealm
{
    public sealed class MpPlayer
    {
        public int Id;
        public string Name;
        public bool Connected = true;
        public bool WorldReady;
        public string Status = "";

        // character creation
        public bool PrefsLocked;
        public string Race, Sex, Hand;
        public bool StatsLocked;
        // Set once the shared search has picked this player's character
        public int ArchitectId;
        public bool Dropped;

        [JsonIgnore] public int Peer = -1;   // host only: which connection this player is on
        [JsonIgnore] public Color Color => Multiplayer.PlayerColor(Id);
    }

    // everything a joiner needs to build the host's world from scratch
    public sealed class MpWorldSettings
    {
        public int Seed, Width, Length, Civs, Age, Threat, Size;
        public double Prosperity;
        public double FinalCycle;
        public string Hash;
        public string Realm, Campaign;
    }

    public sealed class MpChatLine { public int From; public string Name, Text; public DateTime At; }

    public static class Multiplayer
    {
        // beta and full builds can't share a game: what people say uses the shared dice, and beta says less
        static string BuildName => Game1.Version + (Game1.beta ? " beta" : "");

        public const int MaxPlayers = 4;

        public static bool ModeSelected;

        public static INetTransport Net;
        public static bool Active => Net != null;
        public static bool IsHost;
        public static int LocalId;
        public static string LocalName = DefaultName();
        public static string LastJoinCode = "";
        public static readonly List<MpPlayer> Players = new List<MpPlayer>();
        // lobby, prefs, stats, game
        public static string Phase = "lobby";
        public static bool Started => Phase != "lobby";
        public static MpWorldSettings Settings;
        public static string Status = "";
        public static bool StatusIsError;
        public static readonly List<MpChatLine> Chat = new List<MpChatLine>();
        public static double SyncTargetCycle = -1;
        public static bool HostLost;
        public static bool EnemyScaling = true;
        public static bool ConsoleOn;
        public static bool TimelineMode = Environment.GetEnvironmentVariable("LIGHTREALM_TIMELINE") != "0";   // (test runs can start with it off)
        public static int TimelineCapSeconds = Timeline.DefaultCapCycles / 10;
        public static bool DriftMode;
        static bool _reconnecting;

        public static MpPlayer Me => Players.FirstOrDefault(p => p.Id == LocalId);
        public static MpPlayer Player(int id) => Players.FirstOrDefault(p => p.Id == id);
        public static bool EveryoneConnected => Players.All(p => p.Connected || p.Dropped) && !HostLost;
        public static string Waiting => (HostLost ? Loc.T("multiplayer.the_host") : string.Join(", ", Players.Where(p => !p.Connected && !p.Dropped).Select(p => p.Name)));

        static readonly Color[] Palette = { new Color(186, 164, 255), new Color(112, 216, 208), new Color(236, 204, 112), new Color(132, 210, 124) };
        public static Color PlayerColor(int id) => Palette[Math.Abs(id) % Palette.Length];

        static string DefaultName()
        {
            string n = Environment.UserName;
            if (string.IsNullOrWhiteSpace(n))
            {
                n = "Player";
            }
            return n.Length > 16 ? n.Substring(0, 16) : n;
        }

        // starting / leaving
        // Host: open a lobby for the world that was just generated
        public static void HostSession(string realmJson = null, string campaignJson = null)
        {
            Leave();
            ConsoleOn = Lightrealm.ConsoleCommands.Chosen;   // the New Game screen's checkbox
            var w = Game1.GameWorld;
            Settings = new MpWorldSettings
            {
                Seed = w.Seed,
                Width = Game1.CurrentlySelectedWorldWidth,
                Length = Game1.CurrentlySelectedWorldLength,
                Civs = Game1.NumberOfCivilizations,
                Age = Game1.CurrentlySelectedWorldAge,
                Threat = Game1.CurrentlySelectedGrievanceType,
                Prosperity = Game1.ProsperityMultiplier,
                Size = Game1.CurrentlySelectedWorldSize,
                FinalCycle = w.Cycle,
                Hash = DeterminismTest.WorldHash(w),
                Realm = realmJson,
                Campaign = campaignJson,
            };
            Net = SteamTransport.CreateDefault();
            Net.Host();
            IsHost = true;
            LocalId = 0;
            Phase = "lobby";
            Players.Add(new MpPlayer { Id = 0, Name = LocalName, WorldReady = true, Status = "host" });
            Status = "";
        }

        public static void JoinSession(string code)
        {
            Leave();
            LastJoinCode = code;
            Net = SteamTransport.CreateDefault();
            IsHost = false;
            LocalId = -1;
            Phase = "lobby";
            SetStatus("Connecting...");
            Net.Join(code);
        }

        public static void Leave()
        {
            try { Net?.Close(); } catch { }
            Net = null;
            IsHost = false;
            LocalId = 0;
            Players.Clear();
            Chat.Clear();
            Settings = null;
            SyncTargetCycle = -1;
            HostLost = false;
            Phase = "lobby";
            _transfers.Clear();
            Button.TurnLocked = null;
            MultiplayerGame.Reset();
        }

        internal static void SetStatus(string s, bool error = false) { Status = s; StatusIsError = error; }

        // sending
        // To the host; on the host itself, handled as if it had arrived from us
        internal static void ToHostOrSelf(NetMsg m)
        {
            if (Net == null)
            {
                return;
            }
            if (IsHost)
            {
                m.From = 0;
                MultiplayerGame.HostHandle(m, Me);
            }
            else
            {
                ToHost(m);
            }
        }

        internal static void ToHost(NetMsg m)
        {
            if (Net != null && !IsHost)
            {
                Net.Send(0, NetProtocol.Encode(m));
            }
        }

        internal static void ToAll(NetMsg m, int exceptPeer = -1)
        {
            if (Net == null || !IsHost)
            {
                return;
            }
            m.From = m.From < 0 ? 0 : m.From;
            Net.Broadcast(NetProtocol.Encode(m), exceptPeer);
        }

        internal static void ToPlayer(MpPlayer p, NetMsg m)
        {
            if (Net != null && IsHost && p.Peer > 0)
            {
                Net.Send(p.Peer, NetProtocol.Encode(m));
            }
        }

        internal static void SendPlayers() => ToAll(NetMsg.Make("players", new { Players, Phase, Scaling = EnemyScaling, Console = ConsoleOn, Timeline = TimelineMode, TimelineCap = TimelineCapSeconds, Drift = DriftMode }));

        // chat
        public static void SendChat(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || Net == null)
            {
                return;
            }
            if (text.Length > 200)
            {
                text = text.Substring(0, 200);
            }
            if (IsHost)
            {
                AddChat(0, text);
                ToAll(new NetMsg { Type = "chat", From = 0, Body = Newtonsoft.Json.Linq.JToken.FromObject(new { Text = text }) });
            }
            else
            {
                ToHost(NetMsg.Make("chat", new { Text = text }));
            }
        }

        public static void AddChat(int from, string text)
        {
            var p = Player(from);
            Chat.Add(new MpChatLine { From = from, Name = p?.Name ?? "?", Text = text, At = DateTime.UtcNow });
            if (Chat.Count > 60)
            {
                Chat.RemoveAt(0);
            }
            ToLog(Loc.Cat(p?.Name ?? "?", ": ", text), PlayerColor(from));
            // and over their character's head, when it's in the scene (SpeechBubbles.cs)
            try
            {
                var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
                var who = party?.FirstOrDefault(a => MultiplayerGame.OwnerOf(a) == from && a.IsAlive) ?? party?.FirstOrDefault(a => MultiplayerGame.OwnerOf(a) == from);
                SpeechBubbles.Say(who, text);
            }
            catch { }
            try { Game1.MenuSelect?.Play(Game1.SoundVolume / 100f * 0.5f, 0.3f, 0f); } catch { }
        }

        // A line from the game itself (someone joined, left, a ping...)
        public static void Notice(LocString text)
        {
            Chat.Add(new MpChatLine { From = -1, Name = "", Text = text?.Render(), At = DateTime.UtcNow });
            ToLog(text, Microsoft.Xna.Framework.Color.LightGray);
        }

        static void ToLog(LocString text, Microsoft.Xna.Framework.Color color)
        {
            if (Phase == "game" && Game1.GameWorld != null)
            {
                Game1.MakeLocalObservation(text, color, new EntityList<Entity>());
            }
        }

        // the game loop
        static DateTime _lastAnnounce;

        public static void Update(Game1 game)
        {
            if (Net == null)
            {
                return;
            }
            if (IsHost && Phase == "lobby" && (DateTime.UtcNow - _lastAnnounce).TotalSeconds > 1)
            {
                _lastAnnounce = DateTime.UtcNow;
                LanDiscovery.Announce(Net.JoinCode, LocalName, Players.Count, Players.Count < MaxPlayers, ConsoleOn);
            }
            int guard = 0;
            while (Net != null && guard++ < 500 && Net.Poll(out var e))
            {
                switch (e.Kind)
                {
                    case NetEventKind.Connected:
                        _reconnecting = false;
                        if (!IsHost)
                        {
                            HostLost = false;
                            ToHost(NetMsg.Make("hello", new HelloMsg { Version = NetProtocol.Version, Game = BuildName, Name = LocalName, RejoinId = LocalId }));
                            SetStatus(Loc.En("multiplayer.connected_waiting_for_the_host"));
                        }
                        break;
                    case NetEventKind.Disconnected:
                        if (IsHost)
                        {
                            PeerLeft(e.Peer);
                        }
                        else
                        {
                            HostGone();
                        }
                        break;
                    case NetEventKind.Error:
                        SetStatus(e.Message, true);
                        // mid-game, a failed
                        if (!IsHost && _reconnecting && Started && Game1.GameWorld != null)
                        {
                            HostLost = true;
                            HostLostTrace?.Invoke((Loc.En("multiplayer.failed_reconnect") + " ") + e.Message);
                        }
                        _reconnecting = false;
                        if (!IsHost && LocalId < 0)
                        {
                            var keep = Status;
                            Leave();
                            SetStatus(keep, true);
                        }
                        break;
                    case NetEventKind.Data:
                        var m = NetProtocol.Decode(e.Data);
                        if (m == null)
                        {
                            break;
                        }
                        if (IsHost)
                        {
                            HostHandle(m, e.Peer);
                        }
                        else
                        {
                            ClientHandle(m, game);
                        }
                        break;
                }
            }
            if (_transfers.Count > 0 && IsHost)
            {
                PumpTransfer();
            }
            if (Net != null && Phase != "game")
            {
                MultiplayerGame.Pump(game); // in game, TurnActions.Gate pumps (it handles replays)
            }
        }

        sealed class HelloMsg { public int Version; public string Game; public string Name; public int RejoinId; }

        // host side
        static void HostHandle(NetMsg m, int peer)
        {
            var from = Players.FirstOrDefault(p => p.Peer == peer && p.Connected);
            switch (m.Type)
            {
                case "hello":
                {
                    var h = m.Get<HelloMsg>();
                    if (h.Version != NetProtocol.Version || h.Game != BuildName)
                    {
                        Refuse(peer, Loc.En("multiplayer.version_mismatch_host_has", ("version", BuildName)));
                        return;
                    }
                    string name = Unique(string.IsNullOrWhiteSpace(h.Name) ? "Player" : h.Name.Trim(), null);
                    MpPlayer p;
                    if (Started)
                    {
                        // only someone who was already in this game may come back
                        p = Players.FirstOrDefault(x => !x.Connected && x.Id == h.RejoinId) ?? Players.FirstOrDefault(x => !x.Connected && x.Name == h.Name);
                        if (p == null)
                        {
                            Refuse(peer, Loc.En("multiplayer.that_game_has_already_started"));
                            return;
                        }
                    }
                    else
                    {
                        if (Players.Count >= MaxPlayers)
                        {
                            Refuse(peer, Loc.En("multiplayer.that_lobby_is_full"));
                            return;
                        }
                        p = new MpPlayer { Id = Enumerable.Range(1, MaxPlayers).First(i => Players.All(x => x.Id != i)), Name = name };
                        Players.Add(p);
                    }
                    p.Peer = peer;
                    p.Connected = true;
                    p.Dropped = false;
                    Net.Send(peer, NetProtocol.Encode(NetMsg.Make("welcome", new { You = p.Id, Settings, Phase, Rejoin = Started })));
                    Notice((Started ? Loc.S("multiplayer.reconnected", ("name", p.Name)) : Loc.S("multiplayer.joined", ("name", p.Name))));
                    if (!Started)
                    {
                        p.Status = Loc.En("multiplayer.building_the_world");
                    }
                    SendPlayers();
                    break;
                }
                case "chat":
                    if (from == null)
                    {
                        return;
                    }
                    string text = (string)m.Body?["Text"] ?? "";
                    if (text.Length > 200)
                    {
                        text = text.Substring(0, 200);
                    }
                    AddChat(from.Id, text);
                    ToAll(new NetMsg { Type = "chat", From = from.Id, Body = Newtonsoft.Json.Linq.JToken.FromObject(new { Text = text }) });
                    break;
                case "status":
                    if (from == null)
                    {
                        return;
                    }
                    from.Status = (string)m.Body?["Text"] ?? "";
                    SendPlayers();
                    break;
                case "worldready":
                {
                    if (from == null)
                    {
                        return;
                    }
                    string hash = (string)m.Body?["Hash"];
                    if (hash == Settings.Hash)
                    {
                        from.WorldReady = true;
                        from.Status = "ready";
                    }
                    else
                    {
                        from.Status = Loc.En("multiplayer.receiving_the_host_s_world");
                        StartTransfer(from);
                    }
                    SendPlayers();
                    break;
                }
                case "gotworld":
                    if (from == null)
                    {
                        return;
                    }
                    from.WorldReady = (string)m.Body?["Hash"] == Settings.Hash;
                    from.Status = from.WorldReady ? "ready" : Loc.En("multiplayer.world_doesn_t_match_try_rejoining");
                    SendPlayers();
                    break;
                default:
                    if (from != null)
                    {
                        MultiplayerGame.HostHandle(m, from);
                    }
                    break;
            }
        }

        static string Unique(string name, MpPlayer except)
        {
            if (name.Length > 16)
            {
                name = name.Substring(0, 16);
            }
            string n = name; int k = 2;
            while (Players.Any(p => p != except && p.Name == n)) n = name + " " + k++;
            return n;
        }

        static void Refuse(int peer, string why)
        {
            Net.Send(peer, NetProtocol.Encode(NetMsg.Make("refuse", new { Reason = why })));
            Net.Kick(peer);
        }

        static void PeerLeft(int peer)
        {
            var p = Players.FirstOrDefault(x => x.Peer == peer);
            if (p == null)
            {
                return;
            }
            if (!Started)
            {
                Players.Remove(p);
                Notice(Loc.S("multiplayer.left", ("name", p.Name)));
            }
            else if (Phase == "game" && Game1.GameWorld?.Campaign != null && !Game1.GameWorld.Campaign.Over)
            {
                // Realmwalker
                p.Connected = false; p.Peer = -1; p.Dropped = true;
                Notice(Loc.S("multiplayer.disconnected_their_character_falls_unconscious_and", ("name", p.Name)));
                SendPlayers();
                Realms.RealmwalkerNet.HostDropped(p);
                return;
            }
            else
            {
                p.Connected = false;
                p.Peer = -1;
                Notice(Loc.S("multiplayer.disconnected_the_game_is_paused_until", ("name", p.Name)));
            }
            SendPlayers();
        }

        public static void StartGame()
        {
            if (!IsHost || Started || !Players.All(p => p.WorldReady))
            {
                return;
            }
            Phase = "prefs";
            SendPlayers();
            ToAll(NetMsg.Make("start"));
            MultiplayerGame.Begin();
        }

        // client side
        static void ClientHandle(NetMsg m, Game1 game)
        {
            switch (m.Type)
            {
                case "refuse":
                {
                    string why = (string)m.Body?["Reason"] ?? Loc.En("multiplayer.the_host_turned_you_away");
                    Leave();
                    SetStatus(why, true);
                    if (Game1.GameState != "joingame")
                    {
                        Game1.SwitchState("joingame", true);
                    }
                    break;
                }
                case "welcome":
                {
                    int you = (int)m.Body["You"];
                    bool rejoin = (bool?)m.Body["Rejoin"] ?? false;
                    Settings = m.Body[Loc.EnLabel("button.settings")].ToObject<MpWorldSettings>();
                    bool haveWorld = rejoin && LocalId == you && Game1.GameWorld != null;
                    LocalId = you;
                    if (rejoin)
                    {
                        // tell the host what we still have
                        SetStatus(haveWorld ? "" : Loc.En("multiplayer.rejoining_receiving_the_world_from_the"));
                        MultiplayerGame.AskToResume(haveWorld);
                        break;
                    }
                    if (Settings.Realm != null)
                    {
                        Realms.RealmwalkerNet.BuildFromHost(Settings);
                        break;
                    }
                    SetStatus(Loc.En("multiplayer.building_the_host_s_world_the"));
                    BuildWorldFromSeed();
                    break;
                }
                case "players":
                {
                    var list = m.Body["Players"].ToObject<List<MpPlayer>>();
                    Players.Clear();
                    Players.AddRange(list);
                    Phase = (string)m.Body["Phase"] ?? Phase;
                    if (m.Body["Scaling"] != null)
                    {
                        EnemyScaling = (bool)m.Body["Scaling"]; // the host's lobby option, shown to everyone
                    }
                    if (m.Body["Timeline"] != null)
                    {
                        TimelineMode = (bool)m.Body["Timeline"];
                    }
                    ConsoleOn = m.Body["Console"] != null && (bool)m.Body["Console"];
                    if (m.Body["TimelineCap"] != null)
                    {
                        TimelineCapSeconds = (int)m.Body["TimelineCap"];
                    }
                    DriftMode = m.Body[Loc.EnLabel("button.drift")] != null && (bool)m.Body[Loc.EnLabel("button.drift")];
                    // the host confirmed our world matches
                    if (Status.StartsWith("Checking the world") && Players.FirstOrDefault(p => p.Id == LocalId)?.WorldReady == true)
                    {
                        SetStatus("");
                    }
                    break;
                }
                case "chat":
                    AddChat(m.From, (string)m.Body?["Text"] ?? "");
                    break;
                case "worldchunk":
                    ReceiveChunk(m);
                    break;
                case "start":
                    MultiplayerGame.Begin();
                    break;
                default:
                    MultiplayerGame.ClientHandle(m);
                    break;
            }
        }

        public static Action<string> HostLostTrace;
        static void HostGone()
        {
            HostLostTrace?.Invoke(Loc.En("multiplayer.disconnected_event"));
            if (LocalId < 0 || Game1.GameWorld == null || !Started)
            {
                Leave();
                SetStatus(Loc.En("multiplayer.lost_the_connection_to_the_host_2"), true);
                Game1.SwitchState("joingame", true);
                return;
            }
            HostLost = true;   // mid-game: pause and offer to reconnect
            MultiplayerGame.BeginCatchUp();   // and act on nothing until caught up after reconnecting
            Notice(Loc.S("multiplayer.lost_the_connection_to_the_host"));
        }

        public static void Reconnect()
        {
            if (Net == null || IsHost)
            {
                return;
            }
            MultiplayerGame.BeginCatchUp();   // our world is stale until the host has resent what we missed
            _reconnecting = true;
            try { Net.Close(); } catch { }
            Net = SteamTransport.CreateDefault();
            Net.Join(LastJoinCode);
        }

        // world sync
        static void BuildWorldFromSeed()
        {
            var s = Settings;
            Game1.CurrentlySelectedWorldWidth = s.Width;
            Game1.CurrentlySelectedWorldLength = s.Length;
            Game1.NumberOfCivilizations = s.Civs;
            Game1.CurrentlySelectedWorldAge = s.Age;
            Game1.CurrentlySelectedGrievanceType = s.Threat;
            Game1.ProsperityMultiplier = s.Prosperity;
            Game1.CurrentlySelectedWorldSize = s.Size;
            Game1.SeedPrompt = s.Seed.ToString();
            Game1.TriedDeathSeed = false;
            SyncTargetCycle = s.FinalCycle;
            Game1.PrepareNewGame(keepSession: true);
            Game1.Announcements.Clear();
            Game1.SwitchState("generatingworld", true);
            ToHost(NetMsg.Make("status", new { Text = Loc.En("multiplayer.building_the_world") }));
        }

        public static void WorldBuilt()
        {
            SyncTargetCycle = -1;
            SetStatus(Loc.En("multiplayer.checking_the_world_against_the_host"));
            ToHost(NetMsg.Make("worldready", new { Hash = DeterminismTest.WorldHash(Game1.GameWorld) }));
            Game1.SwitchState("mplobby", true);
        }

        // fallback
        sealed class Transfer { public MpPlayer To; public byte[] Data; public int Sent; public int Index; public int Count; public int WorldId; public string Rnd; public string Hash; public string Extra; }
        static readonly List<Transfer> _transfers = new List<Transfer>();
        const int ChunkSize = 2 * 1024 * 1024;

        // Host: send our world to one player
        public static void SendWorld(MpPlayer to, string extra) => StartTransfer(to, extra);

        static void StartTransfer(MpPlayer to, string extra = null)
        {
            var w = Game1.GameWorld;
            string tmp = Path.Combine(Path.GetTempPath(), $"lightrealm_send_{Environment.ProcessId}.bin");
            Game1.SerializeObjectToBinaryFile(tmp, w);
            var data = NetProtocol.Compress(File.ReadAllBytes(tmp));
            try { File.Delete(tmp); } catch { }
            _transfers.RemoveAll(x => x.To == to);   // a newer world for the same player replaces the old one
            _transfers.Add(new Transfer
            {
                To = to, Data = data, Count = (data.Length + ChunkSize - 1) / ChunkSize,
                WorldId = w.EntityLedger.FirstOrDefault(x => x.Value == w).Key,
                Rnd = JsonConvert.SerializeObject(w.rnd),
                Hash = Phase == "lobby" ? Settings.Hash : DeterminismTest.WorldHash(w),
                Extra = extra,
            });
        }

        static void PumpTransfer()
        {
            foreach (var t in _transfers.ToList()) PumpTransfer(t);
        }

        static void PumpTransfer(Transfer t)
        {
            if (!t.To.Connected)
            {
                _transfers.Remove(t);
                return;
            }
            for (int n = 0; n < 2 && t.Index < t.Count; n++, t.Index++)
            {
                int len = Math.Min(ChunkSize, t.Data.Length - t.Sent);
                var chunk = new byte[len];
                Buffer.BlockCopy(t.Data, t.Sent, chunk, 0, len);
                t.Sent += len;
                var msg = NetMsg.Make("worldchunk", new { t.Index, t.Count, t.WorldId, Rnd = t.Index == 0 ? t.Rnd : null, t.Hash, Extra = t.Index == t.Count - 1 ? t.Extra : null });
                msg.Chunk = chunk;
                ToPlayer(t.To, msg);
            }
            if (t.Index >= t.Count)
            {
                _transfers.Remove(t);
            }
        }

        static MemoryStream _incoming;
        static string _incomingRnd;
        public static float TransferProgress = -1;

        static void ReceiveChunk(NetMsg m)
        {
            int index = (int)m.Body["Index"], count = (int)m.Body["Count"];
            if (index == 0)
            {
                _incoming = new MemoryStream();
                _incomingRnd = (string)m.Body["Rnd"];
                if (Started)
                {
                    MultiplayerGame.Receiving = true;
                }
            }
            if (_incoming == null)
            {
                return;
            }
            _incoming.Write(m.Chunk, 0, m.Chunk.Length);
            TransferProgress = (index + 1) / (float)count;
            SetStatus(Loc.En("multiplayer.receiving_the_host_s_world_2", ("T", (int)(TransferProgress * 100))));
            if (index < count - 1)
            {
                return;
            }

            string tmp = Path.Combine(Path.GetTempPath(), $"lightrealm_recv_{Environment.ProcessId}.bin");
            File.WriteAllBytes(tmp, NetProtocol.Decompress(_incoming.ToArray()));
            _incoming = null;
            TransferProgress = -1;
            var world = Game1.DeserializeObjectFromBinaryFile<World>(tmp);
            try { File.Delete(tmp); } catch { }
            var rnd = JsonConvert.DeserializeObject<SerializableRandom>(_incomingRnd);
            rnd?.Initialize();
            Game1.GameWorld = world;
            world.EntityLedger[(int)m.Body["WorldId"]] = world;
            world.rnd = rnd ?? new SerializableRandom(world.Seed);
            string mine = DeterminismTest.WorldHash(world);
            ToHost(NetMsg.Make("gotworld", new { Hash = mine }));
            string extra = (string)m.Body["Extra"];
            if (extra != null)
            {
                MultiplayerGame.ResumeFromTransfer(extra);
            }
            else
            {
                SetStatus("");
                if (Game1.GameState != "mplobby")
                {
                    Game1.SwitchState("mplobby", true);
                }
            }
        }
    }
}
