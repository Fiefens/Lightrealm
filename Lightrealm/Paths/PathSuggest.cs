using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class PathSuggest
    {
        public static readonly string[] Stats = { "STR", "DEX", "AGL", "END", "FOC", "CHA", "CRE" };
        public const double Decay = 0.7;

        static int StatValue(Architect a, string s) => s switch
        {
            "STR" => a.Strength, "DEX" => a.Dexterity, "AGL" => a.Agility, "END" => a.Endurance,
            "FOC" => a.Focus, "CHA" => a.Charisma, "CRE" => a.Creativity, _ => 0,
        };
        static IEnumerable<PathScreen.PathInfo> PathsOf(string stat) => PathScreen.Paths.Where(p => p.Stat == stat);
        static bool InParty(Architect a) => a != null && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;

        public static PlayNotes Refresh(Architect a)
        {
            var n = PlayNotes.Of(a);
            if (n == null)
            {
                return null;
            }
            if (n.LevelSeen < 0)
            {
                n.LevelSeen = a.Level;
            }
            while (n.LevelSeen < a.Level)
            {
                for (int i = 0; i < n.Affinity.Length; i++) n.Affinity[i] *= Decay;
                n.LevelSeen++;
            }
            if (n.LevelSeen > a.Level)
            {
                n.LevelSeen = a.Level;
            }
            // each known spell counts once for Focus
            foreach (var s in a.SpellsKnown)
                if (s?.Name != null && n.Signal(Loc.En("path_suggest.knownspell") + s.Name) == 0)
                {
                    n.Count(Loc.En("path_suggest.knownspell") + s.Name);
                    Bump(n, "FOC", 3);
                }
            return n;
        }

        static void Bump(PlayNotes n, string stat, double by)
        {
            int i = Array.IndexOf(Stats, stat);
            if (i >= 0)
            {
                n.Affinity[i] += by;
            }
        }

        public static void Add(Architect a, string stat, double by, string counter, double count = 1)
        {
            if (!InParty(a))
            {
                return;
            }
            var n = Refresh(a);
            Bump(n, stat, by);
            if (counter != null)
            {
                n.Count(counter, count);
            }
        }

        // signals (3.2 / 3.3)
        // A command was accepted (CommandProcessor.RunCommandInner)
        public static void Command(Architect a, string id, List<Entity> subjects)
        {
            if (id == null || !InParty(a))
            {
                return;
            }
            bool fighting = a.CombatCycles > 0;
            switch (id)
            {
                case "demand_surrender": Add(a, "CHA", 3, "surrenders"); Signal(a, "Illusions", 2); break;
                case "persuade": case "ask_trade": case "ask_them_join": case "ask_to_join": Add(a, "CHA", 2, "talks"); break;
                case "shove": Add(a, "STR", 1, "shoves"); Signal(a, "Body", 1); break;
                case "carry": Add(a, "STR", 1, "carries"); Signal(a, "Body", 1); Signal(a, "Void", 1); break;
                case "attack_body_part_with_item": Add(a, "DEX", 1, "precise"); Signal(a, "Reality", 1); break;
                case "throw_item_at": Signal(a, "Reality", 1); break;
                case "hide": case "sneak":
                    Add(a, "AGL", 0.5, "stealth");
                    Signal(a, "Shadow", 1);
                    if (fighting)
                    {
                        Signal(a, "Illusions", 1);
                    }
                    break;
                case "craft": case "temper": case "polish": case "sculpt": case "carve": case "brew": Add(a, "CRE", 1, "crafts"); Signal(a, "Forge", 1); break;
                case "reforge": Add(a, "CRE", 2, "crafts"); Signal(a, "Forge", 2); break;
                case "read_object": case "recall_information": Signal(a, Loc.En("path_screen.lore"), 1); break;
                case "raise_dead": case "fire_spectral_bolt": Signal(a, "Death", 1); break;
                case "use_skill":
                    string sk = subjects?.FirstOrDefault()?.Metadata;
                    if (sk == "escape" || sk == "dash")
                    {
                        Add(a, "AGL", 1, "escapes");
                        Signal(a, "Ethereality", 1);
                    }
                    if (sk == "body slam" || sk == "leg sweep")
                    {
                        Signal(a, "Body", 1);
                    }
                    if (sk == Loc.En("fight_log.quick_strike") || sk == Loc.En("fight_log.double_strike") || sk == "concentration")
                    {
                        Signal(a, "Time", 1);
                    }
                    if (sk == "backflip" || sk == "deflect")
                    {
                        Signal(a, "Light", 1);
                    }
                    break;
            }
            if (id.Contains("imbue"))
            {
                Add(a, "CRE", 2, "imbues");
                Signal(a, "Stars", 1);
            }
            else if (id.StartsWith("conjure"))
            {
                Add(a, "CRE", 1, "conjures");
                Signal(a, "Stars", 1);
            }
            if (id.Contains("channel"))
            {
                Add(a, "FOC", 1, "channels");
            }
            if (id.Contains("void"))
            {
                Signal(a, "Void", 1);
            }
            if (id.Contains("heal"))
            {
                Signal(a, "Life", 1);
            }
            if (fighting && (id == "leave_structure" || id == "move_direction"))
            {
                Add(a, "AGL", 2, "flees");
                Signal(a, "Ethereality", 1);
            }
        }

        // A spell was cast (Architect.CastSpell)
        public static void Cast(Architect a, string spell)
        {
            if (!InParty(a))
            {
                return;
            }
            Add(a, "FOC", 1, "spells");
            string s = (spell ?? "").ToLowerInvariant();
            if (s.Contains("flame") || s.Contains("fire") || s.Contains("heat"))
            {
                Signal(a, "Heat", 1);
            }
            if (s.Contains("revive") || s.Contains("resurrect") || s.Contains("heal") || s.Contains("growth"))
            {
                Signal(a, "Life", 2);
            }
            if (s.Contains("animate") || s.Contains("spectral"))
            {
                Signal(a, "Death", 1);
            }
            if (s == "hold" || s == "intercept")
            {
                Signal(a, "Time", 1);
            }
            if (s == "expel" || s == "extract")
            {
                Signal(a, "Ethereality", 1);
            }
        }

        public static void Landed(Architect attacker, bool thrown, Architect struck, double power)
        {
            if (InParty(attacker))
            {
                if (thrown)
                {
                    Add(attacker, "DEX", 0.7, "throws");
                }
                else
                {
                    Add(attacker, "STR", 0.5, "melee");
                    if (attacker.MainHeldObject == null && attacker.OffHeldObject == null)
                    {
                        Signal(attacker, "Body", 0.3);
                    }
                }
            }
            if (InParty(struck) && struck.IsAlive)
            {
                Add(struck, "END", 0.02 * Math.Max(0, power), "taken", Math.Max(0, power));
            }
        }

        public static void Reacted(Architect a)
        {
            if (InParty(a))
            {
                Add(a, "AGL", 1, "reactions");
                Signal(a, "Light", 1);
            }
        }

        public static void FightBegan(Architect a)
        {
            if (!InParty(a))
            {
                return;
            }
            var w = a.MainHeldObject ?? a.OffHeldObject;
            if (w != null && w.IsWeapon && w.Weight >= 1800)
            {
                Add(a, "STR", 2, "heavyweapon");
                Signal(a, "Storms", 1);
            }
            if (Threat.GearBonus(a) - (w != null && w.IsWeapon ? Threat.WeaponMax : 0) >= Threat.ArmorMax * 0.5)
            {
                Add(a, "END", 2, "armour");
                Signal(a, "Forge", 0.5);
            }
            if (a.FireSeconds > 0)
            {
                Signal(a, "Heat", 1);
            }
        }

        static void Signal(Architect a, string path, double by)
        {
            if (InParty(a))
            {
                PlayNotes.Of(a).Count(Loc.En("path_suggest.path") + path, by);
            }
        }

        // the suggestion
        public class Pick { public PathScreen.PathInfo Path; public string Reason; public bool OffStat; }

        public static Dictionary<string, double> StatScores(Architect a)
        {
            var n = Refresh(a);
            var d = new Dictionary<string, double>();
            for (int i = 0; i < Stats.Length; i++)
                d[Stats[i]] = n.Affinity[i] + 2 * StatValue(a, Stats[i]) + 5 * PathsOf(Stats[i]).Sum(p => p.Get(a));
            if (n.Affinity.Sum() < 10 && RoleStat() is string rs)
            {
                d[rs] += 5;
            }
            return d;
        }

        // the Drift role's top stat (singleplayer's chosen role), or null
        static string RoleStat()
        {
            var role = Game1.GameWorld?.Drift?.Role;
            var r = role == null ? null : DriftSetup.Roles.FirstOrDefault(x => x.Id == role);
            if (r?.Stats == null)
            {
                return null;
            }
            // role order: STR DEX AGL CHA FOC CRE END
            string[] order = { "STR", "DEX", "AGL", "CHA", "FOC", "CRE", "END" };
            int best = 0;
            for (int i = 1; i < r.Stats.Length && i < order.Length; i++)
            {
                if (r.Stats[i] > r.Stats[best])
                {
                    best = i;
                }
            }
            return order[best];
        }

        static IEnumerable<PathScreen.PathInfo> Ranked(Architect a, string stat)
        {
            var n = PlayNotes.Of(a);
            return PathsOf(stat).Select((p, i) => (p, i))
                .OrderByDescending(x => x.p.Get(a) > 0 ? 1 : 0).ThenByDescending(x => n.Signal(Loc.En("path_suggest.path") + x.p.Name)).ThenBy(x => x.i)
                .Select(x => x.p);
        }

        // playtest 12-09: by the highest stat only (not by what you've done); a stat with too few paths
        // is topped up from the next highest stat until there are at least three
        // Settings: 0 = in Drift only, 1 = always, 2 = never
        public static int Mode;

        static int Channelled(Architect a) => PathScreen.Paths.Count(p => p.Get(a) > 0);

        // nobody who has picked a path needs one suggested: their own lights up instead (PathScreen)
        public static bool Wanted(Architect a) => a != null && Channelled(a) == 0 && (Mode == 1 || Mode == 0 && Game1.GameWorld?.Drift != null);

        public static List<Pick> Suggest(Architect a) => Wanted(a) ? Best(a) : new List<Pick>();

        public static List<Pick> Best(Architect a)
        {
            var list = new List<Pick>();
            if (a == null)
            {
                return list;
            }
            var order = Stats.OrderByDescending(s => StatValue(a, s)).ThenBy(s => Array.IndexOf(Stats, s)).ToList();
            foreach (var stat in order)
            {
                if (list.Count >= 3)
                {
                    break;
                }
                bool off = stat != order[0];
                foreach (var p in Ranked(a, stat)) list.Add(new Pick { Path = p, Reason = Reason(a, stat, off), OffStat = off });
            }
            return list;
        }

        public static string Reason(Architect a, string stat, bool next)
        {
            string statName = Loc.T("path_suggest.stat." + stat.ToLowerInvariant());
            return Loc.T(next ? "path_suggest.why_next" : "path_suggest.why_highest", ("n", StatValue(a, stat)), ("stat", statName));
        }
    }
}
