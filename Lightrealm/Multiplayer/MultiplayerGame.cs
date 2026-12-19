using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;

namespace Lightrealm
{
    public static class MultiplayerGame
    {
        internal static Game1 G;

        // actions
        public sealed class NetAction
        {
            public long Seq;
            public int Player;
            public string Kind;
            // the character acting (0 for things that aren't a character's action)
            public int Actor;
            public string State;
            public JToken Data;
            public override string ToString() => Loc.En("multiplayer_game.by_player", ("seq", Seq), ("kind", Kind), ("player", Player)) + (Actor != 0 ? $" as {Actor}" : "");
        }

        sealed class SeqQueue
        {
            readonly SortedDictionary<long, NetAction> _bySeq = new();
            public int Count => _bySeq.Count;
            public void Enqueue(NetAction a)
            {
                if (!_bySeq.ContainsKey(a.Seq))
                {
                    _bySeq[a.Seq] = a;
                }
            }   // a resend of one we hold: ignore
            public NetAction Peek() { foreach (var kv in _bySeq) return kv.Value; throw new InvalidOperationException("empty"); }
            public NetAction Dequeue() { var a = Peek(); _bySeq.Remove(a.Seq); return a; }
            public void Clear() => _bySeq.Clear();
        }

        static readonly SeqQueue _incoming = new SeqQueue();
        static long _hostSeq, _lastApplied;
        static readonly List<NetAction> _sent = new List<NetAction>();               // host: every action, for players who rejoin
        static readonly Dictionary<long, string> _hostPrints = new Dictionary<long, string>();
        static readonly Dictionary<long, Dictionary<int, string>> _clientPrints = new Dictionary<long, Dictionary<int, string>>();
        public static string Desync;
        public static string LastApplyError;
        static long _blockedSeq; static DateTime _blockedSince; static bool _blockedTold;
        public static long LastApplied => _lastApplied;

        static long _catchUpTo;
        public static bool CaughtUp => _lastApplied >= _catchUpTo;
        public static int PendingCount => _incoming.Count;
        public static NetAction PeekPending() => _incoming.Count > 0 ? _incoming.Peek() : null;
        public static bool Applying;
        // Hooks for test harnesses
        public static Action<NetAction> AfterApply;
        public static Action<NetAction> BeforeApply;

        // a player who left
        static readonly Dictionary<int, int> _carriedFor = new Dictionary<int, int>();   // character id -> the player it's held for

        public static void ContinueWithoutMissing()
        {
            if (!Multiplayer.IsHost)
            {
                return;
            }
            foreach (var p in Multiplayer.Players.Where(p => !p.Connected && !p.Dropped).ToList())
            {
                p.Dropped = true;   // no longer waited for
                Submit("carryon", 0, Game1.GameState, new { Player = p.Id, Name = p.Name });
            }
            Multiplayer.SendPlayers();
        }

        public static void ApplyCarryOn(NetAction a, bool back)
        {
            int player = (int)a.Data["Player"];
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null)
            {
                return;
            }
            if (!back)
            {
                foreach (var c in party.Where(c => OwnerOf(c) == player).ToList()) { _carriedFor[c.ID] = player; SetOwner(c, 0); }
                Multiplayer.Notice(Loc.S("multiplayer_game.left_the_host_plays_their_characters", ("value", (string)a.Data["Name"] ?? Loc.En("multiplayer_game.a_player"))));
            }
            else
            {
                foreach (var kv in _carriedFor.Where(kv => kv.Value == player).ToList())
                {
                    var c = party.FirstOrDefault(x => x.ID == kv.Key);
                    if (c != null)
                    {
                        SetOwner(c, player);
                    }
                    _carriedFor.Remove(kv.Key);
                }
                Multiplayer.Notice(Loc.S("multiplayer_game.is_back_and_takes_their_characters", ("value", (string)a.Data["Name"] ?? Loc.En("multiplayer_game.a_player"))));
            }
        }

        public static void Reset()
        {
            _carriedFor.Clear();
            _resyncing.Clear(); _myPrints.Clear(); Receiving = false; ResyncCount = 0;
            _incoming.Clear(); _sent.Clear(); _hostPrints.Clear(); _clientPrints.Clear();
            _hostSeq = 0; _lastApplied = 0; _catchUpTo = 0; Desync = null; Applying = false;
            _prefs.Clear(); _chars.Clear(); _myPrefsLocked = false; _myCharDone = false; _sentPrefs = null; _sentChar = null;
            _driftPicks.Clear(); _myDriftDone = false; _sentDrift = null;
            _ownerOf.Clear();
            TurnActions.Reset();
            GroupTravel.Reset();
            Timeline.Reset(); Timeline.On = false;   // (set again by the start action)
        }

        // Send an action to be applied, in order, on every copy (this one too)
        public static void Submit(string kind, int actor, string state, object data = null)
        {
            var a = new NetAction { Kind = kind, Actor = actor, State = state, Player = Multiplayer.LocalId, Data = data == null ? null : JToken.FromObject(data) };
            if (Multiplayer.IsHost)
            {
                HostOrder(a);
            }
            else
            {
                Multiplayer.ToHost(NetMsg.Make("submit", a));
            }
        }

        static void HostOrder(NetAction a)
        {
            a.Seq = ++_hostSeq;
            _sent.Add(a);
            Multiplayer.ToAll(NetMsg.Make("act", a));
            _incoming.Enqueue(a);
        }

        // every frame: apply whatever actions this copy is ready for
        public static void Pump(Game1 g)
        {
            G = g;
            if (!Multiplayer.Active)
            {
                return;
            }
            int guard = 0;
            while (_incoming.Count > 0 && guard++ < 20 && !Receiving)
            {
                var a = _incoming.Peek();
                // the game pauses while someone is missing
                bool history = _catchUpTo != long.MaxValue && a.Seq <= _catchUpTo;
                // only the host pauses
                // while someone is missing), and holding it stranded a rejoining player behind someone else's drop
                if (!Multiplayer.EveryoneConnected && Multiplayer.IsHost && !history)
                {
                    break;
                }
                if (a.Seq <= _lastApplied)
                {
                    _incoming.Dequeue();
                    continue;
                } // already have it (resent after a rejoin)
                if (a.Seq > _lastApplied + 1)
                {
                    break; // one before it is still on its way (a resend after a rejoin)
                }
                if (TurnActions.Stale(a))
                {
                    // sent for a turn that group travel took away: skipped the same way on every copy
                    _incoming.Dequeue();
                    _lastApplied = a.Seq;
                    TurnActions.Dropped(a);
                    ReportPrint(a.Seq);
                    AfterApply?.Invoke(a);
                    continue;
                }
                if (!CanApply(a))
                {
                    // something is holding the queue: say why once, so a lockup explains itself
                    if (_blockedSeq != a.Seq)
                    {
                        _blockedSeq = a.Seq;
                        _blockedSince = DateTime.UtcNow;
                    }
                    else if (!_blockedTold && (DateTime.UtcNow - _blockedSince).TotalSeconds > 6)
                    {
                        _blockedTold = true;
                        Multiplayer.Notice(Loc.S("multiplayer_game.waiting_to_apply", ("value", a), ("why_not", TurnActions.WhyNot(a))));
                    }
                    break;
                }
                _blockedTold = false;
                _incoming.Dequeue();
                Applying = true;
                Crumbs.Mark((Loc.En("multiplayer_game.apply") + " ") + a);
                BeforeApply?.Invoke(a);
                try { Apply(a); }
                catch (Exception ex) { Multiplayer.Notice(Loc.S("multiplayer_game.action_failed", ("kind", a.Kind), ("message", ex.Message))); LastApplyError = a + ": " + ex; }
                finally { Applying = false; }
                _lastApplied = a.Seq;
                if (a.Kind == "search" || a.Kind == "begin" || a.Kind == "driftprep" || a.Kind == "driftbegin")
                {
                    ReportPrint(a.Seq); // turn actions report once the copy is waiting again
                }
                AfterApply?.Invoke(a);
                if (TurnActions.Replaying)
                {
                    break; // a replayed input runs on this frame's screen
                }
            }
        }

