using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class SecondAdventures
    {
        static bool Gear(Object o) => o != null && (o.IsWeapon || o.Type is "helmet" or "chestplate" or "gauntlets" or "boots" or "shield" or "ring" or "amulet" or "necklace");

        static bool Foe(StoryCtx c, Faction f) => f != null && f != c.F && !f.Dissolved && (f == c.Rival || FactionLife.Positive(f) != FactionLife.Positive(c.F));

        // the rival's core, when it's close enough to be the next stop
        static Location RivalCore(StoryCtx c, Location from)
        {
            var core = c.Rival != null ? FactionLife.Core(c.Rival) : null;
            return core != null && core != c.Core && from != core && FactionLife.Tiles(from, core) <= Journeys.TilesFor(c.Number) ? core : null;
        }

        // 1. The Informer · O · gentle

        public sealed class TheInformer : Adventure
        {
            public override string Id => "the_informer";
            public override int Number => 1;
            public override string Roles => "O";
            public override bool Gentle => true;
            public override Leg Bind(StoryCtx c, string role)
            {
                // who it is
                var cands = new List<(Architect Inf, Architect Kin, Faction Foe)>();
                var foes = c.W.AllFactions.Where(x => Foe(c, x)).OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID).ToList();
                if (foes.Count == 0)
                {
                    return null;
                }
                var foeOf = new Dictionary<int, Faction>();
                foreach (var x in foes) foreach (var m in FactionLife.Members(x)) foeOf.TryAdd(m.ID, x);
                var near = c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16).Take(400).ToList();
                foreach (var a in near.Where(a => !foeOf.ContainsKey(a.ID)))
                    if (new[] { a.Spouse, a.Mother, a.Father }.Concat(a.Siblings).FirstOrDefault(k => k != null && k.IsAlive && foeOf.ContainsKey(k.ID)) is Architect k)
                    {
                        cands.Add((a, k, foeOf[k.ID]));
                    }
                foreach (var a in near.Where(a => foeOf.ContainsKey(a.ID) && FactionLife.Leader(foeOf[a.ID]) != a))
                    if (FactionLife.Leader(foeOf[a.ID]) is Architect boss && boss.IsAlive)
                    {
                        cands.Add((a, boss, foeOf[a.ID]));
                    }
                foreach (var (inf, kin, foe) in cands)
                {
                    var at = At(inf);
                    var house = inf.HomeStructure;
                    if (house == null || house.Burned || house.Block?.District?.Location != at || (c.J != null && c.J.Used.Contains(house.ID)))
                    {
                        continue;
                    }
                    bool spy = kin == FactionLife.Leader(foe) && foeOf.ContainsKey(inf.ID);
                    bool f = kin.Sex == "female", m = kin.Sex == "male";
                    string rel = kin == inf.Spouse ? (f ? "wife" : m ? "husband" : "spouse") : kin == inf.Mother ? "mother" : kin == inf.Father ? "father" : f ? "sister" : m ? "brother" : "sibling";
                    var core = FactionLife.Core(foe);
                    var aim = core != null && core != c.Core && core != at && FactionLife.Tiles(at, core) <= Journeys.TilesFor(c.Number) ? core : null;
                    string twist = spy ? "spy" : Pick(c, ("kin", true), ("paid", inf.Wealth > 40));
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", inf).Set("kin", kin).Set("house", house).Set("faction", foe);
                    if (aim != null)
                    {
                        leg.Set("aim", aim);
                    }
                    string houseName = house.Called();
                    Tell(leg, Loc.T("drift.adv.the_informer.title", ("place", at.Name)),
                        Loc.T("drift.adv.the_informer.0", ("place", at.Name), ("rival", foe.Name)) + " " + Why(c, "drift.adv.the_informer.why"),
                        (spy ? Loc.T("drift.adv.the_informer.1_spy", ("name", inf.Name), ("first", First(inf)), ("kin", kin.Name), ("rival", foe.Name), ("sex", inf.Sex))
                             : Loc.T("drift.adv.the_informer.1", ("name", inf.Name), ("first", First(inf)), ("kin", kin.Name), ("rel", rel), ("rival", foe.Name), ("sex", inf.Sex)))
                            + (twist == "paid" ? " " + Loc.T("drift.adv.the_informer.1_paid", ("first", First(inf)), ("sex", inf.Sex)) : ""),
                        Loc.T("drift.adv.the_informer.2", ("house", houseName), ("place", at.Name), ("first", First(inf)), ("early", c.Gentle ? "yes" : "no"), ("sex", inf.Sex)) + Detour(c, at));
                    var st = Scene(Step("recoverdoc", "search", Loc.T("drift.adv.the_informer.journal", ("house", houseName), ("place", at.Name), ("first", First(inf))), Loc.T("drift.adv.the_informer.done", ("first", First(inf)), ("rival", foe.Name))))
                        .Guard("knowingguards", ("count", "1"));
                    if (!c.Gentle)
                    {
                        st.Guard("lockeddoor");
                    }
                    st.Or(Step("persuade", "talk", null, null).Ent("target", inf).Val("ask", "share_secret"))
                      .Or(Step("subdue", "take", null, null).Ent("target", inf));
                    leg.Steps.Add(st);
                    Reveal(leg, "read", "item", Loc.T("drift.adv.the_informer.read", ("kin", kin.Name), ("first", First(inf)))
                                                + (aim != null ? " " + Loc.T("drift.adv.the_informer.read_aim", ("aim", aim.Name)) : ""), null, aim != null ? "lead:aim" : null);
                    return leg;
                }
                return null;
            }

            // the kin's letters, put in the informer's house
            public override bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by)
            {
                var house = leg.Get<Structure>("house"); var inf = leg.Get<Architect>("target"); var kin = leg.Get<Architect>("kin");
                var sheet = house?.Block?.District?.Location?.HomeCivilization?.CulturalSheet ?? c.Core?.HomeCivilization?.CulturalSheet ?? c.Giver?.HomeLocation?.HomeCivilization?.CulturalSheet;
                if (house == null || inf == null || kin == null || sheet == null)
                {
                    return false;
                }
                var doc = new Object(null, "scroll", new EntityList<Material>() { sheet }, kin);
                LocString text = Loc.T("drift.adv.the_informer.letter", ("first", First(inf)), ("faction", c.F?.Name ?? ""), ("kin", First(kin)));
                doc.LetterContent = new Letter(kin, inf, new TextStorage(text, Color.LightBlue, new EntityList<Entity>()), false);
                doc.Name = Loc.En("second_adventures.letters_from", ("kin", kin.Name)); doc.UpdateNames(true, null, false);
                doc.AddProvenance(Loc.En("second_adventures.letters_from_to", ("stamp", Event.Stamp()), ("kin", kin.Name), ("inf", inf.Name)));
                house.HistoricalObjects.Add(doc);
                QuestLocate.Invalidate();
                leg.Set("item", doc);
                var st = q.Plan.Steps.FirstOrDefault(s => s.Objective == "recoverdoc");
                if (st == null)
                {
                    return false;
                }
                st.Ents["item"] = doc.ID;
                return true;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                }
                else if (way == "fight" || way == "take")
                {
                    yield return "skill";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "buried";
                    yield return "potion:potion of shadows";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => Loc.En("second_adventures.found_out_what_was_telling", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("kin")?.Name));
        }

        // 9. The Turncoat · O

        public sealed class TheTurncoat : Adventure
        {
            public override string Id => "the_turncoat";
            public override int Number => 9;
            public override string Roles => "O";
            public override Leg Bind(StoryCtx c, string role)
            {
                // why they'd talk
                foreach (var foe in c.W.AllFactions.Where(x => Foe(c, x)).OrderBy(x => x == c.Rival ? 0 : 1).ThenBy(x => x.ID))
                {
                    var boss = FactionLife.Leader(foe);
                    if (boss == null || !boss.IsAlive)
                    {
                        continue;
                    }
                    var members = FactionLife.Members(foe).Where(a => a != boss).ToList();
                    var ids = new HashSet<int>(members.Select(m => m.ID)) { boss.ID };
                    foreach (var tc in members.Where(a => c.Open(a) && c.Humanoid(a)).OrderBy(a => a.ID))
                    {
                        Architect x = null, kin = null; string why = null, grudge = null;
                        var g = tc.Grievances.FirstOrDefault(g => ids.Contains(g.Item1));
                        if (g.Item1 == boss.ID || tc.RivalIds.Contains(boss.ID))
                        {
                            why = "boss";
                            grudge = g.Item2;
                        }
                        else if (g.Item1 != 0 || tc.RivalIds.Any(ids.Contains))
                        {
                            why = "feud";
                            x = Entity.EntityGetOrNull<Architect>(g.Item1 != 0 ? g.Item1 : tc.RivalIds.First(ids.Contains));
                            grudge = g.Item2;
                        }
                        else if (new[] { tc.Spouse, tc.Mother, tc.Father }.Concat(tc.Siblings).FirstOrDefault(k => k != null && k.IsAlive && c.MemberIds.Contains(k.ID)) is Architect k)
                        {
                            why = "kin";
                            kin = k;
                        }
                        if (why == null || (why == "feud" && x == null))
                        {
                            continue;
                        }
                        var at = At(tc);
                        var watcher = members.Where(a => a != tc && a != x && c.Open(a) && c.Fair(a) && c.Humanoid(a) && At(a) == at).OrderBy(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                        if (watcher == null)
                        {
                            continue;
                        }
                        var core = FactionLife.Core(foe);
                        var aim = core != null && core != c.Core && core != at && FactionLife.Tiles(at, core) <= Journeys.TilesFor(c.Number) ? core : null;
                        string twist = Pick(c, ("watched", true), ("hunted", !c.Gentle));
                        var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("turncoat", tc).Set("watcher", watcher).Set("boss", boss).Set("faction", foe);
                        if (aim != null)
                        {
                            leg.Set("aim", aim);
                        }
                        bool kf = kin?.Sex == "female", km = kin?.Sex == "male";
                        string rel = kin == null ? "" : kin == tc.Spouse ? (kf ? "wife" : km ? "husband" : "spouse") : kin == tc.Mother ? "mother" : kin == tc.Father ? "father" : kf ? "sister" : km ? "brother" : "sibling";
                        string cast = why switch
                        {
                            "boss" => Loc.T("drift.adv.the_turncoat.1", ("first", First(tc)), ("boss", boss.Name), ("sex", tc.Sex)),
                            "feud" => Loc.T("drift.adv.the_turncoat.1_feud", ("first", First(tc)), ("other", x.Name), ("sex", tc.Sex)),
                            _ => Loc.T("drift.adv.the_turncoat.1_kin", ("first", First(tc)), ("kin", kin.Name), ("rel", rel), ("sex", tc.Sex)),
                        };
                        Tell(leg, Loc.T("drift.adv.the_turncoat.title", ("name", tc.Name)),
                            Loc.T("drift.adv.the_turncoat.0", ("name", tc.Name), ("first", First(tc)), ("rival", foe.Name), ("place", at.Name)) + " " + Why(c, "drift.adv.the_turncoat.why"),
                            cast + (!string.IsNullOrWhiteSpace(grudge) ? " " + Loc.T("drift.adv.the_turncoat.grudge", ("grudge", grudge.Trim().TrimEnd('.'))) : ""),
                            Loc.T("drift.adv.the_turncoat.2", ("place", at.Name), ("watcher", watcher.Name), ("first", First(tc)), ("watcher.sex", watcher.Sex), ("sex", tc.Sex)) + Detour(c, at));
                    // scene 1: the watcher
                    var watch = Scene(Step("subdue", "watcher", Loc.T("drift.adv.the_turncoat.watch", ("watcher", watcher.Name), ("place", at.Name)), Loc.T("drift.adv.the_turncoat.watched", ("watcher", First(watcher)))))
                        .Ent("target", watcher).Guard("knowingguards", ("count", "1"));
                    if (twist == "hunted")
                    {
                        watch.Guard("ambush", ("chance", "60"), ("count", "2")).Obstacles.Last().Ents["sender"] = boss.ID;
                    }
                    watch.Or(Step("persuade", "look_away", null, null).Ent("target", watcher).Val("ask", "leave_gate"));
                    leg.Steps.Add(watch);
                    // scene 2: the turncoat talks
                    leg.Steps.Add(Step("persuade", "talk", Loc.T("drift.adv.the_turncoat.journal", ("name", tc.Name)), Loc.T("drift.adv.the_turncoat.done", ("first", First(tc))))
                        .Ent("target", tc).Val("ask", "share_secret")
                        .Or(Step("act", "tie", null, null).Ent("target", tc).Val("how", "tie")));
                    Reveal(leg, "talk", "turncoat", Loc.T("drift.adv.the_turncoat.talk", ("faction", foe.Name)) + (aim != null ? " " + Loc.T("drift.adv.the_turncoat.talk_aim", ("aim", aim.Name)) : ""), "turncoat", aim != null ? "lead:aim" : null);
                    if (twist == "hunted")
                    {
                        Reveal(leg, "arrive", null, Loc.T("drift.adv.the_turncoat.hunted", ("boss", boss.Name)));
                    }
                    return leg;
                    }
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "spell";
                    yield return "soul";
                }
                else if (way == "tie")
                {
                    yield return "buried";
                    yield return "potion:potion of shadows";
                }
                else
                {
                    yield return "soul";
                }
            }

            public override Location Lead(StoryCtx c, Leg leg) => leg.Get<Location>("aim") ?? base.Lead(c, leg);

            public override string History(Leg leg) => Loc.En("second_adventures.heard_out_who_turned_on", ("architect", leg.Get<Architect>("turncoat")?.Name), ("architectB", leg.Get<Architect>("boss")?.Name));
        }

        // 16. The Stores · M

        public sealed class TheStores : Adventure
        {
            public override string Id => "the_stores";
            public override int Number => 16;
            public override string Roles => "M";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var fort in c.PlacesNear().Where(l => l.Type == "fort" && c.Near(l) && c.SafeAt(l)).Take(6))
                {
                    var owner = FactionGarrison.Owner(fort);
                    if (!Foe(c, owner))
                    {
                        continue;
                    }
                    var store = fort.AllStructures.Where(s => s != null && !s.Burned && s.Block != null && (c.J == null || !c.J.Used.Contains(s.ID)))
                                    .OrderBy(s => s.Type == fort.Type ? 1 : 0).ThenBy(s => s.ID).FirstOrDefault();
                    if (store == null)
                    {
                        continue;
                    }
                    var keeper = FactionLife.Members(owner).Where(a => c.Open(a) && c.Humanoid(a) && At(a) == fort).OrderBy(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    var town = c.PlacesNear(fort, 3).FirstOrDefault(l => c.W.SettlementTypes.Contains(l.Type) && l != c.Core);
                    string twist = Pick(c, ("feeds", town != null), ("plain", true));
                    var leg = new Leg { PlaceId = fort.ID, TwistId = twist }.Set("fort", fort).Set("store", store).Set("faction", owner);
                    if (keeper != null)
                    {
                        leg.Set("keeper", keeper);
                    }
                    if (town != null)
                    {
                        leg.Set("town", town);
                    }
                    string storeName = store.Called();
                    Tell(leg, Loc.T("drift.adv.the_stores.title", ("fort", fort.Name)),
                        Loc.T("drift.adv.the_stores.0", ("faction", owner.Name), ("fort", fort.Name), ("store", storeName)) + " " + Why(c, "drift.adv.the_stores.why"),
                        (keeper != null ? Loc.T("drift.adv.the_stores.1", ("name", keeper.Name), ("first", First(keeper)), ("sex", keeper.Sex)) : Loc.T("drift.adv.the_stores.1_none", ("fort", fort.Name)))
                            + (twist == "feeds" ? " " + Loc.T("drift.adv.the_stores.feeds", ("town", town.Name)) : ""),
                        Loc.T("drift.adv.the_stores.2", ("store", storeName), ("fort", fort.Name)) + (keeper != null ? " " + Loc.T("drift.adv.the_stores.2_keeper", ("first", First(keeper)), ("sex", keeper.Sex)) : "") + Detour(c, fort));
                    var st = Scene(Step("raze", "burn", Loc.T("drift.adv.the_stores.journal", ("store", storeName), ("fort", fort.Name)), Loc.T("drift.adv.the_stores.done", ("faction", owner.Name))))
                        .Ent("structure", store).Guard("knowingguards", ("count", "2")).Guard("traps", ("count", "1"))
                        .Or(Step("strip", "loot", null, null).Ent("structure", store));
                    if (keeper != null)
                    {
                        st.Or(Step("persuade", "talk", null, null).Ent("target", keeper).Val("ask", "hand_over_key"));
                    }
                    leg.Steps.Add(st);
                    if (twist == "feeds")
                    {
                        Reveal(leg, "arrive", null, Loc.T("drift.adv.the_stores.arrive_feeds", ("town", town.Name)));
                    }
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "loot")
                {
                    yield return "store";
                    yield return "potion:potion of stoneskin";
                }
                else if (way == "talk")
                {
                    yield return "soul";
                    yield return "store";
                }
                else
                {
                    yield return "imbued";
                    yield return "potion:potion of vigor";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "loot"
                ? Loc.En("second_adventures.emptied_the_stores_of", ("location", leg.Get<Location>("fort")?.Name))
                : leg.WayUsed == "talk" ? Loc.En("second_adventures.talked_the_keeper_of_out_of", ("location", leg.Get<Location>("fort")?.Name))
                : Loc.En("second_adventures.burned_the_stores_of", ("location", leg.Get<Location>("fort")?.Name));
        }

        // 17. The Stolen Heirloom · M · gentle

        public sealed class StolenHeirloom : Adventure
        {
            public override string Id => "stolen_heirloom";
            public override int Number => 17;
            public override string Roles => "M";
            public override bool Gentle => true;

            public override Leg Bind(StoryCtx c, string role)
            {
                bool Takeable(Object o) => o != null && o.StolenFromId > 0 && o.Name != null && !o.Name.StartsWith((Loc.En("first_adventures.the_headstone_of") + " ")) && o.LetterContent == null && QuestGen.Free(o)
                                           && o.Weight <= RecoverObjective.CarryLimit && (c.J == null || !c.J.Used.Contains(o.ID));
                // what was stolen
                var cands = new List<(Architect Holder, Object Item, Structure House, Location At)>();
                foreach (var a in c.PeopleNear().Where(a => c.Humanoid(a) && c.Fair(a) && a.Age >= 16).Take(400))
                    foreach (var o in a.Inventory.Where(o => Takeable(o) && o.StolenFromId != a.ID).OrderByDescending(o => Gear(o) ? 1 : 0).ThenBy(o => o.ID).Take(1))
                        cands.Add((a, o, null, At(a)));
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l)).Take(16))
                    foreach (var s in l.AllStructures.Where(s => s != null && !s.Burned && s.Block != null).OrderBy(s => s.ID))
                        foreach (var o in s.HistoricalObjects.Where(Takeable).OrderByDescending(o => Gear(o) ? 1 : 0).ThenBy(o => o.ID).Take(1))
                        {
                            var thief = l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.HomeStructure == s && a.ID != o.StolenFromId && c.Open(a) && c.Fair(a) && c.Humanoid(a))
                                         .OrderBy(a => a.ID).FirstOrDefault();
                            cands.Add((thief, o, s, l));
                        }
                foreach (var (holder, item, house, at) in cands)
                {
                    var owner = Entity.EntityGetOrNull<Architect>(item.StolenFromId);
                    if (owner == null || owner == holder || c.Party.Contains(owner) || at == null || !c.Near(at))
                    {
                        continue;
                    }
                    var oat = owner.IsAlive ? At(owner) : null;
                    bool ours = c.MemberIds.Contains(owner.ID);
                    bool back = !ours && owner.IsAlive && !owner.Bound && oat != null && oat != c.Core && QuestLocate.Reachable(owner) && FactionLife.Tiles(at, oat) <= 3 && c.Humanoid(owner);
                    string twist = ours ? "ours" : back ? "theirs" : "lost";
                    var leg = new Leg { PlaceId = at.ID, TwistId = twist }.Set("target", holder).Set("item", item).Set("owner", owner).Set("house", house);
                    string name = item.ReferredToNames.FirstOrDefault() ?? item.Type;
                    string hn = house?.Called() ?? "";
                    string cast = holder == null ? Loc.T("drift.adv.stolen_heirloom.1_house", ("house", hn), ("place", at.Name))
                                : house != null ? Loc.T("drift.adv.stolen_heirloom.1_kept", ("name", holder.Name), ("house", hn), ("place", at.Name), ("sex", holder.Sex))
                                : Loc.T("drift.adv.stolen_heirloom.1", ("name", holder.Name), ("first", First(holder)), ("place", at.Name), ("item", name), ("sex", holder.Sex));
                    string way = holder == null ? Loc.T("drift.adv.stolen_heirloom.2_house", ("place", at.Name), ("item", name), ("house", hn), ("early", c.Gentle ? "yes" : "no"))
                                : Loc.T("drift.adv.stolen_heirloom.2", ("first", First(holder)), ("place", at.Name), ("item", name), ("early", c.Gentle ? "yes" : "no"), ("sex", holder.Sex));
                    Tell(leg, Loc.T("drift.adv.stolen_heirloom.title", ("owner", owner.Name)),
                        Loc.T("drift.adv.stolen_heirloom.0", ("item", name), ("owner", owner.Name), ("ours", ours ? "yes" : "no"), ("dead", owner.IsAlive ? "no" : "yes")) + " " + Why(c, "drift.adv.stolen_heirloom.why"),
                        cast,
                        way + (back ? " " + Loc.T("drift.adv.stolen_heirloom.2_back", ("owner", owner.Name), ("oplace", oat.Name)) : "") + Detour(c, at));
                    var take = Scene(Step("recover", "take", Loc.T("drift.adv.stolen_heirloom.journal", ("item", name), ("name", holder?.Name ?? hn), ("place", at.Name)), Loc.T("drift.adv.stolen_heirloom.taken", ("item", name))))
                        .Ent("item", item).Guard("knowingguards", ("count", c.Gentle ? "1" : "2"));
                    if (!c.Gentle)
                    {
                        take.Guard(house != null ? "lockeddoor" : "traps", house != null ? Array.Empty<(string, string)>() : new[] { ("count", "1") });
                    }
                    if (holder != null)
                    {
                        take.Or(Step("persuade", "talk", null, null).Ent("target", holder).Ent("item", item).Val("ask", "return_item"));
                    }
                    leg.Steps.Add(take);
                    if (back)
                    {
                        leg.Steps.Add(Step("return", "return", Loc.T("drift.adv.stolen_heirloom.back", ("item", name), ("owner", owner.Name), ("oplace", oat.Name)), Loc.T("drift.adv.stolen_heirloom.returned", ("owner", First(owner))))
                            .Ent("item", item).Ent("to", owner));
                    }
                    if (item.Provenance?.Count > 0)
                    {
                        Reveal(leg, "examine", "item", Loc.T("drift.adv.stolen_heirloom.provenance", ("line", item.Provenance[0])));
                    }
                    return leg;
                }
                return null;
            }

            public override LocString Home(DriftState d, Leg leg, Architect by)
            {
                if (leg.TwistId != "ours")
                {
                    return null;
                }
                var owner = leg.Get<Architect>("owner"); var item = leg.Get<Object>("item");
                return Loc.S("drift.adv.stolen_heirloom.home", ("owner", owner?.Name ?? ""), ("item", item?.ReferredToNames.FirstOrDefault() ?? item?.Type ?? ""), ("dead", owner?.IsAlive == true ? "no" : "yes"));
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "potion:potion of mending";
                }
                else if (way == "return")
                {
                    yield return "imbued";
                    yield return "soul";
                }
                else if (way == "fight")
                {
                    yield return "gear:target";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "imbued";
                    yield return "potion:potion of shadows";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "return"
                ? Loc.En("second_adventures.took_back_what_had_stolen_and", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("owner")?.Name))
                : Loc.En("second_adventures.took_back_what_carried_stolen_from", ("architect", leg.Get<Architect>("target")?.Name), ("architectB", leg.Get<Architect>("owner")?.Name));
        }

        // 38. The Hermit · M

        public sealed class TheHermit : Adventure
        {
            public override string Id => "the_hermit";
            public override int Number => 38;
            public override string Roles => "M";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var l in c.PlacesNear().Where(l => c.Near(l) && c.SafeAt(l) && !c.W.SettlementTypes.Contains(l.Type) && !c.W.CalamityStructures.Contains(l.Type)
                                                            && l.Type is not ("tomb" or "fort" or "bastion" or "keep")).Take(20))
                {
                    var people = l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null && a.IsAlive).ToList();
                    if (people.Count == 0 || people.Count > 3)
                    {
                        continue;
                    }
                    var h = people.Where(a => c.Open(a) && c.Humanoid(a) && a.Age >= 30 && a.Level >= Math.Max(5, c.PartyLevel) && At(a) == l)
                                  .OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (h == null)
                    {
                        continue;
                    }
                    var rivalBoss = c.Rival != null ? FactionLife.Leader(c.Rival) : null;
                    if (rivalBoss == h)
                    {
                        continue;
                    }
                    string deed = Deed(h);
                    string twist = Pick(c, ("hunted", rivalBoss != null && rivalBoss.IsAlive && FactionLife.FactionOf(h) != c.Rival), ("alone", true));
                    var leg = new Leg { PlaceId = l.ID, TwistId = twist }.Set("hermit", h);
                    if (twist == "hunted")
                    {
                        leg.Set("boss", rivalBoss);
                    }
                    Tell(leg, Loc.T("drift.adv.the_hermit.title", ("name", h.Name)),
                        Loc.T("drift.adv.the_hermit.0", ("name", h.Name), ("place", l.Name), ("sex", h.Sex)) + " " + Why(c, "drift.adv.the_hermit.why"),
                        (deed != null ? Loc.T("drift.adv.the_hermit.1", ("first", First(h)), ("deed", deed)) : Loc.T("drift.adv.the_hermit.1_none", ("first", First(h)), ("sex", h.Sex)))
                            + (twist == "hunted" ? " " + Loc.T("drift.adv.the_hermit.hunted", ("rival", c.Rival.Name), ("first", First(h)), ("sex", h.Sex)) : ""),
                        Loc.T("drift.adv.the_hermit.2", ("place", l.Name), ("first", First(h)), ("sex", h.Sex)) + Detour(c, l));
                    var st = Scene(Step("subdue", "spar", Loc.T("drift.adv.the_hermit.journal", ("name", h.Name), ("place", l.Name)), Loc.T("drift.adv.the_hermit.done", ("first", First(h)))))
                        .Ent("target", h).Guard("beasts", ("count", "2"));
                    if (twist == "hunted")
                    {
                        st.Guard("ambush", ("chance", "60"), ("count", "2")).Obstacles.Last().Ents["sender"] = rivalBoss.ID;
                    }
                    st.Or(Step("give", "chore", null, null).Ent("to", h).Val("type", "log").Val("count", 3));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "hermit", Loc.T("drift.adv.the_hermit.arrive", ("first", First(h))), "hermit");
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "chore")
                {
                    yield return "spell";
                    yield return "potion:potion of vigor";
                }
                else
                {
                    yield return "skill";
                    yield return "spell";
                }
            }

            public override string History(Leg leg) => leg.WayUsed == "chore"
                ? Loc.En("second_adventures.earned_the_teaching_of_with_a", ("architect", leg.Get<Architect>("hermit")?.Name))
                : Loc.En("second_adventures.beat_in_a_spar_and_earned", ("architect", leg.Get<Architect>("hermit")?.Name));
        }

        // 44. The Fort · F

        public sealed class TheFort : Adventure
        {
            public override string Id => "the_fort";
            public override int Number => 44;
            public override string Roles => "F";
            public override int MinJourney => 2;

            public override Leg Bind(StoryCtx c, string role)
            {
                foreach (var fort in c.PlacesNear().Where(l => l.Type == "fort" && c.Near(l) && c.SafeAt(l)).Take(6))
                {
                    var owner = FactionGarrison.Owner(fort);
                    if (!Foe(c, owner))
                    {
                        continue;
                    }
                    var here = FactionLife.Members(owner).Where(a => a.IsAlive && At(a) == fort).ToList();
                    var cmd = here.Where(a => c.Open(a) && c.Fair(a) && c.Humanoid(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                    if (cmd == null)
                    {
                        continue;
                    }
                    var hall = fort.AllStructures.Where(s => s != null && !s.Burned && s.Block != null).OrderBy(s => s.Type == fort.Type ? 0 : 1).ThenBy(s => s.ID).FirstOrDefault();
                    if (hall == null)
                    {
                        continue;
                    }
                    int green = here.Count(a => a != cmd && a.Level <= cmd.Level - 3);
                    string deed = Deed(cmd);
                    string twist = Pick(c, ("recruits", green >= 2), ("hard", true));
                    var leg = new Leg { PlaceId = fort.ID, TwistId = twist }.Set("target", cmd).Set("fort", fort).Set("hall", hall).Set("faction", owner);
                    string hallName = hall.Called();
                    Tell(leg, Loc.T("drift.adv.the_fort.title", ("fort", fort.Name)),
                        Loc.T("drift.adv.the_fort.0", ("fort", fort.Name), ("faction", owner.Name)) + " " + Why(c, "drift.adv.the_fort.why"),
                        Loc.T("drift.adv.the_fort.1", ("name", cmd.Name), ("first", First(cmd)), ("sex", cmd.Sex)) + (deed != null ? " " + Loc.T("drift.adv.the_fort.deed", ("deed", deed)) : ""),
                        Loc.T("drift.adv.the_fort.2", ("fort", fort.Name), ("first", First(cmd)), ("hall", hallName), ("sex", cmd.Sex)) + Detour(c, fort));
                    var st = Scene(Step("subdue", "storm", Loc.T("drift.adv.the_fort.journal", ("name", cmd.Name), ("fort", fort.Name)), Loc.T("drift.adv.the_fort.done", ("fort", fort.Name))))
                        .Ent("target", cmd).Guard("knowingguards", ("count", c.Gentle ? "2" : "3"), ("plus", "1")).Guard("gatekeeper", ("demand", "weapons"), ("plus", "2")).Guard("traps", ("count", "1"))
                        .Or(Step("burn_one", "burn", null, null).Ent("structure", hall))
                        .Or(Step("persuade", "talk", null, null).Ent("target", cmd).Val("ask", "step_down"))
                        .Or(Hidden(Step("duel", "duel", null, null).Ent("target", cmd)));
                    leg.Steps.Add(st);
                    Reveal(leg, "arrive", "target", Loc.T("drift.adv.the_fort.duel", ("first", First(cmd)), ("sex", cmd.Sex)), "target", "way:duel");
                    if (twist == "recruits")
                    {
                        Reveal(leg, "arrive", null, Loc.T("drift.adv.the_fort.recruits", ("fort", fort.Name)));
                    }
                    return leg;
                }
                return null;
            }

            public override IEnumerable<string> Rewards(Leg leg, string way)
            {
                if (way == "talk")
                {
                    yield return "soul";
                    yield return "store";
                    yield return "crystal";
                }
                else if (way == "burn")
                {
                    yield return "imbued";
                    yield return "crystal";
                    yield return "soul";
                }
                else
                {
                    yield return "gear:target";
                    yield return "greater";
                    yield return way == "duel" ? "skill" : "soul";
                }
            }

            public override string History(Leg leg) => leg.WayUsed switch
            {
                "burn" => Loc.En("second_adventures.burned_the_hall_of", ("location", leg.Get<Location>("fort")?.Name)),
                "talk" => Loc.En("second_adventures.made_give_up", ("architect", leg.Get<Architect>("target")?.Name), ("location", leg.Get<Location>("fort")?.Name)),
                _ => Loc.En("second_adventures.stormed_and_beat", ("location", leg.Get<Location>("fort")?.Name), ("architect", leg.Get<Architect>("target")?.Name)),
            };
        }
    }
}
