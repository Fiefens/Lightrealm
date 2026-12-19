using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Faction : Entity
    {
        public static List<string> ValueList = new List<string>() { "order", "resistance", "enlightenment", "rogue" };
        public static List<string> ResourceList = new List<string>() { "impoverished", "mercenary", "soldier", "magical" };

        public string Description = "";

        public int PlansExecutedSuccessfully = 0;

        public EntityList<Location> InsightedLocations = new EntityList<Location>();

        public Plan CurrentPlan = null;

        public bool Organized = false;
        public string CoreValue = ValueList[Game1.GameWorld.rnd.Next(ValueList.Count)];
        public string ResourceValue = "";

        public EntityList<Group> SatelliteGroups = new EntityList<Group>();
        public Location Base;

        public EntityList<Location> Outposts = new EntityList<Location>();

        // Drift/FactionLife.cs: a faction's home, what it's after, and who it's against
        public Structure House;
        public string Agenda;
        // the faction it stands against (an id; 0 = none yet)
        public int RivalId;
        public bool Dissolved;
        public int PlansFoiled;
        // the last month FactionLife looked after this faction (once a month)
        public int LifeMonth = -1;

        public Faction(Architect Leader, bool Organized)
        {
            this.Organized = Organized;
            this.ResourceValue = ResourceList[Game1.GameWorld.rnd.Next(4)];
            this.CoreValue = ValueList[Game1.GameWorld.rnd.Next(4)];

            Group g = new Group(new EntityList<Architect>() { Leader }, CoreValue, Leader, null);
            g.HomeFaction = this;
            SatelliteGroups.Add(g);

            this.Name = Naming.Unique(Game1.GameWorld, Naming.Kind.Faction, this, Game1.GameWorld.rnd);
        }
    }
}
