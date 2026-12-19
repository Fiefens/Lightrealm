using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    [Serializable]
    public class Journey
    {
        public int Number;
        public int LegsPlanned;
        public List<Leg> Legs = new List<Leg>();
        public List<int> Visited = new List<int>();
        // People and things this journey has already used
        public List<int> Used = new List<int>();
        // What happened (debug and the debrief)
        public List<string> Log = new List<string>();
        // Called home early (no next leg could be built)
        public bool CalledHome;
        public string Proudest;
        public List<int> Helpers = new List<int>();
        public Dictionary<int, int> HelperGroups = new Dictionary<int, int>();
        public Leg Pending;
        public Dictionary<int, int> Caches = new Dictionary<int, int>();
        // Messengers already sent this journey (one per leg at most)
        public List<int> MessengerLegs = new List<int>();

        public Leg Current => Legs.Count == 0 ? null : Legs[Legs.Count - 1];
        // Story legs so far (not road encounters, not the way home)
        public int StoryLegs => Legs.Count(l => l.Role != "H" && l.Role != "R");
    }

    [Serializable]
    public class Reveal
    {
        public string Trigger;
        // the slot it's about ("target", "item"...); empty = the leg's place
        public string Slot;
        public string Line;
        // Who says it (a slot); empty = narration
        public string Speaker;
        public string Effect;
        public bool Said;
    }

    [Serializable]
    public class Leg
    {
        public string TemplateId;
        public string Role;
        public string TwistId;
        public string WayUsed;
        public Dictionary<string, int> Slots = new Dictionary<string, int>();
        // Where the leg happens (the next leg binds near where it ended)
        public int PlaceId;
        public int QuestId;
        // the short line, and the three tellings (vague, "What?", "Huh?")
        public string Title;
        public string[] Lines = new string[3];
        // the steps it runs as (copied into its quest)
        public List<QuestStep> Steps = new List<QuestStep>();
        // What it gave (said at the debrief)
        public List<string> Rewards = new List<string>();
        public bool Failed;
        // the twist's reveal lines and what they change (said once each)
        public List<Reveal> Reveals = new List<Reveal>();
        // Free values for a template (counts, names, a chosen twist detail)
        public Dictionary<string, string> Vals = new Dictionary<string, string>();
        public int LeadId;

        public int Slot(string key) => Slots.TryGetValue(key, out int id) ? id : 0;
        public T Get<T>(string key) where T : Entity => QuestLocate.Live(Slot(key)) as T;
        public Leg Set(string key, Entity e)
        {
            if (e != null)
            {
                Slots[key] = e.ID;
            }
            return this;
        }
    }
}
