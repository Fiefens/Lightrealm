using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public static class QuestGen
    {
        static World W => Game1.GameWorld;

        // Seeds by id - modular: add more with Seeds.Add
        public static readonly List<(string Id, Func<World, Seeded> Make)> Seeds = new()
        {
            ("possession", Possession),
            ("captive", Captive),
            ("debt", Debt),
            ("ward", Ward),
            ("vengeance", Vengeance),
            ("rival", Rival),
            ("grudge", Grudge),
            ("inheritance", Inheritance),
        };

        static readonly HashSet<string> Common = new() { "commission", "claim" };

        // What a seed hands the generator
        public sealed class Seeded
        {
            public Architect Asker;
            public string Sight;
            public string Seed;
            public QuestStep First;
            public Object Belongs;
            public Object Hook;
            public Object Grave;
        }

        // A new quest, or null when nothing in the world fits right now
        public static Quest TryMake(World w)
        {
            QuestModules.EnsureReady();
            var order = Seeds.OrderBy(_ => w.rnd.Next()).ToList();
            if (_onlyAt != null)
            {
                order = order.OrderBy(x => Common.Contains(x.Id) ? 1 : 0).ToList();
            }
            var waiting = w.AllQuests.ToList().Where(q => q?.Plan != null && (q.Plan.State == "waiting" || q.Plan.State == "active")).Select(q => (q.Plan.Seed ?? "").Split(':')[0]).ToList();
            foreach (var (id, make) in order)
            {
                bool local = _onlyAt != null;
                if (!local && waiting.Count(x => x == id) >= (Common.Contains(id) ? 1 : 3))
                {
                    continue;
                }
                if (!local && Common.Contains(id) && w.rnd.Next(3) != 0)
                {
                    continue;
                }
                if (local && id == "commission" && w.rnd.Next(3) != 0)
                {
                    continue;
                }
                Seeded s;
                long t0 = GenProfile.Stamp();
                try { using (QuestLocate.Batch()) s = make(w); }
                finally { GenProfile.Detail("seed " + id, t0); }
                if (s == null)
                {
                    continue;
                }
                if (local && s.Asker != null && s.Asker.Location != _onlyAt)
                {
                    continue; // (some seeds pick their asker anywhere)
                }
                t0 = GenProfile.Stamp();
                var q = Build(w, s, id);
                GenProfile.Detail("build " + id, t0);
                if (q != null)
                {
                    return q;
                }
            }
            return null;
        }

        internal static bool Free(Entity e) => e != null && e.HookedObjective == null && e.IAmAFinalPointerThatFollowsAfterThisObjective == null && e.AssociatedQuest == null && !W.PlotUsed.Contains(e.ID);
        internal static bool InParty(Architect a) => W.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(a) == true;
        // while set (TryMakeAt), only someone living here may ask
        static Location _onlyAt;
        internal static bool Here(Architect a) => _onlyAt == null || a?.Location == _onlyAt;

        // A new quest whose asker lives in
        public static Quest TryMakeAt(World w, Location l)
        {
            _onlyAt = l;
            try { return TryMake(w); }
            finally { _onlyAt = null; }
        }

        internal static bool CanAsk(Architect a) => a != null && (_onlyAt == null || a.Location == _onlyAt) && a.IsAlive && !a.Bound && !InParty(a) && Free(a) && a.Location != null && W.SettlementTypes.Contains(a.Location.Type) && W.HumanoidRaces.Contains(a.Race)
                                           && a.Profession != "trader"   // (always on the road with a caravan)
                                           && QuestLocate.Reachable(a);   // really living there
        static string First(Architect a) => a.Name.Split(' ')[0];

        // seeds

        static Seeded Possession(World w)
        {
            var stories = new List<(Object Item, Architect Owner, Architect Thief, string Why)>();
            // the living who hold any grievance, by ID, sorted once
            Aggrieved aggrieved = null;
            Architect OwnerOf(Object o) => (aggrieved ??= new Aggrieved(w, alive: true)).First(o.Name);
            foreach (var o in w.AllArtifacts.OrderBy(o => o?.ID ?? 0))
            {
                if (o?.Provenance == null || o.Name == null || !Free(o))
                {
                    continue;
                }
                var why = o.Provenance.LastOrDefault(p => p.StartsWith("Taken") || p.StartsWith("Stolen"));
                if (why == null)
                {
                    continue;
                }
                var owner = OwnerOf(o);
                if (!CanAsk(owner))
                {
                    continue;
                }
                var at = QuestLocate.Item(o);
                if (at.At == null || at.At == owner.Location || at.Holder == owner)
                {
                    continue;
                }
                if (at.Holder != null && !QuestLocate.Reachable(at.Holder))
                {
                    continue; // (carried by someone nobody can find)
                }
                var g = owner.Grievances.First(x => x.Item2 != null && x.Item2.Contains(o.Name));
                stories.Add((o, owner, Entity.EntityGetOrNull<Architect>(g.Item1), why));
            }
            // structure stashes hold items not in AllArtifacts too
            foreach (var l in w.AllLocations)
                if (l?.AllStructures != null)
                {
                    foreach (var st in l.AllStructures)
                        foreach (var o in st.HistoricalObjects)
                        {
                            if (o?.Provenance == null || o.Name == null || !Free(o) || stories.Any(s => s.Item == o))
                            {
                                continue;
                            }
                            var why = o.Provenance.LastOrDefault(p => p.StartsWith("Taken") || p.StartsWith("Stolen"));
                            if (why == null)
                            {
                                continue;
                            }
                            var owner = OwnerOf(o);
                            if (!CanAsk(owner) || owner.Location == l)
                            {
                                continue;
                            }
                            var g = owner.Grievances.First(x => x.Item2 != null && x.Item2.Contains(o.Name));
                            stories.Add((o, owner, Entity.EntityGetOrNull<Architect>(g.Item1), why));
                        }
                }
            if (stories.Count == 0)
            {
                return null;
            }
            var (item, ow, thief, whyLine) = stories[w.rnd.Next(stories.Count)];
            var origin = item.Provenance.FirstOrDefault(p => p.StartsWith("Made by") || p.StartsWith("An heirloom"));
            string originText = origin == null ? "" : origin.StartsWith("Made by") ? (" " + Loc.En("quest_gen.made_it", ("origin", origin.Substring(8).TrimEnd('.')))) : (" " + Loc.En("quest_gen.it_was", ("char", char.ToLowerInvariant(origin[0])), ("origin", origin.Substring(1).TrimEnd('.'))));
            string thiefName = thief?.Name ?? "Someone";
            var carrier = QuestLocate.Item(item).Holder;
            if (carrier != null && carrier == thief && QuestLocate.Reachable(carrier) && w.rnd.Next(5) < 2)
            {
                return new Seeded { Asker = ow, Belongs = item, Seed = whyLine,
                    Sight = Loc.En("quest_gen.looks_like_someone_who_has_lost", ("T", Game1.Capitalize(ow.ReferredToNames[0]))),
                    First = new QuestStep
                    {
                        Objective = "confront", SpeakerId = ow.ID,
                        Say = Loc.En("quest_gen.took_from_me_they_still_carry", ("thiefName", thiefName), ("item", item.Name), ("originText", originText), ("location", carrier.Location.Name)),
                        Journal = Loc.En("quest_gen.confront_in_and_make_them_give", ("thiefName", thiefName), ("location", carrier.Location.Name), ("item", item.Name)),
                        DoneLine = Loc.En("quest_gen.gives_it_up", ("thiefName", thiefName)),
                    }.Ent("target", carrier).Ent("item", item).Ent("other", ow).Val("demand", "item") };
            }
            var step = new QuestStep
            {
                Objective = "recover", SpeakerId = ow.ID,
                Say = Loc.En("quest_gen.took_from_me_bring_it_back", ("thiefName", thiefName), ("item", item.Name), ("originText", originText), ("T", Game1.Capitalize(QuestLocate.Where(item)))),
                Journal = Loc.En("quest_gen.recover_for", ("item", item.Name), ("ow", ow.Name), ("questLocate", QuestLocate.Where(item))),
                DoneLine = Loc.En("more_seeds.is_in_your_hands", ("item", item.Name)),
            }.Ent("item", item).Ent("thief", thief).Ent("holder", QuestLocate.Item(item).Holder);
            return new Seeded { Asker = ow, First = step, Belongs = item, Seed = whyLine,
                                Sight = Loc.En("quest_gen.looks_like_someone_who_has_lost", ("T", Game1.Capitalize(ow.ReferredToNames[0]))) };
        }

        static Seeded Captive(World w)
        {
            var found = new List<(Architect Captive, Architect Family)>();
            foreach (var captor in w.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.KidnappedPeopleWhoActuallyMatter.Count > 0).OrderBy(a => a.ID))
                foreach (var cap in captor.KidnappedPeopleWhoActuallyMatter.Where(x => x != null && x.IsAlive && x.Bound && QuestLocate.Reachable(x) && Free(x) && !InParty(x)).OrderBy(x => x.ID))
                {
                    if (cap.District == null || !cap.District.DistrictArchitects.Contains(cap))
                    {
                        continue; // must actually be somewhere to be found
                    }
                    var fam = new[] { cap.Spouse, cap.Mother, cap.Father }
                        .Concat(w.AllHistoricalArchitects.Where(a => a != null && (a.Mother == cap || a.Father == cap)).OrderBy(a => a.ID))
                        .FirstOrDefault(a => CanAsk(a) && a.Location != cap.Location);
                    if (fam != null)
                    {
                        found.Add((cap, fam));
                    }
                }
            if (found.Count == 0)
            {
                return null;
            }
            var (c, f) = found[w.rnd.Next(found.Count)];
            string rel = c.Spouse == f ? Loc.En("quest_gen.my_husband_or_wife") : (c.Mother == f || c.Father == f) ? Loc.En("quest_gen.my_child") : Loc.En("quest_gen.my_mother_or_father");
            rel = c.Spouse == f ? Loc.En("quest_gen.my_spouse") : rel;
            var step = new QuestStep
            {
                Objective = "free", SpeakerId = f.ID,
                Say = Loc.En("quest_gen.was_taken_they_re_held_in", ("c", c.Name), ("rel", rel), ("location", c.Location.Name)),
                Journal = Loc.En("quest_gen.free_held_in_for", ("c", c.Name), ("location", c.Location.Name), ("f", f.Name)),
                DoneLine = Loc.En("quest_gen.is_free", ("c", c.Name)),
            }.Ent("captive", c);
            return new Seeded { Asker = f, First = step, Seed = Loc.En("quest_gen.was_taken_by", ("c", c.Name), ("master", c.Master?.Name ?? "someone")),
                                Sight = Loc.En("quest_gen.keeps_looking_at_the_road_as", ("T", Game1.Capitalize(f.ReferredToNames[0]))) };
        }

        // A debt never paid, and a creditor who gave up waiting
        static Seeded Debt(World w)
        {
            var found = new List<(Architect Creditor, Architect Debtor, string Why)>();
            foreach (var debtor in w.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && a.Debts.Count > 0).OrderBy(a => a.ID))
                foreach (var (cid, amount, since, why) in debtor.Debts)
                {
                    var cr = Entity.EntityGetOrNull<Architect>(cid);
                    if (!CanAsk(cr) || !QuestLocate.Reachable(debtor) || !Free(debtor) || InParty(debtor) || cr.Location == debtor.Location)
                    {
                        continue;
                    }
                    if (!cr.Grievances.Any(g => g.Item1 == debtor.ID))
                    {
                        continue;
                    }
                    found.Add((cr, debtor, $"{amount} {why}"));
                }
            if (found.Count == 0)
            {
                return null;
            }
            var (c, d, owed) = found[w.rnd.Next(found.Count)];
            if (w.rnd.Next(2) == 0)
            {
                return new Seeded { Asker = c, Seed = $"{d.Name} owes {c.Name} {owed}.",
                    Sight = Loc.En("quest_gen.is_counting_coins_and_scowling", ("T", Game1.Capitalize(c.ReferredToNames[0]))),
                    First = new QuestStep
                    {
                        Objective = "confront", SpeakerId = c.ID,
                        Say = Loc.En("quest_gen.owes_me_they_re_in_go", ("d", d.Name), ("owed", owed), ("location", d.Location.Name)),
                        Journal = Loc.En("quest_gen.confront_in_they_owe", ("d", d.Name), ("location", d.Location.Name), ("c", c.Name), ("owed", owed)),
                        DoneLine = Loc.En("quest_gen.pays_up", ("d", d.Name)),
                    }.Ent("target", d).Ent("other", c).Val("demand", "pay") };
            }
            var step = new QuestStep
            {
                Objective = "capture", SpeakerId = c.ID,
                Say = Loc.En("quest_gen.owes_me_and_never_paid_they", ("d", d.Name), ("owed", owed), ("location", d.Location.Name)),
                Journal = Loc.En("quest_gen.make_surrender_in_they_owe", ("d", d.Name), ("location", d.Location.Name), ("c", c.Name), ("owed", owed)),
                DoneLine = Loc.En("quest_gen.gives_up", ("d", d.Name)),
            }.Ent("target", d).Ent("bring", c);
            return new Seeded { Asker = c, First = step, Seed = $"{d.Name} owes {c.Name} {owed}.",
                                Sight = Loc.En("quest_gen.is_counting_coins_and_scowling", ("T", Game1.Capitalize(c.ReferredToNames[0]))) };
        }

        static Seeded Vengeance(World w)
        {
            var found = new List<(Architect Killer, Architect Victim, Architect Kin)>();
            foreach (var ev in QuestLocate.EventsOfKind("killtarget", "killassorted", "battle").Where(e => e.ActorId != 0))
            {
                var killer = Entity.EntityGetOrNull<Architect>(ev.ActorId);
                if (!QuestLocate.Reachable(killer) || !Free(killer) || InParty(killer) || killer.IsCalamity)
                {
                    continue;
                }
                foreach (var victim in ev.Entities.OfType<Architect>().Where(v => v != killer && !v.IsAlive).OrderBy(v => v.ID))
                {
                    var kin = new[] { victim.Spouse, victim.Mother, victim.Father }
                        .Concat(w.AllHistoricalArchitects.Where(a => a != null && (a.Mother == victim || a.Father == victim)).OrderBy(a => a.ID))
                        .FirstOrDefault(a => CanAsk(a) && a.Location != killer.Location);
                    if (kin != null)
                    {
                        found.Add((killer, victim, kin));
                        break;
                    }
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (k, v, f) = found[w.rnd.Next(found.Count)];
            bool alive = w.rnd.Next(3) == 0;
            var step = new QuestStep
            {
                Objective = alive ? "capture" : "kill", SpeakerId = f.ID,
                Say = alive ? Loc.En("quest_gen.killed_they_re_in_i_want", ("k", k.Name), ("v", v.Name), ("location", k.Location.Name))
                            : Loc.En("quest_gen.killed_and_walks_free_in_make", ("k", k.Name), ("v", v.Name), ("location", k.Location.Name)),
                Journal = Loc.En("quest_gen.who_killed", ("T", (alive ? "Capture" : "Kill")), ("k", k.Name), ("v", v.Name), ("location", k.Location.Name)),
                DoneLine = Loc.En("quest_gen.is_avenged", ("v", v.Name)),
            }.Ent("target", k);
            if (alive)
            {
                step.Ent("bring", f); // alive, to answer for it: brought to the one who asked
            }
            return new Seeded { Asker = f, First = step, Seed = $"{k.Name} killed {v.Name}.",
                                Sight = Loc.En("quest_gen.wears_mourning_colours_and_their_eyes", ("T", Game1.Capitalize(f.ReferredToNames[0]))) };
        }

        static Seeded Rival(World w)
        {
            var found = new List<(Architect A, Architect B)>();
            foreach (var a in w.AllHistoricalArchitects.Where(a => a != null && a.RivalIds.Count > 0).OrderBy(a => a.ID))
            {
                if (!CanAsk(a))
                {
                    continue;
                }
                var b = a.RivalIds.Select(Entity.EntityGetOrNull<Architect>).FirstOrDefault(r => QuestLocate.Reachable(r) && Free(r) && !InParty(r) && r.Location != a.Location);
                b ??= a.RivalIds.Select(Entity.EntityGetOrNull<Architect>).FirstOrDefault(r => QuestLocate.Reachable(r) && Free(r) && !InParty(r));
                if (b != null)
                {
                    found.Add((a, b));
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (x, y) = found[w.rnd.Next(found.Count)];
            if (w.rnd.Next(5) < 2)
            {
                return new Seeded { Asker = x, Seed = Loc.En("quest_gen.and_are_rivals_and_is_tired", ("x", x.Name), ("y", y.Name), ("split", x.Name.Split(' ')[0])),
                    Sight = Loc.En("quest_gen.looks_worn_out_like_someone_at", ("T", Game1.Capitalize(x.ReferredToNames[0]))),
                    First = new QuestStep
                    {
                        Objective = "persuade", SpeakerId = x.ID,
                        Say = Loc.En("quest_gen.and_i_have_been_at_each", ("y", y.Name), ("location", y.Location.Name)),
                        Journal = Loc.En("quest_gen.persuade_s_rival_to_make_peace", ("y", y.Name), ("x", x.Name), ("location", y.Location.Name)),
                        DoneLine = Loc.En("quest_gen.agrees_to_make_peace", ("y", y.Name)),
                    }.Ent("target", y).Ent("other", x).Val("ask", "make_peace") };
            }
            var step = new QuestStep
            {
                Objective = "capture", SpeakerId = x.ID,
                Say = Loc.En("quest_gen.has_made_a_fool_of_me", ("y", y.Name), ("location", y.Location.Name)),
                Journal = Loc.En("quest_gen.make_s_rival_yield", ("y", y.Name), ("x", x.Name), ("location", y.Location.Name)),
                DoneLine = $"{y.Name} yields.",
            }.Ent("target", y);
            return new Seeded { Asker = x, First = step, Seed = Loc.En("quest_gen.and_are_rivals", ("x", x.Name), ("y", y.Name)),
                                Sight = Loc.En("quest_gen.mutters_a_name_under_their_breath", ("T", Game1.Capitalize(x.ReferredToNames[0]))) };
        }

        static Seeded Grudge(World w)
        {
            var found = new List<(Architect Asker, Architect Foe, string Why)>();
            foreach (var a in w.AllHistoricalArchitects.Where(a => a != null && a.Grievances.Count > 0).OrderBy(a => a.ID))
            {
                if (!CanAsk(a))
                {
                    continue;
                }
                foreach (var (fid, why) in a.Grievances)
                {
                    var foe = Entity.EntityGetOrNull<Architect>(fid);
                    if (!QuestLocate.Reachable(foe) || !Free(foe) || InParty(foe) || foe == a || foe.IsCalamity || string.IsNullOrWhiteSpace(why))
                    {
                        continue;
                    }
                    found.Add((a, foe, why.Trim())); break;
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (x, f, reason) = found[w.rnd.Next(found.Count)];
            // the grievance in their own words
            string told = reason.StartsWith(f.Name) ? reason : $"{f.Name}{(reason.StartsWith(" ") ? "" : " ")}{reason}";
            told = told.Replace("your community", "our community").Replace(" your ", " my ").TrimEnd('.');
            if (w.rnd.Next(10) < 3)
            {
                return new Seeded { Asker = x, Seed = $"{x.Name}: {told}",
                    Sight = Loc.En("quest_gen.looks_like_they_re_nursing_an", ("T", Game1.Capitalize(x.ReferredToNames[0]))),
                    First = new QuestStep
                    {
                        Objective = "confront", SpeakerId = x.ID,
                        Say = Loc.En("quest_gen.they_re_in_tell_them_to", ("told", told), ("location", f.Location.Name)),
                        Journal = Loc.En("quest_gen.confront_in_they_re_to_leave", ("f", f.Name), ("location", f.Location.Name), ("x", x.Name)),
                        DoneLine = Loc.En("quest_gen.agrees_to_leave_alone", ("f", f.Name), ("split", x.Name.Split(' ')[0])),
                    }.Ent("target", f).Ent("other", x).Val("demand", "leave") };
            }
            bool alive = w.rnd.Next(2) == 0;
            var step = new QuestStep
            {
                Objective = alive ? "capture" : "kill", SpeakerId = x.ID,
                Say = Loc.En("quest_gen.they_re_in", ("told", told), ("location", f.Location.Name), ("T", (alive ? Loc.En("quest_gen.make_them_yield") : Loc.En("quest_gen.see_that_they_never_do_it")))),
                Journal = $"{(alive ? "Make" : Loc.En("built_in_connections.kill"))} {f.Name}{(alive ? " yield" : "")}, for {x.Name}. ({f.Location.Name})",
                DoneLine = alive ? $"{f.Name} yields." : Loc.En("more_seeds.is_dead", ("f", f.Name)),
            }.Ent("target", f);
            if (alive && w.rnd.Next(2) == 0)
            {
                step.Ent("bring", x);
                step.Say = step.Say.Replace(Loc.En("quest_gen.make_them_yield"), "Bring them to me - alive, and tied.");
            }
            return new Seeded { Asker = x, First = step, Seed = $"{x.Name}: {told}",
                                Sight = Loc.En("quest_gen.looks_like_they_re_nursing_an", ("T", Game1.Capitalize(x.ReferredToNames[0]))) };
        }

        sealed class Aggrieved
        {
            readonly string _all; readonly int[] _starts; readonly Architect[] _who;
            public Aggrieved(World w, bool alive)
            {
                var who = w.AllHistoricalArchitects.Where(a => a != null && a.IsAlive == alive && a.Grievances.Any(g => g.Item2 != null)).OrderBy(a => a.ID).ToList();
                var sb = new System.Text.StringBuilder(); _starts = new int[who.Count]; _who = who.ToArray();
                for (int i = 0; i < who.Count; i++)
                {
                    if (i > 0)
                    {
                        sb.Append('\u0002');
                    }
                    _starts[i] = sb.Length;
                    bool first = true;
                    foreach (var g in who[i].Grievances)
                    {
                        if (g.Item2 != null)
                        {
                            if (!first)
                            {
                                sb.Append('\u0001');
                            }
                            sb.Append(g.Item2);
                            first = false;
                        }
                    }
                }
                _all = sb.ToString();
            }
            // the first (by ID) with a grievance containing this text, or null
            public Architect First(string name)
            {
                if (_who.Length == 0)
                {
                    return null;
                }
                int at = _all.IndexOf(name, StringComparison.Ordinal);
                if (at < 0)
                {
                    return null;
                }
                int k = Array.BinarySearch(_starts, at);
                return _who[k >= 0 ? k : ~k - 1];
            }
        }

        static Seeded Inheritance(World w)
        {
            var found = new List<(Object Item, Architect Heir, Architect Dead)>();
            // the dead who hold any grievance, by ID, sorted once
            Aggrieved aggrieved = null;
            Dictionary<Architect, List<Architect>> children = null;
            foreach (var o in w.AllArtifacts.OrderBy(o => o?.ID ?? 0))
            {
                if (o?.Provenance == null || o.Name == null || !Free(o))
                {
                    continue;
                }
                if (o.Weight > RecoverObjective.CarryLimit)
                {
                    continue; // (a stolen statue nobody could carry home)
                }
                if (!o.Provenance.Any(p => p.StartsWith("Taken") || p.StartsWith("Stolen")))
                {
                    continue;
                }
                var dead = (aggrieved ??= new Aggrieved(w, alive: false)).First(o.Name);
                if (dead == null)
                {
                    continue;
                }
                // their children by ID, from one pass over history (was: a pass over everyone for each item)
                if (children == null)
                {
                    children = new Dictionary<Architect, List<Architect>>();
                    foreach (var a in w.AllHistoricalArchitects)
                    {
                        if (a == null)
                        {
                            continue;
                        }
                        if (a.Mother != null)
                        {
                            if (!children.TryGetValue(a.Mother, out var l))
                            {
                                children[a.Mother] = l = new();
                            }
                            l.Add(a);
                        }
                        if (a.Father != null && a.Father != a.Mother)
                        {
                            if (!children.TryGetValue(a.Father, out var l))
                            {
                                children[a.Father] = l = new();
                            }
                            l.Add(a);
                        }
                    }
                    foreach (var l in children.Values) l.Sort((x, y) => x.ID.CompareTo(y.ID));
                }
                var heir = new[] { dead.Spouse }.Concat(children.TryGetValue(dead, out var kids) ? kids : Enumerable.Empty<Architect>()).FirstOrDefault(CanAsk);
                var at = QuestLocate.Item(o);
                if (heir == null || at.At == null || at.Holder == heir)
                {
                    continue;
                }
                if (at.Holder != null && !QuestLocate.Reachable(at.Holder))
                {
                    continue;
                }
                found.Add((o, heir, dead));
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (item, h, d) = found[w.rnd.Next(found.Count)];
            var step = new QuestStep
            {
                Objective = "recover", SpeakerId = h.ID,
                Say = Loc.En("quest_gen.was_s_and_never_got_it", ("item", item.Name), ("d", d.Name), ("split", d.Name.Split(' ')[0]), ("T", Game1.Capitalize(QuestLocate.Where(item)))),
                Journal = Loc.En("quest_gen.recover_s_for", ("item", item.Name), ("d", d.Name), ("h", h.Name), ("questLocate", QuestLocate.Where(item))),
                DoneLine = Loc.En("more_seeds.is_in_your_hands", ("item", item.Name)),
            }.Ent("item", item).Ent("holder", QuestLocate.Item(item).Holder).Ent("thief", BuiltInConnections.ThiefOf(item));
            // they have a headstone
            var stone = Headstone(d);
            if (stone != null && w.rnd.Next(2) == 0)
            {
                step.Vals["grave"] = stone.ID.ToString();
            }
            return new Seeded { Asker = h, First = step, Belongs = stone == null || step.V("grave") == null ? item : null, Grave = step.V("grave") != null ? stone : null, Seed = Loc.En("quest_gen.was_taken_from_the_late", ("item", item.Name), ("d", d.Name)),
                                Sight = Loc.En("quest_gen.wears_an_old_ring_on_a", ("T", Game1.Capitalize(h.ReferredToNames[0]))) };
        }

        static Seeded Ward(World w)
        {
            var found = new List<(Architect Leader, Object Device)>();
            foreach (var l in w.AllLocations.Where(l => l != null && w.SettlementTypes.Contains(l.Type)).OrderBy(l => l.ID))
            {
                var lead = MoreSeeds.Voice(l);
                if (lead == null)
                {
                    continue;
                }
                var dev = BuiltInConnections.DevicesNear(l, 6).FirstOrDefault(d => !d.ConsoleOn);
                if (dev != null)
                {
                    found.Add((lead, dev));
                }
            }
            if (found.Count == 0)
            {
                return null;
            }
            var (le, de) = found[w.rnd.Next(found.Count)];
            string purpose = BuiltInConnections.PurposeOf(de);
            var step = new QuestStep
            {
                Objective = "device", SpeakerId = le.ID,
                Say = Loc.En("quest_gen.the_at_has_gone_dark_and", ("purpose", purpose), ("consoleDropLocation", de.ConsoleDropLocation.Name), ("location", le.Location.Name)),
                Journal = Loc.En("quest_gen.reactivate_the_at_for_of", ("purpose", purpose), ("consoleDropLocation", de.ConsoleDropLocation.Name), ("le", le.Name), ("location", le.Location.Name)),
                DoneLine = Loc.En("built_in_connections.the_hums_back_to_life", ("purpose", purpose)),
            }.Ent("device", de).Val("on", "true").Val("purpose", purpose);
            return new Seeded { Asker = le, First = step, Seed = Loc.En("quest_gen.the_near_is_dark", ("purpose", purpose), ("location", le.Location.Name)),
                                Sight = Loc.En("quest_gen.keeps_glancing_toward_the_horizon_worried", ("T", Game1.Capitalize(le.ReferredToNames[0]))) };
        }

        // the chain

        // Roles a step touches, as the connection table knows them
        static readonly Dictionary<string, string> RoleAlias = new() { ["thief"] = "target", ["holder"] = "target", ["target"] = "target", ["item"] = "item", ["captive"] = "captive", ["device"] = "device",
                                                                          ["device2"] = "device", ["device3"] = "device", ["part"] = "item", ["raider"] = "raider", ["structure"] = "structure", ["place"] = "place" };

        public static Object Headstone(Architect dead)
        {
            if (dead == null)
            {
                return null;
            }
            string name = (Loc.En("first_adventures.the_headstone_of") + " ") + dead.Name;
            return W.AllLocations.Where(l => l?.AllStructures != null).SelectMany(l => l.AllStructures).SelectMany(s => s.HistoricalObjects)
                    .FirstOrDefault(o => o?.Name == name && QuestLocate.Item(o).At != null);
        }

        // tests: a quest from a given seed's output
        public static Quest BuildFrom(World w, Seeded s, string seedId) => Build(w, s, seedId);

        static Quest Build(World w, Seeded s, string seedId)
        {
            var q = new Quest(w, plot: true);
            var plan = new QuestPlan { HookId = s.Hook?.ID ?? s.Asker.ID, HookModule = s.Hook != null ? "document" : "person", AskerId = s.Asker.ID, SightLine = s.Sight, Seed = $"{seedId}: {s.Seed}" };
            q.Plan = plan;
            plan.Steps.Add(s.First);
            if (QuestModules.Objective(s.First.Objective)?.Validate(StepCtx.For(q, s.First)) is string bad)
            {
                Console.WriteLine($"[questgen] {seedId} first step invalid: {bad}");
                return null;
            }

            var used = new HashSet<int>(s.First.Ents.Values) { s.Asker.ID };
            int want = 2 + w.rnd.Next(4);   // 2..5 steps
            while (plan.Steps.Count < want)
            {
                var next = NextStep(w, q, plan.Steps.Last(), used);
                if (next == null)
                {
                    break;
                }
                plan.Steps.Add(next);
                foreach (var id in next.Ents.Values) used.Add(id);
            }
            // about something of theirs: it ends in their hands
            if (s.Belongs != null && !plan.Steps.Any(x => x.Objective == "return"))
            {
                var ret = new QuestStep
                {
                    Objective = "return", SpeakerId = 0,
                    Say = Loc.En("quest_gen.belongs_with_in", ("belongs", s.Belongs.Name), ("asker", s.Asker.Name), ("location", s.Asker.Location.Name)),
                    Journal = Loc.En("quest_gen.return_to_in", ("belongs", s.Belongs.Name), ("asker", s.Asker.Name), ("location", s.Asker.Location.Name)),
                    DoneLine = Loc.En("quest_gen.holds_for_a_long_moment", ("first", First(s.Asker)), ("belongs", s.Belongs.ReferredToNames[0])),
                    Link = "belongs.return",
                }.Ent("item", s.Belongs).Ent("to", s.Asker);
                plan.Steps.Add(ret);
            }
            // an heirloom for the dead: laid at their headstone
            if (s.Grave != null && s.First.Ents.TryGetValue("item", out int gi) && QuestLocate.Live(gi) is Object heirloom)
            {
                var at = QuestLocate.Item(s.Grave).At;
                plan.Steps.Add(new QuestStep
                {
                    Objective = "lay", SpeakerId = 0, Link = "item.grave",
                    Say = Loc.En("quest_gen.belongs_with_its_owner_now_stands", ("heirloom", heirloom.Name), ("T", Game1.Capitalize(s.Grave.Name)), ("at", at?.Name)),
                    Journal = Loc.En("quest_gen.lay_at_in", ("heirloom", heirloom.Name), ("grave", s.Grave.Name), ("at", at?.Name)),
                    DoneLine = Loc.En("quest_gen.you_set_down_by_the_stone", ("heirloom", heirloom.ReferredToNames[0])),
                }.Ent("item", heirloom).Ent("at", s.Grave));
            }
            foreach (var st in plan.Steps) PickObstacles(w, q, st);

            // claim everything so no other quest uses it
            s.Asker.AssociatedQuest = q;
            w.PlotUsed.Add(s.Asker.ID);
            if (s.Hook != null)
            {
                s.Hook.AssociatedQuest = q;
                w.PlotUsed.Add(s.Hook.ID);
            }
            foreach (var st in plan.Steps)
                foreach (var id in st.Ents.Values)
                {
                    var e = QuestLocate.Live(id);
                    if (e is Object o)
                    {
                        w.PlotUsed.Add(o.ID);
                        o.AssociatedQuest ??= q;
                        if (o.ConsoleDropLocation != null)
                        {
                            o.QuestConsoleUsedFor = q;
                        }
                    }
                    else if (e is Architect a && st.Objective != "return")
                    {
                        w.PlotUsed.Add(a.ID);
                    }
                    else if (e is Structure || (e is Location && st.Objective is "clear" or "hold"))
                    {
                        w.PlotUsed.Add(e.ID);
                    }
                }
            return q;
        }

        static QuestStep NextStep(World w, Quest q, QuestStep last, HashSet<int> used)
        {
            var mod = QuestModules.Objective(last.Objective);
            if (mod == null)
            {
                return null;
            }
            var ctx = StepCtx.For(q, last);
            var facts = mod.Touched(ctx).Where(f => RoleAlias.ContainsKey(f.Role)).Select(f => (Role: RoleAlias[f.Role], f.E)).ToList();
            if (q.Plan.Asker != null)
            {
                facts.Add(("asker", q.Plan.Asker));
            }
            QuestStep fallback = null;
            foreach (var (role, fact) in facts)
                foreach (var link in QuestModules.Connections.Where(c => c.From == role).OrderBy(_ => w.rnd.Next()))
                    foreach (var prop in link.Propose(ctx, fact))
                    {
                        var m = QuestModules.Objective(prop.Objective);
                        if (m == null)
                        {
                            continue;
                        }
                        // never the same target twice in one quest (the item may be carried on)
                        if (prop.Ents.Where(kv => kv.Key is not ("item" or "bring" or "to" or "place" or "other")).Any(kv => used.Contains(kv.Value)))
                        {
                            continue;
                        }
                        if (m.Validate(StepCtx.For(q, prop)) != null)
                        {
                            continue;
                        }
                        if (prop.Objective != last.Objective)
                        {
                            return prop;
                        }
                        fallback ??= prop;
                    }
            return fallback;
        }

        internal static void PickObstacles(World w, Quest q, QuestStep st)
        {
            var c = StepCtx.For(q, st);
            bool Fits(string id) => QuestModules.Obstacle(id)?.Fits(st.Objective, c) == true;
            if (st.Objective == "hold" && !st.Obstacles.Any(o => o.Module == "waves"))
            {
                st.Guard("waves", ("count", (2 + w.rnd.Next(2)).ToString()));
                if (c.E<Architect>("raider") is Architect rd)
                {
                    st.Obstacles.Last().Ents["sender"] = rd.ID;
                }
            }
            if (st.V("preset") == "1")
            {
                return; // (the seed chose them: a faction quest's set piece)
            }
            int level = c.Party.Count == 0 ? 1 : (int)Math.Round(c.Party.Average(a => a.Level));
            // the rarer obstacles first, so the common ones fill in around them
            if (Fits("gatekeeper") && level >= 2 && w.rnd.Next(100) < 12)
            {
                st.Guard("gatekeeper", ("plus", (2 + w.rnd.Next(3)).ToString()), ("demand", Gatekeeper.DemandKinds[w.rnd.Next(Gatekeeper.DemandKinds.Length)]));
            }
            if (st.Obstacles.Count < 3 && Fits("pylons") && level >= 3 && w.rnd.Next(100) < (st.Objective is "device" or "network" or "repair" ? 30 : 12))
            {
                st.Guard("pylons", ("count", "2"));
            }
            if (st.Obstacles.Count < 3 && Fits("interloper") && w.rnd.Next(100) < 15)
            {
                st.Guard("interloper", ("count", (2 + w.rnd.Next(2)).ToString()));
            }
            if (st.Obstacles.Count < 3 && Fits("beasts") && w.rnd.Next(100) < 50)
            {
                st.Guard("beasts", ("count", (1 + w.rnd.Next(2)).ToString()));
            }
            if (st.Obstacles.Count < 3 && Fits("lockeddoor") && w.rnd.Next(100) < 20)
            {
                st.Guard("lockeddoor");
            }
            if (st.Obstacles.Count < 3 && Fits("knowingguards") && w.rnd.Next(100) < 75)
            {
                st.Guard("knowingguards", ("count", (2 + w.rnd.Next(3)).ToString()));
            }
            if (st.Obstacles.Count < 3 && Fits("traps") && w.rnd.Next(100) < 50)
            {
                st.Guard("traps", ("count", (1 + w.rnd.Next(3)).ToString()));
            }
            if (st.Obstacles.Count < 3 && Fits("shockmines") && w.rnd.Next(100) < 30)
            {
                st.Guard("shockmines", ("count", "1"), ("building", w.rnd.Next(4) == 0 ? "true" : "false"));
            }
            var sender = c.E<Architect>("thief")?.Group?.Leader ?? c.E<Architect>("target")?.Group?.Leader ?? c.E<Architect>("captive")?.Master ?? c.E<Architect>("thief") ?? c.E<Architect>("holder");
            if (st.Obstacles.Count < 3 && Fits("ambush") && sender != null && sender.IsAlive && w.rnd.Next(3) == 0)
            {
                st.Guard("ambush", ("chance", "75"), ("count", (2 + w.rnd.Next(2)).ToString()));
                st.Obstacles.Last().Ents["sender"] = sender.ID;
            }
        }
    }
}
