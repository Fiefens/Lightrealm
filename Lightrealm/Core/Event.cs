using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Lightrealm
{
    [Serializable]
    public class Event
    {
        public string EventData { get; set; }
        public Region Region { get; set; }
        public bool Significant { get; set; }
        public EntityList<Entity> Entities { get; set; }
        [System.Runtime.Serialization.OptionalField] public string Kind;
        [System.Runtime.Serialization.OptionalField] public int ActorId;
        // World cycle the event was recorded at
        [System.Runtime.Serialization.OptionalField] public double Cycle;
        public Event Typed(string kind, Entity actor) { Kind = kind; ActorId = actor?.ID ?? 0; return this; }

        public static string Stamp()
        {
            double c = Game1.GameWorld?.Cycle ?? 0;
            int month = ((int)Math.Round((decimal)(c / 24192000)) % 12) + 1;
            int year = (int)Math.Round((decimal)(c / 290304000), MidpointRounding.ToZero);
            return $"({month}/{year})";
        }

        // Constructor

        public Event(string @event, Region region, EntityList<Entity> entities, string Override = "")
        {
            EventData = @event;
            Cycle = Game1.GameWorld?.Cycle ?? 0;
            Region = region;
            Entities = entities;
            HistoryAudit.Saw(this);

            foreach (Entity e in entities)
            {
                if (e.GetType() != typeof(Location))
                {
                    e.Significance++;
                }
                e.AssociatedEvents.Add(this);
            }

            if(Game1.MostRecentPartyTurnArchitect != null)
            {
                foreach (Entity e in Entities)
                {
                    if (e is Architect a && Game1.LoadedArchitects.Contains(a))
                    {
                        a.ImportantThisLoad = true;
                    }
                }
            }

            // Determine significance based on override or entity significance
            if (string.IsNullOrEmpty(Override))
            {
                Significant = entities.Any(e => e.Significance >= 8);
            }
            else if (Override.ToLower() == "significant")
            {
                Significant = true;
            }
            else if (Override.ToLower() == "insignificant")
            {
                Significant = false;
            }

            // People and things recorded in a significant event are kept
            if (Significant)
            {
                foreach (Entity e in entities)
                {
                    if (e is Architect a)
                    {
                        a.Significant = true;
                        a.ImportantThisLoad = true;
                        a.AddToNumberOnReload = false;
                        a.Transient = false;
                    }
                }
            }

            // Add to significant events list if the event is significant
            if (Significant && Region != null && Region.Hyperregion != null)
            {
                Region.Hyperregion.SignificantEvents.Add(this);
                Game1.GameWorld.SignificantEvents.Add(this);
            }
        }

    }
}
