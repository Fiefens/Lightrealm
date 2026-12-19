using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    // What a journey leg holds, told up front (playtest 12-09): the road ahead, who stands in the way
    // ("X guards it", "others want it too"), and the spell the giver teaches first
    public static class JourneyBrief
    {
        static World W => Game1.GameWorld;

        // obstacles that are people get their leader's name now, so the warning can name them (world dice: same on every copy)
        static readonly HashSet<string> Named = new() { "knowingguards", "interloper", "gatekeeper", "ambush" };

        public static void Prime(Leg leg)
        {
            if (leg == null || W == null)
            {
                return;
            }
            foreach (var st in leg.Steps)
                foreach (var o in st.Obstacles)
                    if (Named.Contains(o.Module) && !o.Vals.ContainsKey("lead"))
                    {
                        o.Vals["lead"] = W.GenerateUniqueArchitectName(null);
                    }
        }

        // the lead's name on the first one spawned (KnowingGuards / Interloper)
        public static void NameLead(ObstacleSpec o, Architect a)
        {
            if (o == null || a == null || o.Downed > 0 || o.Live.Count > 0 || !o.Vals.TryGetValue("lead", out var name) || string.IsNullOrEmpty(name))
            {
                return;
            }
            a.Name = name;
            a.UpdateNames();
        }

        static int Count(ObstacleSpec o) => int.TryParse(o.Vals.GetValueOrDefault("count"), out int n) ? n : 1;

        // one line per obstacle, said plainly
        public static List<string> Dangers(IEnumerable<QuestStep> steps)
        {
            var lines = new List<string>();
            if (steps == null)
            {
                return lines;
            }
            foreach (var st in steps)
                foreach (var o in st.Obstacles)
                {
                    string lead = o.Vals.GetValueOrDefault("lead");
                    int more = Math.Max(0, Count(o) - 1);
                    string line = o.Module switch
                    {
                        "knowingguards" => more > 0 ? Loc.T("drift.brief.guards_more", ("lead", lead ?? "?"), ("n", more)) : Loc.T("drift.brief.guards", ("lead", lead ?? "?")),
                        "interloper" => Loc.T("drift.brief.interloper", ("lead", lead ?? "?")),
                        "gatekeeper" => Loc.T("drift.brief.gatekeeper"),
                        "ambush" => Loc.T("drift.brief.ambush"),
                        "beasts" => Loc.T("drift.brief.beasts"),
                        "traps" or "shockmines" => Loc.T("drift.brief.traps"),
                        "pylons" => Loc.T("drift.brief.pylons"),
                        "lockeddoor" => Loc.T("drift.brief.lockeddoor"),
                        "waves" => Loc.T("drift.brief.waves"),
                        _ => null,
                    };
                    if (line != null && !lines.Contains(line))
                    {
                        lines.Add(line);
                    }
                }
            return lines;
        }

        public static string Taught(Leg leg) => leg?.Vals.GetValueOrDefault("teach") is string s && s != "" ? Loc.T("drift.brief.taught", ("spell", Game1.Capitalize(s))) : null;

        // The giver teaches the leg's spell before it starts (every player's character in multiplayer)
        public static bool Teach(StoryCtx c, Leg leg, Architect by)
        {
            string name = leg?.Vals.GetValueOrDefault("teach");
            if (string.IsNullOrEmpty(name) || by == null)
            {
                return true;
            }
            var spell = W.AllSpells.FirstOrDefault(s => s?.Metadata == name);
            if (spell == null)
            {
                return false;
            }
            foreach (var a in Journeys.Recipients(by))
                if (!a.SpellsKnown.Contains(spell))
                {
                    a.SpellsKnown.Add(spell);
                }
            var giver = c.Giver;
            by.AnnounceToParty(Loc.S("drift.teach.line", ("giver", giver?.Name ?? ""), ("spell", Game1.Capitalize(name))), Color.Gold, new EntityList<Entity>() { by });
            by.AnnounceToParty(Loc.S("drift.teach." + name), Color.Gold, new EntityList<Entity>());
            return true;
        }
    }
}
