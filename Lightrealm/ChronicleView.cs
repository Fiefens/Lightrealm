using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Rectangle = Microsoft.Xna.Framework.Rectangle;

namespace Lightrealm
{
    /// <summary>
    /// The world-generation "watch" screen. Instead of a raw scroll of every event, history is read as it
    /// happens and turned into:
    ///  - Abridged: the most impactful events of recent decades, shown newest first.
    ///  - Unabridged: every notable event as it happens, newest first.
    ///  - Map pings: notable events flash a diamond on the map where they happened, coloured by kind
    ///    (conflict, founding, politics, culture, migration, other) and sized by impact, with a key below.
    /// Scoring is a heuristic over the event text, the significance of the entities involved, and the
    /// event's own Significant flag. It only reads world state; it never changes it.
    /// </summary>
    public static class ChronicleView
    {
        // Untracked: not counted in Currents (natural/accidental deaths, and anything no rule recognises).
        // It still feeds Headlines and the feed by impact score.
        enum Kind { Conflict, Founding, Politics, Culture, Migration, Untracked }
        const int KindCount = 6;
        const int TrackedCount = 5;

        static readonly string[] KindNames = { "Conflict", "Founding", "Politics", "Culture", "Migration", "Other" };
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
        }

        static World _world;
        static int _processed;
        static readonly List<Scored> _notable = new List<Scored>();   // recent notable events, oldest first
        static readonly List<Scored> _feed = new List<Scored>();
        static readonly List<Scored> _pings = new List<Scored>();
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static int _groupCount, _groupFrame;

        const int NotableKeep = 600;       // how many notable events Abridged picks from
        const int AbridgedYears = 30;      // Abridged prefers the biggest events from this many recent years
        const int AbridgedCount = 12;
        const int FeedCount = 20;
        const int NotableScore = 30;

        static void Reset(World w)
        {
            _world = w;
            _processed = 0;
            _notable.Clear(); _feed.Clear(); _pings.Clear();
        }

        static int CurrentYear(World w) => (int)(w.Cycle / 290304000.0);

