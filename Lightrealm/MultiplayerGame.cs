using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;

namespace Lightrealm
{
    /// <summary>
    /// Multiplayer once the host presses Start: shared character creation, then lockstep play.
    ///
    /// Lockstep: anything that changes the world is a <see cref="NetAction"/>. A player's copy sends it to the host;
    /// the host numbers it and sends it to everyone (itself included); every copy applies actions in that order, each
    /// one only once the copy is at the same point the sender was (same screen, same character's turn). Applying an
    /// action runs the same code a click would. Since the game is deterministic, every copy stays identical; a cheap
    /// fingerprint after each action is compared by the host to catch it if they ever don't.
    /// </summary>
    public static class MultiplayerGame
    {
        internal static Game1 G;

        // ================================================================== actions
        public sealed class NetAction
        {
            public long Seq;
            public int Player;
            public string Kind;
            /// <summary>The character acting (0 for things that aren't a character's action).</summary>
            public int Actor;
            /// <summary>The screen the sender was on; the action waits until this copy is on it too.</summary>
            public string State;
            public JToken Data;
            public override string ToString() => $"#{Seq} {Kind} by player {Player}" + (Actor != 0 ? $" as {Actor}" : "");
        }

        static readonly Queue<NetAction> _incoming = new Queue<NetAction>();
        static long _hostSeq, _lastApplied;
        static readonly List<NetAction> _sent = new List<NetAction>();               // host: every action, for players who rejoin
        static readonly Dictionary<long, string> _hostPrints = new Dictionary<long, string>();
        static readonly Dictionary<long, Dictionary<int, string>> _clientPrints = new Dictionary<long, Dictionary<int, string>>();
        public static string Desync;
        static long _blockedSeq; static DateTime _blockedSince; static bool _blockedTold;
        public static long LastApplied => _lastApplied;
        public static int PendingCount => _incoming.Count;
        /// <summary>Set while an action is being applied, so the code it calls knows it's allowed to change the world.</summary>
        public static bool Applying;
        /// <summary>Hooks for test harnesses.</summary>
        public static Action<NetAction> AfterApply;

        public static void Reset()
        {
            _resyncing.Clear(); _myPrints.Clear(); Receiving = false; ResyncCount = 0;
            _incoming.Clear(); _sent.Clear(); _hostPrints.Clear(); _clientPrints.Clear();
            _hostSeq = 0; _lastApplied = 0; Desync = null; Applying = false;
            _prefs.Clear(); _chars.Clear(); _myPrefsLocked = false; _myCharDone = false;
            _ownerOf.Clear();
            TurnActions.Reset();
            GroupTravel.Reset();
        }

        /// <summary>Send an action to be applied, in order, on every copy (this one too).</summary>
        public static void Submit(string kind, int actor, string state, object data = null)
        {
            var a = new NetAction { Kind = kind, Actor = actor, State = state, Player = Multiplayer.LocalId, Data = data == null ? null : JToken.FromObject(data) };
            if (Multiplayer.IsHost) HostOrder(a);
            else Multiplayer.ToHost(NetMsg.Make("submit", a));
        }

        static void HostOrder(NetAction a)
        {
            a.Seq = ++_hostSeq;
            _sent.Add(a);
            Multiplayer.ToAll(NetMsg.Make("act", a));
            _incoming.Enqueue(a);
        }

