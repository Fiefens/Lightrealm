using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        // everything an AI test touches on an NPC, put back afterwards
        sealed class NpcSnap
        {
            readonly Architect a; readonly (Block, Room) where;
            readonly string task, prof; readonly Architect tgt; readonly int cyc, cool, courage, level;
            readonly decimal energy; readonly int[] paths; readonly decimal charge;
            readonly EntityList<Entity> spells, skills; readonly List<string> inv; readonly bool calamity, undead;
            public NpcSnap(Architect x)
            {
                a = x; where = (x.Block, x.Room); task = x.Task; tgt = x.TargetArchitect; cyc = x.CyclesLeftInTask; cool = x.CooldownCycles;
                energy = x.Energy; prof = x.Profession; courage = x.CourageValue; level = x.Level; charge = x.StormCharge;
                paths = new[] { x.PathOfShadowLevel, x.PathOfLifeLevel, x.PathOfDeathLevel, x.PathOfStarsLevel, x.PathOfHeatLevel, x.PathOfBodyLevel, x.PathOfRealityLevel, x.PathOfLightLevel,
                                x.PathOfTimeLevel, x.PathOfIllusionsLevel, x.PathOfEtherealityLevel, x.PathOfVoidLevel, x.PathOfStormsLevel, x.PathOfForgeLevel, x.PathOfLoreLevel, x.PathOfSoulLevel };
                spells = new EntityList<Entity>(x.SpellsKnown); skills = new EntityList<Entity>(x.SkillsKnown); inv = x.Invocations.ToList();
                calamity = x.IsCalamity; undead = x.IsUndead;
            }
            public static void ZeroPaths(Architect x)
            {
                x.PathOfShadowLevel = x.PathOfLifeLevel = x.PathOfDeathLevel = x.PathOfStarsLevel = x.PathOfHeatLevel = x.PathOfBodyLevel = x.PathOfRealityLevel = x.PathOfLightLevel = 0;
                x.PathOfTimeLevel = x.PathOfIllusionsLevel = x.PathOfEtherealityLevel = x.PathOfVoidLevel = x.PathOfStormsLevel = x.PathOfForgeLevel = x.PathOfLoreLevel = x.PathOfSoulLevel = 0;
            }
            public void Restore()
            {
                var x = a;
                x.Task = task; x.TargetArchitect = tgt; x.CyclesLeftInTask = cyc; x.CooldownCycles = cool; x.Energy = energy; x.Profession = prof;
                x.CourageValue = courage; x.Level = level; x.StormCharge = charge; x.StormformCycles = 0; x.SoulburnCycles = 0;
                x.PathOfShadowLevel = paths[0]; x.PathOfLifeLevel = paths[1]; x.PathOfDeathLevel = paths[2]; x.PathOfStarsLevel = paths[3]; x.PathOfHeatLevel = paths[4];
                x.PathOfBodyLevel = paths[5]; x.PathOfRealityLevel = paths[6]; x.PathOfLightLevel = paths[7]; x.PathOfTimeLevel = paths[8]; x.PathOfIllusionsLevel = paths[9];
                x.PathOfEtherealityLevel = paths[10]; x.PathOfVoidLevel = paths[11]; x.PathOfStormsLevel = paths[12]; x.PathOfForgeLevel = paths[13]; x.PathOfLoreLevel = paths[14]; x.PathOfSoulLevel = paths[15];
                x.SpellsKnown = spells; x.SkillsKnown = skills; x.Invocations = inv; x.IsCalamity = calamity; x.IsUndead = undead;
                x.Brain = null;
                if (x.Block != where.Item1 || x.Room != where.Item2)
                {
                    PathTime.MoveTo(x, where.Item1, where.Item2);
                }
            }
        }

        static void SetDist(Architect x, Architect t, int d) { int cur = x.GetDistance(t); x.ModifyDistance(t, d - cur); }

        static void Hunt(Architect x, Architect t) { x.Task = "killtarget"; x.TargetArchitect = t; x.CyclesLeftInTask = 1000; x.Target = (t.Location, t.District, t.Block, t.Room); }

        static bool Humanoid(Architect x) => W.HumanoidRaces.Contains(x.Race) || W.ExtraRaces.Contains(x.Race);

        static List<Architect> OthersLoaded(int n, Func<Architect, bool> also = null)
        {
            var party = W.GamePlayerAssociation.ActiveParty.Architects;
            var list = Game1.LoadedArchitects.Where(x => x != null && x.IsAlive && !x.IsIllusion && !party.Contains(x) && x.Block != null && x.District == Me.District
                        && !CombatBrain.IsConstruct(x) && !x.IsUndead && (also == null || also(x)))
                .OrderBy(x => x.Block == Me.Block && x.Room == Me.Room ? 0 : 1).ThenBy(x => x.ID).Take(n).ToList();
            Need(list.Count == n, $"needs {n} other living architects loaded");
            return list;
        }

        static void AiTests()
        {
            Test("ai: hysteresis - keeps its target until another scores 30% higher, re-scoring every 10 cycles", () =>
            {
                Expect(!CombatBrain.ShouldSwitch(100, 129) && CombatBrain.ShouldSwitch(100, 131), "the 30% rule is off");
                Expect(CombatBrain.ShouldSwitch(0, 5) && !CombatBrain.ShouldSwitch(-10, -9.5), "a worthless current target isn't replaced sensibly");
                var two = OthersLoaded(2); var npc = two[0]; var other = two[1];
                var s1 = new NpcSnap(npc); var s2 = new NpcSnap(other); Beside(npc); Beside(other);
                int op1 = npc.GetOpinion(Me), op2 = npc.GetOpinion(other); double c0 = W.Cycle;
                try
                {
                    npc.SetOpinion(Me, -200, "none"); npc.SetOpinion(other, -200, "none");
                    npc.Brain = null; Hunt(npc, Me);
                    Expect(CombatBrain.Choose(npc) == Me, "dropped a valid current target with no reason");
                    var role = CombatBrain.RoleOf(npc);
                    var area = (npc.Room != null ? npc.Room.Architects : npc.Block.Architects).ToList();
                    double sMe = CombatBrain.Score(npc, Me, role, area, null);
                    // threat from the other until it scores more than Me, but less than 30% more
                    int guard = 0;
                    while (CombatBrain.Score(npc, other, role, area, null) <= sMe && guard++ < 400) CombatBrain.NoteDamage(other, npc, 1);
                    double sOther = CombatBrain.Score(npc, other, role, area, null);
                    Need(sOther > sMe && sOther < sMe * CombatBrain.SwitchFactor && sMe > 0, $"couldn't set up a near tie ({sMe:0.0} vs {sOther:0.0})");
                    npc.Brain.NextScoreCycle = W.Cycle;   // a scoring round now
                    Expect(CombatBrain.Choose(npc) == Me, "switched for less than a 30% better target (flicker)");
                    // much more threat, but between rounds: no switch yet
                    for (int i = 0; i < 60; i++) CombatBrain.NoteDamage(other, npc, 5);
                    Expect(CombatBrain.Choose(npc) == Me, "re-scored before 10 cycles had passed");
                    W.Cycle += CombatBrain.ScoreEvery;
                    Expect(CombatBrain.Choose(npc) == other, "didn't switch to a far better target at the next round");
                }
                finally { W.Cycle = c0; npc.SetOpinion(Me, op1, "none"); npc.SetOpinion(other, op2, "none"); s1.Restore(); s2.Restore(); }
            });

            Test("ai: engagement slots - two in melee on a target, a third waits (bosses ignore slots)", () =>
            {
                var three = OthersLoaded(3, x => !CombatBrain.IsBoss(x) && !x.PinnedDistance.Contains(Me) && !Me.PinnedDistance.Contains(x)); var snaps = three.Select(x => new NpcSnap(x)).ToList();
                try
                {
                    foreach (var x in three) { Beside(x); Hunt(x, Me); Need(!x.PinnedDistance.Contains(Me), "pinned distance"); }
                    SetDist(three[0], Me, 0); SetDist(three[1], Me, 0); SetDist(three[2], Me, 6);
                    Expect(CombatBrain.SlotHolders(three[2], Me) == 2, $"slot holders {CombatBrain.SlotHolders(three[2], Me)}: "
                        + string.Join("; ", three.Select(x => $"boss {CombatBrain.IsBoss(x)} dist {x.PeekDistance(Me)} range {x.MainHeldObject?.WeaponMaximumRange} task {x.Task} same {x.Block == Me.Block && x.Room == Me.Room}")));
                    Expect(CombatBrain.HasSlot(three[0], Me), "a fighter already in melee lost its slot");
                    Expect(!CombatBrain.HasSlot(three[2], Me), "a third melee attacker got a slot");
                    three[2].IsCalamity = true;
                    Expect(CombatBrain.HasSlot(three[2], Me), "a calamity was held back by slots");
                    three[2].IsCalamity = false;
                    three[1].TargetArchitect = null; three[1].Task = "";
                    Expect(CombatBrain.HasSlot(three[2], Me), "a slot that opened up wasn't free");
                    // the crowding term: a target with two attackers scores lower than one with none
                    var role = CombatBrain.RoleOf(three[2]);
                    var area = (Me.Room != null ? Me.Room.Architects : Me.Block.Architects).ToList();
                    three[1].Task = "killtarget"; three[1].TargetArchitect = Me;
                    double crowded = CombatBrain.Score(three[2], Me, role, area, null);
                    three[0].Task = ""; three[1].Task = "";
                    double free = CombatBrain.Score(three[2], Me, role, area, null);
                    Expect(free > crowded, $"crowding didn't lower the score ({crowded:0} vs {free:0})");
                }
                finally { foreach (var s in snaps) s.Restore(); }
            });

            Test("ai: morale breakpoints - hold, back off, flee, surrender; beasts flee; constructs and undead don't break", () =>
            {
                Expect(CombatBrain.Breakpoint(CombatBrain.MoraleValue(0.6, 1, 1, 1.0, 0), true, false, 1.0) == "hold", "a fresh fighter doesn't hold");
                Expect(CombatBrain.Breakpoint(0.7, true, false, 0.4) == "backoff", "0.7 isn't back off");
                Expect(CombatBrain.Breakpoint(0.4, true, false, 0.3) == "flee", "0.4 isn't flee");
                Expect(CombatBrain.Breakpoint(0.1, true, false, 0.1) == "surrender", "0.1 isn't surrender");
                Expect(CombatBrain.Breakpoint(0.1, false, false, 0.1) == "flee", "can't surrender -> should flee");
                Expect(CombatBrain.Breakpoint(0.05, true, true, 0.1) == "flee", "a beast surrendered");
                Expect(CombatBrain.Breakpoint(2.0, true, true, 0.05) == "flee", "a beast at death's door stood its ground");
                Expect(CombatBrain.Breakpoint(0.3, true, true, 0.2) == "backoff", "a hurt beast bolted");
                Expect(CombatBrain.MoraleValue(0.5, 1, 3, 0.5, 0) < CombatBrain.MoraleValue(0.5, 3, 1, 0.5, 0), "numbers don't matter");
                Expect(CombatBrain.MoraleValue(0.5, 1, 1, 0.5, 0.3) < CombatBrain.MoraleValue(0.5, 1, 1, 0.5, 0), "heavy hits don't matter");

                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); Beside(npc);
                int op = npc.GetOpinion(Me); bool tried = npc.ArchitectsWhoIAttemptedToSurrenderTo.Contains(Me);
                try
                {
                    npc.SetOpinion(Me, -200, "none"); npc.Brain = null; Hunt(npc, Me);
                    npc.Profession = "farmer"; npc.CourageValue = 0; npc.Level = 1; npc.Energy = npc.MaxEnergy;
                    Expect(CombatBrain.Morale(npc) == "hold", "broke at full energy");
                    npc.ArchitectsWhoIAttemptedToSurrenderTo.Add(Me);   // (no surrender message in a test: it must flee)
                    CombatBrain.AddSample(npc.Brain.EnergyCycle, npc.Brain.EnergySample, W.Cycle, (double)npc.MaxEnergy);
                    npc.Energy = npc.MaxEnergy * 0.2m;                   // crossed 50% and 30% at once, a heavy loss
                    string m = CombatBrain.Morale(npc);
                    Expect(m == "flee" && npc.Task == "escape" && npc.TargetArchitect == null, $"a beaten coward didn't flee ({m}, task {npc.Task})");
                    Expect(CombatBrain.Fleeing(npc), "Fleeing() is false while fleeing");
                    // no trigger without an event
                    npc.Brain = null; Hunt(npc, Me); npc.Energy = npc.MaxEnergy;
                    CombatBrain.Morale(npc); npc.Energy = npc.MaxEnergy * 0.9m;
                    Expect(CombatBrain.Morale(npc) == "hold", "a morale check without a trigger");
                    // the undead never break
                    npc.Brain = null; Hunt(npc, Me); npc.IsUndead = true; npc.Energy = npc.MaxEnergy * 0.05m;
                    Expect(CombatBrain.Morale(npc) == "hold" && npc.Task == "killtarget", "the undead broke");
                }
                finally
                {
                    if (!tried)
                    {
                        npc.ArchitectsWhoIAttemptedToSurrenderTo.Remove(Me);
                    }
                    npc.SetOpinion(Me, op, "none"); snap.Restore();
                }
            });

            Test("ai: exposure - fixes its stance by need, retracts a lone open limb, and by the player's numbers", () =>
            {
                Expect(CombatBrain.StanceChance(new[] { 0, 0, 0, 0 }) == 0, "repositions with nothing exposed");
                Expect(CombatBrain.StanceChance(new[] { 120, 0, 0, 0 }) > CombatBrain.StanceChance(new[] { 60, 0, 0, 0 }), "more exposed isn't likelier");
                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); Beside(npc);
                var was = npc.BodyParts.Select(p => p.Exposure).ToList();
                var actions = new List<string>(); var hook = EnemyAI.OnAction;
                void Try() { actions.Clear(); for (int i = 0; i < 400 && actions.Count == 0; i++) { npc.CooldownCycles = 0; EnemyAI.TryFixStance(npc); } }
                try
                {
                    EnemyAI.OnAction = (a, cmd, r) => { if (a == npc) actions.Add(cmd); };
                    foreach (var p in npc.BodyParts) p.Exposure = 0;
                    Try();
                    Expect(actions.Count == 0, "acted with nothing exposed");

                    var arm = npc.FindBodyPart("right arm"); Need(arm != null, "no right arm");
                    arm.Exposure = 130;
                    Try();
                    Expect(actions.SequenceEqual(new[] { "retract" }) && arm.Exposure == 30, $"a lone open arm: {string.Join(",", actions)}, arm at {arm.Exposure}");
                    Expect(npc.CooldownCycles > 0, "retracting took no time");

                    foreach (var p in npc.BodyParts) p.Exposure = 90;
                    Try();
                    var torso = npc.FindBodyPart("torso");
                    Expect(actions.SequenceEqual(new[] { "reposition" }) && torso.Exposure == 90 - 15 - npc.Dexterity, $"open all over: {string.Join(",", actions)}, torso at {torso.Exposure}");
                }
                finally { EnemyAI.OnAction = hook; for (int i = 0; i < was.Count; i++) npc.BodyParts[i].Exposure = was[i]; snap.Restore(); }
            });

            Test("ai: void - after two of its attacks are eaten, it goes melee-only on that target", () =>
            {
                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); Beside(npc);
                int lv = Me.PathOfVoidLevel; decimal e0 = Me.Energy;
                var actions = new List<string>(); var hook = EnemyAI.OnAction;
                try
                {
                    Me.PathOfVoidLevel = 2; Me.Energy = 200;
                    Run("open_void");
                    Need(PathVoid.VoidHere(Me) != null, "no void opened");
                    npc.Brain = null;
                    int eaten = 0;
                    for (int i = 0; i < 400 && eaten < 2; i++) if (PathVoid.TryEat(Me, "spell", "water bolt", npc, null)) eaten++;
                    Need(eaten == 2, "the void never ate twice");
                    Expect(CombatBrain.MeleeOnly(npc, Me), "two eaten, but still free to cast at the void owner");
                    // its kit stays quiet at the void owner
                    NpcSnap.ZeroPaths(npc); npc.SkillsKnown = new EntityList<Entity>(); npc.Invocations = new List<string>();
                    npc.PathOfStormsLevel = 2;
                    EnemyAI.OnAction = (a, cmd, r) => { if (a == npc) actions.Add(cmd); };
                    for (int i = 0; i < 25; i++) { npc.CooldownCycles = 0; npc.Energy = npc.MaxEnergy; npc.StormCharge = 50; EnemyAI.TryAct(npc, Me); }
                    Expect(!actions.Contains("thunderstrike"), "thunderstruck a target whose void ate twice");
                }
                finally { EnemyAI.OnAction = hook; ClearVoid(Me); Me.PathOfVoidLevel = lv; Me.Energy = e0; snap.Restore(); }
            });

            Test("ai: storms - skirmishers and casters steer clear of a near-full charge; bruisers don't care", () =>
            {
                var npc = OthersLoaded(1)[0]; var snap = new NpcSnap(npc); Beside(npc);
                int sl = Me.PathOfStormsLevel; decimal ch = Me.StormCharge; int op = npc.GetOpinion(Me);
                try
                {
                    npc.SetOpinion(Me, -200, "none");
                    var area = (Me.Room != null ? Me.Room.Architects : Me.Block.Architects).ToList();
                    Me.PathOfStormsLevel = 2;
                    foreach (var role in new[] { CombatBrain.Role.Caster, CombatBrain.Role.Skirmisher, CombatBrain.Role.Bruiser })
                    {
                        npc.Brain = null; Me.StormCharge = 0;
                        double calm = CombatBrain.Score(npc, Me, role, area, null);
                        Me.StormCharge = PathStorms.MaxCharge(Me) - 5;
                        double charged = CombatBrain.Score(npc, Me, role, area, null);
                        if (role == CombatBrain.Role.Bruiser)
                        {
                            Expect(charged == calm, "a bruiser shied away from a charge");
                        }
                        else
                        {
                            Expect(charged <= calm - 80, $"{role} didn't steer clear ({calm:0} -> {charged:0})");
                        }
                    }
                }
                finally { Me.PathOfStormsLevel = sl; Me.StormCharge = ch; npc.SetOpinion(Me, op, "none"); snap.Restore(); }
            });

            Test("ai: fractal - a target that leaves for the fractal realm is dropped and re-scored from scratch", () =>
            {
                var two = OthersLoaded(2); var npc = two[0]; var t = two[1];
                var s1 = new NpcSnap(npc); var s2 = new NpcSnap(t); Beside(npc); Beside(t);
                int op = npc.GetOpinion(t);
                try
                {
                    npc.SetOpinion(t, -200, "none"); npc.Brain = null; Hunt(npc, t);
                    Expect(CombatBrain.Choose(npc) == t || npc.TargetArchitect == t, "didn't keep a valid target");
                    t.Fractallize(50, keepInventory: true);
                    var pick = CombatBrain.Choose(npc);
                    Expect(pick != t && npc.TargetArchitect != t, "kept hunting someone in the fractal realm");
                    Expect(npc.Brain.ScoredTargetId != t.ID, "its old score survived");
                    Unfractal(t);
                    Expect(CombatBrain.Candidate(npc, t, false), "not a candidate again once back");
                }
                finally { Unfractal(t); npc.SetOpinion(t, op, "none"); s1.Restore(); s2.Restore(); }
            });

            Test("ai: time stop - a frozen foe does nothing, then re-scores with the time-stopper's threat raised", () =>
            {
                var npc = OthersLoaded(1)[0]; var snap = new NpcSnap(npc); Beside(npc);
                double c0 = W.Cycle; var room = Me.Room; var block = Me.Block;
                double rf = room?.FrozenUntilCycle ?? 0, bf = block.FrozenUntilCycle; int rx = room?.FreezeExemptId ?? 0, bx = block.FreezeExemptId;
                try
                {
                    npc.Brain = null; npc.CooldownCycles = 0;
                    TimeFreeze.Freeze(Me, 30);
                    Expect(TimeFreeze.IsFrozen(npc), "not frozen");
                    string task = npc.Task; int cool = npc.CooldownCycles;
                    Expect(npc.UpdateSelfActionsAndSuch() == null && npc.Task == task && npc.CooldownCycles == cool, "acted while frozen");
                    Expect(npc.Brain?.FrozenById == Me.ID, "didn't note who froze it");
                    W.Cycle += 31;
                    Expect(!TimeFreeze.IsFrozen(npc), "still frozen");
                    CombatBrain.Choose(npc);
                    Expect(CombatBrain.RecentFrom(npc, Me) >= CombatBrain.ThawThreat && npc.Brain.FrozenById == 0, "the time-stopper's threat wasn't raised on thaw");
                }
                finally
                {
                    W.Cycle = c0;
                    if (room != null)
                    {
                        room.FrozenUntilCycle = rf;
                        room.FreezeExemptId = rx;
                    }
                    block.FrozenUntilCycle = bf; block.FreezeExemptId = bx;
                    snap.Restore();
                }
            });

            Test("ai: new-path kits - storms, time, illusions, void, soul and forge pathers use their abilities by the rules", () =>
            {
                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); Beside(npc);
                decimal e0 = Me.Energy; var hook = EnemyAI.OnAction; var room = Me.Room; var block = Me.Block;
                double rf = room?.FrozenUntilCycle ?? 0, bf = block.FrozenUntilCycle; int rx = room?.FreezeExemptId ?? 0, bx = block.FreezeExemptId;
                var used = new List<string>(); var broken = new List<string>();
                var held = npc.MainHeldObject; Object tempWeapon = null;
                try
                {
                    EnemyAI.OnAction = (a, cmd, r) => { if (a != npc) return; used.Add(cmd); if (r != "ok") broken.Add(cmd + ": " + r); };
                    npc.SkillsKnown = new EntityList<Entity>(); npc.Invocations = new List<string>(); npc.Inventory.RemoveAll(o => o.Type == "salve" || o.Type == "bandage" || o.Type == "vial");
                    void Try(Action setup, string want)
                    {
                        NpcSnap.ZeroPaths(npc); setup();
                        for (int i = 0; i < 40 && !used.Contains(want); i++)
                        {
                            npc.CooldownCycles = 0; npc.Energy = npc.MaxEnergy; Me.Energy = Math.Max(Me.Energy, 100);
                            if (npc.Block != Me.Block || npc.Room != Me.Room)
                            {
                                Beside(npc);
                            }
                            EnemyAI.TryAct(npc, Me);
                        }
                        Expect(used.Contains(want), $"never used {want} (used: {string.Join(",", used.Distinct())})");
                    }
                    Try(() => { npc.PathOfStormsLevel = 2; npc.StormCharge = 40; }, "thunderstrike");
                    Try(() => { npc.PathOfTimeLevel = 4; npc.TimeMarkCycle = -1; npc.PathDailyUses.Remove("rewind"); }, "mark_time");
                    Try(() => { npc.PathOfTimeLevel = 6; npc.PathDailyUses.Remove("stall"); npc.TimeMarkCycle = W.Cycle; npc.TimeMark = (npc.Location, npc.District, npc.Block, npc.Structure, npc.Room); }, "stall");
                    Try(() => { npc.PathOfIllusionsLevel = 2; }, "mirror");
                    Try(() => { npc.PathOfVoidLevel = 2; }, "open_void");
                    Try(() => { npc.PathOfSoulLevel = 4; npc.HarvestedSouls = 1; npc.SoulburnCycles = 0; }, "soulburn");
                    if (npc.MainHeldObject == null || !npc.MainHeldObject.IsWeapon || npc.MainHeldObject.IsBodyPart)
                    {
                        tempWeapon = new Object(null, "shortsword", new EntityList<Material>() { W.Metals.Count() > 0 ? W.Metals[0] : W.Stones[0] }, null);
                        npc.MainHeldObject = tempWeapon;
                    }
                    Need(npc.MainHeldObject.IsWeapon, "no weapon to temper");
                    npc.MainHeldObject.TemperUntilCycle = 0;
                    Try(() => { npc.PathOfForgeLevel = 2; }, "temper");
                    Expect(broken.Count == 0, "broke a rule: " + string.Join(" | ", broken.Take(3)));
                }
                finally
                {
                    EnemyAI.OnAction = hook; Me.Energy = e0;
                    ClearIllusions(npc); ClearVoid(npc);
                    npc.TimeMarkCycle = -1; npc.TimeMark = default; npc.HarvestedSouls = 0;
                    if (tempWeapon != null)
                    {
                        npc.MainHeldObject = held;
                    }
                    if (room != null)
                    {
                        room.FrozenUntilCycle = rf;
                        room.FreezeExemptId = rx;
                    }
                    block.FrozenUntilCycle = bf; block.FreezeExemptId = bx;
                    snap.Restore();
                }
            });
        }
    }
}
