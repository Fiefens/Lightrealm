using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static Game1 _game;

        static Architect Someone() => Game1.LoadedArchitects.FirstOrDefault(x => x != null && x != Me && x.IsAlive && W.HumanoidRaces.Contains(x.Race))
                                      ?? W.AllHistoricalArchitects.First(x => x != null && x != Me && x.IsAlive && W.HumanoidRaces.Contains(x.Race));

        static Quest MakeQuest(QuestStep st, Architect asker = null, string seed = "unit")
        {
            var q = new Quest(W, plot: true);
            var a = asker ?? Me;
            q.Plan = new QuestPlan { HookId = a.ID, AskerId = a.ID, Seed = seed, State = "active", Current = 0 };
            st.State = "active";
            q.Plan.Steps.Add(st);
            W.AllQuests.Add(q);
            return q;
        }

        static Object Console(Block b)
        {
            var o = new Object("", "console", new EntityList<Material>() { W.Archaeon }, false, false, null, null, 9999999, false, null, null, null, false);
            o.ConsoleDropLocation = Me.Location; o.ConsoleOn = false;
            b.Objects.Add(o); o.Block = b;
            return o;
        }

        // A building in the player's district with at least n rooms (loaded)
        static Structure Building(int rooms = 1, Func<Structure, bool> extra = null)
        {
            var d = Me.District;
            return d?.Location?.AllStructures.Where(s => s?.Block?.District == d && s.Rooms.Count >= rooms && !s.Burned && (extra == null || extra(s))).OrderBy(s => s.ID).FirstOrDefault();
        }

        static void Put(Architect a, Room r)
        {
            a.Room?.Architects.Remove(a); a.Block?.Architects.Remove(a);
            a.Room = r; a.Block = r?.Structure?.Block ?? a.Block;
            if (r != null)
            {
                r.Architects.Add(a);
            }
            else
            {
                a.Block.Architects.Add(a);
            }
        }

        static void PlaceTests()
        {
            Test("war audit: what wars do in this world (info)", () =>
            {
                var ev = W.HistoricalEvents.Where(e => e != null).ToList();
                int Count(string s) => ev.Count(e => e.EventData != null && e.EventData.Contains(s));
                Record("war audit: wars", "INFO", $"{W.Wars.Count} wars: " + string.Join("; ", W.Wars.Select(w => $"{w.Civilization1?.Name} ({w.Civilization1?.Type}) v {w.Civilization2?.Name} ({w.Civilization2?.Type}), caused by {w.Causee?.Name ?? "hatred"}, frontline {w.Frontline.Count} tiles")));
                Record("war audit: history lines", "INFO", $"declared {Count(Loc.En("chronicle_view.declared_war"))}, divisions forged {Count(Loc.En("world.a_new_division_called"))}, soldiers joined {Count((" " + Loc.En("world.joined") + " "))}, battles {Count("won the fight") + Count("ended in a draw")}, draws {Count("ended in a draw")}, peace {Count("peace")}, of {ev.Count} events");
                var divs = W.AllLocations.Where(l => l?.Divisions != null).SelectMany(l => l.Divisions.Select(d => (l, d))).ToList();
                Record("war audit: armies", "INFO", $"{divs.Count} divisions, {divs.Sum(x => x.d.Architects.Count)} named soldiers + {divs.Sum(x => x.d.OtherSoldiers)} others; people with a division set: {W.AllHistoricalArchitects.Count(a => a?.Division != null)}; by civ: " + string.Join(", ", divs.GroupBy(x => x.l.HomeCivilization?.Name ?? "?").Select(g => $"{g.Key} {g.Count()}/{g.Sum(x => x.d.Architects.Count + x.d.OtherSoldiers)}")));
                var battles = ev.Where(e => e.EventData != null && e.EventData.Contains("won the fight")).ToList();
                Record("war audit: battle events", "INFO", $"with entities: {battles.Count(e => e.Entities.Count > 0)} of {battles.Count}; at a place people live: {battles.Count(e => e.Region?.Location != null)}; significant: {battles.Count(e => e.Significant)}; sample: {battles.FirstOrDefault()?.EventData}");
                var comps = W.EntityLedger.Values.OfType<Composition>().ToList();
                var civsAtWar = new HashSet<Entity>(W.Wars.SelectMany(w => new Entity[] { w.Civilization1, w.Civilization2 }));
                Record("war audit: books", "INFO", $"{comps.Count} compositions; about a war {comps.Count(c => c.Subject is War)}, a division {comps.Count(c => c.Subject is Division)}, a civilization at war {comps.Count(c => c.Subject != null && civsAtWar.Contains(c.Subject))}; wars writable {W.Wars.Count(w => W.SubjectsToWriteAbout.Contains(w))}");
                var decl = ev.Where(e => e.EventData != null && e.EventData.Contains(Loc.En("chronicle_view.declared_war"))).ToList();
                Record("war audit: news", "INFO", $"declarations people in a town can hear (in a settlement, significant): {decl.Count(e => e.Region?.Location != null && e.Significant)} of {decl.Count}");
                var owned = W.WorldMap.Where(r => r?.Owner != null).GroupBy(r => r.Owner).ToDictionary(g => g.Key, g => g.Count());
                Record("war audit: territory", "INFO", string.Join(", ", W.Wars.Select(w => $"{w.Civilization1?.Name} {owned.GetValueOrDefault(w.Civilization1)} tiles v {w.Civilization2?.Name} {owned.GetValueOrDefault(w.Civilization2)}")));
                var ended = ev.Where(e => e.Kind == "peace").ToList();
                Record("war audit: endings", "INFO", $"{ended.Count} ended ({ended.Count(e => e.ActorId != 0)} won, {ended.Count(e => e.ActorId == 0)} exhausted); still at war: {W.Wars.Count(w => !w.Ended)}; e.g. {ended.FirstOrDefault()?.EventData}");
                Record("war audit: what battles did", "INFO", $"battles {ev.Count(e => e.Kind == "battle" && e.EventData.Contains("Battle of"))}, fallen named {ev.Count(e => e.Kind == "battle" && e.EventData.Contains(" fell at "))}, standards taken {Count("took the Standard of")}, burned {ev.Count(e => e.Kind == "razebuilding" && e.EventData.Contains("After the Battle"))}, plundered {ev.Count(e => e.Kind == "theft" && e.EventData.Contains("After the Battle"))}, prisoners {Count("as a prisoner of war")}, news {Count("News reached")}, chronicles {Count("a history of the")}, divisions destroyed {Count(" was destroyed at ")}");
                Record("war audit: a battle", "INFO", ev.LastOrDefault(e => e.Kind == "battle" && e.EventData.Contains("Battle of") && e.EventData.Contains(" lost "))?.EventData ?? ev.LastOrDefault(e => e.Kind == "battle")?.EventData ?? "(none)");
                var live = W.Wars.Where(x => !x.Ended).ToList();
                var why = live.Select(x => $"{x.Name}: officers {WarQuests.Officers(x, x.Civilization1).Count()}/{WarQuests.Officers(x, x.Civilization2).Count()}, standards lost {(WarQuests.LostStandard(x, x.Civilization1) != null ? 1 : 0)}/{(WarQuests.LostStandard(x, x.Civilization2) != null ? 1 : 0)}, front voices {(MoreSeeds.Voice(x.Civilization1.Capitol) != null ? "y" : "n")}/{(MoreSeeds.Voice(x.Civilization2.Capitol) != null ? "y" : "n")}");
                QuestGen.Seeded wf = null; try { wf = WarQuests.Warfront(W); } catch (Exception ex) { why = why.Append("Warfront threw " + ex.Message); }
                Record("war audit: war quests now", "INFO", $"{live.Count} wars on; a war quest: {(wf == null ? "none" : wf.First.Objective + " - " + wf.First.Journal)}; " + string.Join("; ", why));
                Record("war audit: civs", "INFO", string.Join(", ", W.Civilizations.Select(c => $"{c.Name} ({c.Type}/{c.WarType}) capitol {c.Capitol?.Name ?? "none"}")));
            });
            Test("wars: a battle kills real soldiers, takes a standard; a victory takes land and tribute and is written down", () =>
            {
                var civs = W.Civilizations.Where(c => c?.Capitol?.Region != null && c.Capitol.Districts.Count > 0 && c.Capitol.TruePopulation() > 50).OrderBy(c => c.ID).Take(2).ToList();
                Need(civs.Count == 2, "two civilizations with capitals");
                foreach (var old in W.Wars.Where(x => (x.Civilization1 == civs[0] || x.Civilization2 == civs[0] || x.Civilization1 == civs[1] || x.Civilization2 == civs[1])).ToList()) W.Wars.Remove(old);
                var war = WarSim.Declare(civs[0], civs[1], null, "(1/1)");
                Expect(war.Name.Contains(civs[0].Name) && W.SubjectsToWriteAbout.Contains(war), "the war isn't named or writable");
                // raise a division on each side and fight until someone falls
                W.SummonNewDivision(civs[0].Capitol); W.SummonNewDivision(civs[1].Capitol);
                var d1 = civs[0].Capitol.Divisions.LastOrDefault(); var d2 = civs[1].Capitol.Divisions.LastOrDefault();
                Need(d1 != null && d2 != null, "no division could be raised");
                Need(d1.Architects.Count > 0, "a levy with no named soldiers (this world has too few people of note)");
                Expect(d1.Architects.All(a => a.Division == d1 && a.IsAlive), "the division has no real soldiers");
                Expect(d1.Standard != null && d1.Leader.Inventory.Contains(d1.Standard), "the division has no standard");
                int events = W.HistoricalEvents.Count, battles = war.Battles;
                for (int i = 0; i < 40 && war.Dead1 + war.Dead2 == 0; i++) { d1.OtherSoldiers = 20; d2.OtherSoldiers = 1; typeof(WarSim).GetMethod("Battle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { war, "(1/1)" }); }
                Expect(war.Battles > battles, "no battle was fought");
                var named = W.HistoricalEvents.Skip(events).Where(e => e.Kind == "battle" && e.EventData.Contains(" fell at ")).ToList();
                Expect(war.Dead1 + war.Dead2 > 0, "nobody died in battle");
                Expect(named.All(e => e.Entities.OfType<Architect>().First() is Architect dead && !dead.IsAlive), "a soldier said to have fallen is still alive");
                Expect(W.HistoricalEvents.Skip(events).Any(e => e.EventData.Contains("News reached " + civs[0].Capitol.Name)), "the news never reached the capital");
                Record("wars: a battle (info)", "INFO", W.HistoricalEvents.Skip(events).FirstOrDefault(e => e.EventData.Contains("Battle"))?.EventData);
                // a decisive end
                int w1 = civs[0].Capitol.Wealth, owned = W.WorldMap.Count(r => r?.Owner == civs[0]);
                war.Score = WarSim.VictoryScore;
                typeof(WarSim).GetMethod("CheckEnd", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { war, "(1/1)", 1 });
                Expect(war.Ended && war.Winner == civs[0], "the war didn't end in victory");
                Expect(civs[0].Capitol.Wealth >= w1 && W.WorldMap.Count(r => r?.Owner == civs[0]) >= owned, "the winner got nothing");
                Expect(W.HistoricalEvents.Any(e => e.Kind == "peace" && e.EventData.Contains(war.Name.Substring(4))), "no record of the war's end");
                Expect(war.Chronicles > 0 || civs[0].Capitol.AllStructures.Count == 0, "no history of the war was written");
                Expect(!civs[0].Capitol.Divisions.Any(), "the divisions didn't stand down at peace");
                Record("wars: the end (info)", "INFO", W.HistoricalEvents.Last(e => e.Kind == "peace").EventData + $" (lands {war.LandsTaken}, tribute {war.Tribute}, chronicles {war.Chronicles})");
            });
            Test("wars: a war step done moves the war toward the side the party fought for", () =>
            {
                var civs = W.Civilizations.Where(c => c?.Capitol?.Region != null).OrderBy(c => c.ID).Skip(2).Take(2).ToList();
                Need(civs.Count == 2, "two civilizations");
                foreach (var old in W.Wars.Where(x => x.Civilization1 == civs[0] || x.Civilization2 == civs[0] || x.Civilization1 == civs[1] || x.Civilization2 == civs[1]).ToList()) W.Wars.Remove(old);
                var war = WarSim.Declare(civs[0], civs[1], null, "(1/1)");
                var st = new QuestStep { Objective = "hold", DoneLine = "They broke." }.Val("war", war.ID).Val("side", civs[1].ID);
                WarQuests.StepDone(null, st, Me);
                Expect(war.Score < 0, $"helping {civs[1].Name} didn't move the war their way (score {war.Score})");
                war.Score = -(WarSim.VictoryScore - 1);
                WarQuests.StepDone(null, st, Me);
                Expect(war.Ended && war.Winner == civs[1], "tipping the war over the edge didn't end it in their favour");
            });
            Test("lay: an heirloom laid down by the headstone", () =>
            {
                var room = Me.Room; Put(Me, null);
                var stone = new Object("", "statue", new EntityList<Material>() { W.Stones[0] }, null) { Name = "the headstone of Someone" };
                Me.Block.Objects.Add(stone); stone.Block = Me.Block;
                var ring = Item("small chalice", W.Metals.First());
                var st = new QuestStep { Objective = "lay", Journal = "Lay it down." }.Ent("item", ring).Ent("at", stone);
                var q = MakeQuest(st);
                QuestRuntime.Tick();
                Expect(q.Plan.State == "active", "done before anything was laid down");
                Run("drop_item", ring);
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"laying it by the stone didn't finish the step (state {q.Plan.State})");
                Me.Block.Objects.Remove(stone); Me.Block.Objects.Remove(ring);
                Put(Me, room);
            });
            Test("devices: every console has a purpose, a network and its own texture", () =>
            {
                Need(W.QuestConsoles.Count > 0, "no consoles fell in this world");
                foreach (var o in W.QuestConsoles.Take(12))
                {
                    Expect(Devices.Purposes.Contains(Devices.Purpose(o)), $"odd purpose '{Devices.Purpose(o)}'");
                    Expect(Devices.NetworkOf(o).Contains(o), "a console isn't in its own network");
                    Expect(Devices.TextureKey(o) == Loc.En("devices.device") + Devices.Purpose(o), "no purpose texture key");
                    Expect(Devices.NetworkOf(o).All(x => Devices.Purpose(x) == Devices.Purpose(o)), "a network mixes purposes");
                }
                Record("devices: purposes (info)", "INFO", Tally(W.QuestConsoles.Select(Devices.Purpose)) + $"; networks {W.QuestConsoles.Select(Devices.Network).Distinct().Count()} for {W.QuestConsoles.Count} consoles");
            });

            Test("devices: pylons lock a quest device; then it takes several tries", () =>
            {
                Need(Me.Block != null && Me.District != null, "player isn't on a block");
                var room = Me.Room; Put(Me, null);
                var dev = Console(Me.Block);
                var st = new QuestStep { Objective = "device", Journal = "Wake it." }.Ent("device", dev).Val("on", "true");
                var spec = new ObstacleSpec { Module = "pylons" };
                st.Obstacles.Add(spec);
                var other = Me.District.DistrictMap.First(b => b != null && b != Me.Block);
                var pylon = new Object(null, "pylon", new EntityList<Material>() { W.Shadesteel }, null) { Integrity = 100 };
                other.Objects.Add(pylon); pylon.Block = other; spec.Live.Add(pylon.ID);
                var q = MakeQuest(st);
                var said = Run("toggle_console", dev);
                Expect(!dev.ConsoleOn && Said(said, "pylon"), "the pylons didn't hold the device: " + string.Join(" | ", said.Take(2)));
                pylon.Integrity = 0;
                int tries = 0;
                while (!dev.ConsoleOn && tries < 40) { Run("toggle_console", dev); tries++; }
                Expect(dev.ConsoleOn, "the device never came on");
                Expect(tries >= Devices.Needed(dev), $"it came on after {tries} tries, wanted at least {Devices.Needed(dev)}");
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the device step didn't finish (state {q.Plan.State})");
                Record("devices: tries (info)", "INFO", $"{tries} tries for {Devices.Needed(dev)} needed");
                Me.Block.Objects.Remove(dev); other.Objects.Remove(pylon);
                Put(Me, room);
            });

            Test("devices: a broken device needs its part, then comes back", () =>
            {
                var room = Me.Room; Put(Me, null);
                var dev = Console(Me.Block);
                var part = new Object(null, "bar", new EntityList<Material>() { W.Metals.First() }, null);
                var st = new QuestStep { Objective = "repair", Journal = "Mend it." }.Ent("device", dev).Ent("part", part);
                var q = MakeQuest(st);
                QuestModules.Objective("repair").Begin(StepCtx.For(q, st));
                Expect(dev.ConsoleBroken && !dev.ConsoleOn, "the device didn't start broken");
                var said = Run("toggle_console", dev);
                Expect(!dev.ConsoleOn && Said(said, "broken"), "toggling a broken device without the part did something: " + string.Join(" | ", said.Take(2)));
                Me.Inventory.Add(part);
                for (int i = 0; i < 40 && !dev.ConsoleOn; i++) Run("toggle_console", dev);
                Expect(dev.ConsoleOn && !dev.ConsoleBroken, "the part didn't mend it");
                Expect(!Me.Inventory.Contains(part), "the part wasn't used up");
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the repair step didn't finish (state {q.Plan.State})");
                Me.Block.Objects.Remove(dev);
                Put(Me, room);
            });

            Test("fire: raze lights a room, it spreads through doors, and the building burns down", () =>
            {
                var s = Building(2, x => x.Rooms.Any(r => r.Objects.OfType<Door>().Any(d => d.DestinationRoom?.Structure == x)));
                Need(s != null, "no building with connected rooms in this district");
                var room = Me.Room; decimal energy = Me.Energy;
                double cycle = W.Cycle;
                var start = s.Rooms.First(r => r.Objects.OfType<Door>().Any(d => d.DestinationRoom?.Structure == s));
                Put(Me, start);
                var st = new QuestStep { Objective = "raze", Journal = "Burn it." }.Ent("structure", s);
                var q = MakeQuest(st);
                var said = Run("raze");
                Expect(Fire.Burning(start), "raze didn't light the room: " + string.Join(" | ", said.Take(2)));
                Me.Energy = Me.MaxEnergy; decimal full = Me.Energy;
                W.Cycle += Fire.SpreadAfter + 10; Fire.Update();
                Expect(Me.Energy < full, $"the fire didn't hurt the one standing in it ({Me.Energy} of {full}, in the burning room {start.Architects.Contains(Me)})");
                var next = start.Objects.OfType<Door>().First(d => d.DestinationRoom?.Structure == s).DestinationRoom;
                Expect(Fire.Burning(next) || Fire.BurntOut(next), "the fire didn't spread through the door");
                Put(Me, null);
                for (int i = 0; i < 12 && !s.Burned; i++)
                {
                    W.Cycle += Fire.BurnCycles; Fire.Update();
                    foreach (var r in s.Rooms.Where(r => !Fire.Burning(r) && !Fire.BurntOut(r)).ToList()) Fire.Light(null, r, false);   // (rooms no door reaches)
                }
                Expect(s.Burned, "every room burnt but the building isn't razed");
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the raze step didn't finish (state {q.Plan.State})");
                W.Cycle = cycle; Me.Energy = energy; Me.FireSeconds = 0;
                Put(Me, room);
            });

            Test("hold: waves come while you hold; leaving starts it over", () =>
            {
                var s = Building(1, x => !x.Burned);
                Need(s != null, "no building in this district");
                var room = Me.Room; double cycle = W.Cycle;
                var raider = Someone();
                var st = new QuestStep { Objective = "hold", Journal = "Hold it." }.Ent("structure", s).Val("cycles", 120).Val("waves", 2);
                st.Guard("waves", ("count", "2")); st.Obstacles[0].Ents["sender"] = raider.ID;
                var q = MakeQuest(st);
                Put(Me, s.Rooms[0]);
                QuestRuntime.Tick();
                Expect(st.V("in") == "1", "taking the post wasn't noticed");
                Expect(st.Obstacles[0].Live.Count == 2, $"{st.Obstacles[0].Live.Count} raiders in the first wave, wanted 2");
                W.Cycle += 50; QuestRuntime.Tick();
                Expect(st.I("held") >= 50, $"holding didn't count (held {st.V("held")})");
                // leave for real
                Put(Me, null);
                var away = Me.District.DistrictMap.First(b => b != s.Block);
                Me.Block.Architects.Remove(Me); Me.Block = away; away.Architects.Add(Me);
                W.Cycle += 10; QuestRuntime.Tick();
                Expect(st.V("held") == "0", "leaving didn't break the hold");
                Put(Me, s.Rooms[0]);
                for (int i = 0; i < 10 && q.Plan.State == "active"; i++) { W.Cycle += 40; QuestRuntime.Tick(); }
                Expect(q.Plan.State == "done", $"the hold never finished (held {st.V("held")}, state {q.Plan.State})");
                Expect(st.Obstacles[0].V("sent") is string sent && int.Parse(sent) >= 2, "the second wave never came");
                foreach (var a in Game1.LoadedArchitects.Where(a => a.Transient && a.Profession == "raider").ToList()) { a.IsAlive = false; }
                W.Cycle = cycle;
                Put(Me, room);
            });

            Test("mark: handed a banner; dropped in a top room, it's done", () =>
            {
                var s = Building(1);
                Need(s != null, "no building in this district");
                var room = Me.Room;
                var st = new QuestStep { Objective = "mark", Journal = "Plant it." }.Ent("structure", s);
                var q = MakeQuest(st);
                QuestModules.Objective("mark").Begin(StepCtx.For(q, st));
                var banner = st.Ents.TryGetValue("item", out int bid) ? QuestLocate.Live(bid) as Object : null;
                Expect(banner != null && Me.Inventory.Contains(banner), "no banner was handed over");
                var top = MarkObjective.Top(s).First();
                Put(Me, top);
                var said = Run("drop_item", banner);
                Expect(top.Objects.Contains(banner), "dropping it didn't leave it in the room: " + string.Join(" | ", said.Take(2)));
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the mark step didn't finish (state {q.Plan.State})");
                top.Objects.Remove(banner);
                Put(Me, room);
            });

            Test("strip: done when nothing that can be carried is left", () =>
            {
                var s = Building(1);
                Need(s != null, "no building in this district");
                var room = Me.Room;
                Put(Me, s.Rooms[0]);
                s.Rooms[0].Objects.Add(new Object(null, "small chalice", new EntityList<Material>() { W.Metals.First() }, null));
                var st = new QuestStep { Objective = "strip", Journal = "Empty it." }.Ent("structure", s);
                var q = MakeQuest(st);
                QuestRuntime.Tick();
                Expect(q.Plan.State == "active", "a building with things in it counted as stripped");
                var c = StepCtx.For(q, st);
                foreach (var o in StripObjective.Left(c, s)) { foreach (var r in s.Rooms) r.Objects.Remove(o); s.HistoricalObjects.Remove(o); Me.Inventory.Add(o); }
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the strip step didn't finish (state {q.Plan.State}, {StripObjective.Left(c, s).Count} left)");
                Put(Me, room);
            });

            Test("offer: a quest's offering at an altar comes back divine", () =>
            {
                var room = Me.Room; Put(Me, null);
                var altar = new Object(null, "altar", new EntityList<Material>() { W.Stones[0] }, null);
                Me.Block.Objects.Add(altar); altar.Block = Me.Block;
                var st = new QuestStep { Objective = "offer", Journal = "Offer it." }.Ent("place", Me.Location);
                var q = MakeQuest(st);
                var cup = Item("small chalice", W.Metals.First());
                var said = Run("give_item", cup, altar);
                Expect(st.V("converted") == cup.ID.ToString(), "the offering wasn't made divine: " + string.Join(" | ", said.Take(3)));
                Expect(cup.Materials.Contains(W.Prismite) || cup.Materials.Contains(W.Shadesteel), "it isn't prismite or shadesteel");
                foreach (var b in new[] { Me.Block }) b.Objects.Remove(cup);
                Me.Room?.Objects.Remove(cup);
                if (!Me.Inventory.Contains(cup))
                {
                    Me.Inventory.Add(cup);
                }
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the offer step didn't finish (state {q.Plan.State})");
                Me.Block.Objects.Remove(altar); Me.Inventory.Remove(cup);
                Put(Me, room);
            });

            Test("craft and gather: the ore, then the bar", () =>
            {
                var g = new QuestStep { Objective = "gather", Journal = "Ore." }.Val("type", "ore").Val("count", 2).Ent("place", Me.Location);
                var q = MakeQuest(g);
                QuestModules.Objective("gather").Begin(StepCtx.For(q, g));
                QuestRuntime.Tick();
                Expect(q.Plan.State == "active", "gathering finished with no ore");
                var ores = new[] { Item("ore", W.Metals.First()), Item("ore", W.Metals.First()) };
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"two ore didn't finish the gather step (state {q.Plan.State})");
                Need(_game != null && Game1.Recipes.Any(r => r.Item1 == "bar"), "no game instance or bar recipe");
                var c = new QuestStep { Objective = "craft", Journal = "A bar." }.Val("type", "bar");
                var q2 = MakeQuest(c);
                var made = _game.CraftShared(Me, Game1.Recipes.FindIndex(r => r.Item1 == "bar"), ores.ToList());
                Expect(made != null && made.Type == "bar", "crafting the bar failed");
                QuestRuntime.Tick();
                Expect(q2.Plan.State == "done", $"the craft step didn't finish (state {q2.Plan.State})");
                Me.Inventory.Remove(made);
            });

            Test("documents: a found note starts its quest when read; recoverdoc needs reading", () =>
            {
                var npc = Someone();
                var letter = new Object("A Letter Left Behind", "scroll", new EntityList<Material>() { W.Cloths[0] }, npc);
                Me.Inventory.Add(letter);
                var st = new QuestStep { Objective = "talk", Say = "The letter asks you to find its writer.", Journal = "Find the writer." }.Ent("who", npc);
                var q = MakeQuest(st, npc);
                q.Plan.State = "waiting"; q.Plan.Current = -1; st.State = "pending";
                q.Plan.HookId = letter.ID; q.Plan.HookModule = "document"; letter.AssociatedQuest = q;
                Expect(!q.Obsolete().Item1, "a note in the player's hands counts as lost");
                Run("read_object", letter);
                Expect(q.Plan.State == "active", "reading the note didn't start its quest");
                QuestRuntime.Fail(q, "unit test");
                var doc = new Object("The Ledger", "book", new EntityList<Material>() { W.Cloths[0] }, npc);
                Me.Inventory.Add(doc);
                var rd = new QuestStep { Objective = "recoverdoc", Journal = "Read it." }.Ent("item", doc);
                var q2 = MakeQuest(rd);
                QuestRuntime.Tick();
                Expect(q2.Plan.State == "active", "holding the document finished it without reading");
                Run("read_object", doc);
                QuestRuntime.Tick();
                Expect(q2.Plan.State == "done", $"reading the document didn't finish the step (state {q2.Plan.State})");
                Me.Inventory.Remove(letter); Me.Inventory.Remove(doc);
            });

            Test("gatekeeper: blocks the door; comply, go in, and get it all back after", () =>
            {
                var s = Building(1, x => x.Block != null);
                Need(s != null, "no building in this district");
                var room = Me.Room;
                Put(Me, null);
                Me.Room = null; Me.Block.Architects.Remove(Me); Me.Block = s.Block; s.Block.Architects.Add(Me);
                var prize = new Object(null, "small chalice", new EntityList<Material>() { W.Metals.First() }, null);
                s.Rooms[0].Objects.Add(prize); prize.Room = s.Rooms[0]; prize.Block = s.Block;
                var st = new QuestStep { Objective = "recover", Journal = "Get it." }.Ent("item", prize);
                st.Guard("gatekeeper", ("demand", "weapons"), ("plus", "2"));
                var q = MakeQuest(st);
                var c = StepCtx.For(q, st); var o = st.Obstacles[0];
                QuestModules.Obstacle("gatekeeper").Spawn(c, o, s.Block.District);
                var k = Gatekeeper.Keeper(o);
                Expect(k != null && k.Level >= Me.Level + 2, $"no keeper, or not strong (level {k?.Level} vs {Me.Level})");
                var blade = Item("dagger", W.Metals.First()); blade.IsWeapon = true;
                Persuasion.Waiting.Clear();
                QuestRuntime.Tick();
                Expect(Persuasion.Waiting.TryGetValue(Me.ID, out var p) && p.Mode == "gate", "the keeper's price wasn't put to the player");
                Me.Enter(s, false);
                Expect(Me.Room == null, "walked past the keeper without paying");
                Persuasion.ResolveConfront(Me.ID, "demand");
                Expect(o.V("passed") == "1" && !Me.Inventory.Contains(blade), "complying didn't take the weapon and let them pass");
                Me.CooldownCycles = 0; Me.CombatCycles = 0;
                Me.Enter(s, false);
                Expect(Me.Room?.Structure == s, "complied, but still can't go in");
                s.Rooms[0].Objects.Remove(prize); Me.Inventory.Add(prize);
                QuestRuntime.Tick();
                Expect(q.Plan.State == "done", $"the step didn't finish (state {q.Plan.State})");
                Expect(Me.Inventory.Contains(blade), "the weapon wasn't given back after");
                k.IsAlive = false;
                Me.Inventory.Remove(prize); Me.Inventory.Remove(blade);
                Put(Me, room);
            });

            Test("locked door: reinforced, and the key on the guard outside opens it", () =>
            {
                var s = Building(1, x => x.Block != null && !x.Reinforced);
                Need(s != null, "no building in this district");
                var room = Me.Room;
                Put(Me, null); Me.Block.Architects.Remove(Me); Me.Block = s.Block; s.Block.Architects.Add(Me);
                var prize = new Object(null, "small chalice", new EntityList<Material>() { W.Metals.First() }, null);
                s.Rooms[0].Objects.Add(prize); prize.Room = s.Rooms[0]; prize.Block = s.Block;
                var st = new QuestStep { Objective = "recover", Journal = "Get it." }.Ent("item", prize);
                st.Guard("lockeddoor");
                var q = MakeQuest(st);
                var o = st.Obstacles[0];
                QuestModules.Obstacle("lockeddoor").Spawn(StepCtx.For(q, st), o, s.Block.District);
                Expect(s.Reinforced, "the building wasn't locked");
                var keeper = o.Live.Select(QuestLocate.Live).OfType<Architect>().FirstOrDefault();
                var key = keeper?.Inventory.FirstOrDefault(x => x.Type == "key");
                Expect(key != null && keeper.Block == s.Block && keeper.Room == null, "no keyholder outside");
                Me.Enter(s, false);
                Expect(Me.Room == null, "went through a locked door");
                keeper.Inventory.Remove(key); Me.Inventory.Add(key);
                Me.CooldownCycles = 0; Me.CombatCycles = 0;
                Me.Enter(s, false);
                Expect(!s.Reinforced && Me.Room?.Structure == s, "the key didn't open it");
                QuestRuntime.Fail(q, "unit test");
                keeper.IsAlive = false; Me.Inventory.Remove(key); s.Rooms[0].Objects.Remove(prize);
                Put(Me, room);
            });

            Test("interloper: a rival crew makes for the objective and takes it; unloading drops it", () =>
            {
                var d = Me.District;
                var target = d.DistrictMap[24];
                var prize = new Object(null, "small chalice", new EntityList<Material>() { W.Metals.First() }, null);
                target.Objects.Add(prize); prize.Block = target;
                var st = new QuestStep { Objective = "recover", Journal = "Get it first." }.Ent("item", prize);
                st.Guard("interloper", ("count", "2"));
                var q = MakeQuest(st);
                var o = st.Obstacles[0]; var c = StepCtx.For(q, st);
                var room = Me.Room; var block = Me.Block;
                var hide = d.Location.AllStructures.Where(s => s?.Block?.District == d && s.Block != target && s.Rooms.Count > 0).OrderBy(s => s.ID).FirstOrDefault();
                Need(hide != null, "no building to keep out of the way in");
                Put(Me, null); Me.Block.Architects.Remove(Me); Me.Block = hide.Block; Put(Me, hide.Rooms[0]);
                QuestModules.Obstacle("interloper").Spawn(c, o, d);
                var lead = o.Live.Select(QuestLocate.Live).OfType<Architect>().First();
                for (int i = 0; i < 20 && o.V("got") != "1"; i++) { o.Vals["next"] = "0"; foreach (var a in o.Live.Select(QuestLocate.Live).OfType<Architect>()) { a.Task = ""; a.TargetArchitect = null; } QuestModules.Obstacle("interloper").Tick(c, o); }
                Expect(o.V("got") == "1" && lead.Inventory.Contains(prize), $"the crew never took it (lead at block {d.DistrictMap.IndexOf(lead.Block)})");
                Expect(st.Ents.TryGetValue("holder", out int hid) && hid == lead.ID, "the step doesn't know who has it now");
                QuestModules.Obstacle("interloper").Despawn(c, o);
                Expect(!lead.Inventory.Contains(prize) && (lead.Block?.Objects.Contains(prize) ?? false), "the prize left with the crew instead of being dropped");
                QuestRuntime.Fail(q, "unit test");
                lead.Block?.Objects.Remove(prize);
                foreach (var a in Game1.LoadedArchitects.Where(a => a.Transient && a.Profession == "mercenary").ToList()) a.IsAlive = false;
                Me.Block.Architects.Remove(Me); Me.Block = block; Me.Block.Architects.Add(Me); Put(Me, room);
            });

            Test("beasts and keepers: only where they belong", () =>
            {
                QuestModules.EnsureReady();
                var lair = W.AllLocations.FirstOrDefault(l => l != null && (l.Type == "lair" || l.Type == "tomb" || l.Type == "hoard") && l.AllStructures.Any(s => s.HistoricalObjects.Count > 0));
                var town = W.AllLocations.FirstOrDefault(l => l != null && W.SettlementTypes.Contains(l.Type) && l.AllStructures.Any(s => s.HistoricalObjects.Count > 0));
                Need(lair != null && town != null, "no lair or town with things in it");
                StepCtx At(Location l)
                {
                    var it = l.AllStructures.First(s => s.HistoricalObjects.Count > 0).HistoricalObjects.First();
                    return StepCtx.For(null, new QuestStep { Objective = "recover" }.Ent("item", it));
                }
                Expect(QuestModules.Obstacle("beasts").Fits("recover", At(lair)), $"no beasts in a {lair.Type}");
                Expect(!QuestModules.Obstacle("beasts").Fits("recover", At(town)), $"beasts in a {town.Type}");
                Expect(!QuestModules.Obstacle("gatekeeper").Fits("recover", At(lair)), $"a gatekeeper in a {lair.Type}");
                Expect(QuestModules.Obstacle("gatekeeper").Fits("recover", At(town)), $"no gatekeeper possible in a {town.Type}");
                Expect(!QuestModules.Obstacle("knowingguards").Fits("gather", At(town)) && !QuestModules.Obstacle("traps").Fits("offer", At(town)), "guards on a gathering trip, or traps on an offering");
            });

            Test("quests: every seed either makes a valid first step or says no (info)", () =>
            {
                QuestModules.EnsureReady();
                var res = new List<string>(); var bad = new List<string>();
                foreach (var (id, make) in QuestGen.Seeds)
                {
                    QuestGen.Seeded s = null;
                    try { s = make(W); } catch (Exception ex) { bad.Add($"{id} threw {ex.GetType().Name} @ {Where(ex)}"); continue; }
                    if (s == null)
                    {
                        res.Add(id + ": none");
                        continue;
                    }
                    var m = QuestModules.Objective(s.First.Objective);
                    var why = m?.Validate(StepCtx.For(null, s.First));
                    res.Add($"{id}: {s.First.Objective}{(why != null ? " (INVALID: " + why + ")" : "")}");
                    if (why != null)
                    {
                        bad.Add($"{id}: {why}");
                    }
                }
                Record("quests: seeds this world can make (info)", "INFO", string.Join("; ", res));
                // the facts behind the rarer seeds, so "none" can be told from a bug
                bool Settle(Location l) => l != null && W.SettlementTypes.Contains(l.Type);
                int attacks = W.HistoricalEvents.Count(e => e?.Kind == "genericattack"), attacksOnTowns = W.HistoricalEvents.Count(e => e?.Kind == "genericattack" && Settle(e.Entities.OfType<Location>().FirstOrDefault()));
                int razings = W.HistoricalEvents.Count(e => e?.Kind == "razebuilding"), burnt = W.HistoricalEvents.Count(e => e?.Kind == "razebuilding" && e.Entities.OfType<Structure>().Any(s => s.Burned));
                int letters = W.AllLocations.Where(Settle).SelectMany(l => l.AllStructures).SelectMany(s => s.HistoricalObjects).Count(o => o?.LetterContent != null);
                int towers = W.AllLocations.SelectMany(l => l.AllStructures).Count(s => s?.Type == "watchtower");
                int dark = W.QuestConsoles.Count(o => !o.ConsoleOn), free = W.QuestConsoles.Count(o => !o.ConsoleOn && o.QuestConsoleUsedFor == null && !W.PlotUsed.Contains(o.ID));
                var civs = string.Join(",", W.Civilizations.Where(c => W.DecidedOutcastCivs.Contains(c.Type)).Select(c => c.Type));
                Record("quests: facts behind the seeds (info)", "INFO", $"attacks {attacks} (on towns {attacksOnTowns}); razings {razings} (burnt {burnt}); letters lying in towns {letters}; watchtowers {towers}; consoles dark {dark} (free {free}); outcasts {civs}; spires {W.AllLocations.Count(l => l?.Type == "spire")}; garrisons {W.AllLocations.Count(l => l?.Type == "garrison")}");
                Expect(bad.Count == 0, string.Join("; ", bad));
            });
            Test("realms: module objectives (capture, device, raze, gatekeeper) check out in the creator's validator", () =>
            {
                QuestModules.EnsureReady();
                bool Has(string id) => id is "boss" or "con" or "hall" or "town";
                var ok = new Realms.RealmObjective { Id = "o1", Kind = "capture", Target = "boss", Obstacles = { new Realms.RealmObstacle { Module = "knowingguards", Params = { ["count"] = "3" } } } };
                Expect(RealmQuestBridge.Check(ok, Has).Count == 0, "a good capture objective was refused: " + string.Join("; ", RealmQuestBridge.Check(ok, Has)));
                var dev = new Realms.RealmObjective { Id = "o2", Kind = "repair", Params = { ["device"] = "con" }, Obstacles = { new Realms.RealmObstacle { Module = "pylons" }, new Realms.RealmObstacle { Module = "interloper" } } };
                Expect(RealmQuestBridge.Check(dev, Has).Count == 0, "a good repair objective was refused: " + string.Join("; ", RealmQuestBridge.Check(dev, Has)));
                var raze = new Realms.RealmObjective { Id = "o3", Kind = "raze", Params = { ["structure"] = "hall" }, Obstacles = { new Realms.RealmObstacle { Module = "gatekeeper", Params = { ["demand"] = "toll" } } } };
                Expect(RealmQuestBridge.Check(raze, Has).Count == 0, "a good raze objective was refused: " + string.Join("; ", RealmQuestBridge.Check(raze, Has)));
                var bad = new Realms.RealmObjective { Id = "o4", Kind = "gather", Params = { ["type"] = "ore", ["nonsense"] = "1" }, Obstacles = { new Realms.RealmObstacle { Module = "knowingguards" } } };
                var why = RealmQuestBridge.Check(bad, Has);
                Expect(why.Any(x => x.Contains("nonsense")) && why.Any(x => x.Contains("doesn't make sense")), "a bad gather objective wasn't caught: " + string.Join("; ", why));
            });
        }
    }
}
