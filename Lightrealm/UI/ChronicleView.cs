using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    public static class ChronicleView
    {
        // Untracked
        enum Kind { Conflict, Founding, Politics, Culture, Migration, Untracked }
        const int KindCount = 6;
        const int TrackedCount = 5;

        static readonly string[] KindNames = { Loc.EnLabel("chronicle_view.conflict"), Loc.EnLabel("chronicle_view.founding"), Loc.EnLabel("chronicle_view.politics"), "Culture", Loc.EnLabel("chronicle_view.migration"), "Other" };
        static Color KindColor(Kind k) => k switch
        {
            Kind.Conflict => UITheme.Danger,
            Kind.Founding => UITheme.Success,
            Kind.Politics => UITheme.Notice,
            Kind.Culture => UITheme.Social,
            Kind.Migration => UITheme.Lore,
            _ => UITheme.TextMuted
        };

        class Scored
        {
            public string Text;
            public int Score;
            public Kind Kind;
            public int Year;
            public double Seen;   // real time when ingested
            public int RegionX = -1, RegionZ = -1;
            public string Actor;      // who did it
            public string Shape;      // the text with names taken out
        }

        static World _world;
        static int _processed;
        static readonly List<Scored> _notable = new List<Scored>();   // recent notable events, oldest first
        static readonly List<Scored> _feed = new List<Scored>();
        static readonly List<Scored> _pings = new List<Scored>();
        // real time for the feed's and map's animations (never the world's)
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static double Now => _clock.Elapsed.TotalSeconds;
        // the newest notable event's text (the top of Unabridged), or null
        public static string NewestFeedText => _feed.Count > 0 ? _feed[0].Text : null;
        // the newest notable event whose text contains this, or null
        public static string FindFeedText(string contains) => _feed.FirstOrDefault(s => s.Text != null && s.Text.Contains(contains))?.Text;
        static int _groupCount, _groupFrame;

        const int NotableKeep = 600;       // how many notable events Abridged picks from
        const int AbridgedYears = 30;
        const int AbridgedCount = 12;
        const int FeedCount = 20;
        const int NotableScore = 30;
        const int AbridgedScore = 45;      // Abridged only takes events this big
        const int AbridgedPerKind = 4;     // so one kind (all wars, all recruiting) can't fill it
        const double AbridgedRefresh = 0.8;   // playtest 12-09: one new row at most per tick, so big years trickle in instead of jumping
        static List<Scored> _abridged = new List<Scored>();
        static readonly Dictionary<Scored, double> _abridgedShown = new();   // when each row came onto the list (its brighten)
        static double _abridgedAt = -1;

        static int CurrentYear(World w) => (int)(w.Cycle / 290304000.0);

        // scoring
        // Pattern syntax
        static readonly (string Pattern, Kind Kind, int Points, bool Violent)[] Rules =
        {
            // Conflict: wars, attacks, crime, and calamities that tear at the world.
            (Loc.En("chronicle_view.declared_war"), Kind.Conflict, 45, false), ("battle*", Kind.Conflict, 20, false), ("siege*", Kind.Conflict, 24, false),
            ("assault", Kind.Conflict, 24, false), ("attack*", Kind.Conflict, 14, false), ("raid*", Kind.Conflict, 16, false),
            ("ambush*", Kind.Conflict, 14, false), ("conquer*", Kind.Conflict, 30, false), (Loc.En("chronicle_view.took_control"), Kind.Conflict, 26, false),
            ("raze", Kind.Conflict, 18, false), ("razed", Kind.Conflict, 26, false), ("razing", Kind.Conflict, 20, false),
            ("destroyed", Kind.Conflict, 20, false), (Loc.En("chronicle_view.declared_enemy"), Kind.Conflict, 16, false), (Loc.En("chronicle_view.nexus_of_evil"), Kind.Conflict, 12, false),
            (Loc.En("chronicle_view.put_an_end_to"), Kind.Conflict, 16, false), ("mercenar*", Kind.Conflict, 10, false), ("piracy", Kind.Conflict, 16, false),
            ("kidnap*", Kind.Conflict, 18, false), (Loc.En("chronicle_view.to_free"), Kind.Conflict, 14, false), ("freed", Kind.Conflict, 14, false),
            ("steal*", Kind.Conflict, 14, false), ("stole", Kind.Conflict, 14, false), ("theft", Kind.Conflict, 14, false),
            ("heist", Kind.Conflict, 16, false), (Loc.En("chronicle_view.engaged_in_combat"), Kind.Conflict, 16, false),
            ("assassinat*", Kind.Conflict, 26, true), ("assassin", Kind.Conflict, 20, true), ("hunted", Kind.Conflict, 16, true),
            ("hunter", Kind.Conflict, 10, true), ("murder*", Kind.Conflict, 18, true), ("slain", Kind.Conflict, 16, true),
            ("executed", Kind.Conflict, 16, true), (Loc.En("chronicle_view.killed_in_the_attempt"), Kind.Conflict, 16, true),
            (Loc.En("chronicle_view.to_death_by"), Kind.Conflict, 14, true), (Loc.En("object.thrown_by"), Kind.Conflict, 14, true),
            ("blight", Kind.Conflict, 24, false), ("calamit*", Kind.Conflict, 34, false), (Loc.En("chronicle_view.calamity"), Kind.Conflict, 34, false),
            ("cataclysm*", Kind.Conflict, 40, false), ("catastroph*", Kind.Conflict, 34, false), ("rupture", Kind.Conflict, 30, false),
            ("decimated", Kind.Conflict, 26, false), (Loc.En("chronicle_view.cursed_the_land"), Kind.Conflict, 26, false), ("unleashed", Kind.Conflict, 22, false),
            ("corrupt*", Kind.Conflict, 18, false), ("ruinous", Kind.Conflict, 10, false), ("killing", Kind.Conflict, 14, false),
            (Loc.En("chronicle_view.lying_in_wait"), Kind.Conflict, 16, false), (Loc.En("chronicle_view.assisting_the_spread"), Kind.Conflict, 12, false), ("threat*", Kind.Conflict, 10, false),

            // Founding: new places, groups and great works raised.
            ("founded", Kind.Founding, 24, false), ("established", Kind.Founding, 18, false), ("establishing", Kind.Founding, 18, false),
            ("built", Kind.Founding, 12, false), ("constructed", Kind.Founding, 12, false), ("construction", Kind.Founding, 12, false),
            ("settled", Kind.Founding, 12, false), ("colon*", Kind.Founding, 14, false), (Loc.En("chronicle_view.new_port"), Kind.Founding, 14, false),
            (Loc.En("chronicle_view.new_district"), Kind.Founding, 18, false), (Loc.En("chronicle_view.expanded_their_influence"), Kind.Founding, 16, false),
            ("spire", Kind.Founding, 14, false), ("forged", Kind.Founding, 12, false), (Loc.En("chronicle_view.sprung_forth"), Kind.Founding, 30, false),
            (Loc.En("chronicle_view.fell_to_the_land"), Kind.Founding, 20, false), ("outpost", Kind.Founding, 6, false), ("sanctum", Kind.Founding, 6, false),

            // Politics: power, leadership, factions, membership, dealings between groups.
            ("council", Kind.Politics, 26, false), ("crowned", Kind.Politics, 24, false), ("alpha", Kind.Politics, 18, false),
            ("elected", Kind.Politics, 20, false), (Loc.En("chronicle_view.took_power"), Kind.Politics, 24, false), ("ruler", Kind.Politics, 14, false),
            ("leader", Kind.Politics, 14, false), ("government*", Kind.Politics, 16, false), ("faction*", Kind.Politics, 10, false),
            ("alliance*", Kind.Politics, 18, false), ("rebellion", Kind.Politics, 22, false), ("incite*", Kind.Politics, 14, false),
            ("takeover", Kind.Politics, 20, false), ("embezzl*", Kind.Politics, 16, false), ("loophole", Kind.Politics, 10, false),
            ("exiled", Kind.Politics, 14, false), (Loc.En("chronicle_view.trading_partners"), Kind.Politics, 14, false), ("authorized", Kind.Politics, 12, false),
            ("recruit*", Kind.Politics, 10, false), (Loc.En("world_subgroup_manager.to_join"), Kind.Politics, 8, false), ("disbanded", Kind.Politics, 12, false),
            ("collapsed", Kind.Politics, 14, false), ("merging", Kind.Politics, 12, false), ("disagreement", Kind.Politics, 6, false),
            ("service", Kind.Politics, 10, false), (Loc.En("chronicle_view.infused_with_incredible_power"), Kind.Politics, 14, false),
            ("warlock", Kind.Politics, 10, false), ("sorcerer", Kind.Politics, 10, false), ("influential", Kind.Politics, 10, false),

            // Culture: works, craft, learning, faith, family.
            ("authored", Kind.Culture, 12, false), ("wrote", Kind.Culture, 10, false), ("composed", Kind.Culture, 12, false),
            ("crafted", Kind.Culture, 8, false), ("legend*", Kind.Culture, 14, false), ("artifact*", Kind.Culture, 14, false),
            ("enchanted", Kind.Culture, 14, false), ("married", Kind.Culture, 10, false), ("children", Kind.Culture, 8, false),
            (Loc.En("chronicle_view.lovely_chat"), Kind.Culture, 6, false), ("library", Kind.Culture, 8, false), (Loc.En("game1.studying"), Kind.Culture, 10, false),
            (Loc.En("chronicle_view.became_an_arch"), Kind.Culture, 16, false), (Loc.En("chronicle_view.secret_of"), Kind.Culture, 14, false), ("industry", Kind.Culture, 12, false),
            ("performed", Kind.Culture, 8, false), (Loc.En("chronicle_view.prism_of_expression"), Kind.Culture, 14, false), ("deities", Kind.Culture, 10, false),
            ("deity", Kind.Culture, 10, false), (Loc.En("chronicle_view.spirit_and_determination"), Kind.Culture, 8, false), (Loc.En("chronicle_view.shifted_their_focus"), Kind.Culture, 6, false),

            // Migration: people and goods moving across the world.
            ("migrat*", Kind.Migration, 18, false), ("messenger", Kind.Migration, 14, false), ("travel*", Kind.Migration, 10, false),
            ("letters", Kind.Migration, 8, false), (Loc.En("chronicle_view.set_off_home"), Kind.Migration, 10, false), (Loc.En("chronicle_view.felt_called"), Kind.Migration, 10, false),
            ("trade", Kind.Migration, 6, false), ("merchant*", Kind.Migration, 8, false), ("purchased", Kind.Migration, 6, false),
            (Loc.En("chronicle_view.carried_the_corpses"), Kind.Migration, 8, false), ("disappeared", Kind.Migration, 8, false), (Loc.En("chronicle_view.placed_in"), Kind.Migration, 8, false),
            (Loc.En("chronicle_view.following_of"), Kind.Migration, 6, false),
        };

        // phrases that mark an event as one person's death
        static readonly string[] DeathMarkers =
        {
            "died", Loc.En("chronicle_view.to_death"), "perished", Loc.En("chronicle_view.was_killed_by_a_beast"), "eviscerated", Loc.En("architect.was_lost_to_the_shadows_2"),
            Loc.En("chronicle_view.pulse_bashed"), Loc.En("chronicle_view.siphoned_by"), Loc.En("chronicle_view.consumed_in_the_rupture")
        };

        static Scored Score(Event e, int year)
        {
            string raw = e.EventData ?? "";
            int eventYear = year;
            string text = StripDate(raw, ref eventYear);
            var points = new int[KindCount];
            bool violent = false;
            foreach (var (pattern, kind, pts, isViolent) in Rules)
                if (Matches(text, pattern))
                {
                    points[(int)kind] += pts;
                    violent |= isViolent;
                }

            int best = (int)Kind.Untracked;
            for (int k = 0; k < TrackedCount; k++)
                if (points[k] > 0 && (best == (int)Kind.Untracked || points[k] > points[best]))
                {
                    best = k;
                }

            bool isDeath = DeathMarkers.Any(m => Matches(text, m));
            if (isDeath)
            {
                best = violent ? (int)Kind.Conflict : (int)Kind.Untracked;
            }

            int score = points.Sum();
            if (e.Significant)
            {
                score += 25;
            }

            // Who was involved matters: famous people and big places make bigger news.
            try
            {
                int sig = 0, count = 0;
                foreach (var ent in e.Entities)
                {
                    if (ent == null)
                    {
                        continue;
                    }
                    sig += Math.Min(ent.Significance, 40);
                    count++;
                    if (count > 8)
                    {
                        break;
                    }
                }
                score += Math.Min(sig, 60) / 2;
            }
            catch { /* an entity in the event no longer exists; score the text alone */ }

            var s = new Scored
            {
                Text = text,
                Score = score,
                Kind = (Kind)best,
                Year = eventYear,
                Seen = Now
            };
            if (e.Region != null)
            {
                s.RegionX = e.Region.X;
                s.RegionZ = e.Region.Z;
            }
            s.Actor = e.ActorId != 0 ? "#" + e.ActorId : null;
            if (s.Actor == null)
            {
                try
                {
                    var first = e.Entities?.FirstOrDefault(x => x != null);
                    if (first != null)
                    {
                        s.Actor = "#" + first.ID;
                    }
                }
                catch { }
            }
            s.Actor ??= text.Split(' ')[0];
            s.Shape = ShapeOf(text);
            return s;
        }

        static string ShapeOf(string text)
        {
            var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => x.Trim('.', ',', ';', ':', '!', '?', '(', ')', '"', '\''))
                            .Where(x => x.Length > 0 && char.IsLower(x[0]));
            return string.Join(" ", words.Take(8));
        }

        static string StripDate(string text, ref int year)
        {
            if (text.StartsWith("("))
            {
                int close = text.IndexOf(')');
                if (close > 0 && close < 20)
                {
                    string inside = text.Substring(1, close - 1);
                    int slash = inside.IndexOf('/');
                    if (slash >= 0 && int.TryParse(inside.Substring(slash + 1), out int y))
                    {
                        year = y;
                    }
                    return text.Substring(close + 1).TrimStart();
                }
            }
            return text;
        }

        // True if
        static bool Matches(string text, string pattern)
        {
            bool prefix = pattern.EndsWith("*");
            string p = prefix ? pattern.Substring(0, pattern.Length - 1) : pattern;
            int i = 0;
            while ((i = text.IndexOf(p, i, StringComparison.Ordinal)) >= 0)
            {
                bool startOk = i == 0 || !char.IsLetter(text[i - 1]);
                int end = i + p.Length;
                bool endOk = prefix || end >= text.Length || !char.IsLetter(text[end]);
                if (startOk && endOk)
                {
                    return true;
                }
                i += 1;
            }
            return false;
        }

        static void Ingest(World w)
        {
            var events = w.HistoricalEvents;
            if (events == null)
            {
                return;
            }
            if (_processed > events.Count)
            {
                _processed = 0;
            }

            int year = CurrentYear(w);
            int budget = 3000;
            while (_processed < events.Count && budget-- > 0)
            {
                var e = events[_processed++];
                if (e == null)
                {
                    continue;
                }
                var s = Score(e, year);
                if (e.Kind == "battle" && e.Region != null && s.Year >= year - 1)
                {
                    BattleBurst(e);
                }

                if (s.Score >= NotableScore)
                {
                    _notable.Add(s);
                    if (_notable.Count > NotableKeep)
                    {
                        _notable.RemoveAt(0);
                    }

                    _feed.Insert(0, s);
                    if (_feed.Count > FeedCount)
                    {
                        _feed.RemoveAt(_feed.Count - 1);
                    }
                    if (s.RegionX >= 0)
                    {
                        _pings.Add(s);
                        if (_pings.Count > 60)
                        {
                            _pings.RemoveAt(0);
                        }
                    }
                }
            }
        }

        // drawing
        public static void Draw(SpriteBatch sb, string activity)
        {
            var w = Game1.GameWorld;
            if (w == null)
            {
                return;
            }
            if (!ReferenceEquals(w, _world))
            {
                _world = w;
                _processed = 0;
                _notable.Clear();
                _feed.Clear();
                _pings.Clear();
                _sparks.Clear();
                _fronts.Clear();
                _frontsAt = -1;
                _abridged.Clear();
                _abridgedShown.Clear();
                _abridgedAt = -1;
            }
            Ingest(w);

            double now = Now;
            DrawFronts(sb, w, now);
            DrawSparks(sb, now);
            DrawPings(sb, now);

            var font = UITheme.Small;
            int x = 1740, width = 800;
            int year = CurrentYear(w);
            int month = (int)(w.Cycle / 24192000.0) % 12 + 1;
            float progress = w.MaxAge > 0 ? MathHelper.Clamp((float)(w.Cycle / 290304000.0 / w.MaxAge), 0f, 1f) : 0f;

            // Header
            var header = new Rectangle(x, 30, width, 140);
            UITheme.Panel(sb, header, Loc.EnLabel("button.chronicle"));
            sb.DrawString(UITheme.Large, Loc.Show(w.Name ?? Loc.En("chronicle_view.the_continent")), new Vector2(x + 26, header.Y + 34), UITheme.Text);
            sb.DrawString(font, Loc.T("chronicle_view.year_month_seed", ("year", year), ("month", month), ("seed", w.Seed)), new Vector2(x + 26, header.Y + 70), UITheme.TextMuted);
            // Progress as a row of diamonds
            int pips = 40;
            for (int i = 0; i < pips; i++)
            {
                bool on = i < (int)(progress * pips);
                UITheme.Diamond(sb, new Vector2(x + 34 + i * 18.5f, header.Y + 106), 12, on ? UITheme.Accent : UITheme.EdgeDim * 0.6f);
            }
            string act = (activity ?? "") + "...";
            Vector2 asz = font.MeasureString(Loc.Show(act));
            sb.DrawString(font, Loc.Show(act), new Vector2(header.Right - asz.X - 26, header.Y + 70), UITheme.Accent);

            // Abridged: the biggest recent events, newest first
            var heads = new Rectangle(x, 200, width, 560);
            UITheme.Panel(sb, heads, Loc.En("chronicle_view.abridged"));
            float y = heads.Y + 36;
            if (_abridgedAt < 0 || now - _abridgedAt > AbridgedRefresh || now < _abridgedAt)
            {
                _abridgedAt = now;
                StepAbridged(Abridged(year).ToList(), now);
            }
            foreach (var s in _abridged)
            {
                if (y + 2 * (font.LineSpacing + 2) + 8 > heads.Bottom - 12)
                {
                    break;
                }
                DrawRow(sb, s, x + 20, ref y, width - 40, now, maxLines: 2, seen: _abridgedShown.TryGetValue(s, out double at) ? at : s.Seen);
            }
            if (_notable.Count == 0)
            {
                UITheme.EmptyNote(sb, heads, Loc.T("chronicle_view.history_hasn_t_started_yet"));
            }

            // unabridged: every notable event as it happens, newest first
            var feed = new Rectangle(x, 790, width, 440);
            UITheme.Panel(sb, feed, Loc.En("chronicle_view.unabridged"));
            y = feed.Y + 36;
            foreach (var s in _feed)
            {
                if (y + font.LineSpacing + 10 > feed.Bottom - 12)
                {
                    break;
                }
                DrawRow(sb, s, x + 20, ref y, width - 40, now, maxLines: 1);
            }
            if (_feed.Count == 0)
            {
                UITheme.EmptyNote(sb, feed, Loc.T("chronicle_view.nothing_notable_yet"));
            }

            // Key for the map diamonds
            DrawKey(sb, new Rectangle(x, 1252, width, 100));

            // footer stats
            if (++_groupFrame % 30 == 1)
            {
                try
                {
                    var ids = new HashSet<int>();
                    foreach (var f in w.AllFactions) foreach (var g in f.SatelliteGroups) ids.Add(g.ID);
                    foreach (var l in w.AllLocations) foreach (var g in l.Divisions) ids.Add(g.ID);
                    foreach (var g in w.Groups) ids.Add(g.ID);
                    _groupCount = ids.Count;
                }
                catch { }
            }
            string stats = Loc.T("chronicle_view.architects_living_groups_letters_works_crafts", ("all_historical_architects_count", w.AllHistoricalArchitects.Count), ("living_architects", w.LivingArchitects), ("group_count", _groupCount), ("total_letters", w.TotalLetters), ("works_of_culture", w.WorksOfCulture), ("total_crafts", w.TotalCrafts));
            sb.DrawString(font, Loc.Show(stats), new Vector2(x + 6, 1370), UITheme.TextMuted);
            sb.DrawString(font, Loc.T("chronicle_view.hover_the_map_for_more_info"), new Vector2(x + 6, 1398), UITheme.TextFaint);
        }

        // the shown list moves toward the target one row per tick: the oldest new event goes in at its place,
        // and rows that dropped out of the target go from the bottom (a long backlog skips to the newest)
        static void StepAbridged(List<Scored> target, double now)
        {
            if (_abridged.Count == 0)
            {
                _abridged = target.ToList();
                foreach (var t in target) _abridgedShown[t] = now;
                return;
            }
            var fresh = target.Where(t => !_abridged.Contains(t)).ToList();   // newest first
            if (fresh.Count > AbridgedCount)
            {
                fresh = fresh.Take(AbridgedCount).ToList();
            }
            if (fresh.Count > 0)
            {
                var add = fresh[fresh.Count - 1];
                int at = _abridged.FindIndex(r => r.Year < add.Year || (r.Year == add.Year && r.Seen < add.Seen));
                _abridged.Insert(at < 0 ? _abridged.Count : at, add);
                _abridgedShown[add] = now;
            }
            for (int i = _abridged.Count - 1; i >= 0 && _abridged.Count > AbridgedCount; i--)
                if (!target.Contains(_abridged[i]))
                {
                    _abridgedShown.Remove(_abridged[i]);
                    _abridged.RemoveAt(i);
                }
            while (_abridged.Count > AbridgedCount)
            {
                _abridgedShown.Remove(_abridged[^1]);
                _abridged.RemoveAt(_abridged.Count - 1);
            }
        }

        // playtest 12-09: the most recent big events (it used to pick the biggest of 30 years, so it barely moved)
        static IEnumerable<Scored> Abridged(int year)
        {
            var perActor = new Dictionary<string, int>();
            var perKind = new int[KindCount];
            var shapes = new HashSet<string>();
            var picked = new List<Scored>();
            void Take(IEnumerable<Scored> pool, int min)
            {
                foreach (var s in pool.Where(s => s.Score >= min))
                {
                    if (picked.Count >= AbridgedCount)
                    {
                        return;
                    }
                    if (picked.Contains(s) || s.Kind == Kind.Untracked)
                    {
                        continue;
                    }
                    if (perKind[(int)s.Kind] >= AbridgedPerKind)
                    {
                        continue;
                    }
                    if (!string.IsNullOrEmpty(s.Shape) && shapes.Contains(s.Shape))
                    {
                        continue;
                    }
                    string actor = s.Actor ?? "";
                    perActor.TryGetValue(actor, out int n);
                    if (n >= 2)
                    {
                        continue;
                    }
                    perActor[actor] = n + 1;
                    perKind[(int)s.Kind]++;
                    if (!string.IsNullOrEmpty(s.Shape))
                    {
                        shapes.Add(s.Shape);
                    }
                    picked.Add(s);
                }
            }
            Take(Newest(_notable.Where(s => s.Year > year - AbridgedYears)), AbridgedScore);
            Take(Newest(_notable), NotableScore);   // a young world: whatever notable there is
            return picked.OrderByDescending(s => s.Year).ThenByDescending(s => s.Seen);
        }

        static IEnumerable<Scored> Newest(IEnumerable<Scored> pool) => pool.Reverse();   // _notable is oldest first

        static void DrawRow(SpriteBatch sb, Scored s, float x, ref float y, float width, double now, int maxLines, double seen = -1)
        {
            var font = UITheme.Small;
            sb.DrawString(font, Loc.Show("Y" + s.Year), new Vector2(x + 4, y), UITheme.TextFaint);

            float textX = x + 64;
            var lines = UITheme.Wrap(font, s.Text, width - 68);
            int shown = Math.Min(lines.Count, maxLines);
            float age = (float)(now - (seen >= 0 ? seen : s.Seen));
            float fresh = MathHelper.Clamp(1f - age / 1.5f, 0f, 1f);       // new rows brighten briefly
            for (int i = 0; i < shown; i++)
            {
                string line = lines[i];
                if (i == shown - 1 && lines.Count > shown)
                {
                    line = TrimToFit(font, line + "...", width - 68);
                }
                sb.DrawString(font, Loc.Show(line), new Vector2(textX, y), Color.Lerp(UITheme.Text, Color.White, fresh));
                y += font.LineSpacing + 2;
            }
            y += 8;
        }

        // What the coloured diamonds that flash on the map mean
        static void DrawKey(SpriteBatch sb, Rectangle area)
        {
            var font = UITheme.Small;
            UITheme.Panel(sb, area, Loc.En("chronicle_view.map_key"));
            float colW = (area.Width - 40) / 3f;
            for (int k = 0; k < KindCount; k++)
            {
                float cx = area.X + 20 + (k % 3) * colW;
                float cy = area.Y + 34 + (k / 3) * 28;
                UITheme.Ring(sb, new Vector2(cx + 10, cy + 10), 16, KindColor((Kind)k));
                sb.DrawString(font, Loc.Label(KindNames[k]), new Vector2(cx + 28, cy), UITheme.TextMuted);
            }
        }

        static string TrimToFit(SpriteFont font, string s, float width)
        {
            while (s.Length > 4 && font.MeasureString(Loc.Show(s)).X > width) s = s.Substring(0, s.Length - 4) + "...";
            return s;
        }

        // wars on the map
        // A battle throws a burst of sparks in both sides' colours where it was fought
        struct Spark { public Vector2 P, V; public double Born; public float Life, Size; public Color C; }
        static readonly List<Spark> _sparks = new List<Spark>();
        static readonly Random _fx = new Random();
        static readonly List<(Vector2 A, Vector2 B, Color C1, Color C2)> _fronts = new();
        static double _frontsAt = -1;

        public static Vector2 TileCenter(int x, int z)
        {
            int tx = Game1.TileXDistance, tz = Game1.TileZDistance;
            return new Vector2(Game1.RegionXMod + x * tx + (z % 2 == 1 ? tx / 2 : 0) + tx / 2f, Game1.RegionYMod + z * tz + tz / 2f);
        }

        static Color CivColor(Civilization c) => c != null && Game1.ColorConverter.TryGetValue(c.EntityColor ?? "", out var col) ? col : new Color(220, 80, 60);

        static void BattleBurst(Event e)
        {
            var war = e.Entities?.OfType<War>().FirstOrDefault();
            Color c1 = CivColor(war?.Civilization1), c2 = CivColor(war?.Civilization2);
            var at = TileCenter(e.Region.X, e.Region.Z);
            double now = Now;
            for (int i = 0; i < 26; i++)
            {
                float an = (float)(_fx.NextDouble() * Math.PI * 2), sp = 30 + (float)_fx.NextDouble() * 90;
                _sparks.Add(new Spark { P = at, V = new Vector2(MathF.Cos(an), MathF.Sin(an)) * sp, Born = now + _fx.NextDouble() * 0.15,
                                        Life = 0.7f + (float)_fx.NextDouble() * 0.8f, Size = 4 + (float)_fx.NextDouble() * 6, C = i % 2 == 0 ? c1 : c2 });
            }
            _sparks.Add(new Spark { P = at, V = Vector2.Zero, Born = now, Life = 0.5f, Size = 46, C = Color.White });   // the clash's flash
            if (_sparks.Count > 1500)
            {
                _sparks.RemoveRange(0, _sparks.Count - 1500);
            }
        }

        static void DrawSparks(SpriteBatch sb, double now)
        {
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var k = _sparks[i];
                float age = (float)(now - k.Born);
                if (age < 0)
                {
                    continue;
                }
                if (age > k.Life)
                {
                    _sparks.RemoveAt(i);
                    continue;
                }
                float t = age / k.Life;
                var p = k.P + k.V * age * (1 - t * 0.5f);
                if (k.V == Vector2.Zero)
                {
                    UITheme.Ring(sb, p, k.Size * (0.4f + t), k.C * (1 - t));
                }
                else
                {
                    UITheme.Diamond(sb, p, k.Size * (1 - t * 0.6f), k.C * (1 - t));
                }
            }
        }

        static void DrawFronts(SpriteBatch sb, World w, double now)
        {
            if (now - _frontsAt > 1.0 || _frontsAt < 0)   // borders move slowly: recomputed once a second
            {
                _frontsAt = now; _fronts.Clear();
                foreach (var war in w.Wars)
                {
                    if (war == null || war.Ended || war.Civilization1 == null || war.Civilization2 == null)
                    {
                        continue;
                    }
                    Color c1 = CivColor(war.Civilization1), c2 = CivColor(war.Civilization2);
                    var pairs = War.BorderPairs(w, war.Civilization1, war.Civilization2);
                    if (pairs.Count > 0)
                    {
                        foreach (var (a, b) in pairs)
                        {
                            // the shared edge of the two hexagons: across the line between their centres, at its middle
                            Vector2 ca = TileCenter(a.X, a.Z), cb = TileCenter(b.X, b.Z), mid = (ca + cb) / 2, d = cb - ca;
                            var perp = Vector2.Normalize(new Vector2(-d.Y, d.X)) * (Game1.TileXDistance * 0.29f);
                            _fronts.Add((mid - perp, mid + perp, c1, c2));
                        }
                    }
                    else
                    {
                        for (int i = 0; i + 1 < war.Frontline.Count; i++)   // no man's land: a line across the gap's middle
                        {
                            var r0 = war.Frontline[i]; var r1 = war.Frontline[i + 1];
                            if (r0 == null || r1 == null)
                            {
                                continue;
                            }
                            _fronts.Add((TileCenter(r0.X, r0.Z), TileCenter(r1.X, r1.Z), c1, c2));
                        }
                    }
                }
            }
            for (int i = 0; i < _fronts.Count; i++)
            {
                var (a, b, c1, c2) = _fronts[i];
                float flicker = 0.45f + 0.35f * MathF.Sin((float)now * 3.1f + i * 1.7f);
                var c = Color.Lerp(Color.Lerp(c1, c2, 0.5f), new Color(255, 70, 50), 0.5f);
                // dashed: two short dashes per edge
                Vector2 d = b - a;
                UITheme.Line(sb, a, b, c * (flicker * 0.3f), 12f);   // a soft glow under it
                UITheme.Line(sb, a, a + d * 0.42f, c * flicker, 4f);
                UITheme.Line(sb, a + d * 0.58f, b, c * flicker, 4f);
            }
        }

        static void DrawPings(SpriteBatch sb, double now)
        {
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                var s = _pings[i];
                float age = (float)(now - s.Seen);
                if (age > 3.5f)
                {
                    _pings.RemoveAt(i);
                    continue;
                }
                float t = age / 3.5f;
                int tx = Game1.TileXDistance, tz = Game1.TileZDistance;
                var p = new Vector2(Game1.RegionXMod + s.RegionX * tx + (s.RegionZ % 2 == 1 ? tx / 2 : 0) + tx / 2f,
                                    Game1.RegionYMod + s.RegionZ * tz + tz / 2f);
                float big = MathHelper.Clamp(s.Score / 40f, 0.6f, 2.5f);
                Color c = KindColor(s.Kind);
                UITheme.Ring(sb, p, (14 + t * 70) * big, c * (1f - t));
                UITheme.Ring(sb, p, 10 * big, c * (1f - t * 0.7f));
            }
        }
    }
}
