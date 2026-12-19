using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        // runs
        static void WithLore(int[] ids, Action body)
        {
            var own = Me.LoreConstellations.ToList(); var pend = Me.PendingLoreDraw.ToList(); int left = Me.LorePicksLeft, owed = Me.LoreDrawsOwed;
            try { Me.LoreConstellations.Clear(); Me.LoreConstellations.AddRange(ids); body(); }
            finally
            {
                Me.LoreConstellations.Clear(); Me.LoreConstellations.AddRange(own);
                Me.PendingLoreDraw.Clear(); Me.PendingLoreDraw.AddRange(pend); Me.LorePicksLeft = left; Me.LoreDrawsOwed = owed;
            }
        }

        static void P7Tests()
        {
            Test("paths: lore draws are deterministic, never offer an owned constellation, and skipped ones come back", () =>
            {
                var rnd0 = W.rnd;
                try
                {
                    WithLore(new[] { 1, 5, 9 }, () =>
                    {
                        W.rnd = new SerializableRandom(4711); var a = PathLore.Draw(Me).ToList();
                        W.rnd = new SerializableRandom(4711); var b = PathLore.Draw(Me).ToList();
                        Expect(a.Count == 4 && a.SequenceEqual(b) && a.Distinct().Count() == 4, $"draws differ or aren't 4 distinct: {string.Join(",", a)} / {string.Join(",", b)}");
                        Expect(Me.LorePicksLeft == 2, $"{Me.LorePicksLeft} picks offered (want 2)");
                        for (int s = 0; s < 300; s++)
                        {
                            W.rnd = new SerializableRandom(s);
                            var d = PathLore.Draw(Me);
                            Expect(!d.Any(Me.HasLore), $"seed {s} offered an owned one: {string.Join(",", d)}");
                        }
                    });
                    // only four left
                    WithLore(Enumerable.Range(1, 20).ToArray(), () =>
                    {
                        W.rnd = new SerializableRandom(5);
                        var d = PathLore.Draw(Me);
                        Expect(d.OrderBy(x => x).SequenceEqual(new[] { 21, 22, 23, 24 }), "the last four weren't the draw: " + string.Join(",", d));
                        Expect(PathLore.Pick(Me, d[0]) && PathLore.Pick(Me, d[1]), "couldn't claim two");
                        Expect(!PathLore.Pick(Me, d[2]) && Me.PendingLoreDraw.Count == 0, "a third pick went through, or the offer stayed open");
                        var again = PathLore.Draw(Me);
                        Expect(again.OrderBy(x => x).SequenceEqual(new[] { d[2], d[3] }.OrderBy(x => x)), "the skipped two didn't come back: " + string.Join(",", again));
                    });
                }
                finally { W.rnd = rnd0; }
            });

            Test("paths: channelling Lore to 2 offers a draw; a level reached while it's open is owed; picks go through \"lorepick\"", () =>
            {
                int lv = Me.PathOfLoreLevel, souls = Me.SpendableLevels, foc = Me.Focus;
                var lore = PathScreen.Paths.First(p => p.Name == Loc.En("path_screen.lore"));
                try
                {
                    WithLore(new int[0], () =>
                    {
                        Me.PendingLoreDraw.Clear(); Me.LorePicksLeft = 0; Me.LoreDrawsOwed = 0;
                        Me.PathOfLoreLevel = 1; Me.SpendableLevels = 3;
                        PathScreen.Channel(Me, lore);
                        Expect(Me.PathOfLoreLevel == 2 && Me.PendingLoreDraw.Count == 4 && Me.LorePicksLeft == 2, $"LVL 2 gave no draw ({Me.PendingLoreDraw.Count} offered)");
                        PathScreen.Channel(Me, lore); PathScreen.Channel(Me, lore);   // to 4 with the draw still open
                        Expect(Me.LoreDrawsOwed == 1, $"LVL 4 draw not owed ({Me.LoreDrawsOwed})");
                        var first = Me.PendingLoreDraw.ToList();
                        // the turn-action kind is wired (an op only the turn loop applies in multiplayer)
                        Expect(!TurnActions.InterceptOp("lorepick", new { Id = first[0] }), "lorepick intercepted outside multiplayer");
                        PathLore.Pick(Me, first[0]); PathLore.Pick(Me, first[1]);
                        Expect(Me.LoreConstellations.Count == 2 && Me.LoreDrawsOwed == 0 && Me.PendingLoreDraw.Count == 4 && !Me.PendingLoreDraw.Any(Me.HasLore),
                            $"the owed draw didn't follow ({Me.LoreConstellations.Count} owned, {Me.PendingLoreDraw.Count} offered, owed {Me.LoreDrawsOwed})");
                    });
                }
                finally { Me.PathOfLoreLevel = lv; Me.SpendableLevels = souls; Me.Focus = foc; }
            });

            Test("paths: lore max energy and speed (Prism, Day, Night, Quetzal)", () =>
            {
                int e0 = 0; double s0 = 0;
                WithLore(new int[0], () => { e0 = Me.MaxEnergy; s0 = Me.GetSpeed(false); });
                WithLore(new[] { PathLore.Prism }, () => Expect(Me.MaxEnergy == (int)(e0 * 1.05) || Me.MaxEnergy == (int)Math.Round(e0 * 1.05) || Me.MaxEnergy > e0, $"Prism: {e0} -> {Me.MaxEnergy}"));
                WithLore(new[] { PathLore.Night }, () => Expect(Me.MaxEnergy < e0, $"Night: {e0} -> {Me.MaxEnergy}"));
                WithLore(new[] { PathLore.Day }, () => Expect(Me.MaxEnergy > e0 && Me.GetSpeed(false) <= s0, $"Day: energy {e0} -> {Me.MaxEnergy}, speed {s0} -> {Me.GetSpeed(false)}"));
                WithLore(new[] { PathLore.Quetzal }, () => Expect(Me.GetSpeed(false) > s0 && PathLore.TravelMult(Me) == 2, $"Quetzal: speed {s0} -> {Me.GetSpeed(false)}"));
            });

            Test("paths: lore damage dealt (Wyrm vs larger, Resistant per ally, Calamity below half, Night attack power)", () =>
            {
                decimal e0 = Me.Energy;
                bool Bigger(Race r) { try { return r?.Size != null && Game1.SizeDifference(r.Size, Me.Race.Size) > 0; } catch { return false; } }
                var big = W.Races.FirstOrDefault(Bigger);
                try
                {
                    WithLore(new[] { PathLore.Wyrm, PathLore.Calamity, PathLore.Night }, () =>
                    {
                        Me.Energy = Me.MaxEnergy;
                        if (big != null)
                        {
                            var giant = new Architect("ut giant", "male", big, 30, "beast", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "none", 1, false);
                            try { Expect(Math.Abs(PathLore.DealtMult(Me, giant) - 1.15) < 1e-9, $"Wyrm x{PathLore.DealtMult(Me, giant)} vs a {big.Size}"); }
                            finally { W.SubjectsToWriteAbout.Remove(giant); giant.Delete(); }
                        }
                        Expect(PathLore.DealtMult(Me, Me) == 1, "Wyrm/Calamity counted at full energy against your own size");
                        Me.Energy = Me.MaxEnergy / 2 - 1;
                        Expect(Math.Abs(PathLore.DealtMult(Me, null) - 1.10) < 1e-9, $"Calamity x{PathLore.DealtMult(Me, null)} below half");
                        Me.UpdateSelfActionsAndSuch();
                        double withNight = Me.ExtraAttackPowerPercentage;
                        Me.LoreConstellations.Remove(PathLore.Night); Me.UpdateSelfActionsAndSuch();
                        Expect(Math.Abs(withNight / Me.ExtraAttackPowerPercentage - 1.06) < 1e-6, $"Night attack power x{withNight / Me.ExtraAttackPowerPercentage}");
                    });
                    WithLore(new[] { PathLore.Resistant }, () =>
                    {
                        Me.Energy = Me.MaxEnergy;
                        int allies = PathLore.AlliesHere(Me);
                        Expect(Math.Abs(PathLore.DealtMult(Me, null) - (1 + 0.05 * allies)) < 1e-9 && allies <= 3, $"Resistant x{PathLore.DealtMult(Me, null)} with {allies} allies");
                    });
                }
                finally { Me.Energy = e0; Me.UpdateSelfActionsAndSuch(); }
            });

            Test("paths: lore damage taken at TakeDamageFromObject (Photonexus integrity, Guardian vs constructs)", () =>
            {
                var part = PartOf(Me); var cr = W.ConstructRaces.FirstOrDefault();
                Need(cr != null, "no construct race");
                var construct = new Architect("ut construct", "male", cr, 30, "beast", new EntityList<Object>(), Me.Location, Me.District, Me.Block, "none", 1, false);
                var sword = new Object(null, "shortsword", new EntityList<Material>() { W.Metals[0] }, null);
                var rnd0 = W.rnd; decimal e0 = Me.Energy, b0 = Me.Bleeding; double p0 = Me.Pain; int i0 = part.Integrity, cov0 = part.Coverage, armor0 = Me.NaturalArmor, bar0 = Me.BarrierStacks;
                int Lost(int[] ids, Architect by)
                {
                    int lost = 0;
                    WithLore(ids, () => { part.Integrity = 100; part.Coverage = 0; Me.NaturalArmor = 0; Me.BarrierStacks = 0; W.rnd = new SerializableRandom(9); part.TakeDamageFromObject(sword, 40, by, "slash"); lost = 100 - part.Integrity; });
                    return lost;
                }
                try
                {
                    int plain = Lost(new int[0], null), photo = Lost(new[] { PathLore.Photonexus }, null);
                    Expect(plain > 0 && photo == (int)(plain * 0.8), $"Photonexus: {plain} -> {photo} integrity lost (want {(int)(plain * 0.8)})");
                    int fromConstruct = Lost(new int[0], construct), guarded = Lost(new[] { PathLore.Guardian }, construct), guardedHuman = Lost(new[] { PathLore.Guardian }, null);
                    Expect(guarded < fromConstruct && guardedHuman == plain, $"Guardian: construct {fromConstruct} -> {guarded}, non-construct {plain} -> {guardedHuman}");
                }
                finally
                {
                    W.rnd = rnd0; part.Integrity = i0; part.Coverage = cov0; Me.NaturalArmor = armor0; Me.BarrierStacks = bar0; Me.Energy = e0; Me.Bleeding = b0; Me.Pain = p0;
                    W.SubjectsToWriteAbout.Remove(construct); construct.Delete(); sword.Delete();
                }
            });

            Test("paths: lore reactions at CalculateSuccessChances (Felae +5 roll/duck, Shade x1.15 in low light)", () =>
            {
                var npc = OtherLoaded(x => x.BodyParts.Any(bp => bp != null && bp.Type != null));
                var atk = new Attack("slash", npc, PartOf(Me), StrikeWith(npc));
                (int sustain, int parry, int block, int duck, int jump, int roll, int disarm, int redirect) C(int[] ids)
                {
                    (int, int, int, int, int, int, int, int) r = default;
                    WithLore(ids, () => r = Me.CalculateSuccessChances(atk, W.ReactionModifierInt, npc, 2));
                    return r;
                }
                var none = C(new int[0]); var fel = C(new[] { PathLore.Felae }); var shade = C(new[] { PathLore.Shade });
                Expect(fel.roll == Math.Min(100, none.roll + 5) && fel.duck == Math.Min(100, none.duck + 5) && fel.parry == none.parry, $"Felae roll {none.roll}->{fel.roll}, duck {none.duck}->{fel.duck}");
                bool dark = PathLore.LowLight(Me);
                Expect(dark ? shade.parry >= none.parry && (none.parry == 0 || none.parry >= 100 || shade.parry > none.parry) : shade.Equals(none),
                    $"Shade ({(dark ? "dark" : "lit")}): parry {none.parry} -> {shade.parry}");
            });

            Test("paths: lore Shiba calms 35% of first opinions and keeps them calm; never once an opinion exists", () =>
            {
                var npc = OtherLoaded(); var rnd0 = W.rnd; var calm0 = npc.LoreCalmedToward;
                try
                {
                    WithLore(new[] { PathLore.Shiba }, () =>
                    {
                        W.rnd = new SerializableRandom(31);
                        int calmed = 0;
                        for (int i = 0; i < 400; i++) { npc.LoreCalmedToward = null; if (PathLore.ShibaCalms(npc, Me, firstOpinion: true)) calmed++; }
                        Expect(calmed > 105 && calmed < 175, $"{calmed}/400 first opinions calmed (want ~140)");
                        npc.LoreCalmedToward = new HashSet<int> { Me.ID };
                        Expect(PathLore.ShibaCalms(npc, Me, firstOpinion: false), "a calmed hostile turned on the next tick");
                        npc.LoreCalmedToward = null;
                        Expect(Enumerable.Range(0, 100).All(_ => !PathLore.ShibaCalms(npc, Me, firstOpinion: false)), "calmed an opinion already formed");
                    });
                    WithLore(new int[0], () => Expect(!Enumerable.Range(0, 100).Any(_ => PathLore.ShibaCalms(npc, Me, firstOpinion: true)), "calmed without the Shiba"));
                }
                finally { W.rnd = rnd0; npc.LoreCalmedToward = calm0; }
            });

            Test("paths: lore Debtshiba picked gives +3 Charisma once; prices are full", () =>
            {
                var lore0 = Me.LoreConstellations == null ? null : new List<int>(Me.LoreConstellations);
                var draw0 = Me.PendingLoreDraw == null ? null : new List<int>(Me.PendingLoreDraw);
                int picks0 = Me.LorePicksLeft, cha0 = Me.Charisma;
                try
                {
                    Me.LoreConstellations = new List<int>();
                    Me.PendingLoreDraw = new List<int> { PathLore.Debtshiba, PathLore.Prism };
                    Me.LorePicksLeft = 2;
                    Expect(PathLore.Pick(Me, PathLore.Debtshiba), "couldn't pick it");
                    Expect(Me.Charisma == cha0 + 3, $"CHA {cha0} -> {Me.Charisma}");
                    Expect(!PathLore.Pick(Me, PathLore.Debtshiba) && Me.Charisma == cha0 + 3, "picked twice / given twice");
                    Expect(PathLore.BuyPrice(Me, 40) == 40 && PathLore.ChromaFragments(Me) == 10, "still a discount");
                }
                finally { Me.LoreConstellations = lore0; Me.PendingLoreDraw = draw0; Me.LorePicksLeft = picks0; Me.Charisma = cha0; }
            });

            Test("paths: lore regen tick (Serpent bleed x0.7, Shobe +3 a second)", () =>
            {
                double c0 = W.Cycle; decimal e0 = Me.Energy, b0 = Me.Bleeding; int cc0 = Me.CombatCycles, fire0 = Me.FireSeconds;
                decimal Delta(int[] ids, decimal bleed)
                {
                    decimal d = 0;
                    WithLore(ids, () => { W.Cycle = Math.Floor(c0 / 60) * 60 + 60; Me.Energy = 50; Me.Bleeding = bleed; Me.CombatCycles = 50; Me.FireSeconds = 0; Me.UpdateSelfActionsAndSuch(); d = Me.Energy - 50; });
                    return d;
                }
                try
                {
                    decimal plain = Delta(new int[0], 10), serp = Delta(new[] { PathLore.Serpent }, 10);
                    Expect(serp - plain == 3, $"Serpent: a 10-stack tick {plain} -> {serp} (want 3 less drained)");
                    decimal rest = Delta(new int[0], 0), shobe = Delta(new[] { PathLore.Shobe }, 0);
                    Expect(shobe - rest == 3, $"Shobe: {rest} -> {shobe} (want +3)");
                }
                finally { W.Cycle = c0; Me.Energy = e0; Me.Bleeding = b0; Me.CombatCycles = cc0; Me.FireSeconds = fire0; }
            });

            Test("paths: lore Nightfell halves blindness, Isofractal +1 imbuement slot, Lair 1.5x proficiency XP", () =>
            {
                int bl0 = Me.BlindCycles; string cause0 = Me.BlindCause;
                var prof0 = Me.Proficiencies.ToList();
                try
                {
                    WithLore(new[] { PathLore.Nightfell, PathLore.Isofractal, PathLore.Lair }, () =>
                    {
                        Me.BlindCycles = 0; Me.InflictBlind(100, "ut");
                        Expect(Me.BlindCycles == 50 && Me.BlindCause == "ut", $"Nightfell: 100 -> {Me.BlindCycles}");
                        Expect(Me.ImbuementCapNow == Me.Creativity + 4, $"Isofractal cap {Me.ImbuementCapNow}");
                        int x0 = Me.Proficiencies.First(p => p.Item1 == "throwing").Item2;
                        Me.ChangeXP("throwing", 10);
                        Expect(Me.Proficiencies.First(p => p.Item1 == "throwing").Item2 == x0 + (int)Math.Round(15 * Architect.PlayerXpGain, MidpointRounding.AwayFromZero), "Lair: 10 XP gave " + (Me.Proficiencies.First(p => p.Item1 == "throwing").Item2 - x0));
                    });
                    WithLore(new int[0], () => { Me.BlindCycles = 0; Me.InflictBlind(100, "ut"); Expect(Me.BlindCycles == 100 && Me.ImbuementCapNow == Me.Creativity + 3, "halved / raised without the constellations"); });
                }
                finally { Me.BlindCycles = bl0; Me.BlindCause = cause0; Me.Proficiencies.Clear(); Me.Proficiencies.AddRange(prof0); }
            });

            Test("paths: lore Cnidriarch stuns ~5% of melee attackers that land a hit", () =>
            {
                var npc = OtherLoaded(); var rnd0 = W.rnd; int u0 = npc.UnconsciousCycles;
                try
                {
                    WithLore(new[] { PathLore.Cnidriarch }, () =>
                    {
                        W.rnd = new SerializableRandom(12);
                        int stuns = 0;
                        for (int i = 0; i < 1000; i++) { npc.UnconsciousCycles = 0; if (PathLore.OnMeleeHitTaken(Me, npc, null)) { stuns++; Expect(npc.UnconsciousCycles == 15, "stun isn't 15 cycles"); } }
                        Expect(stuns > 25 && stuns < 80, $"{stuns}/1000 stunned (want ~50)");
                    });
                }
                finally { W.rnd = rnd0; npc.UnconsciousCycles = u0; }
            });

            Test("paths: lore Moari stands on weaker legs, Cassartrae keeps a weapon in a weaker hand", () =>
            {
                var legs = Me.BodyParts.Where(bp => bp?.Type != null && new[] { "leg", "tentacle", "wing", "fin", "sludge", "sphere", "shard" }.Any(bp.Type.Contains)).ToList();
                Need(legs.Count >= 2, "no legs");
                var li0 = legs.Select(l => l.Integrity).ToList();
                var hand = Me.MainInteractionAppendage; Need(hand != null, "no main hand");
                int h0 = hand.Integrity; var held0 = Me.MainHeldObject;
                var floor = Me.Room != null ? Me.Room.Objects : Me.Block.Objects;
                var knife = new Object(null, "dagger", new EntityList<Material>() { W.Metals[0] }, null);
                try
                {
                    foreach (var l in legs) l.Integrity = 20;
                    WithLore(new int[0], () => Expect(!Me.CanStand(), "stood on 20-integrity legs without the Moari"));
                    WithLore(new[] { PathLore.Moari }, () => Expect(Me.CanStand(), "the Moari couldn't stand on 20-integrity legs"));
                    for (int i = 0; i < legs.Count; i++) legs[i].Integrity = li0[i];

                    hand.Integrity = 45;
                    WithLore(new[] { PathLore.Cassartrae }, () => { Me.MainHeldObject = knife; Me.UpdateSelfActionsAndSuch(); Expect(Me.MainHeldObject == knife, "the Cassartrae dropped it at 45 hand integrity"); });
                    WithLore(new int[0], () => { Me.MainHeldObject = knife; Me.UpdateSelfActionsAndSuch(); Expect(Me.MainHeldObject == null, "kept it at 45 hand integrity without the Cassartrae"); });
                }
                finally
                {
                    for (int i = 0; i < legs.Count; i++) legs[i].Integrity = li0[i];
                    hand.Integrity = h0; Me.MainHeldObject = held0; floor.Remove(knife); hand.OopsIDroppedIt = false; knife.Delete();
                }
            });

            Test("paths: lore Luminarch heals 30% more from a salve; Archaix examine shows the hidden details", () =>
            {
                double p0 = Me.Pain; decimal e0 = Me.Energy; int hs0 = Me.HealStrikes, cc0 = Me.CombatCycles, ds0 = Me.DestabilizedCycles, cd0 = Me.CooldownCycles;
                var npc = OtherLoaded(); int bl0 = Me.BlindCycles;
                try
                {
                    WithLore(new[] { PathLore.Luminarch, PathLore.Archaix }, () =>
                    {
                        Me.Pain = 100; Me.Energy = 50; Me.HealStrikes = 0; Me.CombatCycles = 0;
                        var salve = Item("salve", W.Fibers[0]);
                        Run("consume", salve);
                        Expect(Math.Abs(Me.Pain - (100 - 35 * 1.3)) < 0.01 && Me.Energy == 50 + 5 * 1.3m, $"salve: pain {Me.Pain}, energy {Me.Energy} (want {100 - 35 * 1.3}, {50 + 5 * 1.3m})");
                        Me.BlindCycles = 0;
                        var said = Run("examine", npc);
                        Expect(Said(said, "[The Archaix] Level") && Said(said, "Opinion of"), "no Archaix lines: " + string.Join(" | ", said.Take(6)));
                    });
                    WithLore(new int[0], () => { Me.BlindCycles = 0; Expect(!Said(Run("examine", npc), "[The Archaix]"), "Archaix lines without it"); });
                }
                finally { Me.Pain = p0; Me.Energy = e0; Me.HealStrikes = hs0; Me.CombatCycles = cc0; Me.DestabilizedCycles = ds0; Me.CooldownCycles = cd0; Me.BlindCycles = bl0; }
            });
        }
    }
}