        // Fingerprint of the world after action
        public static void ReportPrint(long seq)
        {
            // the world, plus the turn order
            ulong t = 1469598103934665603UL;
            foreach (var x in Game1.LoadedArchitects) { t ^= (ulong)(x?.ID ?? 0); t *= 1099511628211UL; }
            string print = DeterminismTest.QuickPrint(Game1.GameWorld) + $"/t{Game1.ArchitectIndex}.{Game1.LoadedArchitects.Count}.{t % 100000:00000}.{Game1.MostRecentPartyTurnArchitect?.ID}";
            UnloadDiag(seq);
            LastPrint = $"#{seq} {print}";
            _myPrints[seq] = print;
            if (_myPrints.Count > 400)
            {
                _myPrints.Remove(_myPrints.Keys.Min());
            }
            if (Multiplayer.IsHost)
            {
                _hostPrints[seq] = print;
                CheckPrints(seq);
            }
            else
            {
                Multiplayer.ToHost(NetMsg.Make("print", new { Seq = seq, Print = print }));
            }
            PrintReported?.Invoke(seq, print);
        }
        // Test-only
        static HashSet<int> _diagKeys;
        static Dictionary<int, string> _diagNames;
        static void UnloadDiag(long seq)
        {
            if (Environment.GetEnvironmentVariable("LIGHTREALM_MP_UNLOADDIAG") != "1" || Game1.GameWorld == null)
            {
                return;
            }
            var led = Game1.GameWorld.EntityLedger;
            if (_diagKeys != null && _diagKeys.Count - led.Count > 100)
            {
                var gone = _diagKeys.Where(k => !led.ContainsKey(k)).OrderBy(k => k).Select(k => k + " " + (_diagNames.TryGetValue(k, out var n) ? n : "?"));
                try { System.IO.File.AppendAllLines(Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") + ".unload.txt", new[] { Loc.En("multiplayer_game.after") + seq }.Concat(gone)); } catch { }
            }
            _diagKeys = new HashSet<int>(led.Keys);
            _diagNames = led.Where(kv => kv.Value != null).ToDictionary(kv => kv.Key, kv => kv.Value.GetType().Name + ":" + (kv.Value is Object o ? o.Type : kv.Value.Name));
        }
        public static string LastPrint = "";
        public static Action<long, string> PrintReported;

        static void CheckPrints(long seq)
        {
            if (!_hostPrints.TryGetValue(seq, out var mine) || !_clientPrints.TryGetValue(seq, out var theirs))
            {
                return;
            }
            foreach (var kv in theirs.ToList())
            {
                if (kv.Value != mine)
                {
                    var p = Multiplayer.Player(kv.Key);
                    if (p != null && !_resyncing.Contains(p.Id))
                    {
                        Multiplayer.Notice(Loc.S("multiplayer_game.s_game_stopped_matching_after_action", ("name", p.Name), ("seq", seq)));
                        Resync(p);
                    }
                }
                theirs.Remove(kv.Key);
            }
        }

        static readonly HashSet<int> _resyncing = new HashSet<int>();
        public static int ResyncCount;

        public static void Resync(MpPlayer p)
        {
            _resyncing.Add(p.Id);
            ResyncCount++;
            Multiplayer.SendWorld(p, Newtonsoft.Json.JsonConvert.SerializeObject(BuildResumeState()));
        }

        static string SharedState()
        {
            string st = string.IsNullOrEmpty(Game1.StateToSwitchTo) ? Game1.GameState : Game1.StateToSwitchTo;
            if (st == "optionsmenu")
            {
                st = G?.LastStoredGameStateForMenu ?? "partyturn";
            }
            if (FreeScreens.Is(st) && FreeScreens.Under != null)
            {
                st = FreeScreens.Under; // the shared screen under a no-time screen
            }
            if (st == "tradegui" || st == "crafting" || st == "charedit" || st == "partymanagement" || st == "imbuementmanage" || string.IsNullOrEmpty(st) || st == "optionsmenu")
            {
                st = "partyturn";
            }
            return st;
        }

        static ResumeState BuildResumeState()
        {
            var turn = Game1.MostRecentPartyTurnArchitect;
            return new ResumeState
            {
                LastSeq = _lastApplied, HostSeq = _hostSeq,
                Owners = _ownerOf.ToDictionary(k => k.Key, k => k.Value),
                CarriedFor = _carriedFor.ToDictionary(k => k.Key, k => k.Value),
                AutoTurnOn = Game1.AutoTurnOn,
                MessagesThisLoad = Game1.MessagesThisLoad.Where(e => e != null).Select(e => e.ID).ToList(),
                ObjectsToDeleteOnUnload = Game1.ObjectsToDeleteOnUnload.Where(e => e != null).Select(e => e.ID).ToList(),
                LoadedHooks = Game1.LoadedHooks.Where(e => e != null).Select(e => e.ID).ToList(),
                LoadedFinalPointers = Game1.LoadedFinalPointers.Where(e => e != null).Select(e => e.ID).ToList(),
                LoadedAttackers = Game1.LoadedAttackers.Where(e => e != null).Select(e => e.ID).ToList(),
                Phase = Multiplayer.Phase,
                State = SharedState(),
                ArchitectIndex = Game1.ArchitectIndex,
                TicksSinceLoad = Game1.TicksSinceLoad,
                LoadedIds = Game1.LoadedArchitects.Select(a => a?.ID ?? 0).ToList(),
                TurnId = turn?.ID ?? 0,
                MassTravel = Game1.MassTravelOrderMode,
                Leader = GroupTravel.LeaderId,
                StoredEventId = Game1.StoredEvent?.ID ?? 0,
                Timeline = Lightrealm.Timeline.Save(),
            };
        }

        public static string SessionJson() => Newtonsoft.Json.JsonConvert.SerializeObject(new
        {
            Multiplayer.LocalId, Multiplayer.LocalName, Multiplayer.IsHost, LastApplied = _lastApplied,
            Players = Multiplayer.Players.Select(p => new { p.Id, p.Name, p.ArchitectId }).ToList(),
            Owners = _ownerOf.ToDictionary(k => k.Key, k => k.Value),
        }, Newtonsoft.Json.Formatting.Indented);

        static bool CanApply(NetAction a)
        {
            switch (a.Kind)
            {
                case "search": return Game1.GameState == "choosepreferences" || Game1.GameState == "mpcharwait" || Multiplayer.Phase == "prefs";
                case "begin": return Game1.GameState == "mpcharwait" && string.IsNullOrEmpty(Game1.StateToSwitchTo);
                case "driftprep": return Game1.GameState == "driftrole" && string.IsNullOrEmpty(Game1.StateToSwitchTo);
                case "driftbegin": return Game1.GameState == "mpcharwait" && string.IsNullOrEmpty(Game1.StateToSwitchTo);
                default: return Realms.RealmwalkerNet.Handles(a.Kind) ? Realms.RealmwalkerNet.CanApply(a) : TurnActions.CanApply(a);
            }
        }

        static void Apply(NetAction a)
        {
            switch (a.Kind)
            {
                case "search": ApplySearch(a.Data.ToObject<List<Prefs>>()); break;
                case "begin": ApplyBegin(a.Data.ToObject<List<CharChoice>>()); break;
                case "driftprep": ApplyDriftPrep(); break;
                case "driftbegin": ApplyDriftBegin(a.Data.ToObject<List<DriftPick>>()); break;
                default:
                    if (Realms.RealmwalkerNet.Handles(a.Kind))
                    {
                        Realms.RealmwalkerNet.Apply(a);
                    }
                    else
                    {
                        // whose action this is
                        Game1.ObservationActor = Game1.MostRecentPartyTurnArchitect;
                        try { TurnActions.Apply(a); }
                        finally { Game1.ObservationActor = null; }
                    }
                    break;
            }
        }

        // messages
        public static void HostHandle(NetMsg m, MpPlayer from)
        {
            switch (m.Type)
            {
                case "submit":
                {
                    var a = m.Get<NetAction>();
                    a.Player = from.Id;
                    HostOrder(a);
                    break;
                }
                case "print":
                {
                    long seq = (long)m.Body["Seq"];
                    if (!_clientPrints.TryGetValue(seq, out var d))
                    {
                        _clientPrints[seq] = d = new Dictionary<int, string>();
                    }
                    d[from.Id] = (string)m.Body["Print"];
                    CheckPrints(seq);
                    break;
                }
                case "prefs":
                {
                    var p = m.Get<Prefs>(); p.Player = from.Id;
                    _prefs[from.Id] = p;
                    from.PrefsLocked = true;
                    Multiplayer.SendPlayers();
                    TryRunSearch();
                    break;
                }
                case "driftrole":
                {
                    var c = m.Get<DriftPick>(); c.Player = from.Id;
                    _driftPicks[from.Id] = c;
                    from.StatsLocked = true;
                    Multiplayer.SendPlayers();
                    TryBeginDrift();
                    break;
                }
                case "chardone":
                {
                    var c = m.Get<CharChoice>(); c.Player = from.Id;
                    _chars[from.Id] = c;
                    from.StatsLocked = true;
                    Multiplayer.SendPlayers();
                    TryBegin();
                    break;
                }
                case "resumecheck":
                {
                    bool have = (bool)m.Body["HaveWorld"];
                    long last = (long)m.Body["LastSeq"];
                    string theirPrint = (string)m.Body["Print"];
                    bool matches = have && last <= _lastApplied && (last == 0 || !_hostPrints.TryGetValue(last, out var hp) || hp == theirPrint);
                    if (matches)
                    {
                        // a connection blip and their world still matches: resend whatever they missed
                        foreach (var a in _sent.Where(x => x.Seq > last)) Multiplayer.ToPlayer(from, NetMsg.Make("act", a));
                        Multiplayer.ToPlayer(from, NetMsg.Make("caughtup", new { Seq = _sent.Count > 0 ? _sent[^1].Seq : _lastApplied }));
                        Multiplayer.Notice(Loc.S("multiplayer_game.is_back", ("from", from.Name)));
                    }
                    else
                    {
                        // they restarted, or what they have doesn't match: send our world as it is now
                        Multiplayer.Notice((have ? Loc.S("multiplayer_game.is_back_but_their_world_differs", ("from", from.Name)) : Loc.S("multiplayer_game.is_back_sending_them_the_world", ("from", from.Name))));
                        Resync(from);
                    }
                    Realms.RealmwalkerNet.HostRejoined(from);   // a Realmwalker character held while they were away wakes up
                    if (_carriedFor.ContainsValue(from.Id))
                    {
                        Submit("giveback", 0, Game1.GameState, new { Player = from.Id, Name = from.Name });
                    }
                    break;
                }
                case "resynced":
                    _resyncing.Remove(from.Id);
                    {
                        // resend whatever was put in order after their snapshot, then say how far that goes
                        long after = (long?)m.Body?["After"] ?? _lastApplied;
                        foreach (var a in _sent.Where(x => x.Seq > after)) Multiplayer.ToPlayer(from, NetMsg.Make("act", a));
                        Multiplayer.ToPlayer(from, NetMsg.Make("caughtup", new { Seq = _sent.Count > 0 ? Math.Max(after, _sent[^1].Seq) : after }));
                    }
                    Multiplayer.Notice(Loc.S("multiplayer_game.now_has_the_host_s_world", ("from", from.Name)));
                    break;
                case "grouptravel":
                    // group travel (see GroupTravel.cs)
                    TurnActions.GroupTravelHost(m, from);
                    break;
                case "ping":
                    Multiplayer.ToAll(new NetMsg { Type = "ping", From = from.Id, Body = m.Body });
                    MapPing.Receive(from.Id, (int)m.Body["X"], (int)m.Body["Z"]);
                    break;
                default:
                    Realms.RealmwalkerNet.HostHandle(m, from);
                    break;
            }
        }

        public static void ClientHandle(NetMsg m)
        {
            switch (m.Type)
            {
                case "act": _incoming.Enqueue(m.Get<NetAction>()); break;
                case "caughtup": _catchUpTo = (long)m.Body["Seq"]; break;
                case "desync": Desync = (string)m.Body["Text"]; Multiplayer.Notice(Loc.S("multiplayer_game.desync", ("desync", Desync))); break;
                case "grouptravel": GroupTravelClient(m); break;
                case "ping": MapPing.Receive(m.From, (int)m.Body["X"], (int)m.Body["Z"]); break;
                default: Realms.RealmwalkerNet.ClientHandle(m); break;
            }
        }

        public sealed class ResumeState
        {
            public long LastSeq, HostSeq; public Dictionary<int, int> Owners; public string Phase, State;
            public Dictionary<int, int> CarriedFor;
            public bool AutoTurnOn = true;
            public List<int> MessagesThisLoad, ObjectsToDeleteOnUnload, LoadedHooks, LoadedFinalPointers, LoadedAttackers;
            public int ArchitectIndex, TicksSinceLoad, TurnId, Leader, StoredEventId; public List<int> LoadedIds; public bool MassTravel;
            // the Timeline's clocks and mode (Timeline.cs)
            public Timeline.State Timeline;
        }

        public static bool Receiving;

        public static void BeginCatchUp() { _catchUpTo = long.MaxValue; TurnActions.ForgetOwnInFlight(); }

        public static void AskToResume(bool haveWorld)
        {
            _catchUpTo = long.MaxValue;   // until the host says how far its resend goes
            TurnActions.ForgetOwnInFlight();
            Multiplayer.ToHost(NetMsg.Make("resumecheck", new { HaveWorld = haveWorld && Game1.GameWorld != null, LastSeq = _lastApplied, Print = _myPrints.TryGetValue(_lastApplied, out var p) ? p : "" }));
            if (_myPrefsLocked && _sentPrefs != null)
            {
                Multiplayer.ToHost(NetMsg.Make("prefs", _sentPrefs));
            }
            if (_myCharDone && _sentChar != null)
            {
                Multiplayer.ToHost(NetMsg.Make("chardone", _sentChar));
            }
            if (_myDriftDone && _sentDrift != null)
            {
                Multiplayer.ToHost(NetMsg.Make("driftrole", _sentDrift));
            }
        }
        static readonly Dictionary<long, string> _myPrints = new Dictionary<long, string>();

        public static void ResumeFromTransfer(string extra)
        {
            var st = Newtonsoft.Json.JsonConvert.DeserializeObject<ResumeState>(extra);
            _lastApplied = st.LastSeq;
            // the world is as of the host's last applied action
            _catchUpTo = long.MaxValue;
            _ownerOf.Clear();
            foreach (var kv in st.Owners) _ownerOf[kv.Key] = kv.Value;
            _carriedFor.Clear();
            if (st.CarriedFor != null)
            {
                foreach (var kv in st.CarriedFor) _carriedFor[kv.Key] = kv.Value;
            }
            Game1.AutoTurnOn = st.AutoTurnOn;   // the shared imbuement setting
            List<T> Take<T>(List<int> ids) where T : Entity => (ids ?? new List<int>()).Select(id => Entity.EntityGetOrNull<T>(id)).Where(e => e != null).ToList();
            Game1.MessagesThisLoad = Take<Message>(st.MessagesThisLoad);
            Game1.ObjectsToDeleteOnUnload = Take<Object>(st.ObjectsToDeleteOnUnload);
            Game1.LoadedHooks = Take<Entity>(st.LoadedHooks);
            Game1.LoadedFinalPointers = Take<Entity>(st.LoadedFinalPointers);
            Game1.LoadedAttackers = Take<Architect>(st.LoadedAttackers);
            Multiplayer.Phase = st.Phase;
            // the turn order and the loaded district live outside the world
            Game1.LoadedArchitects = (st.LoadedIds ?? new List<int>()).Select(id => Entity.EntityGet<Architect>(id)).Where(a => a != null).ToList();
            Game1.LoadedArchitectsToRemove = new List<Architect>();
            Game1.ArchitectIndex = st.ArchitectIndex;
            Game1.TicksSinceLoad = st.TicksSinceLoad;
            Game1.MostRecentPartyTurnArchitect = st.TurnId != 0 ? Entity.EntityGet<Architect>(st.TurnId) : OwnCharacter();
            Game1.LastLoadedDistrict = Game1.MostRecentPartyTurnArchitect?.District;
            Game1.MassTravelOrderMode = st.MassTravel;
            GroupTravel.LeaderId = st.Leader;
            Game1.StoredEvent = st.StoredEventId != 0 ? Entity.EntityGet<Unit>(st.StoredEventId) : null;
            Timeline.Load(st.Timeline);
            var mine = OwnCharacter();
            if (mine != null)
            {
                Game1.TheChosenOne = mine;
                foreach (var a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects) { a.ReferredToNames.Remove("myself"); a.ReferredToNames.Remove("me"); }
                mine.AddReferredToName("myself"); mine.AddReferredToName("me");
            }
            if (Game1.MostRecentPartyTurnArchitect != null)
            {
                Game1.AllSubjects = Game1.CollectAllSubjects(Game1.MostRecentPartyTurnArchitect, "none");
            }
            TurnActions.Reset();
            Desync = null;
            Receiving = false;
            Multiplayer.SetStatus("");
            Game1.GameState = st.State;
            Game1.StateToSwitchTo = "";
            Game1.GameStateSwitchTicks = 250;
            if (st.State == "travelmenu")
            {
                Game1.UpdateTravelButtons();
            }
            Multiplayer.Notice(Loc.S("multiplayer_game.your_world_was_replaced_with_the"));
            Multiplayer.ToHost(NetMsg.Make("resynced", new { After = _lastApplied }));
        }

        // ownership
        static readonly Dictionary<int, int> _ownerOf = new Dictionary<int, int>();   // architect id -> player id

        public static int OwnerOf(Architect a) => a != null && _ownerOf.TryGetValue(a.ID, out int p) ? p : -1;
        public static void SetOwner(Architect a, int player)
        {
            if (a != null)
            {
                _ownerOf[a.ID] = player;
            }
        }
        // Someone joined the party because of
        public static void Adopt(Architect joiner, Architect cause)
        {
            if (!Multiplayer.Active || joiner == null || OwnerOf(joiner) >= 0)
            {
                return;
            }
            for (int i = 0; i < 4 && cause != null && OwnerOf(cause) < 0; i++) cause = cause.UndeadCreator;   // (an undead's own undead: its maker's)
            if (cause != null && OwnerOf(cause) >= 0)
            {
                SetOwner(joiner, OwnerOf(cause));
            }
        }
        public static bool IsMine(Architect a) => !Multiplayer.Active || OwnerOf(a) == Multiplayer.LocalId || (OwnerOf(a) < 0 && Multiplayer.IsHost);
        public static Architect ViewCharacter()
        {
            if (!Multiplayer.Active || Multiplayer.Phase != "game")
            {
                return null;
            }
            if (Game1.GameState != "partyturn" && Game1.GameState != "otherturn" && Game1.GameState != "charedit")
            {
                return null; // (the appearance editor dresses your own character)
            }
            var turn = Game1.MostRecentPartyTurnArchitect;
            var mine = OwnCharacter();
            // your own screen, always from your own character
            if (mine == null || mine == turn || !mine.IsAlive || mine.Block == null)
            {
                return null;
            }
            return mine;
        }

        public static Architect SoloFieldViewer()
        {
            if (Multiplayer.Active)
            {
                return null;
            }
            if (Game1.GameState != "partyturn" && Game1.GameState != "otherturn" && Game1.GameState != "reaction")
            {
                return null;
            }
            var turn = Game1.MostRecentPartyTurnArchitect;
            var viewer = SoloViewer();
            if (viewer == null || viewer == turn || viewer.Block == null || turn == null)
            {
                return null;
            }
            if (turn.Block != viewer.Block || turn.Room != viewer.Room)
            {
                return null;
            }
            return viewer;
        }

        static Architect SoloViewer()
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty;
            if (party == null || party.Architects.Count < 2)
            {
                return null;
            }
            var lead = Game1.TheChosenOne;
            if (lead != null && lead.IsAlive && party.Architects.Contains(lead))
            {
                return lead;
            }
            return party.Architects.FirstOrDefault(a => a.IsAlive);
        }

        public static Architect OwnCharacter()
        {
            var w = Game1.GameWorld;
            var party = w?.GamePlayerAssociation?.ActiveParty?.Architects;
            return party?.FirstOrDefault(a => OwnerOf(a) == Multiplayer.LocalId && a.IsAlive) ?? party?.FirstOrDefault(a => OwnerOf(a) == Multiplayer.LocalId);
        }

        // character creation
        public sealed class Prefs { public int Player; public int Race; public int Sex; public bool RightHanded; }
        public sealed class CharChoice
        {
            public int Player;
            public bool Scaling;
            public bool Timeline; public int TimelineCap;
            // the lobby's console commands option (ConsoleCommands.cs)
            public bool Console;
            public int Str, Agl, Dex, End, Cre, Cha, Foc;
            public string Inspiration;
            public bool Companion;
        }

        static readonly Dictionary<int, Prefs> _prefs = new Dictionary<int, Prefs>();
        static readonly Dictionary<int, CharChoice> _chars = new Dictionary<int, CharChoice>();
        static bool _myPrefsLocked, _myCharDone;
        public static bool MyPrefsLocked => _myPrefsLocked;

        // Everyone: the host pressed Start
        public static void Begin()
        {
            Reset();
            if (Game1.GameWorld?.Campaign != null)
            {
                Realms.RealmwalkerNet.Begin();
                return;
            } // Realmwalker: its own character creator
            foreach (var p in Multiplayer.Players) { p.PrefsLocked = false; p.StatsLocked = false; }
            if (Multiplayer.DriftMode)
            {
                // Drift: everyone sees the same faction and roles
                Multiplayer.Phase = "driftrole";
                DriftSetup.Chosen = null; DriftSetup.Problem = null; DriftSetup.Offered.Clear(); DriftSetup.Past.Clear();
                Game1.SwitchState("driftrole", true);
                if (Multiplayer.IsHost)
                {
                    Submit("driftprep", 0, "driftrole");
                }
                return;
            }
            BeginChronicle();
        }

        static void BeginChronicle()
        {
            Multiplayer.Phase = "prefs";
            foreach (var p in Multiplayer.Players) { p.PrefsLocked = false; p.StatsLocked = false; }
            Game1.AlreadyTriedASearch = false;
            Game1.SwitchState("choosepreferences", true);
        }

        // Drift
        public sealed class DriftPick
        {
            public int Player;
            public string Role;
            public bool Companion;
            public bool Scaling, Console, Timeline; public int TimelineCap;
        }
        static readonly Dictionary<int, DriftPick> _driftPicks = new Dictionary<int, DriftPick>();
        static bool _myDriftDone;
        static DriftPick _sentDrift;

        static void ApplyDriftPrep()
        {
            if (DriftSetup.Prepare(Game1.GameWorld))
            {
                return;
            }
            Multiplayer.Notice(Loc.S("drift.mp.no_faction"));
            Multiplayer.DriftMode = false;
            BeginChronicle();
        }

        // this player picked a role on the Drift role screen
        public static void DriftRolePicked(DriftSetup.Role role)
        {
            if (_myDriftDone || role == null || DriftSetup.Chosen == null)
            {
                return;
            }
            _myDriftDone = true;
            var c = new DriftPick { Player = Multiplayer.LocalId, Role = role.Id, Companion = Companion.Enabled };
            Game1.SwitchState("mpcharwait", true);
            if (Multiplayer.IsHost)
            {
                _driftPicks[0] = c;
                Multiplayer.Me.StatsLocked = true;
                Multiplayer.SendPlayers();
                TryBeginDrift();
            }
            else
            {
                _sentDrift = c;
                Multiplayer.ToHost(NetMsg.Make("driftrole", c));
            }
        }

        static void TryBeginDrift()
        {
            if (!Multiplayer.IsHost || Multiplayer.Phase != "driftrole")
            {
                return;
            }
            if (Multiplayer.Players.Any(p => !_driftPicks.ContainsKey(p.Id)))
            {
                return;
            }
            var picks = Multiplayer.Players.OrderBy(p => p.Id).Select(p => _driftPicks[p.Id]).ToList();
            foreach (var c in picks) { c.Scaling = Multiplayer.EnemyScaling; c.Console = Multiplayer.ConsoleOn; c.Timeline = Multiplayer.TimelineMode; c.TimelineCap = Multiplayer.TimelineCapSeconds * 10; }
            Submit("driftbegin", 0, "mpcharwait", picks);
        }

        static void ApplyDriftBegin(List<DriftPick> picks)
        {
            var w = Game1.GameWorld;
            var party = DriftSetup.BeginParty(picks.Select(p => (p.Player, p.Role, p.Companion)).ToList());
            if (party == null)
            {
                Multiplayer.Notice(DriftSetup.Problem ?? Loc.T("drift.mp.no_faction"));
                Multiplayer.DriftMode = false;
                w.Drift = null;
                foreach (var p in Multiplayer.Players) p.StatsLocked = false;
                BeginChronicle();
                return;
            }
            _ownerOf.Clear();
            for (int i = 0; i < picks.Count; i++)
            {
                _ownerOf[party[i].ID] = picks[i].Player;
                var mp = Multiplayer.Player(picks[i].Player);
                if (mp != null)
                {
                    mp.ArchitectId = party[i].ID;
                }
            }
            var leader = party[0];
            Game1.MostRecentPartyTurnArchitect = leader;

            // as ApplyBegin
            Game1.LoadedArchitects = new List<Architect>();
            Game1.LoadedArchitectsToRemove = new List<Architect>();
            Game1.ArchitectIndex = 0;
            Game1.TicksSinceLoad = 0;
            Game1.Announcements.Clear();
            Game1.BlindAnnouncements.Clear();
            Game1.AnnouncementsLastTick = 0;
            leader.District.Load();
            foreach (var a in party)
            {
                if (!w.Calamity.Contains(a))
                {
                    a.TryComment("startup", 100);
                }
            }
            if (!DriftSetup.PlaceAtStart(party))
            {
                var outskirts = leader.District.DistrictMap[Game1.r.Next(leader.District.DistrictMap.Count)];
                foreach (var a in party) { a.Block = outskirts; outskirts.Architects.Add(a); }
            }
            EnemyScaling.Begin(w, picks.Count, picks[0].Scaling);
            ConsoleCommands.Begin(w, picks[0].Console);
            Timeline.Begin(picks[0].Timeline, picks[0].TimelineCap);
            Game1.LoadIntoWorldFirstTime = false;
            Multiplayer.Phase = "game";

            // my own opening (no dice: the synopsis is read straight from the world)
            var mine = OwnCharacter() ?? leader;
            var myPick = picks.FirstOrDefault(p => p.Player == Multiplayer.LocalId) ?? picks[0];
            Game1.TheChosenOne = mine;
            Game1.DoCompanionThing = myPick.Companion;
            foreach (var a in party) { a.ReferredToNames.Remove("myself"); a.ReferredToNames.Remove("me"); }
            mine.AddReferredToName("myself"); mine.AddReferredToName("me");
            Game1.Exposition.Clear();
            foreach (var line in DriftSetup.Synopsis(w, w.Drift.Faction, mine, w.Drift, myPick.Role, party))
                Game1.Exposition.Add(new TextStorage(line, UITheme.Text, new EntityList<Entity>() { w.Drift.Faction }));
            var others = picks.Where(c => c.Player != Multiplayer.LocalId).Select(c => $"{Multiplayer.Player(c.Player)?.Name ?? "?"} plays {party[picks.IndexOf(c)].Name}").ToList();
            if (others.Count > 0)
            {
                Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.travelling_with_you", ("join", string.Join("; ", others))), UITheme.Ally, new EntityList<Entity>()));
            }
            Game1.OpeningExposition = true;
            Game1.ExpositionParagraphs = true;
            Game1.SwitchState("exposition", true);
        }

        public static void UpdatePrefsScreen(Game1 g)
        {
            Game1.PassQuarterCentury.InvisibleLock = true;
            Game1.FindPerson.InvisibleLock = true;
            Game1.ReturnToTitleScreenFromWorldGen.InvisibleLock = true;
            g.KeysNewlyPressed.Remove(Keys.C);
            g.KeysNewlyPressed.Remove(Keys.F);
            Game1.Search.Text = _myPrefsLocked ? Loc.EnLabel("button.locked_in") : Loc.EnLabel("button.lock_in");
            Game1.Search.Disabled = _myPrefsLocked;
            Game1.ToggleRace.Disabled = Game1.ToggleSex.Disabled = Game1.ToggleHandedness.Disabled = _myPrefsLocked;
            if (_myPrefsLocked)
            {
                g.KeysNewlyPressed.Remove(Keys.D1);
                g.KeysNewlyPressed.Remove(Keys.D2);
                g.KeysNewlyPressed.Remove(Keys.D3);
            }
        }

        // Back to normal for singleplayer
        public static void RestoreSingleplayerScreens()
        {
            Game1.PassQuarterCentury.InvisibleLock = false;
            Game1.FindPerson.InvisibleLock = false;
            Game1.ReturnToTitleScreenFromWorldGen.InvisibleLock = false;
            Game1.Search.Text = "Search";
            Game1.Search.Disabled = Game1.ToggleRace.Disabled = Game1.ToggleSex.Disabled = Game1.ToggleHandedness.Disabled = false;
        }

        public static void LockPrefs()
        {
            if (_myPrefsLocked)
            {
                return;
            }
            _myPrefsLocked = true;
            var p = new Prefs { Player = Multiplayer.LocalId, Race = Game1.CurrentlySelectingRace, Sex = Game1.CurrentlySelectingSex, RightHanded = Game1.CurrentlySelectingHandedness };
            if (Multiplayer.IsHost)
            {
                _prefs[0] = p;
                Multiplayer.Me.PrefsLocked = true;
                Multiplayer.SendPlayers();
                TryRunSearch();
            }
            else
            {
                _sentPrefs = p;
                Multiplayer.ToHost(NetMsg.Make("prefs", p));
            }
        }

        static void TryRunSearch()
        {
            if (!Multiplayer.IsHost || Multiplayer.Phase != "prefs")
            {
                return;
            }
            if (Multiplayer.Players.Any(p => !_prefs.ContainsKey(p.Id)))
            {
                return;
            }
            Submit("search", 0, "choosepreferences", Multiplayer.Players.OrderBy(p => p.Id).Select(p => _prefs[p.Id]).ToList());
        }

        public static Action<string> SearchTrace;
        static void ApplySearch(List<Prefs> prefs)
        {
            var w = Game1.GameWorld;
            Dictionary<int, Architect> found = null;
            Location where = null;
            int months = 0;
            SearchTrace?.Invoke("start " + DeterminismTest.QuickPrint(w));
            for (; months < 24 && found == null; months++)
            {
                if (months > 0)
                {
                    w.ProgressDays(28, true);
                    SearchTrace?.Invoke("month " + months + " " + DeterminismTest.QuickPrint(w));
                }
                for (int tier = 0; tier < 3 && found == null; tier++)
                {
                    // candidates per location, in the same order singleplayer searches (newest people first)
                    var byLocation = new Dictionary<Location, List<Architect>>();
                    var order = new List<Location>();
                    foreach (Architect a in w.AllHistoricalArchitects.AsEnumerable().Reverse())
                    {
                        if (!a.IsAlive || a.Location == null || !w.SettlementTypes.Contains(a.Location.Type))
                        {
                            continue;
                        }
                        if (a.Reputation <= -40 || a.IsCalamity || a.Bound || !w.HumanoidRaces.Contains(a.Race) || a.Level > 1)
                        {
                            continue; // level 1 starts only
                        }
                        if (tier < 2 && !(a.Location.TradersAtThisLocation.Count() > 0 && a.Location.Market != null))
                        {
                            continue;
                        }
                        if (tier < 1 && !a.Grievances.Any(g => w.Calamity.Any(c => c.ID == g.Item1)))
                        {
                            continue;
                        }
                        if (!byLocation.TryGetValue(a.Location, out var list))
                        {
                            byLocation[a.Location] = list = new List<Architect>();
                            order.Add(a.Location);
                        }
                        list.Add(a);
                    }
                    foreach (var loc in order)
                    {
                        var pool = byLocation[loc];
                        var pick = new Dictionary<int, Architect>();
                        foreach (var p in prefs)
                        {
                            var race = w.HumanoidRaces[p.Race - 1];
                            var who = pool.FirstOrDefault(a => a.Sex == Game1.Sexes[p.Sex] && a.Race == race && !pick.ContainsValue(a));
                            if (who == null)
                            {
                                pick = null;
                                break;
                            }
                            pick[p.Player] = who;
                        }
                        if (pick != null)
                        {
                            found = pick;
                            where = loc;
                            break;
                        }
                    }
                }
            }

            if (found == null)
            {
                Multiplayer.Notice(Loc.S("multiplayer_game.nowhere_has_a_character_for_everyone", ("months", months)));
                Multiplayer.Phase = "prefs";
                _prefs.Clear();
                _myPrefsLocked = false;
                foreach (var p in Multiplayer.Players) p.PrefsLocked = false;
                Game1.AlreadyTriedASearch = true;
                if (Game1.GameState != "choosepreferences")
                {
                    Game1.SwitchState("choosepreferences", true);
                }
                return;
            }
            if (months > 1)
            {
                Multiplayer.Notice(Loc.S("multiplayer_game.month_passed_while_finding_a_place", ("value", months - 1), ("choice", (months == 2 ? "" : "s"))));
            }

            // the party: everyone's character, the first player leading
            var ordered = prefs.Select(p => found[p.Player]).ToList();
            var leader = ordered[0];
            foreach (var a in ordered) a.PopulateSelf(true);
            w.StoredLocation = where;
            w.GamePlayerAssociation = new Association(new EntityList<Architect>(ordered), "adventurer", leader, where, true);
            _ownerOf.Clear();
            int Month = ((int)Math.Round((decimal)(w.Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(w.Cycle / 290304000), MidpointRounding.ToZero);
            string Date = "(" + Month + "/" + Year + ")";
            foreach (var p in prefs)
            {
                var a = found[p.Player];
                _ownerOf[a.ID] = p.Player;
                a.District?.DistrictArchitects.Remove(a);
                a.District = a.Location.Districts[0];
                if (a.Group != null && a.Group != w.GamePlayerAssociation.ActiveParty)
                {
                    w.HistoricalEvents.Add(new Event(Date + " " + a.Name + " left " + a.Group.Name + (" " + Loc.En("multiplayer_game.for_mysterious_reasons")), a.Location.Region, new EntityList<Entity>() { a, a.Group }));
                    a.Group.Architects.Remove(a);
                }
                a.Group = w.GamePlayerAssociation.ActiveParty;
                a.MainInteractionAppendage = a.FindBodyPart(p.RightHanded ? "right hand" : "left hand");
                a.OffInteractionAppendage = a.FindBodyPart(p.RightHanded ? "left hand" : "right hand");
                a.Bound = false;
                var mp = Multiplayer.Player(p.Player);
                if (mp != null)
                {
                    mp.ArchitectId = a.ID;
                }
            }
            w.ProgressToNextMorning();

            // my own character: on to picking stats, like singleplayer
            var mine = found.TryGetValue(Multiplayer.LocalId, out var m) ? m : leader;
            Game1.TheChosenOne = mine;
            Game1.MostRecentPartyTurnArchitect = leader;
            var grudges = mine.Grievances.Where(g => w.Calamity.Any(c => c.ID == g.Item1)).ToList();
            Game1.FoundLegitimately = grudges.Count > 0 && mine.Location.TradersAtThisLocation.Count() > 0;
            if (grudges.Count > 0)
            {
                Game1.GrievanceDoer = World.EntityGet<Entity>(grudges[0].Item1)?.Name ?? "";
                Game1.GrievanceReason = grudges[0].Item2;
            }
            Multiplayer.Phase = "stats";
            foreach (var p in Multiplayer.Players) p.StatsLocked = false;
            _chars.Clear(); _myCharDone = false;
            G.CurrentlyAssigningSkill = 7;
            G.StoredStr = G.StoredAgl = G.StoredDex = G.StoredEnd = G.StoredCre = G.StoredCha = G.StoredFoc = 0;
            Game1.InspirationSelected = "";
            G.RemoveStatButtons(Game1.Buttons);
            Game1.UpdateStatButtons();
            Game1.SwitchState("pickstatpreferences", true);
        }

        public static void CharDone()
        {
            if (_myCharDone)
            {
                return;
            }
            _myCharDone = true;
            var c = new CharChoice
            {
                Player = Multiplayer.LocalId,
                Str = G.StoredStr, Agl = G.StoredAgl, Dex = G.StoredDex, End = G.StoredEnd, Cre = G.StoredCre, Cha = G.StoredCha, Foc = G.StoredFoc,
                Inspiration = Game1.InspirationSelected, Companion = Game1.DoCompanionThing,
            };
            Game1.SwitchState("mpcharwait", true);
            if (Multiplayer.IsHost)
            {
                _chars[0] = c;
                Multiplayer.Me.StatsLocked = true;
                Multiplayer.SendPlayers();
                TryBegin();
            }
            else
            {
                _sentChar = c;
                Multiplayer.ToHost(NetMsg.Make("chardone", c));
            }
        }

        // a joiner's character-creation choices
        static Prefs _sentPrefs;
        static CharChoice _sentChar;

        static void TryBegin()
        {
            if (!Multiplayer.IsHost || Multiplayer.Phase != "stats")
            {
                return;
            }
            if (Multiplayer.Players.Any(p => !_chars.ContainsKey(p.Id)))
            {
                return;
            }
            var begin = Multiplayer.Players.OrderBy(p => p.Id).Select(p => _chars[p.Id]).ToList();
            foreach (var c in begin) { c.Scaling = Multiplayer.EnemyScaling; c.Console = Multiplayer.ConsoleOn; c.Timeline = Multiplayer.TimelineMode; c.TimelineCap = Multiplayer.TimelineCapSeconds * 10; }
            Submit("begin", 0, "mpcharwait", begin);
        }

        static void ApplyBegin(List<CharChoice> chars)
        {
            var w = Game1.GameWorld;
            var party = w.GamePlayerAssociation.ActiveParty;
            Architect Char(int player) => party.Architects.First(a => OwnerOf(a) == player);
            var leader = Char(chars[0].Player);
            Game1.MostRecentPartyTurnArchitect = leader;

            foreach (var c in chars)
            {
                var a = Char(c.Player);
                a.District = a.Location.Districts[0];
                if (c.Companion)
                {
                    a.CompanionColor = Game1.Colors[Game1.r.Next(Game1.Colors.Count)];
                }
                a.Strength = c.Str; a.Dexterity = c.Dex; a.Agility = c.Agl; a.Charisma = c.Cha; a.Focus = c.Foc; a.Creativity = c.Cre; a.Endurance = c.End;
                a.Energy = a.MaxEnergy;
            }

            // what the exposition screen does on the way in, for the whole party at once
            Game1.LoadedArchitects = new List<Architect>();
            Game1.LoadedArchitectsToRemove = new List<Architect>();
            Game1.ArchitectIndex = 0;
            Game1.TicksSinceLoad = 0;
            // a clean observations log to start, like singleplayer
            Game1.Announcements.Clear();
            Game1.BlindAnnouncements.Clear();
            Game1.AnnouncementsLastTick = 0;
            leader.District.Load();
            foreach (var c in chars)
            {
                var a = Char(c.Player);
                if (!w.Calamity.Contains(a))
                {
                    a.TryComment("startup", 100);
                }
            }
            var market = leader.Location.Market;
            Block outskirts = market == null ? leader.Location.Districts[0].DistrictMap[Game1.r.Next(49)] : null;
            foreach (var c in chars)
            {
                var a = Char(c.Player);
                if (market != null)
                {
                    a.Block = market.Block;
                    a.Room = market.Rooms[0];
                    market.Rooms[0].Architects.Add(a);
                }
                else
                {
                    a.Block = outskirts;
                    outskirts.Architects.Add(a);
                }
            }
            foreach (var c in chars) ApplyInspiration(Char(c.Player), c.Inspiration);
            EnemyScaling.Begin(w, chars.Count, chars.Count > 0 && chars[0].Scaling);
            ConsoleCommands.Begin(w, chars.Count > 0 && chars[0].Console);
            Timeline.Begin(chars.Count > 0 && chars[0].Timeline, chars.Count > 0 ? chars[0].TimelineCap : 0);
            Game1.LoadIntoWorldFirstTime = false;
            Multiplayer.Phase = "game";

            // my own pages, built with a local dice roll so the shared world's dice aren't touched
            var mine = OwnCharacter() ?? leader;
            Game1.TheChosenOne = mine;
            foreach (var a in party.Architects) { a.ReferredToNames.Remove("myself"); a.ReferredToNames.Remove("me"); }
            mine.AddReferredToName("myself"); mine.AddReferredToName("me");
            var saved = WorldRandom.Generating;
            WorldRandom.Generating = new SerializableRandom(Game1.FxRandom.Next(1, int.MaxValue));
            try { G.BuildExposition(mine); }
            finally { WorldRandom.Generating = saved; }
            Game1.Exposition.Add(new TextStorage("", Color.White, new EntityList<Entity>()));
            var others = chars.Where(c => c.Player != Multiplayer.LocalId).Select(c => $"{Multiplayer.Player(c.Player)?.Name ?? "?"} plays {Char(c.Player).Name}").ToList();
            if (others.Count > 0)
            {
                Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.travelling_with_you", ("join", string.Join("; ", others))), UITheme.Ally, new EntityList<Entity>()));
            }
            Game1.InspirationSelected = "";
            Game1.OpeningExposition = true;   // these pages are not copied into the observations log
            Game1.SwitchState("exposition", true);
        }

        static void ApplyInspiration(Architect a, string insp)
        {
            var w = Game1.GameWorld;
            if (string.IsNullOrEmpty(insp))
            {
                return;
            }
            LocString who = a.Name;
            if (insp == "Learn a random offensive spell.")
            {
                var offSpells = new List<string> { "expel", "water bolt", "chaos flare", "flash flame", "ice shock" };
                var options = new EntityList<Entity>(w.AllSpells.Where(s => offSpells.Contains(s.Metadata)).Except(a.SpellsKnown));
                if (options.Any())
                {
                    var s = options[Game1.r.Next(options.Count())];
                    a.SpellsKnown.Add(s);
                    Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.learned_a_new_spell", ("who", who), ("metadata", s.Metadata)), Color.White, new EntityList<Entity>() { s }));
                }
            }
            else if (insp == "Learn a random skill.")
            {
                var options = w.AllSkills.Except(a.SkillsKnown);
                if (options.Any())
                {
                    var s = options[Game1.r.Next(options.Count())];
                    a.SkillsKnown.Add(s);
                    Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.learned_a_new_skill", ("who", who), ("metadata", s.Metadata)), Color.White, new EntityList<Entity>() { s }));
                }
            }
            else if (insp == "Gain 2 random stat improvements.")
            {
                var stats = new List<string> { "Strength", "Dexterity", "Agility", "Endurance", "Charisma", "Focus", "Creativity" };
                for (int i = 0; i < 2 && stats.Count > 0; i++)
                {
                    int index = Game1.r.Next(stats.Count);
                    string st = stats[index]; stats.RemoveAt(index);
                    switch (st)
                    {
                        case "Strength": a.Strength++; break;
                        case "Dexterity": a.Dexterity++; break;
                        case "Agility": a.Agility++; break;
                        case "Endurance": a.Endurance++; break;
                        case "Charisma": a.Charisma++; break;
                        case "Focus": a.Focus++; break;
                        case "Creativity": a.Creativity++; break;
                    }
                    Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.increased_by_1", ("who", who), ("st", st)), Color.White, new EntityList<Entity>()));
                }
            }
            else if (insp == "Gain +5 Max Energy.")
            {
                a.MaxEnergyInspiration = true;
                Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.s_max_energy_has_been_increased", ("who", who)), Color.White, new EntityList<Entity>()));
            }
            else if (insp == "Obtain some Magical Items.")
            {
                int count = w.rnd.Next(2, 4);
                var items = new List<Object>(); var names = new List<string>();
                for (int i = 0; i < count; i++) { var item = w.MagicalSuperLoot(8); a.Inventory.Add(item); items.Add(item); names.Add(item.ReferredToNames[0]); }
                Game1.Announcements.Add(new TextStorage(Loc.S("multiplayer_game.obtained_some_magical_items", ("who", who), ("format_and_list", Game1.FormatAndList(names))), Color.White, new EntityList<Entity>(items)));
            }
        }

        // banner / overlay text
        public static string Banner()
        {
            if (!Multiplayer.Active)
            {
                return null;
            }
            if (Desync != null)
            {
                return Loc.T("multiplayer_game.out_of_sync", ("desync", Desync));
            }
            var rw = Realms.RealmwalkerNet.Banner();
            if (rw != null)
            {
                return rw;
            }
            switch (Multiplayer.Phase)
            {
                case "prefs":
                    return (_myPrefsLocked ? Loc.T("multiplayer_game.waiting_for_to_lock_in", ("name", Names(Multiplayer.Players.Where(p => !p.PrefsLocked)))) : Loc.T("multiplayer_game.choose_your_preferences_then_lock_in"));
                case "stats":
                    return _myCharDone ? (Loc.En("realmwalker_net.waiting_for") + " ") + Names(Multiplayer.Players.Where(p => !p.StatsLocked)) : null;
            }
            if (Multiplayer.Phase == "game" && PlayerOut(Multiplayer.LocalId) && Game1.GameState != "dead")
            {
                return Loc.T("multiplayer_game.you_have_fallen_watching_the_others");
            }
            return TurnActions.Banner();
        }

        public static bool PlayerOut(int player)
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || !_ownerOf.Values.Contains(player))
            {
                return false;
            }
            return !party.Any(a => a != null && a.IsAlive && OwnerOf(a) == player);
        }

        static readonly HashSet<int> _toldOut = new HashSet<int>();
        public static void WatchForFallen()
        {
            if (!Multiplayer.Active || Multiplayer.Phase != "game" || Game1.GameWorld == null)
            {
                _toldOut.Clear();
                return;
            }
            foreach (var p in Multiplayer.Players)
            {
                bool outNow = PlayerOut(p.Id);
                if (outNow && _toldOut.Add(p.Id))
                {
                    Timeline.Trace?.Invoke(Loc.En("multiplayer_game.player_has_fallen_voters_now", ("id", p.Id), ("T", string.Join(",", DisturbanceVote.Voters()))));   // (test log)
                    Multiplayer.Notice((p.Id == Multiplayer.LocalId ? Loc.S("multiplayer_game.all_your_characters_are_dead_you") : Loc.S("multiplayer_game.has_fallen_all_their_characters_are", ("name", p.Name))));
                }
                else if (!outNow)
                {
                    _toldOut.Remove(p.Id);
                }
            }
        }

        public static Color BannerColor()
        {
            if (Desync != null)
            {
                return UITheme.Danger;
            }
            if (Multiplayer.Phase == "game" && PlayerOut(Multiplayer.LocalId) && Game1.GameState != "dead")
            {
                return UITheme.Danger;
            }
            return TurnActions.BannerColor();
        }

        static string Names(IEnumerable<MpPlayer> ps) { var l = ps.Select(p => p.Name).ToList(); return l.Count == 0 ? "everyone" : string.Join(", ", l); }
        static void GroupTravelClient(NetMsg m) => TurnActions.GroupTravelClient(m);
    }
}
