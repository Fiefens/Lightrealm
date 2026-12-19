using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class WorldWatch
    {
        const int Keep = 40;
        static readonly Queue<string> _recent = new();
        static readonly object _lock = new();
        static string _lastState;
        static long _frames;
        static World _reportedFor;

        public static void Note(string what)
        {
            try
            {
                string line = $"[{DateTime.Now:HH:mm:ss}] cycle {Game1.GameWorld?.Cycle ?? 0:0} {Game1.GameState}: {what}";
                lock (_lock) { _recent.Enqueue(line); while (_recent.Count > Keep) _recent.Dequeue(); }
            }
            catch { }
        }

        public static string Recent { get { lock (_lock) return string.Join(Environment.NewLine, _recent); } }

        public static void Tick()
        {
            if (Game1.GameState != _lastState)
            {
                Note($"state {_lastState} -> {Game1.GameState}");
                _lastState = Game1.GameState;
            }
            if (++_frames % 300 != 0)
            {
                return;
            }
            var w = Game1.GameWorld;
            if (w == null || w == _reportedFor)
            {
                return;
            }
            try
            {
                var stale = w.AllFactions._entityIds.Where(id => !w.EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id)).ToList();
                if (stale.Count == 0)
                {
                    return;
                }
                _reportedFor = w;
                string dir = Path.Combine(Game1.DocumentsFolderPath, "LightrealmData", "crashreports");   // (a test run's LIGHTREALM_SAVE_DIR)
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, $"stale_factions_{DateTime.Now:yyyyMMdd_HHmmss}_{w.Name}.txt");
                File.WriteAllText(path,
                    "[Lightrealm: stale faction ids in World.AllFactions]" + Environment.NewLine +
                    "Not a crash (the game skips them), but please send this file: it shows what happened just before." + Environment.NewLine + Environment.NewLine +
                    $"World: {w.Name}, seed {w.Seed}, cycle {w.Cycle:0}, state {Game1.GameState}" + Environment.NewLine +
                    $"Stale ids: {string.Join(", ", stale)} (of {w.AllFactions._entityIds.Count} listed; ledger {w.EntityLedger.Count}, next id {w.NextUniqueID})" + Environment.NewLine + Environment.NewLine +
                    "=== Recent events (oldest first) ===" + Environment.NewLine + Recent + Environment.NewLine);
            }
            catch { }
        }
    }

    public static class HangWatch
    {
        static Thread _thread;
        static long _frames;
        static DateTime _lastEnd = DateTime.UtcNow;
        static long _reportedFrame = -1;
        // What the turn loop is on right now (set every pass; cheap)
        public static volatile string Where = "";

        public static void Start()
        {
            if (_thread != null)
            {
                return;
            }
            Crumbs.On = true;   // the last steps of each frame, for the report
            _thread = new Thread(Watch) { IsBackground = true, Name = "HangWatch" };
            _thread.Start();
        }

        // End of every game frame
        public static void FrameDone() { _frames++; _lastEnd = DateTime.UtcNow; }

        static void Watch()
        {
            while (true)
            {
                Thread.Sleep(1000);
                try
                {
                    if ((DateTime.UtcNow - _lastEnd).TotalSeconds < 10 || _reportedFrame == _frames)
                    {
                        continue;
                    }
                    _reportedFrame = _frames;
                    Write("frame stuck for 10 s", "");
                }
                catch { }
            }
        }

        public static bool LoopGuard(ref int passes)
        {
            if (++passes < 2_000_000)
            {
                return false;
            }
            if (passes == 2_000_000)
            {
                Write("the turn loop ran 2,000,000 passes in one frame", "");
            }
            return true;
        }

        static readonly object _lock = new object();
        public static void Write(string what, string extra)
        {
            lock (_lock)
            {
                try
                {
                    string dir = Path.Combine(Game1.DocumentsFolderPath, "LightrealmData", "crashreports");
                    Directory.CreateDirectory(dir);
                    var w = Game1.GameWorld;
                    var turn = Game1.MostRecentPartyTurnArchitect;
                    string text =
                        $"Lightrealm hang report ({DateTime.Now:yyyy-MM-dd HH:mm:ss}): {what}\n" +
                        $"screen {Game1.GameState} (switching to '{Game1.StateToSwitchTo}'), cycle {w?.Cycle}, turn {turn?.Name} ({turn?.ID}) cooldown {turn?.CooldownCycles}\n" +
                        $"turn loop at: {Where}\n" +
                        $"turn order index {Game1.ArchitectIndex} of {Game1.LoadedArchitects?.Count}\n" +
                        $"multiplayer: {(Multiplayer.Active ? $"player {Multiplayer.LocalId}, phase {Multiplayer.Phase}, applied #{MultiplayerGame.LastApplied}, pending {MultiplayerGame.PendingCount}" : "off")}\n" +
                        $"timeline: {(Timeline.On ? Newtonsoft.Json.JsonConvert.SerializeObject(Timeline.Save()) : "off")}\n" +
                        $"party: {string.Join("; ", w?.GamePlayerAssociation?.ActiveParty?.Architects?.Select(a => $"{a.Name}[{a.ID}] alive {a.IsAlive} cd {a.CooldownCycles} uncon {a.UnconsciousCycles} hold {a.HoldCycles} active {a.PartyActive}") ?? Enumerable.Empty<string>())}\n" +
                        $"last steps: {Crumbs.Dump()}\n" +
                        (string.IsNullOrEmpty(extra) ? "" : extra + "\n") +
                        $"recent events:\n{WorldWatch.Recent}\n";
                    File.WriteAllText(Path.Combine(dir, $"hang_{DateTime.Now:yyyyMMdd_HHmmss}.txt"), text);
                }
                catch { }
            }
        }
    }

    public static class RoomWatch
    {
        static readonly HashSet<int> _noticed = new();
        static District _district;
        static readonly Dictionary<int, (Block B, Room R)> _last = new();
        static HashSet<(Block, Room)> _partyLast = new();

        static List<Architect> Party => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.ToList() ?? new List<Architect>();

        // CommandProcessor.RunCommand: a party member named these
        public static void Used(Architect executor, IEnumerable<Entity> subjects)
        {
            if (executor == null || subjects == null || !Party.Contains(executor))
            {
                return;
            }
            foreach (var s in subjects)
            {
                if (s is Architect a && a != executor)
                {
                    _noticed.Add(a.ID);
                }
            }
        }

        // worth announcing their comings and goings
        public static bool Noteworthy(Architect a, List<Architect> party)
        {
            if (a == null || !a.IsAlive || party.Contains(a))
            {
                return false;
            }
            bool fighting = party.Contains(a.TargetArchitect) || party.Any(p => p.TargetArchitect == a);
            if (a.CombatCycles > 0 && fighting)
            {
                return true;
            }
            if (a.Task == "escape" && (fighting || _noticed.Contains(a.ID)))
            {
                return true;
            }
            return _noticed.Contains(a.ID);
        }

        public static void Cycle()
        {
            var party = Party;
            if (party.Count == 0)
            {
                return;
            }
            var district = party.FirstOrDefault(p => p.IsAlive)?.District;
            if (district != _district)
            {
                _district = district;
                _noticed.Clear();
                _last.Clear();
                _partyLast.Clear();
            }

            var partyNow = new HashSet<(Block, Room)>(party.Where(p => p.IsAlive && p.Block != null).Select(p => (p.Block, p.Room)));
            foreach (var a in Game1.LoadedArchitects)
            {
                if (a == null || party.Contains(a))
                {
                    continue;
                }
                var now = (a.Block, a.Room);
                if (_last.TryGetValue(a.ID, out var was) && (was.B != now.Block || was.R != now.Room) && a.IsAlive && Noteworthy(a, party))
                {
                    LocString who = Game1.Capitalize(a.ReferredToNames[0]);
                    // arrived where the party already was
                    if (now.Block != null && partyNow.Contains(now) && _partyLast.Contains(now))
                    {
                        Say(party, now, (was.R == null && now.Room != null ? Loc.S("room_watch.enters_the_structure", ("who", who)) : (now.Room != null ? Loc.S("room_watch.enters_the_room", ("who", who)) : Loc.S("room_watch.arrives", ("who", who)))), Color.LightGreen, a);
                    }
                    // left where the party still is
                    else if (was.B != null && partyNow.Contains(was) && _partyLast.Contains(was))
                    {
                        Say(party, was, (was.R != null && now.Room == null ? Loc.S("room_watch.leaves_the_structure", ("who", who)) : (was.R != null ? Loc.S("room_watch.leaves_the_room", ("who", who)) : Loc.S("room_watch.leaves", ("who", who)))), Color.LightGray, a);
                    }
                }
                _last[a.ID] = now;
            }
            _partyLast = partyNow;
        }

        static void Say(List<Architect> party, (Block B, Room R) place, LocString text, Color c, Architect who)
        {
            var seer = party.FirstOrDefault(p => p.IsAlive && p.Block == place.B && p.Room == place.R);
            if (seer == null)
            {
                return;
            }
            var was = LogSight.Source; LogSight.Source = seer;   // multiplayer: seen by whoever is in that room
            try { Game1.MakeObservation(text, c, new EntityList<Entity> { who }); } finally { LogSight.Source = was; }
        }
    }
}
