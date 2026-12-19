using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void ConsoleTests()
        {
            bool Type(string line) => ConsoleCommands.TryHandle(Me, line);
            void Silent(System.Action body)
            {
                int ann = Game1.Announcements.Count, exp = Game1.Exposition.Count;
                double cycle = W.Cycle; int cd = Me.CooldownCycles;
                body();
                Expect(Game1.Announcements.Count == ann, "said something: " + string.Join(" | ", Game1.Announcements.Skip(ann).Select(a => a.Data)));
                Expect(Game1.Exposition.Count == exp, "added exposition");
                Expect(W.Cycle == cycle && Me.CooldownCycles == cd, $"took time (cycle {cycle} -> {W.Cycle}, cooldown {cd} -> {Me.CooldownCycles})");
            }

            Test("console: off by default, a / line runs as an ordinary prompt", () =>
            {
                W.ConsoleEnabled = false;
                int inv = Me.Inventory.Count;
                Expect(!Type("/item dagger " + W.Metals[0].Name), "a / line was taken while console commands are off");
                Expect(Me.Inventory.Count == inv, "an item appeared while off");
            });

            Test("console: /item spawns an ownerless, creatorless item of one material", () =>
            {
                W.ConsoleEnabled = true;
                try
                {
                    var metal = W.Metals.OrderBy(m => m.ID).First();
                    int before = Me.Inventory.Count;
                    Silent(() => Expect(Type("/item dagger " + metal.Name), "not taken"));
                    Expect(Me.Inventory.Count == before + 1, $"pack {before} -> {Me.Inventory.Count}");
                    var o = Me.Inventory.Last();
                    Expect(o.Type == "dagger" && o.Materials.Count == 1 && o.Materials[0] == metal && o.Owner == null && o.Creator == null, $"made {o.Type} of {string.Join(",", o.Materials.Select(m => m.Name))}, owner {o.Owner?.ID}, creator {o.Creator?.ID}");
                    Silent(() => Type("/item big cup " + metal.Name + " 3"));
                    Expect(Me.Inventory.Count(x => x.Type == "big cup" && x.Materials[0] == metal) >= 3, "multi-word type with a count didn't make 3");
                    int n = Me.Inventory.Count;
                    Silent(() => Type("/item notathing " + metal.Name));
                    Silent(() => Type("/item dagger notamaterial"));
                    Expect(Me.Inventory.Count == n, "nonsense made an item");
                }
                finally { W.ConsoleEnabled = false; }
            });

            Test("console: /learn and /unlearn paths, spells, skills, invocations", () =>
            {
                W.ConsoleEnabled = true;
                try
                {
                    Silent(() => Type("/learn path shadow 5"));
                    Expect(Me.PathOfShadowLevel == 5, $"shadow {Me.PathOfShadowLevel}");
                    Silent(() => Type("/unlearn path shadow"));
                    Expect(Me.PathOfShadowLevel == 0, $"shadow after unlearn {Me.PathOfShadowLevel}");
                    Silent(() => Type("/learn spell water bolt"));
                    Expect(Me.SpellsKnown.Any(s => s.Metadata == "water bolt"), "water bolt not learned");
                    Silent(() => Type("/unlearn spell water bolt"));
                    Expect(!Me.SpellsKnown.Any(s => s.Metadata == "water bolt"), "water bolt not forgotten");
                    Silent(() => Type("/learn skill all"));
                    Expect(W.AllSkills.All(k => Me.SkillsKnown.Any(s => s.Metadata == k.Metadata)), "not every skill learned");
                    Silent(() => Type("/unlearn skills all"));
                    Expect(Me.SkillsKnown.Count == 0, $"{Me.SkillsKnown.Count} skills left");
                    Silent(() => Type("/learn invocation siphon"));
                    Expect(Me.Invocations.Contains("siphoning"), "siphoning not learned");
                    Silent(() => Type("/unlearn invocation siphoning"));
                    Expect(!Me.Invocations.Contains("siphoning"), "siphoning not forgotten");
                }
                finally { W.ConsoleEnabled = false; }
            });

            Test("console: /invincible keeps you up through a killing blow", () =>
            {
                W.ConsoleEnabled = true;
                try
                {
                    Silent(() => Type("/invincible"));
                    Expect(Me.Invincible, "not invincible");
                    Me.Energy = -500; Me.Pain = 999; Me.Bleeding = 50;
                    ConsoleCommands.KeepUp(Me);
                    Expect(Me.IsAlive && Me.Energy >= Me.MaxEnergy && Me.Pain == 0 && Me.Bleeding == 0, $"alive {Me.IsAlive} energy {Me.Energy} pain {Me.Pain} bleed {Me.Bleeding}");
                    Silent(() => Type("/invincible off"));
                    Expect(!Me.Invincible, "still invincible after off");
                }
                finally { Me.Invincible = false; W.ConsoleEnabled = false; }
            });

            Test("console: /spawn makes a person of that race beside you", () =>
            {
                W.ConsoleEnabled = true;
                try
                {
                    var race = Me.Race;
                    var here = Me.Room != null ? Me.Room.Architects : Me.Block.Architects;
                    int before = here.Count;
                    Silent(() => Type($"/spawn {race.Name} female 33 4 guard"));
                    Expect(here.Count == before + 1, $"people here {before} -> {here.Count}");
                    var a = here.Last();
                    Expect(a.Race == race && a.Sex == "female" && a.Age == 33 && a.Profession == "guard" && Game1.LoadedArchitects.Contains(a) && Me.District.DistrictArchitects.Contains(a),
                           $"race {a.Race?.Name} sex {a.Sex} age {a.Age} role {a.Profession} loaded {Game1.LoadedArchitects.Contains(a)}");
                    var wild = W.WildRaces.OrderBy(r => r.ID).FirstOrDefault();
                    if (wild != null)
                    {
                        Silent(() => Type("/spawn " + wild.Name));
                        Expect(here.Last().Race == wild, "wild race not spawned");
                    }
                }
                finally { W.ConsoleEnabled = false; }
            });
        }
    }
}
