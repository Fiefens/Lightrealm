using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void ClearIllusions(Architect a)
        {
            foreach (var x in PathIllusions.Of(a, soulBody: true)) PathIllusions.Dissolve(x, shatter: false, quiet: true);
            if (a.IsProjecting)
            {
                PathIllusions.SnapBack(a, "return");
            }
        }

        // brings
        static (Block, Room) Beside(Architect x)
        {
            var was = (x.Block, x.Room);
            if (x.Block != Me.Block || x.Room != Me.Room)
            {
                PathTime.MoveTo(x, Me.Block, Me.Room);
            }
            return was;
        }

        static Object StrikeWith(Architect x) => x.MainInteractionAppendage ?? x.BodyParts.First(bp => bp != null);
        static Object PartOf(Architect x) => x.BodyParts.First(bp => bp != null && bp.Type != null);

        static void P4Tests()
        {
            Test("paths: a weapon hit on a mirror double lands, does nothing, and shows it up to that attacker only", () =>
            {
                var npc = OtherLoaded(); var was = Beside(npc);
                // a second hostile who never strikes it
                var party = W.GamePlayerAssociation.ActiveParty.Architects;
                var other = Game1.LoadedArchitects.Where(x => x != null && x != Me && x != npc && x.IsAlive && !x.IsIllusion && !party.Contains(x)
                        && x.Block != null && x.District == Me.District && !W.ConstructRaces.Contains(x.Race)).OrderBy(x => x.ID).FirstOrDefault();
                Need(other != null, "no second architect loaded");
                var wasOther = Beside(other); int otherOp0 = other.GetOpinion(Me);
                int lv = Me.PathOfIllusionsLevel; decimal e0 = Me.Energy;
                try
                {
                    other.SetOpinion(Me, -200, "none");
                    Me.PathOfIllusionsLevel = 2; Me.Energy = 100;
                    Run("mirror");
                    var d = PathIllusions.Doubles(Me).FirstOrDefault();
                    Need(d != null, "no double made");
                    Expect(Me.Energy == 100 - PathIllusions.MirrorCost, $"mirror cost {100 - Me.Energy}");
                    Expect(d.IsIllusion && d.ArchitectILookLike == Me && (Me.Room != null ? Me.Room.Architects : Me.Block.Architects).Contains(d), "the double isn't beside you, looking like you");
                    var (tint, alpha) = PathIllusions.DrawTint(d);
                    Expect(alpha < 0.7f && PathIllusions.DrawTint(Me).Item2 == 1f, $"the double isn't drawn translucent (alpha {alpha})");
                    var part = PartOf(d); decimal integ = part.Integrity;
                    Game1.CalculateAttack("slash", npc, part, "decideforme", StrikeWith(npc));
                    Expect(d.Energy == d.MaxEnergy && part.Integrity == integ, $"the hit did something (energy {d.Energy}/{d.MaxEnergy}, integrity {integ}->{part.Integrity})");
                    Expect(d.SeenThroughBy.SetEquals(new[] { npc.ID }), "not revealed to exactly the attacker: " + string.Join(",", d.SeenThroughBy));
                    Expect(PathIllusions.Hidden(npc, d), "the attacker still sees the double as a target");
                    Expect(!d.IllusionGone, "the double shattered while a hostile still believed in it");
                    Expect(!PathIllusions.Hidden(other, d), "someone who never hit it sees through it");
                }
                finally { ClearIllusions(Me); Me.PathOfIllusionsLevel = lv; Me.Energy = e0; other.SetOpinion(Me, otherOp0, "none"); PathTime.MoveTo(other, wasOther.Item1, wasOther.Item2); PathTime.MoveTo(npc, was.Item1, was.Item2); }
            });

            Test("paths: mirror keeps 1 double, 2 from LVL 4", () =>
            {
                int lv = Me.PathOfIllusionsLevel; decimal e0 = Me.Energy;
                try
                {
                    Me.PathOfIllusionsLevel = 2; Me.Energy = 200;
                    Run("mirror"); Run("mirror");
                    Expect(PathIllusions.Doubles(Me).Count == 1, $"{PathIllusions.Doubles(Me).Count} doubles at LVL 2");
                    Me.PathOfIllusionsLevel = 4;
                    Run("mirror"); Run("mirror"); Run("mirror");
                    Expect(PathIllusions.Doubles(Me).Count == 2, $"{PathIllusions.Doubles(Me).Count} doubles at LVL 4");
                    Expect(PathHud.IllusionCount(Me) == 2, "the HUD count is off");
                    Expect(Game1.GetUnlockedPathAbilities(Me).Any(s => s.Contains("mirror")), "mirror missing from the ability list");
                    Me.PathOfIllusionsLevel = 0;
                    var said = Run("mirror");
                    Expect(Said(said, "don't know how"), "mirror allowed below LVL 2");
                }
                finally { ClearIllusions(Me); Me.PathOfIllusionsLevel = lv; Me.Energy = e0; }
            });

            Test("paths: illusions deal 0 and leave no corpse", () =>
            {
                var npc = OtherLoaded(x => x.BodyParts.Any(bp => bp != null && bp.Type != null)); var was = Beside(npc);
                int lv = Me.PathOfIllusionsLevel; decimal e0 = Me.Energy, ne0 = npc.Energy; double c0 = W.Cycle;
                try
                {
                    Me.PathOfIllusionsLevel = 6; Me.Energy = 100; Me.PathDailyUses.Remove("phantasm");
                    Run("phantasm");
                    var p = PathIllusions.Of(Me).FirstOrDefault(x => x.IllusionHasAI);
                    Need(p != null, "no phantasm made");
                    Expect(Me.Energy == 100 - PathIllusions.PhantasmCost, "phantasm cost wrong");
                    Expect(W.WildRaces.Contains(p.Race) || W.WildRaces.Count == 0, $"the phantasm isn't a wild beast ({p.Race?.Name})");
                    var said = Run("phantasm");
                    Expect(Said(said, "can't shape another"), "no phantasm cooldown");
                    var part = PartOf(npc); decimal integ = part.Integrity;
                    Game1.CalculateAttack("slash", p, part, "decideforme", StrikeWith(p));
                    Expect(npc.Energy == ne0 && part.Integrity == integ, $"the phantasm's blow did something (energy {ne0}->{npc.Energy}, integrity {integ}->{part.Integrity})");
                    // it can't die: it's simply gone, and nothing lies where it stood
                    var floor = p.Room != null ? p.Room.Architects : p.Block.Architects;
                    p.IsAlive = false;
                    p.UpdateSelfActionsAndSuch();
                    Expect(!floor.Contains(p) && Entity.EntityGetOrNull<Architect>(p.ID) == null && p.IllusionGone, "a dead phantasm stayed (a corpse)");
                    // and a double fades on time
                    Me.PathOfIllusionsLevel = 2;
                    Run("mirror");
                    var d = PathIllusions.Doubles(Me).First();
                    W.Cycle = d.IllusionExpiresCycle + 1;
                    d.UpdateSelfActionsAndSuch();
                    Expect(d.IllusionGone && !floor.Contains(d), "the double outlived its time");
                }
                finally { W.Cycle = c0; ClearIllusions(Me); Me.PathOfIllusionsLevel = lv; Me.Energy = e0; Me.PathDailyUses.Remove("phantasm"); npc.Energy = ne0; PathTime.MoveTo(npc, was.Item1, was.Item2); }
            });

            Test("paths: constructs ignore illusions, and a seen-through double is dropped as a target", () =>
            {
                var npc = OtherLoaded(); var was = Beside(npc);
                int lv = Me.PathOfIllusionsLevel; decimal e0 = Me.Energy; int op0 = npc.GetOpinion(Me);
                string task0 = npc.Task; var t0 = npc.TargetArchitect; int cd0 = npc.CooldownCycles;
                try
                {
                    Me.PathOfIllusionsLevel = 2; Me.Energy = 100;
                    Run("mirror");
                    var d = PathIllusions.Doubles(Me).First();
                    var cr = W.ConstructRaces.FirstOrDefault();
                    Need(cr != null, "no construct race");
                    var construct = new Architect("ut construct", "male", cr, 30, "beast", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "none", 1, false);
                    Expect(PathIllusions.Hidden(construct, d), "a construct would target an illusion");
                    Expect(!PathIllusions.Hidden(construct, Me), "a construct ignores the real you");
                    W.SubjectsToWriteAbout.Remove(construct); construct.Delete();
                    // npc hates you, has seen through the double, and was going for it: it lets it go
                    d.SeenThroughBy.Add(npc.ID);
                    npc.Task = "killtarget"; npc.TargetArchitect = d; npc.CooldownCycles = 0;
                    npc.UpdateSelfActionsAndSuch();
                    Expect(npc.TargetArchitect != d, "still targeting a double it saw through");
                }
                finally
                {
                    ClearIllusions(Me); Me.PathOfIllusionsLevel = lv; Me.Energy = e0;
                    npc.SetOpinion(Me, op0, "none"); npc.Task = task0; npc.TargetArchitect = t0; npc.CooldownCycles = cd0;
                    PathTime.MoveTo(npc, was.Item1, was.Item2);
                }
            });

            Test("paths: Displacement avoids the strike, consumes an illusion, costs energy and is capped", () =>
            {
                var npc = OtherLoaded(); var was = Beside(npc);
                int lv = Me.PathOfIllusionsLevel; decimal e0 = Me.Energy; double c0 = W.Cycle; int cc0 = Me.CombatCycles;
                try
                {
                    Me.PathOfIllusionsLevel = 8; Me.Energy = 300; Me.DisplaceUses = 0; Me.DisplaceReadyCycle = 0;
                    Run("mirror"); Run("mirror");
                    Need(PathIllusions.Doubles(Me).Count == 2, "couldn't make two doubles");
                    Expect(PathIllusions.CanDisplace(Me), "Displacement not offered with doubles beside you");
                    var part = PartOf(Me); decimal integ = part.Integrity, before = Me.Energy;
                    Game1.CalculateAttack("slash", npc, part, "displace", StrikeWith(npc));
                    Expect(part.Integrity == integ && Me.Energy == before - PathIllusions.DisplaceCost, $"the strike landed or the cost is off (integrity {integ}->{part.Integrity}, energy {before}->{Me.Energy})");
                    Expect(PathIllusions.Doubles(Me).Count == 1 && Me.DisplaceUses == 1, $"no illusion consumed ({PathIllusions.Doubles(Me).Count} left, uses {Me.DisplaceUses})");
                    Expect(!PathIllusions.CanDisplace(Me), "no cooldown after a Displacement");
                    W.Cycle += PathIllusions.DisplaceCooldown + 1;
                    Expect(PathIllusions.CanDisplace(Me), "still on cooldown");
                    Me.DisplaceUses = PathIllusions.DisplacePerFight;
                    Expect(!PathIllusions.CanDisplace(Me), "more than 3 a fight");
                    string act = "displace";
                    Expect(!PathIllusions.React(npc, Me, ref act) && act == "sustain" && PathIllusions.Doubles(Me).Count == 1, "a capped Displacement still went through");
                    Me.CombatCycles = 0; PathIllusions.OwnerTick(Me);
                    Expect(Me.DisplaceUses == 0, "the cap didn't reset out of combat");
                }
                finally { W.Cycle = c0; ClearIllusions(Me); Me.PathOfIllusionsLevel = lv; Me.Energy = e0; Me.DisplaceUses = 0; Me.DisplaceReadyCycle = 0; Me.CombatCycles = cc0; PathTime.MoveTo(npc, was.Item1, was.Item2); }
            });

            Test("paths: project leaves a stand-in, limits commands, and snaps back when it's hit or time runs out", () =>
            {
                var spot = EmptySpot(); Need(spot != null, "no empty place in the player's district");
                var (away, room) = spot.Value;
                var npc = OtherLoaded(); var was = Beside(npc);
                var home = Me.Block; var homeRoom = Me.Room;
                int lv = Me.PathOfSoulLevel; decimal e0 = Me.Energy; double c0 = W.Cycle;
                try
                {
                    Me.PathOfSoulLevel = 6; Me.Energy = 100;
                    Run("project_soul");
                    Expect(Me.IsProjecting && Me.Energy == 100 - PathIllusions.ProjectCost, "not projecting / cost off");
                    var body = Entity.EntityGetOrNull<Architect>(Me.ProjectBodyId);
                    Need(body != null && body.IsSoulBody, "no body stand-in");
                    Expect(body.Block == home && body.Room == homeRoom && body.ArchitectILookLike == Me, "the stand-in isn't where you stood, looking like you");
                    Expect(PathIllusions.Hidden(npc, Me), "the soul can be targeted");
                    Expect(PathIllusions.DrawTint(Me).Item1 != Microsoft.Xna.Framework.Color.White, "the soul isn't drawn cyan");
                    var said = Run("mirror");
                    Expect(Said(said, "only move and look"), "a projected soul could use another ability");
                    PathTime.MoveTo(Me, away, room);
                    Game1.CalculateAttack("slash", npc, PartOf(body), "decideforme", StrikeWith(npc));
                    Expect(!Me.IsProjecting && Me.Block == home && Me.Room == homeRoom && body.IllusionGone, "the hit on the stand-in didn't snap the soul back");

                    Me.Energy = 100;
                    Run("project_soul");
                    Need(Me.IsProjecting, "couldn't project again");
                    PathTime.MoveTo(Me, away, room);
                    W.Cycle = Me.ProjectEndCycle;
                    PathIllusions.OwnerTick(Me);
                    Expect(!Me.IsProjecting && Me.Block == home && Me.Room == homeRoom, "time running out didn't snap the soul back");
                }
                finally { W.Cycle = c0; ClearIllusions(Me); PathTime.MoveTo(Me, home, homeRoom); Me.PathOfSoulLevel = lv; Me.Energy = e0; PathTime.MoveTo(npc, was.Item1, was.Item2); }
            });

            Test("paths: a void survives Delete through an Entity reference; /give void is owned by the giver", () =>
            {
                int lv = Me.PathOfVoidLevel;
                try
                {
                    Me.PathOfVoidLevel = 2;
                    W.ConsoleEnabled = true;
                    Expect(ConsoleCommands.TryHandle(Me, "/give void"), "not taken");
                    var v = PathVoid.VoidHere(Me);
                    Need(v != null, "/give void made no void here");
                    Expect(v.VoidOwnerId == Me.ID && PathVoid.VoidsOf(Me).Contains(v), "the given void has no owner");
                    var floor = v.Room != null ? v.Room.Objects : v.Block.Objects;
                    ((Entity)v).Delete();
                    Expect(Entity.EntityGetOrNull<Object>(v.ID) == v && floor.Contains(v), "deleted through an Entity reference");
                    PathVoid.Close(v, spill: false);
                    Expect(Entity.EntityGetOrNull<Object>(v.ID) == null, "the given void couldn't be closed");
                }
                finally { W.ConsoleEnabled = false; foreach (var v in PathVoid.VoidsOf(Me)) PathVoid.Close(v, spill: false); Me.PathOfVoidLevel = lv; }
            });
        }
    }
}
