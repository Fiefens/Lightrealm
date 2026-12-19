using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        // escape odds, enemies' paths and the hints about them, spell tomes
        static void EnemyTests()
        {
            Test("enemies: escape is decided by the one best placed to stop you, by level, agility and size", () =>
            {
                var two = OthersLoaded(2, Humanoid); var a = two[0]; var b = two[1];
                var sa = new NpcSnap(a); var sb = new NpcSnap(b);
                int lv = Me.Level, aa = a.Agility, ba = b.Agility;
                try
                {
                    Me.Level = 5; a.Level = 5; b.Level = 5; a.Agility = b.Agility = Me.Agility;
                    int even = Escape.Against(Me, a);
                    b.Level = 9; int strong = Escape.Against(Me, b);
                    Expect(strong < even, $"level 9 ({strong}) is no harder to escape than level 5 ({even})");
                    b.Level = 5; b.Agility = Me.Agility + 5;
                    Expect(Escape.Against(Me, b) < even, "an agile foe is no harder to escape");
                    Expect(Escape.EaseOf(100) == EscapeEase.Trivial && Escape.EaseOf(75) == EscapeEase.Easier && Escape.EaseOf(20) == EscapeEase.Harder, "the words don't match the odds");
                    Me.Level = 30; a.Level = 1;
                    Expect(Escape.Against(Me, a) >= Escape.TrivialFrom, $"level 30 from level 1 gives {Escape.Against(Me, a)}");
                    foreach (var e in Enum.GetValues(typeof(EscapeEase)).Cast<EscapeEase>()) Expect(!Escape.Name(e).Contains("escape."), "no word for " + e);
                }
                finally { Me.Level = lv; a.Agility = aa; b.Agility = ba; sa.Restore(); sb.Restore(); }
            });

            Test("enemies: with nobody after you, getting away always works", () =>
            {
                Need(Escape.Chasers(Me).Count == 0, "someone's after the player");
                Expect(Me.EscapeChance() == 100 && Escape.EaseOf(Me.EscapeChance()) == EscapeEase.Trivial, $"{Me.EscapeChance()}%");
            });

            Test("enemies: paths - the Calamity walks them whatever its level, up to 6; level 8 is for the strongest; off means the old rule", () =>
            {
                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); bool rolled = npc.KitRolled, was = EnemyPaths.Free; int id = npc.ID;
                try
                {
                    NpcSnap.ZeroPaths(npc); npc.KitRolled = false; npc.IsCalamity = true;
                    int walk = 0, over = 0, n = 0;
                    foreach (var x in W.AllHistoricalArchitects.Where(x => x != null && x.IsAlive && Humanoid(x) && !x.KitRolled && EnemyPaths.Walking(x).Path < 0).Take(400))
                    {
                        bool c = x.IsCalamity; int l = x.Level;
                        try
                        {
                            x.IsCalamity = true; x.Level = 2;
                            var (p, at) = EnemyPaths.For(x);
                            n++;
                            if (p >= 0) walk++;
                            if (at > EnemyPaths.FreeCap) over++;
                            Expect(EnemyPaths.For(x) == (p, at), "the answer changed on asking again");
                            x.Level = 10;
                            Expect(EnemyPaths.For(x).Path < 0 || EnemyPaths.For(x).Level == 8, $"level 10: path level {EnemyPaths.For(x).Level}");
                        }
                        finally { x.IsCalamity = c; x.Level = l; }
                    }
                    Need(n >= 20, "too few people to count");
                    Expect(walk > n * 0.55, $"{walk} of {n} Calamity members walk a path");
                    Expect(over == 0, $"{over} past path level {EnemyPaths.FreeCap} at level 2");
                    Record("enemies: Calamity members on a path", "INFO", $"{walk} of {n}");
                    npc.Level = 3;
                    EnemyPaths.Free = false;
                    Expect(EnemyPaths.For(npc).Level <= 2, $"switched off, a level 3 walks at {EnemyPaths.For(npc).Level}");
                }
                finally { EnemyPaths.Free = was; npc.KitRolled = rolled; snap.Restore(); }
            });

            Test("enemies: a place's omen names the kind of place and comes from who's there", () =>
            {
                int said = 0;
                foreach (var l in W.AllLocations.Where(l => l != null && l.Districts.Count > 0))
                {
                    foreach (var o in EnemyPaths.Omens(l))
                    {
                        said++;
                        Expect(!o.Contains("{") && !o.Contains("omen.") && o.EndsWith("."), o);
                    }
                }
                Expect(said > 0, "nowhere has an omen");
                Record("enemies: omens", "INFO", $"{W.AllLocations.Count(l => l != null && l.Districts.Count > 0 && EnemyPaths.Omens(l).Count > 0)} of {W.AllLocations.Count} places");
            });

            Test("enemies: a Path of Reality foe works on its own gear, then on yours", () =>
            {
                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); Beside(npc);
                var held = Me.MainHeldObject; int op = npc.GetOpinion(Me);
                var parts = npc.BodyParts.Select(p => (p, p.Integrity, p.RealityAugmented)).ToList();
                var sword = new Object(null, "shortsword", new EntityList<Material> { W.Metals[0] }, null) { Owner = Me };
                try
                {
                    NpcSnap.ZeroPaths(npc); npc.PathOfRealityLevel = 6; npc.Energy = npc.MaxEnergy; npc.SetOpinion(Me, -200, "none"); Hunt(npc, Me); SetDist(npc, Me, 0);
                    Me.MainHeldObject = sword;
                    double heat = sword.HeatInCelsius; bool fortified = false;
                    for (int i = 0; i < 200 && sword.HeatInCelsius <= heat; i++)
                    {
                        npc.CooldownCycles = 0; npc.Energy = npc.MaxEnergy; npc.Brain = null;
                        EnemyAI.TryAct(npc, Me);
                        fortified |= npc.BodyParts.Any(p => p.RealityAugmented);
                    }
                    Expect(fortified, "it never hardened itself");
                    Expect(sword.HeatInCelsius > heat, "200 turns and the weapon's no hotter");
                    Expect(!sword.RealityAugmented, "the warp used up the player's own change to it");
                }
                finally
                {
                    Me.MainHeldObject = held; Me.Inventory.Remove(sword); Me.Block?.Objects.Remove(sword); Me.Room?.Objects.Remove(sword);
                    foreach (var (p, i, r) in parts) { p.Integrity = i; p.RealityAugmented = r; }
                    npc.SetOpinion(Me, op, "none"); snap.Restore();
                }
            });

            Test("tomes: every spell has one, it reads, it teaches, and it isn't written down as an artifact", () =>
            {
                var known = new EntityList<Entity>(Me.SpellsKnown); int cool = Me.CooldownCycles; int arts = W.AllArtifacts.Count;
                try
                {
                    foreach (var spell in W.AllSpells)
                    {
                        Me.SpellsKnown.Clear();
                        var t = Tomes.Make(spell);
                        Expect(Tomes.Is(t) && t.Name.Contains(spell.Metadata), "not a tome: " + t.Name);
                        Me.Inventory.Add(t);
                        Run("read_object", t);
                        Me.Inventory.Remove(t);
                        Expect(Me.SpellsKnown.Contains(spell), "reading taught no " + spell.Metadata);
                    }
                    Expect(W.AllArtifacts.Count == arts, "tomes were filed as artifacts");
                }
                finally { Me.SpellsKnown = known; Me.CooldownCycles = cool; }
            });

            Test("tomes: shelves hold one now and then, more in libraries; casters carry one of theirs", () =>
            {
                Block b = Me.Block ?? Me.District.DistrictMap[0];
                int Count(string type)
                {
                    int found = 0;
                    for (int i = 0; i < 300; i++)
                    {
                        var s = new Structure(type, new EntityList<Object>(), new EntityList<Room>(), b, new EntityList<Material> { W.Woods[0] }, new List<string>(), new List<string>(), 3, 0, 0);
                        var r = new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>());
                        if (type == "library") r.Objects.Add(new Object(null, "bookcase", new EntityList<Material> { W.Woods[0] }, null));
                        Tomes.Shelve(r);
                        found += r.Objects.Sum(o => o.ContainedObjects.Count(Tomes.Is));
                        foreach (var k in W.UniqueNameCatalogue.Where(p => p.Value == s).Select(p => p.Key).ToList()) W.UniqueNameCatalogue.Remove(k);
                        W.SubjectsToWriteAbout.Remove(s);
                    }
                    return found;
                }
                int lib = Count("library"), house = Count("house"), market = Count("market");
                Record("tomes: in 300 rooms", "INFO", $"library {lib}, house {house}, market {market}; one sells for {Tomes.Make(W.AllSpells[0]).Value()}");
                Expect(lib > 90 && lib < 180, $"{lib} in 300 library rooms");
                Expect(house > 2 && house < 40, $"{house} in 300 house rooms");
                Expect(market == 0, "a market shelved one");

                var npc = OthersLoaded(1, Humanoid)[0]; var snap = new NpcSnap(npc); var bag = new EntityList<Object>(npc.Inventory);
                try
                {
                    npc.SpellsKnown = new EntityList<Entity> { W.AllSpells[3] };
                    for (int i = 0; i < 60; i++) Tomes.Carry(npc);
                    var got = npc.Inventory.Where(Tomes.Is).ToList();
                    Expect(got.Count > 10 && got.Count < 40 && got.All(t => t.SpecialKnowledge == W.AllSpells[3]), $"{got.Count} of 60");
                }
                finally { npc.Inventory = bag; snap.Restore(); }
            });
        }
    }
}
