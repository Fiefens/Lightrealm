using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Hyperregion : Entity
    {
        public List<Region> ContainedRegions = new List<Region>();
        public string Color;
        public int X = 0;
        public int Z = 0;

        public List<Event> Events = new List<Event>();
        public List<Event> SignificantEvents = new List<Event>();

    }
}