        /// <summary>Every frame: apply whatever actions this copy is ready for.</summary>
        public static void Pump(Game1 g)
        {
            G = g;
            if (!Multiplayer.Active) return;
            int guard = 0;
            while (_incoming.Count > 0 && guard++ < 20 && Multiplayer.EveryoneConnected && !Receiving)
            {
                var a = _incoming.Peek();
                if (a.Seq <= _lastApplied) { _incoming.Dequeue(); continue; }   // already have it (resent after a rejoin)
                if (!CanApply(a))
                {
                    // something is holding the queue: say why once, so a lockup explains itself
                    if (_blockedSeq != a.Seq) { _blockedSeq = a.Seq; _blockedSince = DateTime.UtcNow; }
                    else if (!_blockedTold && (DateTime.UtcNow - _blockedSince).TotalSeconds > 6)
                    {
                        _blockedTold = true;
                        Multiplayer.Notice($"(Waiting to apply {a}: {TurnActions.WhyNot(a)})");
                    }
                    break;
                }
                _blockedTold = false;
                _incoming.Dequeue();
                Applying = true;
                Crumbs.Mark("apply " + a);
                try { Apply(a); }
                catch (Exception ex) { Multiplayer.Notice($"Action {a.Kind} failed: {ex.Message}"); }
                finally { Applying = false; }
                _lastApplied = a.Seq;
                if (a.Kind == "search" || a.Kind == "begin") ReportPrint(a.Seq);   // turn actions report once the copy is waiting again
                AfterApply?.Invoke(a);
                if (TurnActions.Replaying) break;   // a replayed input runs on this frame's screen; nothing else this frame
            }
        }

        /// <summary>Fingerprint of the world after action <paramref name="seq"/>: the host compares everyone's.</summary>
        public static void ReportPrint(long seq)
        {
            // the world, plus the turn order (kept outside the world): who is loaded, and whose turn comes next
            ulong t = 1469598103934665603UL;
            foreach (var x in Game1.LoadedArchitects) { t ^= (ulong)(x?.ID ?? 0); t *= 1099511628211UL; }
            string print = DeterminismTest.QuickPrint(Game1.GameWorld) + $"/t{Game1.ArchitectIndex}.{Game1.LoadedArchitects.Count}.{t % 100000:00000}.{Game1.MostRecentPartyTurnArchitect?.ID}";
            LastPrint = $"#{seq} {print}";
            _myPrints[seq] = print;
            if (_myPrints.Count > 400) _myPrints.Remove(_myPrints.Keys.Min());
            if (Multiplayer.IsHost) { _hostPrints[seq] = print; CheckPrints(seq); }
            else Multiplayer.ToHost(NetMsg.Make("print", new { Seq = seq, Print = print }));
            PrintReported?.Invoke(seq, print);
        }
        public static string LastPrint = "";
        public static Action<long, string> PrintReported;

        static void CheckPrints(long seq)
        {
            if (!_hostPrints.TryGetValue(seq, out var mine) || !_clientPrints.TryGetValue(seq, out var theirs)) return;
            foreach (var kv in theirs.ToList())
            {
                if (kv.Value != mine)
                {
                    var p = Multiplayer.Player(kv.Key);
                    if (p != null && !_resyncing.Contains(p.Id))
                    {
                        Multiplayer.Notice($"{p.Name}'s game stopped matching after action #{seq}; sending them the host's world.");
                        Resync(p);
                    }
                }
                theirs.Remove(kv.Key);
            }
        }

        static readonly HashSet<int> _resyncing = new HashSet<int>();
        public static int ResyncCount;

        /// <summary>Host: send one player our world as it is now, with the turn order (which lives outside the world).</summary>
        public static void Resync(MpPlayer p)
        {
            _resyncing.Add(p.Id);
            ResyncCount++;
            Multiplayer.SendWorld(p, Newtonsoft.Json.JsonConvert.SerializeObject(BuildResumeState()));
        }

        static ResumeState BuildResumeState()
        {
            var turn = Game1.MostRecentPartyTurnArchitect;
            return new ResumeState
            {
                LastSeq = _lastApplied, HostSeq = _hostSeq,
                Owners = _ownerOf.ToDictionary(k => k.Key, k => k.Value),
                Phase = Multiplayer.Phase,
                State = string.IsNullOrEmpty(Game1.StateToSwitchTo) ? Game1.GameState : Game1.StateToSwitchTo,
                ArchitectIndex = Game1.ArchitectIndex,
                TicksSinceLoad = Game1.TicksSinceLoad,
                LoadedIds = Game1.LoadedArchitects.Select(a => a?.ID ?? 0).ToList(),
                TurnId = turn?.ID ?? 0,
                MassTravel = Game1.MassTravelOrderMode,
                Leader = GroupTravel.LeaderId,
                StoredEventId = Game1.StoredEvent?.ID ?? 0,
            };
        }

