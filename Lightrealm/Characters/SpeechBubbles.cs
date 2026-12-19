using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class SpeechBubbles
    {
        public sealed class Bubble
        {
            public Architect Who;
            public string Text;
            public double Born, Life;
            public int Seq;
            internal Vector2 Pos; internal bool Placed;
        }

        public const int MaxWidth = 420, PadX = 14, PadY = 8, Gap = 6, Tail = 12, TopLimit = 70, BottomLimit = 1380;
        const int PerSpeaker = 3, MaxLive = 14;

        static readonly List<Bubble> _live = new List<Bubble>();
        static readonly Dictionary<Architect, Rectangle> _heads = new Dictionary<Architect, Rectangle>();
        static readonly Stopwatch _clock = Stopwatch.StartNew();
        static int _seq;

        public static double TimeShift;
        public static double Now => _clock.Elapsed.TotalSeconds + TimeShift;
        public static IReadOnlyList<Bubble> Live { get { Expire(); return _live; } }

        public static void Clear() { _live.Clear(); _heads.Clear(); }
        public static IReadOnlyDictionary<Architect, Rectangle> Figures => _heads;

        // How long a line stays up: longer lines stay longer (3 to 8 s)
        public static double LifeFor(string text) => Math.Clamp(2.5 + 0.055 * (text?.Length ?? 0), 3.0, 8.0);

        public static void Say(Architect who, LocString text) => Say(who, text?.Render());

        public static void Say(Architect who, string text)
        {
            if (who == null || string.IsNullOrWhiteSpace(text))
            {
                return;
            }
            text = text.Trim();
            double now = Now;
            // the same line from the same person again straight away
            var same = _live.LastOrDefault(b => b.Who == who && b.Text == text && now - b.Born < 1.0);
            if (same != null)
            {
                same.Born = now;
                return;
            }
            _live.Add(new Bubble { Who = who, Text = text, Born = now, Life = LifeFor(text), Seq = ++_seq });
            // a few lines per speaker and a few on screen at all: the oldest go first
            var mine = _live.Where(b => b.Who == who).ToList();
            for (int i = 0; i < mine.Count - PerSpeaker; i++) _live.Remove(mine[i]);
            while (_live.Count > MaxLive) _live.RemoveAt(0);
        }

        static void Expire() { double now = Now; _live.RemoveAll(b => now - b.Born >= b.Life); }

        public static void Note(Architect a, Rectangle figure)
        {
            if (a != null)
            {
                _heads[a] = figure;
            }
        }

        public static Point HeadOf(Rectangle figure) => new Point(figure.Center.X, figure.Y + figure.Height / 12);

        static SpriteFont Font => Game1.BabyShibafont;

        public static List<string> Lines(string text) => UITheme.Wrap(Font, text, MaxWidth - PadX * 2);

        public static Point SizeOf(string text)
        {
            var lines = Lines(text);
            float w = lines.Count == 0 ? 0 : lines.Max(l => Font.MeasureString(Loc.Show(l)).X);
            return new Point((int)Math.Ceiling(w) + PadX * 2, lines.Count * Font.LineSpacing + PadY * 2);
        }

        public static List<(Bubble b, Rectangle box, Point head)> Layout(IReadOnlyDictionary<Architect, Rectangle> figures)
        {
            Expire();
            var placed = new List<(Bubble b, Rectangle box, Point head)>();
            foreach (var b in _live.Where(b => figures.ContainsKey(b.Who)).OrderByDescending(b => b.Seq))
            {
                var head = HeadOf(figures[b.Who]);
                var size = SizeOf(b.Text);
                int x = Math.Clamp(head.X - size.X / 2, 10, 2550 - size.X);
                var natural = new Rectangle(x, head.Y - Tail - size.Y, size.X, size.Y);
                var box = natural;
                bool moved = true;
                while (moved)
                {
                    moved = false;
                    foreach (var p in placed)
                        if (Grown(p.box).Intersects(box))
                        {
                            box.Y = p.box.Top - Gap - size.Y;
                            moved = true;
                        }
                }
                if (box.Top < TopLimit)
                {
                    // no room above: go below the head instead, past anything already there
                    box = natural; box.Y = Math.Max(head.Y + Tail, TopLimit);
                    moved = true;
                    while (moved)
                    {
                        moved = false;
                        foreach (var p in placed)
                            if (Grown(p.box).Intersects(box))
                            {
                                box.Y = p.box.Bottom + Gap;
                                moved = true;
                            }
                    }
                    box.Y = Math.Min(box.Y, BottomLimit - size.Y);
                }
                placed.Add((b, box, head));
            }
            return placed;
        }

        static Rectangle Grown(Rectangle r) { r.Inflate(Gap / 2, Gap / 2); return r; }

        public static void Draw(SpriteBatch sb, float dt)
        {
            try
            {
                if (_live.Count == 0)
                {
                    return;
                }
                double now = Now;
                var layout = Layout(_heads);
                // a speaker's lowest line points at them; one pushed off them gets a thin line to their head
                var lowest = layout.GroupBy(l => l.b.Who).ToDictionary(g => g.Key, g => g.OrderByDescending(l => l.box.Bottom).First().b);
                // oldest drawn first, so the newest is on top where they touch
                foreach (var (b, box, head) in layout.OrderBy(l => l.b.Seq))
                {
                    var target = new Vector2(box.X, box.Y);
                    if (!b.Placed)
                    {
                        b.Pos = target;
                        b.Placed = true;
                    }
                    else
                    {
                        b.Pos += (target - b.Pos) * Math.Min(1f, dt * 12f);
                    }
                    var r = new Rectangle((int)b.Pos.X, (int)b.Pos.Y, box.Width, box.Height);

                    double age = now - b.Born, left = b.Life - age;
                    float a = (float)Math.Clamp(Math.Min(age / 0.12, left / 0.5), 0, 1);
                    if (a <= 0)
                    {
                        continue;
                    }
                    var fill = Color.Black * (0.62f * a);
                    var edge = Color.White * a;

                    bool below = r.Top > head.Y;
                    bool pointer = lowest[b.Who] == b || below;
                    int tx = Math.Clamp(head.X, r.X + 16, r.Right - 16);
                    UITheme.Fill(sb, r, fill);
                    // border: the edge facing the head leaves a gap where the tail joins
                    int t = 2, half = Tail - 2;
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, t, r.Height), edge);
                    UITheme.Fill(sb, new Rectangle(r.Right - t, r.Y, t, r.Height), edge);
                    int nearY = below ? r.Y : r.Bottom - t, farY = below ? r.Bottom - t : r.Y;
                    UITheme.Fill(sb, new Rectangle(r.X, farY, r.Width, t), edge);
                    if (pointer)
                    {
                        UITheme.Fill(sb, new Rectangle(r.X, nearY, tx - half - r.X, t), edge);
                        UITheme.Fill(sb, new Rectangle(tx + half, nearY, r.Right - tx - half, t), edge);
                        // the tail: rows narrowing to a point, white along both slopes
                        for (int i = 0; i < Tail; i++)
                        {
                            int hw = half - i * half / Tail;
                            int y = below ? r.Y - 1 - i : r.Bottom + i;
                            if (hw > 1)
                            {
                                UITheme.Fill(sb, new Rectangle(tx - hw + t, y, (hw - t) * 2, 1), fill);
                            }
                            UITheme.Fill(sb, new Rectangle(tx - hw, y, t, 1), edge);
                            UITheme.Fill(sb, new Rectangle(tx + hw - t, y, t, 1), edge);
                        }
                        // pushed away from the speaker: a faint line from the tail's tip to their head
                        int tip = below ? r.Y - Tail : r.Bottom + Tail;
                        int gapToHead = below ? tip - head.Y : head.Y - tip;
                        if (gapToHead > 10)
                        {
                            UITheme.Fill(sb, new Rectangle(tx - 1, below ? head.Y : tip, 2, gapToHead), Color.White * (0.45f * a));
                        }
                    }
                    else
                    {
                        UITheme.Fill(sb, new Rectangle(r.X, nearY, r.Width, t), edge);
                    }

                    int ly = r.Y + PadY;
                    foreach (var line in Lines(b.Text))
                    {
                        string shown = Loc.Show(line);
                        float lw = Font.MeasureString(Loc.Show(shown)).X;
                        sb.DrawString(Font, Loc.Show(shown), new Vector2(r.X + (r.Width - lw) / 2f, ly), Color.White * a);
                        ly += Font.LineSpacing;
                    }
                }
            }
            finally { _heads.Clear(); }
        }
    }

    public static class NpcBarks
    {
        static readonly HashSet<(int, int)> _said = new HashSet<(int, int)>();
        static double _lastCycle = -1000;

        static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
        {
            ["intruders"] = new[] { "npc_barks.intruder", "npc_barks.invader", "npc_barks.interloper" },
            ["allevil"] = new[] { "npc_barks.evil_1", "npc_barks.evil_2", "npc_barks.evil_3" },
            ["indebted"] = new[] { "npc_barks.debt_1", "npc_barks.debt_2" },
            ["other"] = new[] { "npc_barks.other_1", "npc_barks.other_2", "npc_barks.other_3" },
        };

        // Someone in the party just became an enemy of
        public static void TurnedHostile(Architect speaker, Architect target, string reason)
        {
            var w = Game1.GameWorld;
            var party = w?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (speaker == null || target == null || party == null || !party.Contains(target) || party.Contains(speaker))
            {
                return;
            }
            if (!speaker.IsAlive || speaker.Bound || speaker.UnconsciousCycles > 0)
            {
                return;
            }
            if (!(w.HumanoidRaces.Contains(speaker.Race) || w.ExtraRaces.Contains(speaker.Race)))
            {
                return; // (beasts don't make speeches)
            }
            if (!_said.Add((speaker.ID, target.ID)))
            {
                return;
            }
            if (w.Cycle - _lastCycle < 40 && w.Cycle >= _lastCycle)
            {
                return; // (someone just shouted: the rest join in silently)
            }
            _lastCycle = w.Cycle;
            var set = Lines.TryGetValue(reason ?? "other", out var l) ? l : Lines["other"];
            string id = set[(int)((uint)speaker.ID % (uint)set.Length)];
            speaker.AnnounceToParty(Loc.S("npc_barks.says", ("name", Game1.Capitalize(speaker.ReferredToNames[0])), ("line", Loc.S(id))), Color.Red, new EntityList<Entity>() { speaker });
            SpeechBubbles.Say(speaker, Loc.S(id));   // over their head too (SpeechBubbles.cs)
        }
    }
}
