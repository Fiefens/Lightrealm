using System.Linq;

namespace Lightrealm
{
    // Caravans leave captured and dead members behind and take on someone new. (A captive used to stay on the caravan's
    // rolls: every stop brought them back to the market, still in chains.)
    public static class Caravans
    {
        static bool Lost(Architect a) => a == null || !a.IsAlive || a.Bound;

        public static void Refresh(Group g, Location here)
        {
            if (g == null || here?.Districts == null || !(g.Architects.Any(Lost) || g.Architects.Count == 0))
            {
                return;
            }
            var w = Game1.GameWorld;
            var party = w.GamePlayerAssociation?.ActiveParty?.Architects;
            int crew = System.Math.Max(1, g.Architects.Count);
            foreach (var a in g.Architects.Where(Lost).ToList())
            {
                g.Architects.Remove(a);
                if (a == null)
                {
                    continue;
                }
                a.Group = null;
                a.IsLoadedTrader = false;
                if (a.IsAlive && a.Profession == "trader")
                {
                    a.Profession = "merchant";   // (off the road: the world lists them where they're held)
                }
            }
            bool Free(Architect a) => a != null && a.IsAlive && !a.Bound && !a.Incapacitated && a.Group == null && a.Division == null && !a.IsCalamity && !a.Transient
                && a.Age >= Architect.AdultAge && a.Age <= 60 && a.HookedObjective == null && a.Race != null && w.HumanoidRaces.Contains(a.Race)
                && a.NextMigrationLocation == null && here.Government != a && (party == null || !party.Contains(a)) && !Game1.LoadedArchitects.Contains(a);
            foreach (var a in here.Districts.SelectMany(d => d.DistrictArchitects).Where(Free).OrderByDescending(a => a.Profession == "merchant").ThenBy(a => a.ID).Take(crew - g.Architects.Count).ToList())
            {
                g.Architects.Add(a);
                a.Group = g;
                a.GroupLoyalty = 5;
            }
            if (g.Leader == null || !g.Architects.Contains(g.Leader))
            {
                g.Leader = g.Architects.FirstOrDefault() ?? g.Leader;
            }
        }
    }
}
