using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class WorldWedges
    {
        public const int Heartland = 0, Fringe = 1, CalamityWedge = 2;

        // How much likelier a wedge's own things are inside it than outside
        public const int Favour = 4;

        static double Angle(World w)
        {
            if (double.IsNaN(w.WedgeAngle))
            {
                w.WedgeAngle = w.rnd.NextDouble() * Math.PI * 2;
            }
            return w.WedgeAngle;
        }

        public static int WedgeOf(World w, int x, int z)
        {
            double cx = (w.Width - 1) / 2.0, cz = (w.Length - 1) / 2.0;
            double a = Math.Atan2(z - cz, x - cx) - Angle(w);
            a %= Math.PI * 2;
            if (a < 0)
            {
                a += Math.PI * 2;
            }
            return Math.Min(2, (int)(a / (Math.PI * 2 / 3)));
        }

        // 0 at the centre, 1 at the middle of an edge (corners a little over 1)
        public static double Radius(World w, int x, int z)
        {
            double cx = (w.Width - 1) / 2.0, cz = (w.Length - 1) / 2.0;
            return Math.Sqrt(Math.Pow((x - cx) / Math.Max(1, cx), 2) + Math.Pow((z - cz) / Math.Max(1, cz), 2));
        }

        // A lair or settlement could stand here
        public static bool Open(World w, int x, int z)
        {
            if (x < 0 || z < 0 || x >= w.Width || z >= w.Length)
            {
                return false;
            }
            var r = w.WorldMap[x + z * w.Width];
            return r != null && r.Location == null && r.Biome != "ocean" && r.Biome != "void" && r.Biome != "ethereal";
        }

        // picks one item, items inside
        public static T Pick<T>(World w, IList<T> items, Func<T, (int X, int Z)> at, int wedge)
        {
            if (items == null || items.Count == 0)
            {
                return default;
            }
            var weights = items.Select(i => { var (x, z) = at(i); return WedgeOf(w, x, z) == wedge ? Favour : 1; }).ToList();
            int roll = w.rnd.Next(weights.Sum());
            for (int i = 0; i < items.Count; i++)
            {
                roll -= weights[i];
                if (roll < 0)
                {
                    return items[i];
                }
            }
            return items[^1];
        }

        public static bool AcceptHeartland(World w, int x, int z) => WedgeOf(w, x, z) == Heartland || w.rnd.Next(Favour) == 0;

        public static (int X, int Z)? Stronghold(World w)
        {
            var spots = new List<(int X, int Z)>();
            for (double minR = 0.55; minR >= 0 && spots.Count == 0; minR -= 0.15)
                for (int x = 0; x < w.Width; x++)
                    for (int z = 0; z < w.Length; z++)
                        if (Open(w, x, z) && WedgeOf(w, x, z) == CalamityWedge && Radius(w, x, z) >= minR)
                        {
                            spots.Add((x, z));
                        }
            if (spots.Count == 0)
            {
                for (int x = 0; x < w.Width; x++)
                    for (int z = 0; z < w.Length; z++)
                        if (Open(w, x, z))
                        {
                            spots.Add((x, z));
                        }
            }
            return spots.Count == 0 ? null : spots[w.rnd.Next(spots.Count)];
        }

        public const double MonumentLo = 1, MonumentHi = 1.75, FortressHi = 2.5, TowerLo = 2.75, RingsEnd = 3.5;
        public const int RingCandidates = 4;
        public const int KeepsInsidePercent = 35;
        public const int KeepCandidates = 3;

        public static double Unit(World w) => Math.Max(2, Math.Min(w.Width, w.Length) / 20.0);

        public static (int X, int Z) Lair(World w, int tier, (int X, int Z)? master)
        {
            double u = Unit(w);
            var centre = (w.Calamity.Count > 0 ? w.LairSpotOf(w.Calamity[0]) : null) ?? master;
            if (centre == null)
            {
                return Anywhere(w, tier, null, double.MaxValue);
            }
            var (cx, cz) = centre.Value;
            double D(int x, int z, (int X, int Z) p) => Math.Sqrt((x - p.X) * (x - p.X) + (z - p.Z) * (z - p.Z));

            if (tier >= 4)
            {
                (double lo, double hi) = tier switch { 8 => (MonumentLo, MonumentHi), 6 => (MonumentHi, FortressHi), _ => (TowerLo, RingsEnd) };
                for (int grow = 0; grow < 6; grow++)
                {
                    var spots = Band(w, centre.Value, lo * u, (hi + grow * 0.5) * u);
                    if (spots.Count == 0)
                    {
                        continue;
                    }
                    // lairs already in this ring
                    double rLo = lo * u, rHi = (hi + grow * 0.5) * u;
                    var ring = (w.LairSpots?.Values ?? Enumerable.Empty<(int X, int Z)>()).Where(p => p != centre.Value)
                        .Where(p => { double d = D(p.X, p.Z, centre.Value); return d >= rLo - 0.5 && d <= rHi + 0.5; }).ToList();
                    double Gap((int X, int Z) c) { double m = double.MaxValue; foreach (var o in ring) m = Math.Min(m, D(c.X, c.Z, o)); return m; }
                    var best = spots[w.rnd.Next(spots.Count)];
                    double bestGap = Gap(best);
                    for (int i = 1; i < RingCandidates; i++)
                    {
                        var c = spots[w.rnd.Next(spots.Count)];
                        double g = Gap(c);
                        if (g > bestGap)
                        {
                            best = c;
                            bestGap = g;
                        }
                    }
                    return best;
                }
                return Anywhere(w, tier, centre, 0);
            }

            // keeps
            if (w.rnd.Next(100) < KeepsInsidePercent)
            {
                var near = master ?? centre.Value;
                for (int grow = 0; grow < 3; grow++)
                {
                    var spots = Band(w, near, 1, (2 + grow) * u).Where(p => D(p.X, p.Z, centre.Value) <= RingsEnd * u).ToList();
                    if (spots.Count > 0)
                    {
                        return spots[w.rnd.Next(spots.Count)];
                    }
                }
            }
            return Anywhere(w, tier, centre, RingsEnd * u);
        }

        // Open tiles at distance lo..hi from
        static List<(int X, int Z)> Band(World w, (int X, int Z) p, double lo, double hi)
        {
            var spots = new List<(int X, int Z)>();
            int r = (int)Math.Ceiling(hi);
            for (int x = Math.Max(0, p.X - r); x <= Math.Min(w.Width - 1, p.X + r); x++)
                for (int z = Math.Max(0, p.Z - r); z <= Math.Min(w.Length - 1, p.Z + r); z++)
                {
                    double d = Math.Sqrt((x - p.X) * (x - p.X) + (z - p.Z) * (z - p.Z));
                    if (d >= lo && d <= hi && Open(w, x, z))
                    {
                        spots.Add((x, z));
                    }
                }
            return spots;
        }

        // an open tile at least
        static (int X, int Z) Anywhere(World w, int tier, (int X, int Z)? centre, double minFromCentre)
        {
            var all = new List<(int X, int Z)>();
            for (int pass = 0; pass < 2 && all.Count == 0; pass++)
                for (int x = 0; x < w.Width; x++)
                    for (int z = 0; z < w.Length; z++)
                        if (Open(w, x, z) && (pass == 1 || centre == null || Math.Sqrt((x - centre.Value.X) * (x - centre.Value.X) + (z - centre.Value.Z) * (z - centre.Value.Z)) > minFromCentre))
                        {
                            all.Add((x, z));
                        }
            if (all.Count == 0)
            {
                return (0, 0);
            }
            var best = Pick(w, all, p => p, CalamityWedge);
            if (tier > 2 || w.LairSpots == null || w.LairSpots.Count == 0)
            {
                return best;
            }
            var others = w.LairSpots.Values.ToList();
            double Gap((int X, int Z) p) { double m = double.MaxValue; foreach (var o in others) m = Math.Min(m, (p.X - o.X) * (p.X - o.X) + (p.Z - o.Z) * (p.Z - o.Z)); return m; }
            double bestGap = Gap(best);
            for (int i = 1; i < KeepCandidates; i++)
            {
                var c = Pick(w, all, p => p, CalamityWedge);
                double g = Gap(c);
                if (g > bestGap)
                {
                    best = c;
                    bestGap = g;
                }
            }
            return best;
        }
    }
}
