using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class Relations
    {
        static World W => Game1.GameWorld;
        static int Year => (int)Math.Round(W.Cycle / 290304000);

        public static void Yearly()
        {
            if (W?.AllLocations == null)
            {
                return;
            }
            foreach (var l in W.AllLocations.ToList())
            {
                if (l?.Districts == null)
                {
                    continue;
                }
                var people = l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.IsAlive && !a.Bound && a.Location == l && !a.Transient && W.HumanoidRaces.Contains(a.Race)).Distinct().OrderBy(a => a.ID).ToList();
                if (people.Count < 2)
                {
                    continue;
                }
                Mentors(l, people);
                Rivals(l, people);
                Debts(l, people);
                Rivalries(l, people);
            }
        }

        static void Log(string s, Location l, params Entity[] who) => W.HistoricalEvents.Add(new Event($"{Event.Stamp()} {s}", l.Region, new EntityList<Entity>(who)));

        static void Mentors(Location l, List<Architect> people)
        {
            // no one apprentices to an indolent (someone without a job)
            foreach (var young in people.Where(a => a.Age < 25 && a.MentorId == 0 && !string.IsNullOrEmpty(a.Profession) && a.Profession != "indolent"))
            {
                if (W.rnd.Next(6) != 0)
                {
                    continue;
                }
                var mentor = people.Where(m => m != young && m.Profession == young.Profession && m.Age >= young.Age + 10 && m.Level > young.Level).OrderByDescending(m => m.Level).ThenBy(m => m.ID).FirstOrDefault();
                if (mentor == null)
                {
                    continue;
                }
                young.MentorId = mentor.ID;
                Log(Loc.En("relations.became_the_apprentice_of_a_of", ("young", young.Name), ("mentor", mentor.Name), ("profession", mentor.Profession), ("l", l.Name)), l, young, mentor);
            }
        }

        static void Rivals(Location l, List<Architect> people)
        {
            var notables = people.Where(a => Homes.IsNotable(a) || a.Level >= 3).ToList();
            foreach (var a in notables)
            {
                if (a.RivalIds.Count > 0 || W.rnd.Next(10) != 0)
                {
                    continue;
                }
                // the same trade first
                var b = notables.Where(x => x != a && x.Profession == a.Profession && x.RivalIds.Count == 0 && x.Spouse != a).OrderBy(x => x.ID).FirstOrDefault()
                     ?? notables.Where(x => x != a && x.RivalIds.Count == 0 && x.Spouse != a && a.Group != null && x.Group != null && a.Group != x.Group).OrderBy(x => x.ID).FirstOrDefault();
                if (b == null)
                {
                    continue;
                }
                a.RivalIds.Add(b.ID); b.RivalIds.Add(a.ID);
                Log(Loc.En("relations.and_both_s_of_became_bitter", ("a", a.Name), ("b", b.Name), ("profession", a.Profession), ("l", l.Name)), l, a, b);
            }
        }

        static void Debts(Location l, List<Architect> people)
        {
            foreach (var debtor in people.Where(a => a.Debts.Count > 0).ToList())
            {
                for (int i = debtor.Debts.Count - 1; i >= 0; i--)
                {
                    var (creditorId, amount, since, why) = debtor.Debts[i];
                    var creditor = Entity.EntityGetOrNull<Architect>(creditorId);
                    if (creditor == null || !creditor.IsAlive)
                    {
                        debtor.Debts.RemoveAt(i);
                        continue;
                    }
                    if (debtor.Wealth >= amount && W.rnd.Next(3) == 0)
                    {
                        debtor.Wealth -= amount; creditor.Wealth += amount;
                        debtor.Debts.RemoveAt(i);
                        Log(Loc.En("relations.paid_the_owed", ("debtor", debtor.Name), ("creditor", creditor.Name), ("amount", amount), ("why", why)), l, debtor, creditor);
                    }
                    else if (Year - since >= 3 && !creditor.Grievances.Any(g => g.Item1 == debtor.ID))
                    {
                        creditor.Grievances.Add((debtor.ID, Loc.En("relations.owes_me_and_never_paid", ("debtor", debtor.Name), ("amount", amount), ("why", why))));
                        Log(Loc.En("relations.gave_up_waiting_for_the_owes", ("creditor", creditor.Name), ("amount", amount), ("debtor", debtor.Name), ("why", why)), l, creditor, debtor);
                    }
                }
            }
        }

        static void Rivalries(Location l, List<Architect> people)
        {
            foreach (var a in people.Where(x => x.RivalIds.Count > 0).ToList())
            {
                if (W.rnd.Next(25) != 0)
                {
                    continue;
                }
                var rival = Entity.EntityGetOrNull<Architect>(a.RivalIds[0]);
                if (rival == null || !rival.IsAlive)
                {
                    continue;
                }
                // something the rival stole from me comes back first
                var theirs = (rival.HomeStructure?.HistoricalObjects ?? Enumerable.Empty<Object>()).Concat(rival.Inventory.Where(o => o != null && !o.IsBodyPart)).Where(o => o?.Name != null).ToList();
                Object back = theirs.Where(o => o.StolenFromId == a.ID).OrderBy(o => o.ID).FirstOrDefault();
                Object prize = back ?? theirs.Where(o => o.StolenFromId == 0).OrderBy(o => o.ID).FirstOrDefault();
                if (prize == null)
                {
                    continue;
                }
                if (back != null)
                {
                    rival.HomeStructure?.HistoricalObjects.Remove(back);
                    rival.Inventory.Remove(back);
                    if (a.HomeStructure != null)
                    {
                        a.HomeStructure.HistoricalObjects.Add(back);
                    }
                    else
                    {
                        a.Inventory.Add(back);
                    }
                    back.StolenFromId = 0;
                    back.AddProvenance(Loc.En("relations.taken_back_by_from_their_rival", ("a", a.Name), ("rival", rival.Name), ("year", Year)));
                    a.Grievances.RemoveAll(g => g.Item1 == rival.ID && g.Item2.Contains(back.Name));
                    W.HistoricalEvents.Add(new Event(Loc.En("relations.took_back_which_had_stolen_from", ("stamp", Event.Stamp()), ("a", a.Name), ("back", back.Name), ("rival", rival.Name), ("rivalB", rival.Name), ("l", l.Name)), l.Region, new EntityList<Entity>() { a, rival, back }).Typed("rivaltheft", a));
                    continue;
                }
                rival.HomeStructure?.HistoricalObjects.Remove(prize);
                rival.Inventory.Remove(prize);
                if (a.HomeStructure != null)
                {
                    a.HomeStructure.HistoricalObjects.Add(prize);
                }
                else
                {
                    a.Inventory.Add(prize);
                }
                prize.StolenFromId = rival.ID;
                prize.AddProvenance(Loc.En("relations.stolen_from_by_their_rival_year", ("rival", rival.Name), ("a", a.Name), ("year", Year), ("T", (a.HomeStructure != null ? (Loc.En("relations.and_hidden_at") + " ") + a.HomeStructure.Name : ""))));
                if (!rival.Grievances.Any(g => g.Item1 == a.ID))
                {
                    rival.Grievances.Add((a.ID, Loc.En("relations.my_rival_stole_from_me", ("a", a.Name), ("prize", prize.Name))));
                }
                W.HistoricalEvents.Add(new Event(Loc.En("relations.s_went_missing_some_in_whisper", ("stamp", Event.Stamp()), ("rival", rival.Name), ("type", prize.Type), ("prize", prize.Name), ("l", l.Name), ("a", a.Name)), l.Region, new EntityList<Entity>() { rival, prize }).Typed("rivaltheft", a));
            }
        }
    }
}
