using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    [Serializable]
    public class PlayNotes
    {
        public double[] Affinity = new double[7];
        public Dictionary<string, double> Signals = new Dictionary<string, double>();
        // Abilities, spells, powers and consumables used in any fight so far
        public HashSet<string> EverUsed = new HashSet<string>();
        public Dictionary<string, int> RecapProgress = new Dictionary<string, int>();
        public HashSet<string> RecapNamed = new HashSet<string>();
        public string LastLesson = "";
        public int LevelSeen = -1;

        public static PlayNotes Of(Architect a)
        {
            if (a == null)
            {
                return null;
            }
            return a.PlayNotes ??= new PlayNotes();
        }
        public void Count(string key, double by = 1) { Signals.TryGetValue(key, out var v); Signals[key] = v + by; }
        public double Signal(string key) => Signals.TryGetValue(key, out var v) ? v : 0;
        public bool Retired(string lesson) => RecapProgress.TryGetValue(lesson, out var n) && n >= 2;
        public void Progress(string lesson) { RecapProgress.TryGetValue(lesson, out var n); RecapProgress[lesson] = n + 1; }
    }

    public class FightLog
    {
        public const double HighPain = 0.7;
        public const int ExposedAt = 70;

        public double Start, End;
        public bool Over, Died;
        public int Seconds;
        public List<float> EnergySamples = new(), PainSamples = new();
        public List<bool> KoSamples = new(), ReliefSamples = new();
        public List<int> HitSeconds = new();
        public int HighPainSeconds, Faltered, KnockedOutByPain, KoCyclesLost, PainReliefInReach, ExposedSeconds;
        public string KillingBlowPart; public int KillingBlowPartExposure = -1;
        public int KillerId, KillerLevel; public string KillerName;
        public HashSet<string> Available = new(), Used = new();
        public List<string> PotionsCarriedAtEntry = new(), PotionsDrunk = new();
        public bool DrankEarly, RetreatedInHighPain, ExposureBroughtDown, KoActive;
        public ThreatTier EntryTier = ThreatTier.Unknown, ThreatTierAtStart = ThreatTier.Unknown;
        public int EnemyLevel, MyLevel, Foes;
        public double MaxEnergySeen;
        public string DeathCause;
        readonly HashSet<int> _partsHigh = new();

        // the store (local)
        public static readonly Dictionary<int, FightLog> Logs = new();
        class Entry { public int LocationId; public double Cycle; public ThreatTier Tier; public List<string> Potions = new(); public List<(string, double)> Drank = new(); public bool Fought; }
        static readonly Dictionary<int, Entry> _entries = new();
        public static void Clear() { Logs.Clear(); _entries.Clear(); }

        public static FightLog Of(Architect a) => a != null && Logs.TryGetValue(a.ID, out var l) ? l : null;
        static FightLog Live(Architect a) { var l = Of(a); return l != null && !l.Over ? l : null; }
        static double Now => Game1.GameWorld?.Cycle ?? 0;
        static bool InParty(Architect a) => a != null && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;
        static double PainRatio(Architect a) => a.Pain / Math.Max(1, a.PainTolerance * EnemyScaling.Of(a));
        static IEnumerable<Object> Carried(Architect a)
        {
            if (a.Inventory != null)
            {
                foreach (var o in a.Inventory)
                {
                    if (o != null)
                    {
                        yield return o;
                    }
                }
            }
            if (a.MainHeldObject != null)
            {
                yield return a.MainHeldObject;
            }
            if (a.OffHeldObject != null)
            {
                yield return a.OffHeldObject;
            }
        }

        // hooks
        public static void Entered(Location l)
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (l == null || party == null)
            {
                return;
            }
            var tier = Threat.KnownTier(l);
            foreach (var a in party)
                if (a != null)
                {
                    _entries[a.ID] = new Entry { LocationId = l.ID, Cycle = Now, Tier = tier, Potions = Carried(a).Where(Potion.Is).Select(o => o.Type).Distinct().ToList() };
                }
        }

        public static void Tick(Architect a)
        {
            if (!InParty(a) || !a.IsAlive)
            {
                return;
            }
            var log = Of(a);
            bool fighting = a.CombatCycles > 0;
            if (fighting && (log == null || log.Over))
            {
                log = Begin(a);
            }
            if (log == null || log.Over)
            {
                return;
            }
            if (!fighting)
            {
                Finish(a, log);
                return;
            }
            if ((long)Math.Round(Now) % 10 != 0)
            {
                return;
            }

            log.Seconds++;
            double e = (double)a.Energy / Math.Max(1, a.MaxEnergy), p = PainRatio(a);
            log.EnergySamples.Add((float)e); log.PainSamples.Add((float)Math.Min(1.0, p));
            log.MaxEnergySeen = Math.Max(log.MaxEnergySeen, (double)a.Energy);
            bool ko = a.UnconsciousCycles > 0 && log.KoActive;
            if (a.UnconsciousCycles <= 0)
            {
                log.KoActive = false;
            }
            log.KoSamples.Add(ko);
            bool relief = Carried(a).Any(o => o.Type == "salve");
            log.ReliefSamples.Add(relief);
            if (p >= HighPain)
            {
                log.HighPainSeconds++;
                if (relief)
                {
                    log.PainReliefInReach++;
                }
            }
            bool exposed = false;
            foreach (var part in a.BodyParts)
            {
                if (part == null)
                {
                    continue;
                }
                if (part.Exposure >= ExposedAt)
                {
                    exposed = true;
                    log._partsHigh.Add(part.ID);
                }
                else if (part.Exposure < 50 && log._partsHigh.Contains(part.ID))
                {
                    log.ExposureBroughtDown = true;
                }
            }
            if (exposed)
            {
                log.ExposedSeconds++;
            }
            foreach (var o in Carried(a))
            {
                if (Potion.Is(o) || o.Type == "salve")
                {
                    log.Available.Add(o.Type);
                }
            }
        }

        static FightLog Begin(Architect a)
        {
            var log = new FightLog { Start = Now, MyLevel = a.Level };
            Logs[a.ID] = log;
            foreach (var x in AvailableFor(a)) log.Available.Add(x);
            if (_entries.TryGetValue(a.ID, out var en) && en.LocationId == (a.Location?.ID ?? -1))
            {
                log.EntryTier = en.Tier;
                log.PotionsCarriedAtEntry.AddRange(en.Potions);
                log.DrankEarly = en.Drank.Count > 0;
                log.PotionsDrunk.AddRange(en.Drank.Select(d => d.Item1));
                en.Fought = true;
            }
            PathSuggest.FightBegan(a);
            var foes = FoesAround(a);
            log.Foes = foes.Count;
            log.EnemyLevel = foes.Count == 0 ? 0 : foes.Max(f => f.Level);
            double party = Threat.PartyPower();
            if (foes.Count > 0 && party > 0)
            {
                log.ThreatTierAtStart = Threat.TierOf(Threat.GroupPower(foes.Select(Threat.Power)) / party);
            }
            return log;
        }

        static List<Architect> FoesAround(Architect a)
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            var here = a.Room != null ? a.Room.Architects : a.Block?.Architects;
            if (here == null || party == null)
            {
                return new List<Architect>();
            }
            return here.Where(x => x != null && x.IsAlive && !party.Contains(x)
                && ((x.TargetArchitect != null && party.Contains(x.TargetArchitect)) || Threat.WouldFight(x, party))).ToList();
        }

        static void Finish(Architect a, FightLog log)
        {
            log.Over = true; log.End = Now;
            var notes = PlayNotes.Of(a);
            if (log.ExposureBroughtDown)
            {
                notes.Progress("C");
            }
            if (log.RetreatedInHighPain && log.KnockedOutByPain == 0)
            {
                notes.Progress("A");
            }
            if (log.Seconds > 60)
            {
                PathSuggest.Add(a, "END", 1, null);
            }
        }

        // A command was accepted (CommandProcessor.RunCommandInner)
        public static void Command(Architect a, string id, List<Entity> subjects)
        {
            if (!InParty(a) || id == null)
            {
                return;
            }
            string name = id == "use_skill" ? subjects?.FirstOrDefault()?.Metadata
                        : id == "consume" ? (subjects?.FirstOrDefault() as Object)?.Type
                        : id.Replace('_', ' ');
            var log = Live(a);
            if (id == "consume" && name == "salve" && PainRatio(a) >= HighPain)
            {
                PlayNotes.Of(a).Progress("A"); // relief taken in high pain
            }
            if (log == null || string.IsNullOrEmpty(name))
            {
                return;
            }
            if (Retreats.Contains(id) && PainRatio(a) >= HighPain)
            {
                log.RetreatedInHighPain = true;
            }
            Use(a, log, name);
        }
        static readonly HashSet<string> Retreats = new() { "distance_from_target", "leave_structure", "move_direction", "sprint", "surrender", "reposition", "walk" };

        // A spell was cast (Architect.CastSpell)
        public static void Spell(Architect a, string spell)
        {
            var log = Live(a);
            if (log != null && !string.IsNullOrEmpty(spell))
            {
                Use(a, log, spell.ToLowerInvariant());
            }
        }
        static void Use(Architect a, FightLog log, string name)
        {
            log.Used.Add(name);
            if (log.Available.Contains(name) || Weight(name) > 0)
            {
                PlayNotes.Of(a).EverUsed.Add(name);
            }
        }

        // A potion was drunk (Potion.Drink)
        public static void Drank(Architect a, string type)
        {
            if (!InParty(a))
            {
                return;
            }
            var log = Live(a);
            if (log != null)
            {
                log.PotionsDrunk.Add(type);
                if (Now - log.Start <= 100)
                {
                    log.DrankEarly = true;
                }
                Use(a, log, type);
            }
            if (_entries.TryGetValue(a.ID, out var en) && en.LocationId == (a.Location?.ID ?? -1))
            {
                en.Drank.Add((type, Now));
                // at the door: before the place's first fight (or in its first 10 s)
                if (en.Tier >= ThreatTier.Risky && (!en.Fought || (log != null && Now - log.Start <= 100)))
                {
                    PlayNotes.Of(a).Progress("B");
                }
            }
        }

        public static void Hit(Architect owner, Object part, Architect by)
        {
            var log = Live(owner);
            if (log == null || part == null)
            {
                return;
            }
            log.KillingBlowPart = part.Type; log.KillingBlowPartExposure = part.Exposure;
            if (by != null)
            {
                log.KillerId = by.ID;
                log.KillerLevel = by.Level;
                log.KillerName = by.ReferredToNames?.FirstOrDefault() ?? by.Name;
            }
            log.HitSeconds.Add(log.Seconds);
        }
        public static void OnFaltered(Architect a)
        {
            var l = Live(a);
            if (l != null)
            {
                l.Faltered++;
            }
        }
        public static void PassedOut(Architect a, int cycles)
        {
            var l = Live(a);
            if (l != null)
            {
                l.KnockedOutByPain++;
                l.KoCyclesLost += cycles;
                l.KoActive = true;
            }
        }

        // the character died (Architect's death path)
        public static void OnDied(Architect a)
        {
            if (!InParty(a))
            {
                return;
            }
            var log = Of(a);
            if (log == null || (log.Over && !log.Died && Now - log.End > 600))
            {
                log = new FightLog { Start = Now, MyLevel = a.Level, Over = true };
                Logs[a.ID] = log;
            }
            log.Over = true; log.Died = true; log.End = Now;
            log.DeathCause = a.DeathCause;
            if (log.KillerId == 0 && a.LastBlowById != 0 && Entity.EntityGetOrNull<Architect>(a.LastBlowById) is Architect k)
            {
                log.KillerId = k.ID;
                log.KillerLevel = k.Level;
                log.KillerName = k.ReferredToNames?.FirstOrDefault() ?? k.Name;
            }
            Recap.Invalidate();
        }

        // what the character could have used
        static readonly HashSet<string> Defensive = new()
        {
            "deflect", "backflip", Loc.En("fight_log.become_shadow"), Loc.En("fight_log.evoke_healing"), "hold", "intercept", "phase", "veil", "rewind", "stop time", Loc.En("fight_log.mark_time"),
            "phylactery", "mirror", "phantasm", Loc.En("fight_log.fortify_everything"), "salve", "bandage", "vial",
            "potion of stoneskin", "potion of deflection", "potion of swiftness", "potion of shadows", "potion of mending", "potion of vigor",
            "elixir of the unseen", "elixir of iron faith",
        };
        static readonly HashSet<string> Control = new()
        {
            "escape", "dash", "leg sweep", "body slam", "tremor", "shatter", "rise", "ice shock", "chaos flare", "evoke blindness", "emergent growth",
            "force throw", "blip", "shove", "degravitate", "mindreave", "potion of the grove",
        };
        static readonly HashSet<string> Damage = new()
        {
            Loc.En("fight_log.double_strike"), Loc.En("fight_log.quick_strike"), Loc.En("fight_log.severing_strike"), "finale", "concentration", "dropkick", "water bolt", "flash flame", "starstrike",
            "starsmite", "flamestrike", "evoke strike", "fire spectral bolt", "thunderstrike", Loc.En("fight_log.channel_storm"), "inflame", "soulburn", Loc.En("fight_log.raise_dead"),
            "potion of might", "elixir of fervor",
        };
        public static int Weight(string name) => Defensive.Contains(name) ? 3 : Control.Contains(name) ? 2 : Damage.Contains(name) ? 1 : 0;

        public static IEnumerable<string> AvailableFor(Architect a)
        {
            var set = new HashSet<string>();
            foreach (var e in a.SkillsKnown)
            {
                if (e?.Metadata != null)
                {
                    set.Add(e.Metadata);
                }
                else if (e?.Name != null)
                {
                    set.Add(e.Name);
                }
            }
            foreach (var e in a.SpellsKnown)
            {
                if (e?.Name != null)
                {
                    set.Add(e.Name.ToLowerInvariant());
                }
            }
            try { foreach (var s in Game1.AbilitiesFor(a)) set.Add(s); } catch { }
            foreach (var o in Carried(a))
            {
                if (Potion.Is(o) || o.Type == "salve")
                {
                    set.Add(o.Type);
                }
            }
            return set.Where(s => Weight(s) > 0);
        }
    }

    public static class Recap
    {
        public const int ShowAt = 30;
        public class Result
        {
            public string What, Lesson, Second, LessonId;
            public Architect Who; public FightLog Log;
            public List<(string Id, int Score, string Text)> Candidates = new();
        }

        static Result _cached; static bool _dirty = true;
        public static bool ShowFight;
        public static void Invalidate() { _dirty = true; ShowFight = false; }

        public static Architect Subject()
        {
            if (Multiplayer.Active)
            {
                return MultiplayerGame.OwnCharacter();
            }
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || party.Count == 0)
            {
                return null;
            }
            return party.Where(a => a != null && FightLog.Of(a)?.Died == true).OrderByDescending(a => FightLog.Of(a).End).FirstOrDefault() ?? party.FirstOrDefault();
        }

        public static Result Current()
        {
            if (!_dirty && _cached != null)
            {
                return _cached;
            }
            _dirty = false;
            var a = Subject();
            _cached = a == null ? null : Build(a, FightLog.Of(a), true);
            return _cached;
        }

        static string T(string id, params (string, object)[] args) => Loc.T(id, args);
        static string Pick(PlayNotes n, string baseId) => n.LastLesson == baseId + ".1" ? baseId + ".2" : baseId + ".1";

        public static Result Build(Architect a, FightLog log, bool commit)
        {
            var r = new Result { Who = a, Log = log };
            var notes = PlayNotes.Of(a);
            log ??= new FightLog();

            // 1. what happened (always)
            if (log.KillerId != 0 && !string.IsNullOrEmpty(log.KillingBlowPart))
            {
                r.What = T("recap.what.blow", ("killer", log.KillerName ?? "?"), ("lv", log.KillerLevel), ("part", log.KillingBlowPart));
            }
            else if (log.KillerId != 0)
            {
                r.What = T("recap.what.killer", ("killer", log.KillerName ?? "?"), ("lv", log.KillerLevel));
            }
            else if (!string.IsNullOrEmpty(log.DeathCause ?? a.DeathCause))
            {
                r.What = T("recap.what.cause", ("name", a.Name), ("cause", log.DeathCause ?? a.DeathCause));
            }
            else
            {
                r.What = T("recap.what.unknown");
            }

            // 2. the lessons, scored
            int tierSteps = Math.Max(0, (int)log.EntryTier - (int)ThreatTier.Even);
            // A. pain knock-outs
            if (!notes.Retired("A") && (log.KnockedOutByPain > 0 || (log.HighPainSeconds >= 20 && log.Faltered >= 3)))
            {
                int score = 40 + 15 * log.KnockedOutByPain + log.KoCyclesLost / 10 / 2 + (log.PainReliefInReach > 10 ? 20 : 0);
                string id = log.PainReliefInReach > 10 ? "recap.a.salve" : "recap.a.ko";
                id = Pick(notes, id);
                r.Candidates.Add((id, score, T(id, ("secs", Math.Max(1, log.KoCyclesLost / 10)))));
            }
            // B. a potion carried into a dangerous place, not drunk at the door
            string potion = BestPotion(log);
            if (!notes.Retired("B") && potion != null && !log.DrankEarly && log.EntryTier >= ThreatTier.Risky)
            {
                int score = 30 + 10 * tierSteps + (Fits(potion, log) ? 10 : 0);
                string id = Pick(notes, "recap.b");
                r.Candidates.Add((id, score, T(id, ("tier", Threat.Name(log.EntryTier == ThreatTier.Beyond ? ThreatTier.Deadly : log.EntryTier)), ("potion", potion))));
            }
            // C. exposure
            double exposedShare = log.Seconds > 0 ? (double)log.ExposedSeconds / log.Seconds : 0;
            bool exposedBlow = log.KillingBlowPartExposure >= FightLog.ExposedAt;
            if (!notes.Retired("C") && (exposedBlow || exposedShare > 0.4))
            {
                int score = 35 + (exposedBlow ? 25 : 0) + (int)(exposedShare * 100 / 2);
                string id = Pick(notes, exposedBlow ? "recap.c.blow" : "recap.c.share");
                r.Candidates.Add((id, score, T(id, ("part", log.KillingBlowPart ?? "?"), ("pct", log.KillingBlowPartExposure), ("share", (int)(exposedShare * 100)))));
            }
            // D. something they never used
            string best = null; double bestW = 0;
            foreach (var x in log.Available.OrderBy(s => s, StringComparer.Ordinal))
            {
                if (log.Used.Contains(x) || (notes.RecapNamed.Contains(x) && notes.EverUsed.Contains(x)))
                {
                    continue;
                }
                if (!Usable(a, log, x))
                {
                    continue;
                }
                double w = FightLog.Weight(x) * (notes.EverUsed.Contains(x) ? 1 : 1.5);
                if (w > bestW)
                {
                    bestW = w;
                    best = x;
                }
            }
            if (best != null)
            {
                int score = (int)Math.Min(70, 20 + bestW * 10);
                string id = Pick(notes, "recap.d");
                r.Candidates.Add((id, score, T(id, ("ability", best), ("desc", Describe(best)))));
            }

            var top = r.Candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
            // E. out of their depth: no blame
            // playtest 12-09: by real level gap only (a level 2 beast is not "beyond" a level 1)
            bool beyond = Math.Max(log.EnemyLevel, log.KillerLevel) >= log.MyLevel + 3;
            if (beyond && log.Died)
            {
                string id = Pick(notes, "recap.depth");
                r.Lesson = T(id, ("lv", Math.Max(log.EnemyLevel, log.KillerLevel)), ("mine", log.MyLevel));
                r.LessonId = id;
                var b = r.Candidates.FirstOrDefault(c => c.Id.StartsWith("recap.b"));
                if (b.Id != null)
                {
                    r.Second = b.Text;
                }
            }
            else if (top.Id != null && top.Score >= ShowAt)
            {
                r.Lesson = top.Text;
                r.LessonId = top.Id;
            }

            if (commit && r.LessonId != null)
            {
                notes.LastLesson = r.LessonId;
                if (r.LessonId.StartsWith("recap.d") && best != null)
                {
                    notes.RecapNamed.Add(best);
                }
            }
            return r;
        }

        static readonly string[] HeavyHit = { "potion of stoneskin", "potion of deflection", "potion of swiftness", "elixir of iron faith" };
        static bool Fits(string potion, FightLog log)
        {
            string cause = (log.DeathCause ?? "").ToLowerInvariant();
            if (cause.Contains("bled") || cause.Contains("blood"))
            {
                return potion == "potion of mending";
            }
            if (log.KillerId != 0 && HeavyHit.Contains(potion))
            {
                return true;
            }
            if (log.Foes >= 3 && (potion == "potion of shadows" || potion == "elixir of the unseen"))
            {
                return true;
            }
            return potion == "potion of vigor" && log.EnergySamples.Count > 0 && log.EnergySamples.Average() < 0.35;
        }
        // the carried potion that best fits how they died (else the first one)
        static string BestPotion(FightLog log) =>
            log.PotionsCarriedAtEntry.Where(p => !log.PotionsDrunk.Contains(p)).OrderByDescending(p => Fits(p, log) ? 1 : 0).ThenBy(p => p, StringComparer.Ordinal).FirstOrDefault();

        static bool Usable(Architect a, FightLog log, string x)
        {
            bool spell = a.SpellsKnown.Any(e => e?.Name != null && e.Name.ToLowerInvariant() == x);
            if (spell && log.MaxEnergySeen < 15)
            {
                return false;
            }
            if (x == "force throw" && a.BlindCycles > 0)
            {
                return false;
            }
            return true;
        }

        // the ability's existing short description (its first sentence)
        static string Describe(string x)
        {
            if (Game1.SkillSpellDescriptions.TryGetValue(x, out var d) || Game1.SimplifiedSkillSpellDescriptions.TryGetValue(x, out d))
            {
                int cut = d.IndexOf(" (", StringComparison.Ordinal);
                if (cut > 0)
                {
                    d = d.Substring(0, cut);
                }
                int dot = d.IndexOf(". ", StringComparison.Ordinal);
                return Loc.Show(dot > 0 ? d.Substring(0, dot + 1) : d);
            }
            if (Potion.IsKind(x))
            {
                return Potion.EffectText(x) + ".";
            }
            if (x == "salve")
            {
                return T("recap.desc.salve");
            }
            return "";
        }

        // the death screen
        static Rectangle ToggleRect => new Rectangle(1130, 700, 300, 50);
        static bool _prevDown; static Point _mouse;

        public static void Update(Point m)
        {
            bool down = Game1.currentMouseState.LeftButton == Microsoft.Xna.Framework.Input.ButtonState.Pressed;
            bool click = down && !_prevDown; _prevDown = down; _mouse = m;
            var r = Current();
            if (click && r?.Log != null && r.Log.Seconds > 0 && ToggleRect.Contains(m))
            {
                ShowFight = !ShowFight;
            }
        }

        public static void Draw(SpriteBatch sb)
        {
            var r = Current();
            if (r == null)
            {
                return;
            }
            var font = UITheme.Small;
            float y = 530;
            void Centered(string s, Color c) { s = Loc.Show(s); foreach (var line in UITheme.Wrap(font, s, 1300)) { sb.DrawString(font, Loc.Show(line), new Vector2(1280 - font.MeasureString(Loc.Show(line)).X / 2, y), c); y += 34; } }
            Centered(r.What, UITheme.Text);
            if (r.Lesson != null)
            {
                y += 12;
                Centered(T("recap.next_time"), UITheme.TextMuted);
                Centered(r.Lesson, UITheme.Notice);
                if (r.Second != null)
                {
                    Centered(r.Second, UITheme.Notice);
                }
            }
            if (r.Log == null || r.Log.Seconds <= 0)
            {
                return;
            }
            var tr = ToggleRect;
            UITheme.ButtonFrame(sb, tr, tr.Contains(_mouse));
            string label = Loc.Show(T(ShowFight ? "recap.hide_fight" : "recap.show_fight"));
            sb.DrawString(font, Loc.Show(label), new Vector2(tr.Center.X - font.MeasureString(Loc.Show(label)).X / 2, tr.Y + 12), UITheme.Text);
            if (ShowFight)
            {
                DrawTimeline(sb, r.Log, new Rectangle(680, 770, 1200, 400));
            }
        }

        static void DrawTimeline(SpriteBatch sb, FightLog log, Rectangle box)
        {
            UITheme.Panel(sb, box, null, false, UITheme.EdgeDim, new Color(10, 10, 15, 230));
            var plot = new Rectangle(box.X + 30, box.Y + 30, box.Width - 60, box.Height - 140);
            int n = Math.Max(2, log.EnergySamples.Count);
            float X(int i) => plot.X + plot.Width * i / (float)(n - 1);
            float Y(float v) => plot.Bottom - plot.Height * MathHelper.Clamp(v, 0, 1);
            for (int i = 0; i < log.KoSamples.Count; i++)
                if (log.KoSamples[i])
                {
                    sb.Draw(UITheme.Pixel, new Rectangle((int)X(i), plot.Y, Math.Max(2, (int)(plot.Width / (float)(n - 1))), plot.Height), new Color(120, 20, 20) * 0.5f);
                }
            sb.Draw(UITheme.Pixel, new Rectangle(plot.X, (int)Y((float)FightLog.HighPain), plot.Width, 1), new Color(255, 60, 60) * 0.5f);
            void Line(List<float> v, Color c)
            {
                for (int i = 1; i < v.Count; i++)
                {
                    var a = new Vector2(X(i - 1), Y(v[i - 1])); var b = new Vector2(X(i), Y(v[i]));
                    var d = b - a;
                    float len = d.Length();
                    if (len < 0.5f)
                    {
                        continue;
                    }
                    sb.Draw(UITheme.Pixel, a, null, c, (float)Math.Atan2(d.Y, d.X), Vector2.Zero, new Vector2(len, 3), SpriteEffects.None, 0);
                }
            }
            Line(log.EnergySamples, UITheme.Lore);
            Line(log.PainSamples, UITheme.Danger);
            foreach (int s in log.HitSeconds) sb.Draw(UITheme.Pixel, new Rectangle((int)X(Math.Min(s, n - 1)), plot.Bottom + 4, 2, 12), UITheme.Combat);
            for (int i = 0; i < log.ReliefSamples.Count; i += 3)
                if (log.ReliefSamples[i])
                {
                    UITheme.Diamond(sb, new Vector2(X(i), plot.Bottom + 34), 8, UITheme.TextFaint);
                }
            var font = UITheme.Small;
            float ly = box.Bottom - 62;
            foreach (var line in UITheme.Wrap(font, Loc.Show(T("recap.timeline.legend", ("secs", log.Seconds))), box.Width - 60))
            { sb.DrawString(font, Loc.Show(line), new Vector2(box.X + 30, ly), UITheme.TextMuted); ly += 26; }
        }
    }
}