        // ------------------------------------------------------------------ scoring
        // Pattern syntax: a plain pattern must match whole words ("war" does not match "warlock"); a trailing '*'
        // matches any word starting with it ("kidnap*" matches "kidnapping"). Matching is case-sensitive so that
        // capitalised names never trigger a rule. Violent = evidence that someone caused a death (see Score).
        static readonly (string Pattern, Kind Kind, int Points, bool Violent)[] Rules =
        {
            // Conflict: wars, attacks, crime, and calamities that tear at the world.
            ("declared war", Kind.Conflict, 45, false), ("battle*", Kind.Conflict, 20, false), ("siege*", Kind.Conflict, 24, false),
            ("assault", Kind.Conflict, 24, false), ("attack*", Kind.Conflict, 14, false), ("raid*", Kind.Conflict, 16, false),
            ("ambush*", Kind.Conflict, 14, false), ("conquer*", Kind.Conflict, 30, false), ("took control", Kind.Conflict, 26, false),
            ("raze", Kind.Conflict, 18, false), ("razed", Kind.Conflict, 26, false), ("razing", Kind.Conflict, 20, false),
            ("destroyed", Kind.Conflict, 20, false), ("declared enemy", Kind.Conflict, 16, false), ("nexus of evil", Kind.Conflict, 12, false),
            ("put an end to", Kind.Conflict, 16, false), ("mercenar*", Kind.Conflict, 10, false), ("piracy", Kind.Conflict, 16, false),
            ("kidnap*", Kind.Conflict, 18, false), ("to free", Kind.Conflict, 14, false), ("freed", Kind.Conflict, 14, false),
            ("steal*", Kind.Conflict, 14, false), ("stole", Kind.Conflict, 14, false), ("theft", Kind.Conflict, 14, false),
            ("heist", Kind.Conflict, 16, false), ("engaged in combat", Kind.Conflict, 16, false),
            ("assassinat*", Kind.Conflict, 26, true), ("assassin", Kind.Conflict, 20, true), ("hunted", Kind.Conflict, 16, true),
            ("hunter", Kind.Conflict, 10, true), ("murder*", Kind.Conflict, 18, true), ("slain", Kind.Conflict, 16, true),
            ("executed", Kind.Conflict, 16, true), ("killed in the attempt", Kind.Conflict, 16, true),
            ("to death by", Kind.Conflict, 14, true), ("thrown by", Kind.Conflict, 14, true),
            ("blight", Kind.Conflict, 24, false), ("calamit*", Kind.Conflict, 34, false), ("Calamity", Kind.Conflict, 34, false),
            ("cataclysm*", Kind.Conflict, 40, false), ("catastroph*", Kind.Conflict, 34, false), ("rupture", Kind.Conflict, 30, false),
            ("decimated", Kind.Conflict, 26, false), ("cursed the land", Kind.Conflict, 26, false), ("unleashed", Kind.Conflict, 22, false),
            ("corrupt*", Kind.Conflict, 18, false), ("ruinous", Kind.Conflict, 10, false), ("killing", Kind.Conflict, 14, false),
            ("lying in wait", Kind.Conflict, 16, false), ("assisting the spread", Kind.Conflict, 12, false), ("threat*", Kind.Conflict, 10, false),

            // Founding: new places, groups and great works raised.
            ("founded", Kind.Founding, 24, false), ("established", Kind.Founding, 18, false), ("establishing", Kind.Founding, 18, false),
            ("built", Kind.Founding, 12, false), ("constructed", Kind.Founding, 12, false), ("construction", Kind.Founding, 12, false),
            ("settled", Kind.Founding, 12, false), ("colon*", Kind.Founding, 14, false), ("new port", Kind.Founding, 14, false),
            ("new district", Kind.Founding, 18, false), ("expanded their influence", Kind.Founding, 16, false),
            ("spire", Kind.Founding, 14, false), ("forged", Kind.Founding, 12, false), ("sprung forth", Kind.Founding, 30, false),
            ("fell to the land", Kind.Founding, 20, false), ("outpost", Kind.Founding, 6, false), ("sanctum", Kind.Founding, 6, false),

            // Politics: power, leadership, factions, membership, dealings between groups.
            ("council", Kind.Politics, 26, false), ("crowned", Kind.Politics, 24, false), ("alpha", Kind.Politics, 18, false),
            ("elected", Kind.Politics, 20, false), ("took power", Kind.Politics, 24, false), ("ruler", Kind.Politics, 14, false),
            ("leader", Kind.Politics, 14, false), ("government*", Kind.Politics, 16, false), ("faction*", Kind.Politics, 10, false),
            ("alliance*", Kind.Politics, 18, false), ("rebellion", Kind.Politics, 22, false), ("incite*", Kind.Politics, 14, false),
            ("takeover", Kind.Politics, 20, false), ("embezzl*", Kind.Politics, 16, false), ("loophole", Kind.Politics, 10, false),
            ("exiled", Kind.Politics, 14, false), ("trading partners", Kind.Politics, 14, false), ("authorized", Kind.Politics, 12, false),
            ("recruit*", Kind.Politics, 10, false), ("to join", Kind.Politics, 8, false), ("disbanded", Kind.Politics, 12, false),
            ("collapsed", Kind.Politics, 14, false), ("merging", Kind.Politics, 12, false), ("disagreement", Kind.Politics, 6, false),
            ("service", Kind.Politics, 10, false), ("infused with incredible power", Kind.Politics, 14, false),
            ("warlock", Kind.Politics, 10, false), ("sorcerer", Kind.Politics, 10, false), ("influential", Kind.Politics, 10, false),

            // Culture: works, craft, learning, faith, family.
            ("authored", Kind.Culture, 12, false), ("wrote", Kind.Culture, 10, false), ("composed", Kind.Culture, 12, false),
            ("crafted", Kind.Culture, 8, false), ("legend*", Kind.Culture, 14, false), ("artifact*", Kind.Culture, 14, false),
            ("enchanted", Kind.Culture, 14, false), ("married", Kind.Culture, 10, false), ("children", Kind.Culture, 8, false),
            ("lovely chat", Kind.Culture, 6, false), ("library", Kind.Culture, 8, false), ("studying", Kind.Culture, 10, false),
            ("became an arch*", Kind.Culture, 16, false), ("secret of", Kind.Culture, 14, false), ("industry", Kind.Culture, 12, false),
            ("performed", Kind.Culture, 8, false), ("prism of expression", Kind.Culture, 14, false), ("deities", Kind.Culture, 10, false),
            ("deity", Kind.Culture, 10, false), ("spirit and determination", Kind.Culture, 8, false), ("shifted their focus", Kind.Culture, 6, false),

            // Migration: people and goods moving across the world.
            ("migrat*", Kind.Migration, 18, false), ("messenger", Kind.Migration, 14, false), ("travel*", Kind.Migration, 10, false),
            ("letters", Kind.Migration, 8, false), ("set off home", Kind.Migration, 10, false), ("felt called", Kind.Migration, 10, false),
            ("trade", Kind.Migration, 6, false), ("merchant*", Kind.Migration, 8, false), ("purchased", Kind.Migration, 6, false),
            ("carried the corpses", Kind.Migration, 8, false), ("disappeared", Kind.Migration, 8, false), ("placed in", Kind.Migration, 8, false),
            ("following of", Kind.Migration, 6, false),
        };

