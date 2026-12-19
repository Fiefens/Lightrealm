using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        static void UiRoundTests()
        {
            Test("uiround: every typed line goes in the Up history, waits included, newest last, no back-to-back repeats", () =>
            {
                var saved = Me.PreviousPrompts.ToList(); int idx = Me.PromptIndex; string sp = Me.SavedPrompt;
                try
                {
                    Me.PreviousPrompts.Clear(); Me.PreviousPrompts.Add("");
                    Me.RememberPrompt("look around");
                    Me.RememberPrompt("wait five cycles");
                    Me.RememberPrompt("wait five cycles");
                    Me.RememberPrompt("  ");
                    Expect(Me.PreviousPrompts.SequenceEqual(new[] { "", "look around", "wait five cycles" }), string.Join(" | ", Me.PreviousPrompts));
                    Expect(Me.PromptIndex == 0 && Me.SavedPrompt == "", "navigation not reset");
                    for (int i = 0; i < 150; i++) Me.RememberPrompt("cmd " + i);
                    Expect(Me.PreviousPrompts.Count == 101 && Me.PreviousPrompts[0] == "" && Me.PreviousPrompts.Last() == "cmd 149", $"cap: {Me.PreviousPrompts.Count}");
                }
                finally { Me.PreviousPrompts.Clear(); Me.PreviousPrompts.AddRange(saved); Me.PromptIndex = idx; Me.SavedPrompt = sp; }
            });

            Test("uiround: 'open void' stays a command with a void in the room; subjects still swap elsewhere", () =>
            {
                var voidThing = new Object(null, "void", new EntityList<Material> { W.Metals[0] }, null);
                var sword = new Object(null, "dagger", new EntityList<Material> { W.Metals[0] }, null);
                var subs = new List<Entity> { voidThing };
                string r = Game1.PlaceSubjects(Loc.En("game1.open_void"), new Dictionary<string, Entity> { ["void"] = voidThing }, ref subs);
                Expect(r == Loc.En("game1.open_void") && Game1.CommandIdForPhrase(r) == "open_void", r);
                Expect(Game1.CommandIdForPhrase(Loc.En("game1.enter_void")) == "enter_void", Loc.En("game1.enter_void"));
                subs = new List<Entity> { sword, voidThing };
                r = Game1.PlaceSubjects("put dagger in void", new Dictionary<string, Entity> { ["dagger"] = sword, ["void"] = voidThing }, ref subs);
                Expect(r == "put ~ in void" && Game1.CommandIdForPhrase(r) == "put_in_void" && subs.Count == 1 && subs[0] == sword, r + " / " + subs.Count);
                subs = new List<Entity> { sword };
                r = Game1.PlaceSubjects("drop dagger", new Dictionary<string, Entity> { ["dagger"] = sword }, ref subs);
                Expect(r == "drop ~" && subs.Count == 1, r);
            });

            Test("uiround: the 'beyond you' warning counts only those who'd fight the party", () =>
            {
                var d = W.AllLocations.Where(l => W.SettlementTypes.Contains(l.Type)).SelectMany(l => l.Districts)
                    .FirstOrDefault(dd => dd.DistrictArchitects.Any(a => a != null && a.IsAlive && !a.Bound && !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a)));
                Need(d != null, "no settlement with residents");
                var loc = d.Location;
                var others = d.DistrictArchitects.Where(a => a != null && a.IsAlive && !a.Bound).ToList();
                var npc = others.First(a => !W.GamePlayerAssociation.ActiveParty.Architects.Contains(a));
                var levels = others.ToDictionary(a => a, a => a.Level);
                var tags = npc.OppositionTags.ToList(); int mine = Me.Level;
                int g = loc.GuardiansInNetwork, an = loc.AnimalsInNetwork;
                try
                {
                    foreach (var a in others) a.Level = 1;
                    loc.GuardiansInNetwork = 0; loc.AnimalsInNetwork = 0;
                    Me.Level = 1; npc.Level = 9; npc.OppositionTags.Clear();
                    foreach (var p in W.GamePlayerAssociation.ActiveParty.Architects) npc.RemoveOpinion(p);
                    Expect(Threat.LocationLevel(loc) < 9 && !Threat.Hostiles(loc).Contains(npc), $"a peaceful level 9 in a {loc.Type} counted against a level 1 party (level {Threat.LocationLevel(loc)})");
                    npc.OppositionTags.Add("intruders");
                    Expect(Threat.Dangerous(loc), $"a level 9 who attacks intruders read as {Threat.Assess(loc)}");
                    npc.OppositionTags.Clear();
                    npc.SetOpinion(Me, -247, "anger");
                    Expect(Threat.Dangerous(loc), $"a level 9 who hates the party read as {Threat.Assess(loc)}");
                }
                finally
                {
                    foreach (var kv in levels) kv.Key.Level = kv.Value;
                    npc.OppositionTags.Clear(); npc.OppositionTags.AddRange(tags); npc.RemoveOpinion(Me);
                    Me.Level = mine; loc.GuardiansInNetwork = g; loc.AnimalsInNetwork = an;
                }
            });

            Test("uiround: only something huge weighs enough for the companion's line", () =>
            {
                int end = Me.Endurance;
                try
                {
                    Me.Endurance = 1;
                    var big = new Object(null, "dagger", new EntityList<Material> { W.Metals[0] }, null) { Weight = 20000 };
                    var small = new Object(null, "dagger", new EntityList<Material> { W.Metals[0] }, null) { Weight = 1500 };
                    Expect(CompanionDirector.HeavyPct(Me, big) == 70, $"20 kg (capped at 70): {CompanionDirector.HeavyPct(Me, big)}%");
                    Expect(CompanionDirector.HeavyPct(Me, small) < CompanionDirector.HeavyFrom, $"1.5 kg: {CompanionDirector.HeavyPct(Me, small)}%");
                    big.IsMagical = true;
                    Expect(CompanionDirector.HeavyPct(Me, big) < CompanionDirector.HeavyFrom, "a magical 20 kg thing counts a fifth");
                    Expect(Loc.Has("companion.first.heavy") && Loc.Has("companion.first.heal"), "new lines missing from English.xlsx");
                }
                finally { Me.Endurance = end; }
            });

            Test("uiround: orbs are baubles, not healing", () =>
            {
                var orb = new Object(null, "orb", new EntityList<Material> { W.Metals[0] }, null);
                Expect(Game1.InventoryCategory(orb) != Loc.En("game1.healing"), Game1.InventoryCategory(orb));
            });
        }
    }
}
