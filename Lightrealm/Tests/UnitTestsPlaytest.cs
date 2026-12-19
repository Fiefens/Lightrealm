using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void PlaytestTests()
        {
            Test("playtest: drop on a carried person puts them down (used to crash on the Object cast)", () =>
            {
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                if (Me.Room != null)
                {
                    Me.Block.Architects.Remove(npc);
                    Me.Room.Architects.Add(npc);
                    npc.Room = Me.Room;
                }
                else if (!Me.Block.Architects.Contains(npc))
                {
                    Me.Block.Architects.Add(npc);
                }
                if (!Game1.LoadedArchitects.Contains(npc))
                {
                    Game1.LoadedArchitects.Add(npc);
                }
                npc.PinDistance(Me);   // right beside the player
                var heldMain = Me.MainHeldObject; var heldOff = Me.OffHeldObject;
                Me.MainHeldObject = null; Me.OffHeldObject = null;
                npc.UnconsciousCycles = 200;
                Run("carry", npc);
                foreach (var b in new[] { Me.Block }) { b.Architects.RemoveAll(x => b.ArchitectsToRemove.Contains(x)); b.ArchitectsToRemove.Clear(); }
                if (Me.Room != null)
                {
                    Me.Room.Architects.RemoveAll(x => Me.Room.ArchitectsToRemove.Contains(x));
                    Me.Room.ArchitectsToRemove.Clear();
                }
                Expect(Me.CarryingEntity == npc, "carry didn't pick them up");
                Run("drop_item", npc);
                Expect(Me.CarryingEntity == null, "still carrying after drop");
                var here = Me.Room != null ? Me.Room.Architects : Me.Block.Architects;
                Expect(here.Contains(npc) && npc.Block == Me.Block && npc.Room == Me.Room && npc.District == Me.District, "not placed beside the carrier");
                Me.MainHeldObject = heldMain; Me.OffHeldObject = heldOff;
                npc.UnpinDistance(Me); Me.RemoveDistance(npc);
                here.Remove(npc); Game1.LoadedArchitects.Remove(npc); W.SubjectsToWriteAbout.Remove(npc); npc.Delete();
            });

            Test("playtest: someone carried comes along to another district (not deleted on unload)", () =>
            {
                var here = Me.District; var loc = Me.Location;
                Need(here != null && here.IsLoaded, "player's district not loaded");
                var other = loc.Districts.FirstOrDefault(d => d != here) ?? here;
                var (b0, r0) = (Me.Block, Me.Room);
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                Me.Block.Architects.Remove(npc);
                if (!Game1.LoadedArchitects.Contains(npc))
                {
                    Game1.LoadedArchitects.Add(npc);
                }
                npc.UnconsciousCycles = 99999;
                Me.CarryingEntity = npc;   // as the carry command leaves it: on no block list
                try
                {
                    here.Unload();
                    Expect(W.EntityLedger.ContainsKey(npc.ID), "the carried person was deleted with the old district");
                    Me.Location = loc; Me.District = other;
                    other.Load();
                    Expect(Game1.LoadedArchitects.Contains(npc) && npc.District == other && npc.Block != null && npc.Block.District == other,
                        $"not loaded with the carrier (loaded {Game1.LoadedArchitects.Contains(npc)}, district {npc.District?.Name}, block {npc.Block?.ID})");
                    Expect(!other.DistrictArchitects.Contains(npc) && !here.DistrictArchitects.Contains(npc), "filed as a resident while carried");
                    Me.Block = other.DistrictMap[24]; Me.Room = null; Me.Block.Architects.Add(Me);
                    Run("drop_item", npc);
                    Expect(Me.CarryingEntity == null && Me.Block.Architects.Contains(npc) && npc.District == other, "not put down in the new district");
                }
                finally
                {
                    Me.CarryingEntity = null;
                    if (other.IsLoaded)
                    {
                        other.Unload();
                    }
                    W.SubjectsToWriteAbout.Remove(npc); if (W.EntityLedger.ContainsKey(npc.ID)) npc.Delete();
                    Me.Location = loc; Me.District = here;
                    here.Load();
                    Me.Block = b0; Me.Room = r0;
                    if (r0 != null)
                    {
                        if (!r0.Architects.Contains(Me))
                        {
                            r0.Architects.Add(Me);
                        }
                    }
                    else if (b0 != null && !b0.Architects.Contains(Me))
                    {
                        b0.Architects.Add(Me);
                    }
                    Game1.LastLoadedDistrict = here;
                }
            });

            if (System.Environment.GetEnvironmentVariable("LIGHTREALM_BLOAT") == "1")
            {
                Test("playtest: save bloat - what grows over repeated district visits (info)", () =>
            {
                var here = Me.District; var (b0, r0) = (Me.Block, Me.Room);
                var places = W.AllLocations.Where(l => l.Districts.Count > 0).GroupBy(l => l.Type).Select(g => g.First().Districts[0]).Take(12).ToList();
                Dictionary<string, int> Snap()
                {
                    var d = W.EntityLedger.Values.GroupBy(e => e?.GetType().Name ?? "(null)").ToDictionary(g => "ledger " + g.Key, g => g.Count());
                    foreach (var g in W.EntityLedger.Values.OfType<Object>().GroupBy(o => "obj " + o.Type + (o.Owner != null ? " (owned)" : "") + (o.Block == null && o.Room == null ? " (nowhere)" : ""))) d[g.Key] = g.Count();
                    foreach (var g in W.EntityLedger.Values.OfType<Architect>().GroupBy(x => "arch " + x.Profession + (x.IsAlive ? "" : " (dead)"))) d[g.Key] = g.Count();
                    d["historical events"] = W.HistoricalEvents.Count;
                    d["historical architects"] = W.AllHistoricalArchitects.Count;
                    d["temp ledger"] = Game1.TemporaryEntityLedger.Count;
                    d["subjects to write about"] = W.SubjectsToWriteAbout.Count;
                    foreach (var f in typeof(World).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                        if (f.GetValue(W) is System.Collections.ICollection c)
                        {
                            d["world." + f.Name] = c.Count;
                        }
                    foreach (var p in typeof(World).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                        if (p.GetIndexParameters().Length == 0)
                        {
                            try { if (p.GetValue(W) is System.Collections.ICollection c) d["world." + p.Name] = c.Count; } catch { }
                        }
                    return d;
                }
                here.Unload();
                try {
                foreach (var d in places) { d.Load(); d.Unload(); }   // first visit builds things once
                var before = Snap();
                for (int round = 0; round < 5; round++) foreach (var d in places) { d.Load(); d.Unload(); }
                var after = Snap();
                var grew = after.Where(kv => kv.Value - before.GetValueOrDefault(kv.Key) != 0)
                    .OrderByDescending(kv => kv.Value - before.GetValueOrDefault(kv.Key))
                    .Select(kv => $"{kv.Key} {before.GetValueOrDefault(kv.Key)}->{kv.Value}");
                Record("playtest: bloat (info)", "INFO", $"5 rounds over {places.Count} districts: " + string.Join("; ", grew.Take(40)));
                int growth = after.GetValueOrDefault("world.EntityLedger") - before.GetValueOrDefault("world.EntityLedger");
                Expect(growth < 300, $"the ledger grew by {growth} over 5 rounds of the same visits (respawned guardians/animals kept?)");
                int names = after.GetValueOrDefault("world.UniqueNameCatalogue") - before.GetValueOrDefault("world.UniqueNameCatalogue");
                Expect(names < 100, $"the name catalogue grew by {names}");
                } finally {
                here.Load(); Game1.LastLoadedDistrict = here;
                Me.Block = b0; Me.Room = r0; Me.District = here; Me.Location = here.Location;
                if (r0 != null)
                {
                    if (!r0.Architects.Contains(Me))
                    {
                        r0.Architects.Add(Me);
                    }
                }
                else if (!b0.Architects.Contains(Me))
                {
                    b0.Architects.Add(Me);
                }
                }
            });
            }

            Test("playtest: menu row (Return/Paths) is centred", () =>
            {
                int n = 2;
                int left = Game1.MenuRowX(0), right = Game1.MenuRowX(n - 1) + 212;
                Expect(System.Math.Abs((left + right) / 2 - 1280) <= 1, $"row {left}..{right} isn't centred on 1280");
                Expect(PathScreen.OpenButton.X == Game1.MenuRowX(1), "buttons not on the row");
            });

            Test("playtest: taking from a container goes to the bag, not an empty hand", () =>
            {
                Need(W.GamePlayerAssociation.ActiveParty.Architects.Contains(Me), "player not in the active party");
                Me.MainHeldObject = null; Me.OffHeldObject = null;
                var potion = new Object(null, "dagger", new EntityList<Material>() { W.Metals[0] }, null);
                Game1.StowTakenItem(Me, potion);
                Expect(Me.MainHeldObject == null && Me.OffHeldObject == null && Me.Inventory.Contains(potion), "went into a hand");
                Me.Inventory.Remove(potion);
            });

            Test("playtest: constructs feel no pain", () =>
            {
                var race = W.ConstructRaces.FirstOrDefault();
                Need(race != null, "no construct race");
                var c = new Architect("", "male", race, 20, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 1, false);
                c.Pain = 500;
                c.UpdateSelfActionsAndSuch();
                Expect(c.Pain == 0 && c.UnconsciousCycles == 0, $"pain {c.Pain}, unconscious {c.UnconsciousCycles}");
                foreach (var x in Game1.LoadedArchitects.ToList()) if (x != null && x.ArchitectsForOpinions.Contains(c)) x.RemoveOpinion(c);
                c.Room?.Architects.Remove(c); c.Block?.Architects.Remove(c); W.SubjectsToWriteAbout.Remove(c); c.Delete();
            });

            Test("playtest: void - devouring yourself says so; entering needs 50 energy", () =>
            {
                Me.PathOfVoidLevel = 8;
                try
                {
                    Expect(!PathVoid.Devour(Me, Me), "devoured self");
                    Expect(PathVoid.EnterMinEnergy == 50, "threshold changed");
                }
                finally { Me.PathOfVoidLevel = 0; }
            });

            // second batch
            Test("playtest: an unconscious NPC on the ground doesn't stand straight back up (void disgorge)", () =>
            {
                var npc = Game1.LoadedArchitects.FirstOrDefault(x => x != null && x.IsAlive && x.Block != null && x.CanStand() && !x.Bound
                    && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(x) && !TimeFreeze.IsFrozen(x) && !x.IsIllusion);
                Need(npc != null, "no loaded NPC that can stand");
                bool ground = npc.OnGround; int uncon = npc.UnconsciousCycles; int cd = npc.CooldownCycles;
                try
                {
                    npc.OnGround = true; npc.UnconsciousCycles = 200;
                    npc.UpdateSelfActionsAndSuch();
                    Expect(npc.OnGround, "stood up while unconscious");
                    npc.UnconsciousCycles = 0;
                    npc.UpdateSelfActionsAndSuch();
                    Expect(!npc.OnGround, $"never got up once awake (can stand {npc.CanStand()})");
                }
                finally { npc.OnGround = ground; npc.UnconsciousCycles = uncon; npc.CooldownCycles = cd; }
            });

            Test("playtest: phylactery can bind to an item in the bag, not only a held one", () =>
            {
                int lv = Me.PathOfSoulLevel; decimal e0 = Me.Energy;
                var o = new Object(null, "dagger", new EntityList<Material>() { W.Metals[0] }, null);
                Me.Inventory.Add(o);
                try
                {
                    Me.PathOfSoulLevel = 8; Me.Energy = 100; PathSoul.BreakBond(Me, PathSoul.Phylactery(Me)); Me.PhylacteryMade = false;
                    Expect(PathSoul.Bind(Me, o) && Me.PhylacteryId == o.ID && o.PhylacteryOf == Me.ID, "couldn't bind a bag item");
                    Expect(Game1.RecognizedCommands["phylactery"].Item2[0] == "inventory", "the target list is still held items only");
                    // "Are you forgetting something?"
                    Expect(PathSoul.LeftBehind(Me) == null, "blocked while carrying the phylactery");
                    Me.Inventory.Remove(o);
                    var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                    o.Room = Me.Room; o.Block = Me.Room == null ? Me.Block : null; floor.Add(o);
                    try
                    {
                        Expect(PathSoul.LeftBehind(Me) == o, "a phylactery left on the floor didn't stop the party leaving");
                        Expect(PathSoul.BlockLeaving(Me), "BlockLeaving let them go");
                    }
                    finally { floor.Remove(o); o.Room = null; o.Block = null; Me.Inventory.Add(o); }
                }
                finally { PathSoul.BreakBond(Me, o); Me.PhylacteryMade = false; Me.Inventory.Remove(o); Me.PathOfSoulLevel = lv; Me.Energy = e0; Me.CooldownCycles = 0; }
            });

            Test("playtest: a book bound to a weapon still reads, draws as an item, and holds as the weapon", () =>
            {
                var skill = W.AllSkills.FirstOrDefault();
                Need(skill != null, "no skills");
                var book = new Object(null, "skill scroll", new EntityList<Material>() { W.Glass }, null) { SpecialKnowledge = skill };
                var sword = new Object(null, "longsword", new EntityList<Material>() { W.Metals[0] }, null);
                var known = Me.SkillsKnown.ToList(); bool studied = Me.StudiedSkillThisLocation;
                Me.Inventory.Add(book); Me.Inventory.Add(sword);
                MultiObject bound = null;
                try
                {
                    Run("bind", book, sword);
                    bound = Me.Inventory.OfType<MultiObject>().FirstOrDefault(m => m.BoundObjects.Contains(book));
                    Need(bound != null, "bind made nothing");
                    Expect(MultiObject.HasWriting(bound) && bound.ReadableParts().Contains(book), "the bound object has nothing to read");
                    Expect(Game1.ItemIndex.ContainsKey(MultiObject.SpriteType(bound)), $"no item art for '{bound.Type}' ({MultiObject.SpriteType(bound)})");
                    Expect(Rig.RigSeq.WeaponFor(bound.Type) == "longsword", $"held as '{Rig.RigSeq.WeaponFor(bound.Type)}'");
                    Me.SkillsKnown.Remove(skill); Me.StudiedSkillThisLocation = false; Me.CooldownCycles = 0;
                    Run("read_object", bound);
                    Expect(Me.SkillsKnown.Contains(skill), "reading the bound object didn't read the scroll");
                    Expect(!Me.Inventory.Contains(book) && Me.Inventory.Contains(bound), "reading left the part loose in the bag");
                }
                finally
                {
                    if (bound != null)
                    {
                        Me.Inventory.Remove(bound);
                    }
                    Me.Inventory.Remove(book); Me.Inventory.Remove(sword);
                    Me.SkillsKnown.Clear(); Me.SkillsKnown.AddRange(known); Me.StudiedSkillThisLocation = studied; Me.CooldownCycles = 0;
                }
            });

            Test("playtest: a travel-event location is not a clearing (no camp)", () =>
            {
                var c = W.AllLocations.FirstOrDefault(Clearings.Is);
                Need(c != null, "no clearing in this world");
                int camp = c.ClearingCamp;
                try
                {
                    c.ClearingCamp = Clearings.NotAClearing;
                    Expect(!Clearings.Is(c), "an event-marked location still counts as a clearing");
                }
                finally { c.ClearingCamp = camp; }
                Expect(Clearings.Is(c), "a real clearing stopped counting");
            });

            Test("playtest: blind - abilities aren't refused, throwing / shoving still are", () =>
            {
                var npc = OtherLoaded();
                Need(npc != null, "no one else loaded");
                int bl = Me.BlindCycles, cd = Me.CooldownCycles;
                try
                {
                    Me.BlindCycles = 200; Me.CooldownCycles = 0;
                    Expect(Said(Run("shove", npc), "throw or shove"), "shoving while blind wasn't refused");
                    Me.CooldownCycles = 0;
                    Expect(!Said(Run("fortify_everything"), "throw or shove"), "an ability was refused for blindness");
                }
                finally { Me.BlindCycles = bl; Me.CooldownCycles = cd; }
            });

            Test("playtest: the travel warning ignores isofractals (peaceful) unless the party stole from them", () =>
            {
                var d = W.AllLocations.SelectMany(l => l.Districts).FirstOrDefault(dd => dd.DistrictArchitects.Any(a => a != null && a.IsAlive && !a.Bound && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a)));
                Need(d != null, "no district with residents");
                var loc = d.Location;
                var npc = d.DistrictArchitects.First(a => a != null && a.IsAlive && !a.Bound && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a));
                var race = npc.Race; int lv = npc.Level; bool thief = Me.IsofractalThief; var tags = npc.OppositionTags.ToList();
                try
                {
                    npc.Race = W.GetRace("isofractal"); npc.Level = 99; Me.IsofractalThief = false; if (!npc.OppositionTags.Contains("intruders")) npc.OppositionTags.Add("intruders");   // (only those who would fight count)
                    Expect(Threat.LocationLevel(loc) < 99, "a peaceful isofractal set the place's level");
                    Me.IsofractalThief = true;
                    Expect(Threat.LocationLevel(loc) == 99, "a robbed isofractal didn't count");
                }
                finally { npc.Race = race; npc.Level = lv; Me.IsofractalThief = thief; npc.OppositionTags.Clear(); npc.OppositionTags.AddRange(tags); }
            });

            Test("playtest: a Time mark lapses after 12 s and is cleared (the party is told)", () =>
            {
                int lvl = Me.PathOfTimeLevel; double mc = Me.TimeMarkCycle; var tm = Me.TimeMark;
                try
                {
                    Me.PathOfTimeLevel = 4;
                    Me.TimeMark = (Me.Location, Me.District, Me.Block, Me.Structure, Me.Room);
                    Me.TimeMarkCycle = PathDaily.Now(Me) - 100;
                    PathTime.Tick(Me);
                    Expect(Me.TimeMarkCycle >= 0, "lapsed early");
                    Me.TimeMarkCycle = PathDaily.Now(Me) - PathTime.MarkCycles - 1;
                    PathTime.Tick(Me);
                    Expect(Me.TimeMarkCycle < 0, "the mark didn't lapse");
                }
                finally { Me.PathOfTimeLevel = lvl; Me.TimeMarkCycle = mc; Me.TimeMark = tm; }
            });
                    // void projectiles end to end
            // Game1.HandleThrownObjects at a void owner is swallowed
            Test("playtest: void - a thrown knife and a spectral bolt are swallowed in flight, then ejected back and land", () =>
            {
                var npc = OtherLoaded();
                var (nb, nr) = (npc.Block, npc.Room);
                int lv = Me.PathOfVoidLevel; decimal e0 = Me.Energy, ne0 = npc.Energy; int cd0 = Me.CooldownCycles;
                var myParts = Me.BodyParts.Select(bp => (bp, bp.Integrity)).ToList();
                var theirParts = npc.BodyParts.Select(bp => (bp, bp.Integrity)).ToList();
                var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                var here = Me.Room != null ? Me.Room.Architects : Me.Block.Architects;
                var made = new List<Object>();
                void Heal() { foreach (var (bp, i) in myParts) bp.Integrity = i; foreach (var (bp, i) in theirParts) bp.Integrity = i; Me.Energy = 100; npc.Energy = ne0; }
                // throws one at Me until the void takes it (or 80 tries); true when swallowed
                bool ThrowUntilEaten(System.Func<Object> make)
                {
                    for (int i = 0; i < 80; i++)
                    {
                        var o = make(); made.Add(o);
                        o.Thrower = npc; o.AirborneTarget = Me.BodyParts[0]; o.AirborneCyclesToHitTarget = 0; o.AirbornePower = 1;
                        o.Room = Me.Room; o.Block = Me.Room == null ? Me.Block : null;
                        floor.Add(o);
                        Game1.HandleThrownObjects(floor, here, Me.Block, Me.Room);
                        Heal();
                        if (Me.VoidItems.Contains(o) || Me.VoidOrder.Count > 0)
                        {
                            return true;
                        }
                        floor.Remove(o);
                    }
                    return false;
                }
                // flies the ejected thing until it lands (at most 20 passes)
                void Fly(System.Func<bool> landed) { for (int i = 0; i < 20 && !landed(); i++) Game1.HandleThrownObjects(floor, here, Me.Block, Me.Room); }
                try
                {
                    if (npc.Block != Me.Block || npc.Room != Me.Room)
                    {
                        PathTime.MoveTo(npc, Me.Block, Me.Room);
                    }
                    Me.PinDistance(npc);
                    Me.PathOfVoidLevel = 4; Me.Energy = 100;
                    Need(PathVoid.Open(Me), "couldn't open a void");

                    // a thrown knife
                    Expect(ThrowUntilEaten(() => Item("knife")), "80 knives thrown and the void never swallowed one");
                    var knife = Me.VoidItems.LastOrDefault();
                    Expect(knife != null && !floor.Contains(knife) && knife.AirborneTarget == null && Me.VoidOrder.Contains(Loc.En("path_void.item") + knife.ID), "the swallowed knife isn't held by the void");
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    var said = Run("eject", npc);
                    Expect(Said(said, "spits") && knife.Thrower == Me && knife.VoidEjected && floor.Contains(knife) && knife.AirborneTarget is Object kt && kt.Creator == npc,
                        "the knife wasn't spat back at the thrower");
                    Fly(() => knife.AirborneTarget == null || !floor.Contains(knife));
                    Expect(knife.AirborneTarget == null || !floor.Contains(knife), "the ejected knife never landed");
                    floor.Remove(knife);

                    // a conjured spectral bolt
                    Heal(); Me.VoidOrder.Clear(); Me.VoidCharges.Clear(); Me.VoidItems.Clear();
                    Expect(ThrowUntilEaten(() => new Object(null, "bolt", new EntityList<Material>() { W.Spectre }, npc)), "80 spectral bolts and the void never swallowed one");
                    Expect(Me.VoidCharges.Contains("ability:fire_spectral_bolt"), $"stored as [{string.Join(", ", Me.VoidOrder)}], not a spectral bolt charge");
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    int before = floor.Count;
                    said = Run("eject", npc);
                    var bolt = floor.OfType<Object>().LastOrDefault(o => o.Type == "bolt" && o.Thrower == Me);
                    Expect(Said(said, "spits") && bolt != null && bolt.AirborneTarget == npc && !Me.VoidCharges.Any(), "the bolt wasn't spat back as Me's");
                    Fly(() => bolt.AirborneTarget == null || !floor.Contains(bolt));
                    Expect(bolt.AirborneTarget == null || !floor.Contains(bolt), "the ejected bolt never landed");
                    Expect(Me.Energy == 100 - PathVoid.EjectCost, $"energy {Me.Energy} (the eject alone should cost)");
                }
                finally
                {
                    Me.UnpinDistance(npc);
                    floor.RemoveMissing();   // (an earlier test may have deleted something lying here)
                    foreach (var o in made) floor.Remove(o);
                    foreach (var o in floor.Where(o => o != null && o.Thrower == Me && o.Type == "bolt").ToList()) floor.Remove(o);
                    ClearVoid(Me); Heal();
                    PathTime.MoveTo(npc, nb, nr);
                    Me.PathOfVoidLevel = lv; Me.Energy = e0; Me.CooldownCycles = cd0;
                }
            });

            Test("playtest: a surrendered foe struck again fights back (cornered: won't yield or flee again)", () =>
            {
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                if (!Game1.LoadedArchitects.Contains(npc))
                {
                    Game1.LoadedArchitects.Add(npc);
                }
                var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                floor.RemoveMissing();
                var floor0 = floor.ToList();
                try
                {
                    Surrender.Yield(npc, Me);
                    Expect(npc.ArchitectsWhoISurrenderedTo.Contains(Me) && Me.ArchitectsWhoSurrenderedToMe.Contains(npc), "didn't yield");
                    Surrender.StruckAfterYield(Me, npc);
                    Expect(!npc.ArchitectsWhoISurrenderedTo.Contains(Me) && !Me.ArchitectsWhoSurrenderedToMe.Contains(npc), "the surrender still stands");
                    Expect(npc.TargetArchitect == Me && npc.Task == "killtarget" && npc.CombatCycles > 0, $"not fighting back (task {npc.Task}, target {npc.TargetArchitect?.Name})");
                    Expect(npc.Brain?.Cornered == true && CombatBrain.Morale(npc) == "hold", "not cornered");
                    Expect(Surrender.DemandChance(Me, npc) == 0 && !Surrender.WouldConsider(npc), "would yield again");
                    // someone who never yielded: nothing changes
                    var other = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                    Surrender.StruckAfterYield(Me, other);
                    Expect(other.Brain?.Cornered != true && other.TargetArchitect == null, "a foe who never yielded was changed");
                    Me.Block.Architects.Remove(other); other.Delete();
                }
                finally
                {
                    foreach (var o in floor.Where(o => !floor0.Contains(o)).ToList()) floor.Remove(o);
                    Me.ArchitectsWhoSurrenderedToMe.Remove(npc);
                    Me.Block.Architects.Remove(npc); Game1.LoadedArchitects.Remove(npc); W.SubjectsToWriteAbout.Remove(npc); npc.Delete();
                }
            });

            Test("playtest: someone carried who wakes up wriggles free and is put down", () =>
            {
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                Me.Block.Architects.Remove(npc);
                if (!Game1.LoadedArchitects.Contains(npc))
                {
                    Game1.LoadedArchitects.Add(npc);
                }
                var c0 = Me.CarryingEntity;
                try
                {
                    Me.CarryingEntity = npc;   // as carry leaves it: on no block list
                    npc.UnconsciousCycles = 0;
                    CommandProcessor.WakeWhileCarried(npc);
                    var here = Me.Room != null ? Me.Room.Architects : Me.Block.Architects;
                    Expect(Me.CarryingEntity == null && here.Contains(npc) && npc.Block == Me.Block && npc.Room == Me.Room, "still carried / not put down beside the carrier");
                }
                finally
                {
                    Me.CarryingEntity = c0;
                    (Me.Room != null ? Me.Room.Architects : Me.Block.Architects).Remove(npc);
                    Game1.LoadedArchitects.Remove(npc); W.SubjectsToWriteAbout.Remove(npc); npc.Delete();
                }
            });

            Test("playtest: arena books read out their text; every potion kind is stocked", () =>
            {
                var books = ArenaBooks.Make(W).ToList();
                Expect(books.Count == ArenaBooks.Books.Length && books.Any(b => b.Name == Loc.En("arena_books.a_primer_on_potions")), "no potion book");
                var pots = ArenaBooks.Potions(W, 2).ToList();
                Expect(Potion.Kinds.All(k => pots.Count(o => o.Type == k) == 2), "not every potion kind stocked");
                var book = books[0];
                Me.Inventory.Add(book);
                try
                {
                    var said = Run("read_object", book);
                    Expect(Said(said, "Tab and click"), "reading the potion book didn't show its text: " + string.Join(" | ", said));
                }
                finally { Me.Inventory.Remove(book); }
            });

            Test("playtest: a following party member keeps up, fights who's after the party, and modes cycle", () =>
            {
                var party = W.GamePlayerAssociation.ActiveParty.Architects;
                var other = Me.District.DistrictMap.FirstOrDefault(b => b != null && b != Me.Block);
                Need(other != null, "no second block");
                var pal = new Architect("", "female", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, other, "", 2, false);
                var foe = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                foreach (var x in new[] { pal, foe }) if (!Game1.LoadedArchitects.Contains(x)) Game1.LoadedArchitects.Add(x);
                if (Me.Room != null)
                {
                    Me.Block.Architects.Remove(foe);
                    Me.Room.Architects.Add(foe);
                    foe.Room = Me.Room;
                }
                else if (!Me.Block.Architects.Contains(foe))
                {
                    Me.Block.Architects.Add(foe);
                }
                var turn0 = Game1.MostRecentPartyTurnArchitect;
                try
                {
                    Game1.MostRecentPartyTurnArchitect = Me;
                    PartyFollow.JoinFollowing(pal);
                    Expect(party.Contains(pal) && PartyFollow.Mode(pal) == PartyFollow.Following && !pal.PartyActive, $"joined as {PartyFollow.Mode(pal)}");
                    Expect(PartyFollow.CarriedAlong(pal) && PartyFollow.ReactsAlone(pal), "a follower holds the party back / waits for the player to react");
                    // keeps up with the leader
                    pal.CooldownCycles = 0;
                    PartyFollow.Tick(pal);
                    Expect(pal.Block == Me.Block && pal.Room == Me.Room, "didn't follow to the leader's block / room");
                    // someone here after the party: the follower goes for them
                    foe.Task = "killtarget"; foe.TargetArchitect = Me;
                    var picked = PartyFollow.Target(pal, Me); Expect(picked == foe, $"didn't pick the one hunting the party (picked {picked?.Name}; foe in room {foe.Room?.ID} block {foe.Block?.ID}, pal room {pal.Room?.ID} block {pal.Block?.ID}, me room {Me.Room?.ID} block {Me.Block?.ID}, foe district {foe.District?.ID} pal {pal.District?.ID})");
                    pal.CooldownCycles = 0;
                    var att = PartyFollow.Tick(pal);
                    Expect(pal.TargetArchitect == foe && (att == null || foe.BodyParts.Contains(att.Target)), "not fighting the foe");
                    // the cycle: Following -> Stationary -> Controlled -> Following
                    PartyFollow.Cycle(pal); Expect(PartyFollow.Mode(pal) == PartyFollow.Stationary && !PartyFollow.Applies(pal), $"after one click: {PartyFollow.Mode(pal)}");
                    PartyFollow.Cycle(pal); Expect(PartyFollow.Mode(pal) == PartyFollow.Controlled && pal.PartyActive, $"after two clicks: {PartyFollow.Mode(pal)}");
                    PartyFollow.Cycle(pal); Expect(PartyFollow.Mode(pal) == PartyFollow.Following, $"after three clicks: {PartyFollow.Mode(pal)}");
                    // the last controlled member stays controlled
                    pal.PartyActive = false;
                    PartyFollow.Cycle(Me); Expect(Me.PartyActive, "the only controlled member stopped being controlled");
                }
                finally
                {
                    Game1.MostRecentPartyTurnArchitect = turn0;
                    party.Remove(pal); Me.PartyActive = true;
                    foreach (var x in new[] { pal, foe })
                    {
                        x.Room?.Architects.Remove(x); x.Block?.Architects.Remove(x);
                        Game1.LoadedArchitects.Remove(x); W.SubjectsToWriteAbout.Remove(x); x.Delete();
                    }
                }
            });

            Test("playtest: outcast places are stocked on load (shrines, grove altar, traps, grenades) and don't grow on revisits", () =>
            {
                var here = Me.District; var (b0, r0) = (Me.Block, Me.Room);
                var report = new List<string>();
                int Count(District d, System.Func<Object, bool> f)
                    => d.DistrictMap.Where(b => b != null).Sum(b => b.Objects.Count(f) + b.Objects.Sum(o => o.ContainedObjects.Count(f))
                        + (b.Structures ?? new EntityList<Structure>()).SelectMany(st => st.Rooms).Sum(r => r.Objects.Count(f) + r.Objects.Sum(o => o.ContainedObjects.Count(f))));
                here.Unload();
                try
                {
                    foreach (var type in new[] { "monastery", "preserve", "hoard", "commune" })
                    {
                        var l = W.AllLocations.Where(x => x.Type == type && x.Districts.Count > 0).OrderBy(x => x.ID).FirstOrDefault();
                        if (l == null)
                        {
                            report.Add(type + ": none in this world");
                            continue;
                        }
                        var d = l.Districts[0];
                        d.Load();
                        int potions = Count(d, o => Potion.Is(o) && !Potion.Kinds.Contains(o.Type)), traps = Count(d, Traps.IsTrap), grenades = Count(d, o => o.Type.Contains("grenade")), vines = Count(d, o => o.Type == ExtraPlaces.VineOutfit);
                        d.Unload(); d.Load();
                        int potions2 = Count(d, o => Potion.Is(o) && !Potion.Kinds.Contains(o.Type)), traps2 = Count(d, Traps.IsTrap), grenades2 = Count(d, o => o.Type.Contains("grenade"));
                        report.Add($"{type}: special potions {potions}->{potions2}, traps {traps}->{traps2}, grenades {grenades}->{grenades2}, vine outfits {vines}");
                        if (type == "monastery")
                        {
                            Expect(potions > 0 && potions2 == potions, $"monastery shrines: elixirs {potions}->{potions2}, shrines {Count(d, o => o.Name == ExtraPlaces.ShrineName)}, monastery blocks {d.DistrictMap.Count(b => b?.Structures?.Any(st => st.Type == type) == true)}");
                        }
                        if (type == "preserve")
                        {
                            Expect(potions > 0 && vines >= 1 && potions2 == potions, "no grove altar stock");
                        }
                        if (type == "hoard")
                        {
                            Expect(traps > 0 && traps2 <= traps + 2, "hoard traps missing or growing");
                        }
                        int mostInARoom = d.DistrictMap.Where(b => b != null).SelectMany(b => b.Structures ?? new EntityList<Structure>()).SelectMany(st => st.Rooms).Select(r => r.Objects.Count(o => o.Type.Contains("grenade"))).DefaultIfEmpty(0).Max();
                        if (type == "commune")
                        {
                            Expect(grenades > 0 && mostInARoom <= 14 && traps > 0, $"commune: grenades {grenades}->{grenades2}, most in a room {mostInARoom}, traps {traps}");
                        }
                        if (type == "hoard" || type == "commune")
                        {
                            var trap = d.DistrictMap.Where(b => b != null).SelectMany(b => b.Objects).FirstOrDefault(Traps.IsTrap);
                            var local = d.DistrictArchitects.FirstOrDefault(a => a != null && a.IsAlive && a.Location == l);
                            if (trap != null && local != null)
                            {
                                Expect(ExtraPlaces.KnowsTrap(local, trap) && !ExtraPlaces.KnowsTrap(Me, trap), "a local doesn't know their own trap (or the player does)");
                            }
                        }
                        d.Unload();
                    }
                }
                finally
                {
                    here.Load(); Game1.LastLoadedDistrict = here;
                    Me.Block = b0; Me.Room = r0; Me.District = here; Me.Location = here.Location;
                    if (r0 != null)
                    {
                        if (!r0.Architects.Contains(Me))
                        {
                            r0.Architects.Add(Me);
                        }
                    }
                    else if (!b0.Architects.Contains(Me))
                    {
                        b0.Architects.Add(Me);
                    }
                }
                Record("playtest: outcast places (info)", "INFO", string.Join("; ", report));
            });

            Test("playtest: soft grenades burn / hold; the vine outfit is worn alone (+2 AGI, double Focus casting)", () =>
            {
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                var vines = new Object(null, ExtraPlaces.VineOutfit, new EntityList<Material> { W.Fibers[0] }, null);
                var clothes0 = Me.Clothing.ToList(); int agi0 = Me.Agility;
                try
                {
                    var crowd = new EntityList<Architect>() { npc };
                    Expect(ExtraPlaces.SoftGrenade(new Object(null, "vine grenade", new EntityList<Material> { W.Glass }, null), crowd) && npc.HoldCycles >= 150, "vine grenade didn't hold");
                    Expect(ExtraPlaces.SoftGrenade(new Object(null, "fire grenade", new EntityList<Material> { W.Glass }, null), crowd) && npc.FireSeconds > 0, "fire grenade didn't burn");
                    Expect(!ExtraPlaces.SoftGrenade(new Object(null, "lightning grenade", new EntityList<Material> { W.Glass }, null), crowd), "lightning grenade taken as a soft one");
                    // worn alone
                    Me.Clothing.Clear();
                    Me.Inventory.Add(vines);
                    Run("wear_item", vines);
                    Expect(ExtraPlaces.WearsVines(Me), "couldn't put the vines on");
                    ExtraPlaces.VineTick(Me);
                    Expect(Me.Agility == agi0 + 2, $"agility {Me.Agility} (want {agi0 + 2})");
                    Expect(!Me.DrawsUnderwear, "underwear still drawn under the vines");
                    var shirt = Item("longsleeve shirt");
                    Expect(ExtraPlaces.RefuseWear(Me, new List<Entity> { shirt }), "a shirt went on over the vines");
                    Me.Clothing.Remove(vines); ExtraPlaces.VineTick(Me);
                    Expect(Me.Agility == agi0, "agility not given back");
                }
                finally
                {
                    Me.Clothing.Clear(); foreach (var c in clothes0) Me.Clothing.Add(c);
                    Me.Inventory.Remove(vines); Me.Agility = agi0; Me.VineAgilityGiven = false;
                    Me.Block.Architects.Remove(npc); Game1.LoadedArchitects.Remove(npc); W.SubjectsToWriteAbout.Remove(npc); npc.Delete();
                }
            });

            Test("playtest: quest givers - how many towns can offer one (info)", () =>
            {
                bool Waiting(Quest q) => q?.Plan != null && !q.Dissolved && q.Plan.State == "waiting";
                int waitingBefore = W.AllQuests.Count(Waiting);
                var towns = W.AllLocations.Where(l => W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0).ToList();
                int tried = 0, made = 0; var bySeed = new Dictionary<string, int>();
                foreach (var l in towns.Take(40))
                {
                    tried++;
                    var q = Quests.QuestGen.TryMakeAt(W, l);
                    if (q == null || q.Failed)
                    {
                        continue;
                    }
                    made++; W.AllQuests.Add(q);
                    string s = (q.Plan?.Seed ?? "?").Split(':')[0];
                    bySeed[s] = bySeed.GetValueOrDefault(s) + 1;
                }
                var hooks = W.AllQuests.Where(Waiting).Select(q => Quests.QuestLocate.Live(q.Plan.HookId)).ToList();
                int liveHooks = hooks.Count(h => h is Architect a && a.IsAlive);
                int inTown = hooks.Count(h => h is Architect a && a.IsAlive && a.Location != null && W.SettlementTypes.Contains(a.Location.Type));
                Record("playtest: quest givers (info)", "INFO", $"{towns.Count} towns; waiting quests before {waitingBefore}; TryMakeAt made {made}/{tried} ({string.Join(", ", bySeed.Select(kv => kv.Key + " " + kv.Value))}); waiting now {W.AllQuests.Count(Waiting)}, live architect hooks {liveHooks}, in a town {inTown}");
                Expect(made * 2 >= tried, $"only {made} of {tried} towns could make a quest on arrival");
            });

            // pirates (Pirates.cs)
            void Visit(District d, System.Action body)
            {
                var here = Me.District; var (b0, r0) = (Me.Block, Me.Room);
                here.Unload();
                try { d.Load(); body(); d.Unload(); }
                finally
                {
                    here.Load(); Game1.LastLoadedDistrict = here;
                    Me.Block = b0; Me.Room = r0; Me.District = here; Me.Location = here.Location;
                    if (r0 != null)
                    {
                        if (!r0.Architects.Contains(Me))
                        {
                            r0.Architects.Add(Me);
                        }
                    }
                    else if (!b0.Architects.Contains(Me))
                    {
                        b0.Architects.Add(Me);
                    }
                }
            }

            Test("playtest: pirate cove has a cave with a cartography table (treasure map) and a Ship Catalog; no growth on revisits", () =>
            {
                var cove = W.AllLocations.Where(l => l.Type == "cove" && l.Districts.Count > 0).OrderBy(l => l.ID).FirstOrDefault();
                if (cove == null)
                {
                    Record("playtest: pirate cove (info)", "INFO", "no cove in this world");
                    return;
                }
                var d = cove.Districts[0];
                Visit(d, () =>
                {
                    var cave = d.DistrictMap.Where(b => b?.Structures != null).SelectMany(b => b.Structures).FirstOrDefault(s => s.Type == "cave");
                    Expect(cave != null && cave.Rooms.Count > 0, "no cave (with rooms) at the cove");
                    var room = cave.Rooms[0];
                    int Tables() => room.Objects.Count(o => o.Type == Pirates.CartographyTable);
                    int Catalogs() => room.Objects.Count(o => o.Type == Pirates.ShipCatalog);
                    var table = room.Objects.FirstOrDefault(o => o.Type == Pirates.CartographyTable);
                    Expect(Tables() == 1 && Catalogs() == 1, $"tables {Tables()}, catalogs {Catalogs()}");
                    Expect(table != null && table.Fixture && table.ContainedObjects.Count(Pirates.IsTreasureMap) == 1, "no treasure map on the table");
                    var tb = Pirates.TreasureBlock();
                    Expect(tb != null && tb.BuriedObjects.Any(o => o.Type == Loc.En("pirates.invocation_crystal")), "no buried crystal at the treasure block");
                    Expect(Pirates.TreasureBlock() == tb, "the treasure block changed between calls");
                    Expect(!string.IsNullOrEmpty(Pirates.TreasureLine().ToString()), "empty map line");
                    d.Unload(); d.Load();
                    cave = d.DistrictMap.Where(b => b?.Structures != null).SelectMany(b => b.Structures).First(s => s.Type == "cave");
                    room = cave.Rooms[0];
                    Expect(Tables() == 1 && Catalogs() == 1, $"after a revisit: tables {Tables()}, catalogs {Catalogs()}");
                    Expect(room.Objects.First(o => o.Type == Pirates.CartographyTable).ContainedObjects.Count(Pirates.IsTreasureMap) == 1, "treasure maps grew (or vanished) on a revisit");
                });
            });

            Test("playtest: buying a vessel - fragments, one per party, waits off the coast, sailing on the map", () =>
            {
                var p = W.GamePlayerAssociation.ActiveParty;
                var v0 = p.Vessel; var (cx, cz) = (p.MapCursorX, p.MapCursorZ);
                var catalog = new Object(null, Pirates.ShipCatalog, new EntityList<Material> { W.Fibers[0] }, null);
                var frags = Enumerable.Range(0, Pirates.VesselPrice).Select(_ => new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null)).ToList();
                var here = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                int cd0 = Me.CooldownCycles;
                try
                {
                    p.Vessel = null;
                    Me.Inventory.RemoveAll(o => o.Type == "fragment" && o.Materials.Count > 0 && o.Materials[0] == W.Vitalium);
                    Expect(!Pirates.Buy(Me, catalog) && p.Vessel == null, "bought a vessel with no fragments");
                    foreach (var f in frags) Me.Inventory.Add(f);
                    Expect(Pirates.Buy(Me, catalog) && p.Vessel != null && !p.Vessel.Active, "couldn't buy with enough fragments");
                    Expect(!frags.Any(f => Me.Inventory.Contains(f)), "fragments not paid");
                    Expect(!Pirates.Buy(Me, catalog), "a second vessel was sold");
                    // the coast: any place with ocean within 6 tiles
                    var coast = W.AllLocations.Where(l => l != null).OrderBy(l => l.ID).FirstOrDefault(l =>
                    {
                        for (int dz = -6; dz <= 6; dz++) for (int dx = -6; dx <= 6; dx++)
                            {
                                int x = l.X + dx, z = l.Z + dz;
                                if (x >= 0 && z >= 0 && x < W.Width && z < W.Length && W.WorldMap[x + z * W.Width].Biome == "ocean")
                                {
                                    return true;
                                }
                            }
                        return false;
                    });
                    if (coast == null)
                    {
                        Record("playtest: vessel (info)", "INFO", "no coast in this world");
                        return;
                    }
                    Pirates.OnLeave(coast);
                    var v = p.Vessel;
                    Expect(v.Active && W.WorldMap[v.X + v.Z * W.Width].Biome == "ocean", "the vessel isn't waiting on water");
                    Expect(Pirates.CanSailTo(p, v.X, v.Z), "can't step onto the vessel's tile");
                    p.MapCursorX = v.X; p.MapCursorZ = v.Z;
                    Expect(Pirates.Aboard(p), "not aboard on the vessel's tile");
                    // sail one ocean tile on (if there is one next to it)
                    var next = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }.Select(t => (x: v.X + t.Item1, z: v.Z + t.Item2))
                        .FirstOrDefault(t => t.x >= 0 && t.z >= 0 && t.x < W.Width && t.z < W.Length && W.WorldMap[t.x + t.z * W.Width].Biome == "ocean" && !(t.x == 0 && t.z == 0));
                    if (next != default)
                    {
                        Expect(Pirates.CanSailTo(p, next.x, next.z), "can't sail on from the vessel");
                        p.MapCursorX = next.x; p.MapCursorZ = next.z;
                        Pirates.AfterStep(p, true);
                        Expect(v.X == next.x && v.Z == next.z && Pirates.Aboard(p), "the vessel didn't come along");
                    }
                    p.MapCursorX = cx; p.MapCursorZ = cz;
                    Expect(!Pirates.Aboard(p) || (cx == v.X && cz == v.Z), "aboard away from the vessel");
                }
                finally
                {
                    p.Vessel = v0; p.MapCursorX = cx; p.MapCursorZ = cz; Me.CooldownCycles = cd0;
                    foreach (var f in frags) { Me.Inventory.Remove(f); here.Remove(f); f.Delete(); }
                    catalog.Delete();
                }
            });

            Test("playtest: aboard, the hull takes 80% of the crew's damage and breaks; cannons fire only from a boat", () =>
            {
                var p = W.GamePlayerAssociation.ActiveParty;
                var v0 = p.Vessel; var room0 = Me.Room; var biome0 = Me.Block.Biome; var energy0 = Me.Energy; int cd0 = Me.CooldownCycles;
                var loc = Me.Location ?? Me.District.Location;
                var npc = new Architect("", "male", Me.Race, 30, "mercenary", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "", 2, false);
                if (!Game1.LoadedArchitects.Contains(npc))
                {
                    Game1.LoadedArchitects.Add(npc);
                }
                try
                {
                    p.Vessel = null;
                    Expect(!Pirates.CanFireCannon(Me) && Pirates.HullTakes(Me, 50) == 50, "a cannon / hull with no vessel");
                    Me.Room = null; Me.Block.Biome = "ocean";
                    p.Vessel = new Vessel { Active = true, X = loc.X, Z = loc.Z, BlockId = Me.Block.ID };   // (moored on Me's block)
                    Expect(Pirates.OnBoat(Me) && Pirates.CanFireCannon(Me), "not on the boat outdoors on water");
                    int crew = Pirates.HullTakes(Me, 50);
                    Expect(crew == 10 && p.Vessel.Hull == Pirates.HullMax - 10, $"crew took {crew}, hull {p.Vessel.Hull}");   // (a quarter of the rest: cannons break ships)
                    Me.Energy = 100; Me.CooldownCycles = 0;
                    int balls0 = Me.Block.Objects.Count(o => o.Type == Pirates.Cannonball);
                    Expect(Pirates.Fire(Me, npc, false, aimed: true), "couldn't fire the cannon");
                    Expect(Me.Block.Objects.Count(o => o.Type == Pirates.Cannonball) == balls0 + 1 && Me.Energy == 100 - Pirates.CannonEnergy, "no cannonball / energy not spent");
                    Pirates.HullTakes(Me, 10000);
                    Expect(p.Vessel == null, "the hull didn't break");
                    Me.Block.Biome = biome0;
                    p.Vessel = new Vessel { Active = true, X = loc.X, Z = loc.Z, BlockId = Me.Block.ID };
                    Expect(!Pirates.OnBoat(Me), "on the boat on dry land");
                }
                finally
                {
                    p.Vessel = v0; Me.Room = room0; Me.Block.Biome = biome0; Me.Energy = energy0; Me.CooldownCycles = cd0;
                    Me.Block.Objects.RemoveAll(o => o.Type == Pirates.Cannonball);
                    if (npc.Room != null)
                    {
                        npc.Room.Architects.Remove(npc);
                    }
                    Me.Block.Architects.Remove(npc); Game1.LoadedArchitects.Remove(npc); W.SubjectsToWriteAbout.Remove(npc); npc.Delete();
                }
            });

            Test("playtest: every cove keeps up to 3 pirate units on the water nearby (once a day)", () =>
            {
                var coves = W.AllLocations.Where(l => l != null && l.Type == "cove").ToList();
                if (coves.Count == 0)
                {
                    Record("playtest: pirate units (info)", "INFO", "no cove in this world");
                    return;
                }
                List<Unit> Near(Location c)
                {
                    var list = new List<Unit>();
                    for (int dz = -Pirates.UnitRadius; dz <= Pirates.UnitRadius; dz++)
                        for (int dx = -Pirates.UnitRadius; dx <= Pirates.UnitRadius; dx++)
                        {
                            int x = c.X + dx, z = c.Z + dz;
                            if (x < 0 || z < 0 || x >= W.Width || z >= W.Length)
                            {
                                continue;
                            }
                            list.AddRange(W.WorldMap[x + z * W.Width].Units.Where(u => u != null && u.Type == Pirates.UnitType && u.TargetLocation == c));
                        }
                    return list;
                }
                int day0 = W.LastPirateDay;
                W.LastPirateDay = -1;
                Pirates.Daily(W);
                var counts = coves.Select(c => Near(c).Count).ToList();
                Expect(counts.All(n => n <= Pirates.UnitsPerCove), $"too many pirate units: {string.Join(",", counts)}");
                var all = coves.SelectMany(Near).ToList();
                Expect(all.All(u => u.Region.Biome == "ocean" && u.UnitArchitects.Count >= 2 && !W.AllUnits.Contains(u)), "a pirate unit on land, empty, or wandering");
                Expect(all.SelectMany(u => u.UnitArchitects).All(a => a.OppositionTags.Contains("intruders")), "pirates not hostile to intruders");
                W.LastPirateDay = -1;
                Pirates.Daily(W);
                Expect(coves.Select(c => Near(c).Count).SequenceEqual(counts), "units grew on a second top-up");
                Record("playtest: pirate units (info)", "INFO", $"{coves.Count} coves; units per cove {string.Join(",", counts)}");
                W.LastPirateDay = day0;
            });

            Test("playtest: the commune has shafts tied to its top floor by bridges (tether doors), stable on revisits", () =>
            {
                var commune = W.AllLocations.Where(l => l.Type == "commune" && l.Districts.Count > 0).OrderBy(l => l.ID).FirstOrDefault();
                if (commune == null)
                {
                    Record("playtest: shafts (info)", "INFO", "no commune in this world");
                    return;
                }
                var d = commune.Districts[0];
                Visit(d, () =>
                {
                    List<Structure> All() => d.DistrictMap.Where(b => b != null).SelectMany(b => b.Structures ?? new EntityList<Structure>()).ToList();
                    int Tethers() => All().SelectMany(s => s.Rooms).Sum(r => r.Objects.Count(o => o is Door t && t.Tether));
                    var shafts = All().Where(s => s.Type == ExtraPlaces.Shaft).ToList();
                    var bridges = All().Where(s => s.Type == ExtraPlaces.Bridge).ToList();
                    Expect(shafts.Count >= 1 && bridges.Count == shafts.Count, $"shafts {shafts.Count}, bridges {bridges.Count}");
                    Expect(shafts.All(s => s.Rooms.Count >= 3) && bridges.All(s => s.Rooms.Count >= 1), "shafts / bridges have no rooms");
                    var top = ExtraPlaces.TopRooms(All().First(s => s.Type == "commune")).FirstOrDefault();
                    foreach (var br in bridges.Where(b => b.Rooms.Count > 0))
                    {
                        Expect(br.Rooms[0].Objects.Any(o => o is Door t && t.Tether && t.DestinationRoom == top), "a bridge isn't tied to the commune's top floor");
                        var last = br.Rooms[br.Rooms.Count - 1];
                        Expect(last.Objects.Any(o => o is Door t && t.Tether && t.DestinationRoom?.Structure?.Type == ExtraPlaces.Shaft), "a bridge isn't tied to its shaft");
                    }
                    int tethers = Tethers();
                    Expect(tethers == bridges.Count * 4, $"tether doors {tethers} (want {bridges.Count * 4})");
                    d.Unload(); d.Load();
                    Expect(Tethers() == tethers, $"tethers {tethers} -> {Tethers()} after a revisit");
                    Record("playtest: shafts (info)", "INFO", $"{shafts.Count} shafts, {bridges.Count} bridges, {tethers} tether doors");
                });
            });
        }
    }
}