        // Phrases that mark an event as one person's death. These only count in Currents when a Violent rule also
        // matched (they were killed by someone); otherwise they're left out.
        static readonly string[] DeathMarkers =
        {
            "died", "to death", "perished", "was killed by a beast", "eviscerated", "was lost to the shadows",
            "pulse bashed", "siphoned by", "consumed in the rupture"
        };

        static Scored Score(Event e, int year)
        {
            string raw = e.EventData ?? "";
            int eventYear = year;
            string text = StripDate(raw, ref eventYear);
            var points = new int[KindCount];
            bool violent = false;
            foreach (var (pattern, kind, pts, isViolent) in Rules)
                if (Matches(text, pattern)) { points[(int)kind] += pts; violent |= isViolent; }

            int best = (int)Kind.Untracked;
            for (int k = 0; k < TrackedCount; k++)
                if (points[k] > 0 && (best == (int)Kind.Untracked || points[k] > points[best])) best = k;

            bool isDeath = DeathMarkers.Any(m => Matches(text, m));
            if (isDeath) best = violent ? (int)Kind.Conflict : (int)Kind.Untracked;

            int score = points.Sum();
            if (e.Significant) score += 25;

            // Who was involved matters: famous people and big places make bigger news.
            try
            {
                int sig = 0, count = 0;
                foreach (var ent in e.Entities)
                {
                    if (ent == null) continue;
                    sig += Math.Min(ent.Significance, 40);
                    count++;
                    if (count > 8) break;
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
                Seen = _clock.Elapsed.TotalSeconds
            };
            if (e.Region != null) { s.RegionX = e.Region.X; s.RegionZ = e.Region.Z; }
            return s;
        }

        /// <summary>
        /// Events start with the world date as "(month/year)". Reads the year from it and returns the text without it.
        /// </summary>
        static string StripDate(string text, ref int year)
        {
            if (text.StartsWith("("))
            {
                int close = text.IndexOf(')');
                if (close > 0 && close < 20)
                {
                    string inside = text.Substring(1, close - 1);
                    int slash = inside.IndexOf('/');
                    if (slash >= 0 && int.TryParse(inside.Substring(slash + 1), out int y)) year = y;
                    return text.Substring(close + 1).TrimStart();
                }
            }
            return text;
        }

        /// <summary>
        /// True if <paramref name="pattern"/> appears in <paramref name="text"/> starting at a word boundary. Without a
        /// trailing '*' it must also end at a word boundary. Case-sensitive, so capitalised names never match.
        /// </summary>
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
                if (startOk && endOk) return true;
                i += 1;
            }
            return false;
        }

        static void Ingest(World w)
        {
            var events = w.HistoricalEvents;
            if (events == null) return;
            if (_processed > events.Count) _processed = 0;

            int year = CurrentYear(w);
            int budget = 3000;
            while (_processed < events.Count && budget-- > 0)
            {
                var e = events[_processed++];
                if (e == null) continue;
                var s = Score(e, year);

                if (s.Score >= NotableScore)
                {
                    _notable.Add(s);
                    if (_notable.Count > NotableKeep) _notable.RemoveAt(0);

                    _feed.Insert(0, s);
                    if (_feed.Count > FeedCount) _feed.RemoveAt(_feed.Count - 1);
                    if (s.RegionX >= 0)
                    {
                        _pings.Add(s);
                        if (_pings.Count > 60) _pings.RemoveAt(0);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ drawing
        public static void Draw(SpriteBatch sb, string activity)
        {
            var w = Game1.GameWorld;
            if (w == null) return;
            if (!ReferenceEquals(w, _world)) Reset(w);
            Ingest(w);

            double now = _clock.Elapsed.TotalSeconds;
            DrawPings(sb, now);

            var font = UITheme.Small;
            int x = 1740, width = 800;
            int year = CurrentYear(w);
            int month = (int)(w.Cycle / 24192000.0) % 12 + 1;
            float progress = w.MaxAge > 0 ? MathHelper.Clamp((float)(w.Cycle / 290304000.0 / w.MaxAge), 0f, 1f) : 0f;

            // Header ---------------------------------------------------------------
            var header = new Rectangle(x, 30, width, 140);
            UITheme.Panel(sb, header, "Chronicle");
            sb.DrawString(UITheme.Large, w.Name ?? "The Continent", new Vector2(x + 26, header.Y + 34), UITheme.Text);
            sb.DrawString(font, $"Year {year}, month {month}   seed {w.Seed}", new Vector2(x + 26, header.Y + 70), UITheme.TextMuted);
            // Progress as a row of diamonds
            int pips = 40;
            for (int i = 0; i < pips; i++)
            {
                bool on = i < (int)(progress * pips);
                UITheme.Diamond(sb, new Vector2(x + 34 + i * 18.5f, header.Y + 106), 12, on ? UITheme.Accent : UITheme.EdgeDim * 0.6f);
            }
            string act = (activity ?? "") + "...";
            Vector2 asz = font.MeasureString(act);
            sb.DrawString(font, act, new Vector2(header.Right - asz.X - 26, header.Y + 70), UITheme.Accent);

            // Abridged: the biggest recent events, newest first ---------------------
            var heads = new Rectangle(x, 200, width, 560);
            UITheme.Panel(sb, heads, "Abridged");
            float y = heads.Y + 36;
            foreach (var s in Abridged(year))
            {
                if (y + 2 * (font.LineSpacing + 2) + 8 > heads.Bottom - 12) break;
                DrawRow(sb, s, x + 20, ref y, width - 40, now, maxLines: 2);
            }
            if (_notable.Count == 0) UITheme.EmptyNote(sb, heads, "History hasn't started yet.");

            // Unabridged: every notable event as it happens, newest first ----------
            var feed = new Rectangle(x, 790, width, 440);
            UITheme.Panel(sb, feed, "Unabridged");
            y = feed.Y + 36;
            foreach (var s in _feed)
            {
                if (y + font.LineSpacing + 10 > feed.Bottom - 12) break;
                DrawRow(sb, s, x + 20, ref y, width - 40, now, maxLines: 1);
            }
            if (_feed.Count == 0) UITheme.EmptyNote(sb, feed, "Nothing notable yet.");

            // Key for the map diamonds ----------------------------------------------
            DrawKey(sb, new Rectangle(x, 1252, width, 100));

            // Footer stats --------------------------------------------------------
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
            string stats = $"Architects {w.AllHistoricalArchitects.Count} ({w.LivingArchitects} living)   Groups {_groupCount}   Letters {w.TotalLetters}   Works {w.WorksOfCulture}   Crafts {w.TotalCrafts}";
            sb.DrawString(font, stats, new Vector2(x + 6, 1370), UITheme.TextMuted);
            sb.DrawString(font, "Hover the map for more info.", new Vector2(x + 6, 1398), UITheme.TextFaint);
        }

        /// <summary>
        /// The most important events from the last <see cref="AbridgedYears"/> years (topped up with older ones while
        /// history is young), shown newest first. Every event is its own row; nothing is merged.
        /// </summary>
        static IEnumerable<Scored> Abridged(int year)
        {
            // At most two rows led by the same actor (first word), so one busy schemer can't fill the panel.
            var perActor = new Dictionary<string, int>();
            var picked = new List<Scored>();
            void Take(IEnumerable<Scored> pool)
            {
                foreach (var s in pool.OrderByDescending(s => s.Score))
                {
                    if (picked.Count >= AbridgedCount) return;
                    string actor = s.Text.Split(' ')[0];
                    perActor.TryGetValue(actor, out int n);
                    if (n >= 2) continue;
                    perActor[actor] = n + 1;
                    picked.Add(s);
                }
            }
            Take(_notable.Where(s => s.Year > year - AbridgedYears));
            Take(_notable.Where(s => s.Year <= year - AbridgedYears));
            return picked.OrderByDescending(s => s.Year).ThenByDescending(s => s.Seen);
        }

        static void DrawRow(SpriteBatch sb, Scored s, float x, ref float y, float width, double now, int maxLines)
        {
            var font = UITheme.Small;
            sb.DrawString(font, "Y" + s.Year, new Vector2(x + 4, y), UITheme.TextFaint);

            float textX = x + 64;
            var lines = UITheme.Wrap(font, s.Text, width - 68);
            int shown = Math.Min(lines.Count, maxLines);
            float age = (float)(now - s.Seen);
            float fresh = MathHelper.Clamp(1f - age / 1.5f, 0f, 1f);       // new rows brighten briefly
            for (int i = 0; i < shown; i++)
            {
                string line = lines[i];
                if (i == shown - 1 && lines.Count > shown) line = TrimToFit(font, line + "...", width - 68);
                sb.DrawString(font, line, new Vector2(textX, y), Color.Lerp(UITheme.Text, Color.White, fresh));
                y += font.LineSpacing + 2;
            }
            y += 8;
        }

        /// <summary>What the coloured diamonds that flash on the map mean.</summary>
        static void DrawKey(SpriteBatch sb, Rectangle area)
        {
            var font = UITheme.Small;
            UITheme.Panel(sb, area, "Map key");
            float colW = (area.Width - 40) / 3f;
            for (int k = 0; k < KindCount; k++)
            {
                float cx = area.X + 20 + (k % 3) * colW;
                float cy = area.Y + 34 + (k / 3) * 28;
                UITheme.Ring(sb, new Vector2(cx + 10, cy + 10), 16, KindColor((Kind)k));
                sb.DrawString(font, KindNames[k], new Vector2(cx + 28, cy), UITheme.TextMuted);
            }
        }

        static string TrimToFit(SpriteFont font, string s, float width)
        {
            while (s.Length > 4 && font.MeasureString(s).X > width) s = s.Substring(0, s.Length - 4) + "...";
            return s;
        }

        static void DrawPings(SpriteBatch sb, double now)
        {
            for (int i = _pings.Count - 1; i >= 0; i--)
            {
                var s = _pings[i];
                float age = (float)(now - s.Seen);
                if (age > 3.5f) { _pings.RemoveAt(i); continue; }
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
