using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public abstract class Adventure : StoryTemplate
    {
        protected static string He(Architect a) => DriftJobs.He(a);

        protected static Leg Tell(Leg leg, string title, string premise, string cast, string way)
        {
            leg.Title = title; leg.Lines[0] = premise; leg.Lines[1] = cast; leg.Lines[2] = way;
            return leg;
        }

        protected static QuestStep Scene(QuestStep st) => st.Val("preset", "1");

        // Where someone is
        protected static Location At(Architect a) => QuestLocate.WhereIs(a);

        protected static (Location Town, Architect Head) TownNear(StoryCtx c, Location at)
        {
            foreach (var l in c.PlacesNear(at, 3).Where(l => c.W.SettlementTypes.Contains(l.Type) && l != c.Core))
            {
                var head = l.Government as Architect ?? (l.Government as Group)?.Leader;
                if (head != null && c.Open(head) && c.Humanoid(head) && At(head) == l)
                {
                    return (l, head);
                }
            }
            return (null, null);
        }

        protected static string Deed(Architect a)
        {
            if (a == null)
            {
                return null;
            }
            var e = QuestLocate.EventsOfKind("killtarget", "kidnaptarget", "theft", "plunder", "rivaltheft", "razebuilding", "battle")
                               .LastOrDefault(x => x.ActorId == a.ID && !string.IsNullOrWhiteSpace(x.EventData));
            if (e == null)
            {
                return null;
            }
            string t = e.EventData.Trim();
            if (t.StartsWith("("))
            {
                int close = t.IndexOf(')');
                if (close > 0)
                {
                    t = t.Substring(close + 1).Trim();
                }
            }
            return t.TrimEnd('.') + ".";
        }

        protected static string Detour(StoryCtx c, Location at)
        {
            if (at == null)
            {
                return "";
            }
            var stop = c.W.AllLocations.Where(l => l != null && l.Districts.Count > 0 && (l.Type is "keep" or "outpost" or "spire") && l != at
                                                    && (c.J == null || !c.J.Visited.Contains(l.ID))
                                                    && FactionLife.Tiles(at, l) <= c.MaxTiles && FactionLife.Tiles(c.Anchor, l) <= c.MaxTiles)
                                       .OrderBy(l => FactionLife.Tiles(c.Anchor, l) + FactionLife.Tiles(l, at)).ThenBy(l => l.ID).FirstOrDefault();
            return stop == null ? "" : " " + Loc.T("drift.adv.detour", ("type", stop.Type), ("place", stop.Name));
        }

        protected static string Why(StoryCtx c, string rowId) => Loc.T(rowId, ("agenda", c.F?.Agenda ?? ""), ("faction", c.F?.Name ?? ""));
    }
}