        /// <summary>What a save keeps about the session, beside each player's own copy of the world.</summary>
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
                default: return TurnActions.CanApply(a);
            }
        }

        static void Apply(NetAction a)
        {
            switch (a.Kind)
            {
                case "search": ApplySearch(a.Data.ToObject<List<Prefs>>()); break;
                case "begin": ApplyBegin(a.Data.ToObject<List<CharChoice>>()); break;
                default: TurnActions.Apply(a); break;
            }
        }

        // ================================================================== messages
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
                    if (!_clientPrints.TryGetValue(seq, out var d)) _clientPrints[seq] = d = new Dictionary<int, string>();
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
                        Multiplayer.Notice($"{from.Name} is back.");
                    }
                    else
                    {
                        // they restarted, or what they have doesn't match: send our world as it is now
                        Multiplayer.Notice(have ? $"{from.Name} is back, but their world differs; sending them the host's." : $"{from.Name} is back; sending them the world.");
                        Resync(from);
                    }
                    break;
                }
                case "resynced":
                    _resyncing.Remove(from.Id);
                    Multiplayer.Notice($"{from.Name} now has the host's world.");
                    break;
                case "grouptravel":
                    GroupTravelHost(m, from);
                    break;
                case "ping":
                    Multiplayer.ToAll(new NetMsg { Type = "ping", From = from.Id, Body = m.Body });
                    MapPing.Receive(from.Id, (int)m.Body["X"], (int)m.Body["Z"]);
                    break;
            }
        }

        public static void ClientHandle(NetMsg m)
        {
            switch (m.Type)
            {
                case "act": _incoming.Enqueue(m.Get<NetAction>()); break;
                case "desync": Desync = (string)m.Body["Text"]; Multiplayer.Notice("Desync: " + Desync); break;
                case "grouptravel": GroupTravelClient(m); break;
                case "ping": MapPing.Receive(m.From, (int)m.Body["X"], (int)m.Body["Z"]); break;
            }
        }

        public sealed class ResumeState
        {
            public long LastSeq, HostSeq; public Dictionary<int, int> Owners; public string Phase, State;
            public int ArchitectIndex, TicksSinceLoad, TurnId, Leader, StoredEventId; public List<int> LoadedIds; public bool MassTravel;
        }

        /// <summary>Joiner: a world is on its way from the host; nothing is applied to the old one meanwhile.</summary>
        public static bool Receiving;

        /// <summary>Joiner coming back: tell the host whether we still hold the world.</summary>
        public static void AskToResume(bool haveWorld) =>
            Multiplayer.ToHost(NetMsg.Make("resumecheck", new { HaveWorld = haveWorld && Game1.GameWorld != null, LastSeq = _lastApplied, Print = _myPrints.TryGetValue(_lastApplied, out var p) ? p : "" }));
        static readonly Dictionary<long, string> _myPrints = new Dictionary<long, string>();

        /// <summary>Joiner: the host's world arrived after a restart; carry on from where the host is.</summary>
        public static void ResumeFromTransfer(string extra)
        {
            var st = Newtonsoft.Json.JsonConvert.DeserializeObject<ResumeState>(extra);
            _lastApplied = st.LastSeq;
            _ownerOf.Clear();
            foreach (var kv in st.Owners) _ownerOf[kv.Key] = kv.Value;
            Multiplayer.Phase = st.Phase;
            // the turn order and the loaded district live outside the world: take the host's exactly (the district is
            // already loaded in the world that arrived, so it isn't loaded again)
            Game1.LoadedArchitects = (st.LoadedIds ?? new List<int>()).Select(id => Entity.EntityGet<Architect>(id)).Where(a => a != null).ToList();
            Game1.LoadedArchitectsToRemove = new List<Architect>();
            Game1.ArchitectIndex = st.ArchitectIndex;
            Game1.TicksSinceLoad = st.TicksSinceLoad;
            Game1.MostRecentPartyTurnArchitect = st.TurnId != 0 ? Entity.EntityGet<Architect>(st.TurnId) : OwnCharacter();
            Game1.LastLoadedDistrict = Game1.MostRecentPartyTurnArchitect?.District;
            Game1.MassTravelOrderMode = st.MassTravel;
            GroupTravel.LeaderId = st.Leader;
            Game1.StoredEvent = st.StoredEventId != 0 ? Entity.EntityGet<Unit>(st.StoredEventId) : null;
            var mine = OwnCharacter();
            if (mine != null)
            {
                Game1.TheChosenOne = mine;
                foreach (var a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects) { a.ReferredToNames.Remove("myself"); a.ReferredToNames.Remove("me"); }
                mine.AddReferredToName("myself"); mine.AddReferredToName("me");
            }
            if (Game1.MostRecentPartyTurnArchitect != null) Game1.AllSubjects = Game1.CollectAllSubjects(Game1.MostRecentPartyTurnArchitect, "none");
            TurnActions.Reset();
            Desync = null;
            Receiving = false;
            Multiplayer.SetStatus("");
            Game1.GameState = st.State;
            Game1.StateToSwitchTo = "";
            Game1.GameStateSwitchTicks = 250;
            if (st.State == "travelmenu") Game1.UpdateTravelButtons();
            Multiplayer.Notice("Your world was replaced with the host's; carrying on from there.");
            Multiplayer.ToHost(NetMsg.Make("resynced"));
        }

        // ================================================================== ownership
        static readonly Dictionary<int, int> _ownerOf = new Dictionary<int, int>();   // architect id -> player id

        /// <summary>Which player controls this character (-1: nobody, i.e. not in the party).</summary>
        public static int OwnerOf(Architect a) => a != null && _ownerOf.TryGetValue(a.ID, out int p) ? p : -1;
        public static void SetOwner(Architect a, int player) { if (a != null) _ownerOf[a.ID] = player; }
        public static bool IsMine(Architect a) => !Multiplayer.Active || OwnerOf(a) == Multiplayer.LocalId || (OwnerOf(a) < 0 && Multiplayer.IsHost);
        /// <summary>The character this screen is drawn from, or null for the usual one (whoever's turn it is).</summary>
        public static Architect ViewCharacter()
        {
            if (!Multiplayer.Active || Multiplayer.Phase != "game") return null;
            if (Game1.GameState != "partyturn" && Game1.GameState != "otherturn") return null;
            var turn = Game1.MostRecentPartyTurnArchitect;
            if (turn != null && IsMine(turn)) return null;     // our own turn (or our follower's): as usual
            var mine = OwnCharacter();
            return mine != null && mine.IsAlive && mine.Block != null ? mine : null;
        }

        public static Architect OwnCharacter()
        {
            var w = Game1.GameWorld;
            var party = w?.GamePlayerAssociation?.ActiveParty?.Architects;
            return party?.FirstOrDefault(a => OwnerOf(a) == Multiplayer.LocalId && a.IsAlive) ?? party?.FirstOrDefault(a => OwnerOf(a) == Multiplayer.LocalId);
        }

        // ================================================================== character creation
        public sealed class Prefs { public int Player; public int Race; public int Sex; public bool RightHanded; }
        public sealed class CharChoice
        {
            public int Player;
            public int Str, Agl, Dex, End, Cre, Cha, Foc;
            public string Inspiration;
            public bool Companion;
        }

        static readonly Dictionary<int, Prefs> _prefs = new Dictionary<int, Prefs>();
        static readonly Dictionary<int, CharChoice> _chars = new Dictionary<int, CharChoice>();
        static bool _myPrefsLocked, _myCharDone;
        public static bool MyPrefsLocked => _myPrefsLocked;

        /// <summary>Everyone: the host pressed Start.</summary>
        public static void Begin()
        {
            Reset();
            Multiplayer.Phase = "prefs";
            foreach (var p in Multiplayer.Players) { p.PrefsLocked = false; p.StatsLocked = false; }
            Game1.AlreadyTriedASearch = false;
            Game1.SwitchState("choosepreferences", true);
        }

        /// <summary>The preferences screen in multiplayer: no searching alone, no history buttons; Lock In instead.</summary>
        public static void UpdatePrefsScreen(Game1 g)
        {
            Game1.PassQuarterCentury.InvisibleLock = true;
            Game1.FindPerson.InvisibleLock = true;
            Game1.ReturnToTitleScreenFromWorldGen.InvisibleLock = true;
            g.KeysNewlyPressed.Remove(Keys.C);
            g.KeysNewlyPressed.Remove(Keys.F);
            Game1.Search.Text = _myPrefsLocked ? "Locked In" : "Lock In";
            Game1.Search.Disabled = _myPrefsLocked;
            Game1.ToggleRace.Disabled = Game1.ToggleSex.Disabled = Game1.ToggleHandedness.Disabled = _myPrefsLocked;
            if (_myPrefsLocked) { g.KeysNewlyPressed.Remove(Keys.D1); g.KeysNewlyPressed.Remove(Keys.D2); g.KeysNewlyPressed.Remove(Keys.D3); }
        }

        /// <summary>Back to normal for singleplayer.</summary>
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
            if (_myPrefsLocked) return;
            _myPrefsLocked = true;
            var p = new Prefs { Player = Multiplayer.LocalId, Race = Game1.CurrentlySelectingRace, Sex = Game1.CurrentlySelectingSex, RightHanded = Game1.CurrentlySelectingHandedness };
            if (Multiplayer.IsHost)
            {
                _prefs[0] = p;
                Multiplayer.Me.PrefsLocked = true;
                Multiplayer.SendPlayers();
                TryRunSearch();
            }
            else Multiplayer.ToHost(NetMsg.Make("prefs", p));
        }

        static void TryRunSearch()
        {
            if (!Multiplayer.IsHost || Multiplayer.Phase != "prefs") return;
            if (Multiplayer.Players.Any(p => !_prefs.ContainsKey(p.Id))) return;
            Submit("search", 0, "choosepreferences", Multiplayer.Players.OrderBy(p => p.Id).Select(p => _prefs[p.Id]).ToList());
        }

        /// <summary>
        /// Everyone runs this with everyone's preferences and gets the same answer: a place where every player has
        /// someone to play, ideally a settlement with a market and people with a grudge against the Calamity.
        /// Looser tiers drop the grudge, then the market. Never dropped: each player's race and sex, alive, a
        /// settlement, reputation above -40, not part of the Calamity, not bound. If nowhere works, a month passes
        /// and it tries again.
        /// </summary>
        static void ApplySearch(List<Prefs> prefs)
        {
            var w = Game1.GameWorld;
            Dictionary<int, Architect> found = null;
            Location where = null;
            int months = 0;
            for (; months < 24 && found == null; months++)
            {
                if (months > 0) w.ProgressDays(28, true);
                for (int tier = 0; tier < 3 && found == null; tier++)
                {
                    // candidates per location, in the same order singleplayer searches (newest people first)
                    var byLocation = new Dictionary<Location, List<Architect>>();
                    var order = new List<Location>();
                    foreach (Architect a in w.AllHistoricalArchitects.AsEnumerable().Reverse())
                    {
                        if (!a.IsAlive || a.Location == null || !w.SettlementTypes.Contains(a.Location.Type)) continue;
                        if (a.Reputation <= -40 || a.IsCalamity || a.Bound || !w.HumanoidRaces.Contains(a.Race)) continue;
                        if (tier < 2 && !(a.Location.TradersAtThisLocation.Count() > 0 && a.Location.Market != null)) continue;
                        if (tier < 1 && !a.Grievances.Any(g => w.Calamity.Any(c => c.ID == g.Item1))) continue;
                        if (!byLocation.TryGetValue(a.Location, out var list)) { byLocation[a.Location] = list = new List<Architect>(); order.Add(a.Location); }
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
                            if (who == null) { pick = null; break; }
                            pick[p.Player] = who;
                        }
                        if (pick != null) { found = pick; where = loc; break; }
                    }
                }
            }

            if (found == null)
            {
                Multiplayer.Notice($"Nowhere has a character for everyone, even after {months} months. Try other preferences.");
                Multiplayer.Phase = "prefs";
                _prefs.Clear();
                _myPrefsLocked = false;
                foreach (var p in Multiplayer.Players) p.PrefsLocked = false;
                Game1.AlreadyTriedASearch = true;
                if (Game1.GameState != "choosepreferences") Game1.SwitchState("choosepreferences", true);
                return;
            }
            if (months > 1) Multiplayer.Notice($"{months - 1} month{(months == 2 ? "" : "s")} passed while finding a place for everyone.");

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
                    w.HistoricalEvents.Add(new Event(Date + " " + a.Name + " left " + a.Group.Name + " for mysterious reasons.", a.Location.Region, new EntityList<Entity>() { a, a.Group }));
                    a.Group.Architects.Remove(a);
                }
                a.Group = w.GamePlayerAssociation.ActiveParty;
                a.MainInteractionAppendage = a.FindBodyPart(p.RightHanded ? "right hand" : "left hand");
                a.OffInteractionAppendage = a.FindBodyPart(p.RightHanded ? "left hand" : "right hand");
                a.Bound = false;
                var mp = Multiplayer.Player(p.Player); if (mp != null) mp.ArchitectId = a.ID;
            }
            w.ProgressToNextMorning();

            // my own character: on to picking stats, like singleplayer
            var mine = found.TryGetValue(Multiplayer.LocalId, out var m) ? m : leader;
            Game1.TheChosenOne = mine;
            Game1.MostRecentPartyTurnArchitect = leader;
            var grudges = mine.Grievances.Where(g => w.Calamity.Any(c => c.ID == g.Item1)).ToList();
            Game1.FoundLegitimately = grudges.Count > 0 && mine.Location.TradersAtThisLocation.Count() > 0;
            if (grudges.Count > 0) { Game1.GrievanceDoer = World.EntityGet<Entity>(grudges[0].Item1)?.Name ?? ""; Game1.GrievanceReason = grudges[0].Item2; }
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

        /// <summary>Called instead of going to "architectfound" once this player has picked stats, inspiration and companion.</summary>
        public static void CharDone()
        {
            if (_myCharDone) return;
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
            else Multiplayer.ToHost(NetMsg.Make("chardone", c));
        }

        static void TryBegin()
        {
            if (!Multiplayer.IsHost || Multiplayer.Phase != "stats") return;
            if (Multiplayer.Players.Any(p => !_chars.ContainsKey(p.Id))) return;
            Submit("begin", 0, "mpcharwait", Multiplayer.Players.OrderBy(p => p.Id).Select(p => _chars[p.Id]).ToList());
        }

        /// <summary>Everyone, same order: stats, companions, the district loads, everyone placed together, inspirations.</summary>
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
                if (c.Companion) a.CompanionColor = Game1.Colors[Game1.r.Next(Game1.Colors.Count)];
                a.Strength = c.Str; a.Dexterity = c.Dex; a.Agility = c.Agl; a.Charisma = c.Cha; a.Focus = c.Foc; a.Creativity = c.Cre; a.Endurance = c.End;
                a.Energy = a.MaxEnergy;
            }

            // what the exposition screen does on the way in, for the whole party at once. The turn order lives
            // outside the world (whose turn is next in the loaded list), so it starts from the same place everywhere.
            Game1.LoadedArchitects = new List<Architect>();
            Game1.LoadedArchitectsToRemove = new List<Architect>();
            Game1.ArchitectIndex = 0;
            Game1.TicksSinceLoad = 0;
            leader.District.Load();
            foreach (var c in chars) { var a = Char(c.Player); if (!w.Calamity.Contains(a)) a.TryComment("startup", 100); }
            var market = leader.Location.Market;
            Block outskirts = market == null ? leader.Location.Districts[0].DistrictMap[Game1.r.Next(49)] : null;
            foreach (var c in chars)
            {
                var a = Char(c.Player);
                if (market != null) { a.Block = market.Block; a.Room = market.Rooms[0]; market.Rooms[0].Architects.Add(a); }
                else { a.Block = outskirts; outskirts.Architects.Add(a); }
            }
            foreach (var c in chars) ApplyInspiration(Char(c.Player), c.Inspiration);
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
            if (others.Count > 0) Game1.Exposition.Add(new TextStorage("Travelling with you: " + string.Join("; ", others) + ".", UITheme.Ally, new EntityList<Entity>()));
            Game1.InspirationSelected = "";
            Game1.SwitchState("exposition", true);
        }

        /// <summary>The singleplayer inspiration rewards (Game1's exposition screen), for any party member.</summary>
        static void ApplyInspiration(Architect a, string insp)
        {
            var w = Game1.GameWorld;
            if (string.IsNullOrEmpty(insp)) return;
            string who = a.Name;
            if (insp == "Learn a random offensive spell.")
            {
                var offSpells = new List<string> { "expel", "water bolt", "chaos flare", "flash flame", "ice shock" };
                var options = new EntityList<Entity>(w.AllSpells.Where(s => offSpells.Contains(s.Metadata)).Except(a.SpellsKnown));
                if (options.Any()) { var s = options[Game1.r.Next(options.Count())]; a.SpellsKnown.Add(s); Game1.Announcements.Add(new TextStorage($"{who} learned a new spell: {s.Metadata}", Color.White, new EntityList<Entity>() { s })); }
            }
            else if (insp == "Learn a random skill.")
            {
                var options = w.AllSkills.Except(a.SkillsKnown);
                if (options.Any()) { var s = options[Game1.r.Next(options.Count())]; a.SkillsKnown.Add(s); Game1.Announcements.Add(new TextStorage($"{who} learned a new skill: {s.Metadata}", Color.White, new EntityList<Entity>() { s })); }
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
                    Game1.Announcements.Add(new TextStorage($"{who}: {st} increased by 1.", Color.White, new EntityList<Entity>()));
                }
            }
            else if (insp == "Gain +5 Max Energy.")
            {
                a.MaxEnergyInspiration = true;
                Game1.Announcements.Add(new TextStorage($"{who}'s max energy has been increased.", Color.White, new EntityList<Entity>()));
            }
            else if (insp == "Obtain some Magical Items.")
            {
                int count = w.rnd.Next(2, 4);
                var items = new List<Object>(); var names = new List<string>();
                for (int i = 0; i < count; i++) { var item = w.MagicalSuperLoot(8); a.Inventory.Add(item); items.Add(item); names.Add(item.ReferredToNames[0]); }
                Game1.Announcements.Add(new TextStorage($"{who} obtained some magical items, " + Game1.FormatAndList(names) + ".", Color.White, new EntityList<Entity>(items)));
            }
        }

        // ================================================================== banner / overlay text
        /// <summary>The line across the top of the screen during a multiplayer game, or null.</summary>
        public static string Banner()
        {
            if (!Multiplayer.Active) return null;
            if (Desync != null) return "Out of sync: " + Desync;
            switch (Multiplayer.Phase)
            {
                case "prefs":
                    return _myPrefsLocked ? "Waiting for " + Names(Multiplayer.Players.Where(p => !p.PrefsLocked)) + " to lock in" : "Choose your preferences, then Lock In";
                case "stats":
                    return _myCharDone ? "Waiting for " + Names(Multiplayer.Players.Where(p => !p.StatsLocked)) : null;
            }
            return TurnActions.Banner();
        }

        public static Color BannerColor()
        {
            if (Desync != null) return UITheme.Danger;
            return TurnActions.BannerColor();
        }

        static string Names(IEnumerable<MpPlayer> ps) { var l = ps.Select(p => p.Name).ToList(); return l.Count == 0 ? "everyone" : string.Join(", ", l); }

        // ================================================================== group travel (see GroupTravel.cs)
        static void GroupTravelHost(NetMsg m, MpPlayer from) => TurnActions.GroupTravelHost(m, from);
        static void GroupTravelClient(NetMsg m) => TurnActions.GroupTravelClient(m);
    }
}
