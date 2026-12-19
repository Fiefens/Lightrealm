using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static partial class UnitTests
    {
        // LIGHTREALM_UITEST=roundshots (with LIGHTREALM_UISHOT): pictures of this round's screens, into LIGHTREALM_SHOTDIR
        static int _shot = -1, _shotFrames;
        static void RoundShots(Game1 game)
        {
            if (_shot < 0 || ++_shotFrames > 60)
            {
                _shot++; _shotFrames = 0;
                WaitControl.Close();
                switch (_shot)
                {
                    case 0:
                        Game1.SwitchState("partyturn", true);
                        break;
                    case 1:
                        WaitControl.Open();
                        break;
                    case 2:
                        for (int i = 0; i < 14; i++) Me.Inventory.Add(new Object(null, i % 2 == 0 ? "dagger" : "longsword", new EntityList<Material> { W.Metals[i % W.Metals.Count] }, null));
                        Game1.SwitchState("imbuementmanage", true);
                        break;
                    case 3:
                        Game1.SwitchState("partyturn", true);
                        break;
                    default:
                        game.Exit();
                        return;
                }
            }
            if (_shot == 3 && _shotFrames == 10)
            {
                UIPreview.InjectKeys.Add(Keys.Escape);
            }
            if (_shotFrames == 45)
            {
                UIPreview.ShotName = System.IO.Path.Combine(Environment.GetEnvironmentVariable("LIGHTREALM_SHOTDIR") ?? ".", $"round_{_shot}.png");
                UIPreview.ExitAfterShot = false;
                UIPreview.ReadyToShoot = true;
            }
        }

        // the Chronicle playtest round of 2026-12-11
        static void ChronicleRoundTests()
        {
            Test("chronicle: players learn 2.5x as fast, others as before, and a level past 2 counts a little less", () =>
            {
                var npc = Npc();
                int mine = Me.GetXP("dodging"), theirs = npc.GetXP("dodging");
                Me.ChangeXP("dodging", 10); npc.ChangeXP("dodging", 10);
                int got = Me.GetXP("dodging") - mine, npcGot = npc.GetXP("dodging") - theirs;
                Expect(got >= 25 && npcGot == 10, $"player +{got}, other +{npcGot}");
                Expect(Me.ProficiencyEffect(2) == 2 && Math.Abs(Me.ProficiencyEffect(6) - 5.6) < 0.001 && npc.ProficiencyEffect(6) == 6, $"{Me.ProficiencyEffect(6)} / {npc.ProficiencyEffect(6)}");
            });

            Test("chronicle: an intruder-hater who is talked down stays down; friends and beasts aren't persuadable", () =>
            {
                var npc = Npc();
                bool hadTag = npc.OppositionTags.Contains("intruders");
                npc.OppositionTags.Add("intruders");
                npc.SetOpinion(Me.ArchitectILookLike, -247, "anger"); npc.Task = "killtarget"; npc.TargetArchitect = Me;
                Persuasion.Waiting.Clear();
                Expect(Persuasion.Begin(Me, npc) == null, "couldn't start");
                Persuasion.Resolve(Me.ID, true);
                Expect(npc.GetOpinion(Me.ArchitectILookLike) >= 50 && npc.TargetArchitect == null, $"opinion {npc.GetOpinion(Me.ArchitectILookLike)}");
                while (npc.OppositionTags.Remove("intruders")) { }
                npc.CombatCycles = 0;
                Expect(Persuasion.Begin(Me, npc) != null && !Persuasion.Waiting.ContainsKey(Me.ID), "a bystander was talked round about nothing");
                if (hadTag) npc.OppositionTags.Add("intruders");
            });

            Test("chronicle: 'drop unused' leaves what's held, channeled, and money; no time passes", () =>
            {
                var bag = Me.Inventory.ToList(); var held = Me.MainHeldObject; int cd = Me.CooldownCycles;
                var junk = new Object(null, "dagger", new EntityList<Material> { W.Metals[0] }, null);
                var money = new Object(null, "fragment", new EntityList<Material> { W.Vitalium }, null);
                try
                {
                    Me.Inventory.Clear(); Me.Inventory.Add(junk); Me.Inventory.Add(money);
                    Expect(UnusedItems.Of(Me).SequenceEqual(new[] { junk }), UnusedItems.Of(Me).Count + " listed");
                    UnusedItems.Drop(Me, 0);
                    Expect(!Me.Inventory.Contains(junk) && Me.Inventory.Contains(money) && Me.MainHeldObject == held, "wrong things dropped");
                    Expect((Me.Room != null ? Me.Room.Objects : Me.Block.Objects).Contains(junk), "it isn't on the ground");
                    Expect(Me.CooldownCycles == cd, "it took time");
                    Me.Inventory.Add(junk); (Me.Room != null ? Me.Room.Objects : Me.Block.Objects).Remove(junk);
                    UnusedItems.Drop(Me, junk.ID);
                    Expect(!Me.Inventory.Contains(junk), "clicking one name didn't drop it");
                }
                finally
                {
                    (Me.Room != null ? Me.Room.Objects : Me.Block.Objects).Remove(junk);
                    Me.Inventory.Clear(); foreach (var o in bag) Me.Inventory.Add(o);
                }
            });

            Test("chronicle: a caravan leaves its captives behind and hires someone free", () =>
            {
                bool Hand(Architect a) => a != null && a.IsAlive && a.Group == null && !a.Bound && a.Age >= Architect.AdultAge && a.Age <= 60 && W.HumanoidRaces.Contains(a.Race) && !Game1.LoadedArchitects.Contains(a);
                var l = W.AllLocations.FirstOrDefault(x => W.SettlementTypes.Contains(x.Type) && x.Districts.Sum(d => d.DistrictArchitects.Count(Hand)) >= 2);
                Need(l != null, "no settlement with free people");
                var crew = l.Districts.SelectMany(d => d.DistrictArchitects).First(Hand);
                var g = new Group(new EntityList<Architect> { crew }, "trade", crew, l);
                crew.Group = g; crew.Bound = true;
                try
                {
                    Caravans.Refresh(g, l);
                    Expect(!g.Architects.Contains(crew) && crew.Group == null, "the captive is still on the rolls");
                    Expect(g.Architects.Count == 1 && !g.Architects[0].Bound && g.Leader == g.Architects[0], $"{g.Architects.Count} hired");
                }
                finally { crew.Bound = false; foreach (var a in g.Architects) a.Group = null; }
            });

            Test("chronicle: a path already picked means no suggestions; Chronicle shows none unless asked to", () =>
            {
                int mode = PathSuggest.Mode, souls = Me.PathOfBodyLevel; var drift = W.Drift;
                try
                {
                    foreach (var p in PathScreen.Paths) Need(p.Get(Me) == 0, "has a path");
                    W.Drift = null; PathSuggest.Mode = 0;
                    Expect(PathSuggest.Suggest(Me).Count == 0, "suggested outside Drift");
                    PathSuggest.Mode = 1;
                    Expect(PathSuggest.Suggest(Me).Count > 0, "'always' shows none");
                    Me.PathOfBodyLevel = 1;
                    Expect(PathSuggest.Suggest(Me).Count == 0, "suggested to someone with a path");
                }
                finally { PathSuggest.Mode = mode; Me.PathOfBodyLevel = souls; W.Drift = drift; }
            });

            Test("chronicle: from a port you sail on without a raft, and stop sailing on land", () =>
            {
                var p = W.GamePlayerAssociation.ActiveParty;
                Region At(int x, int z) => x < 0 || z < 0 || x >= W.Width || z >= W.Length ? null : W.WorldMap[x + z * W.Width];
                var spot = W.WorldMap.Where(r => r?.Biome == "ocean" && r.Location == null && r.Units.Count == 0).Select(r => (Port: r, Sea: At(r.X + 1, r.Z), Land: At(r.X - 1, r.Z)))
                    .FirstOrDefault(t => t.Sea?.Biome == "ocean" && t.Sea.Location == null && t.Land != null && t.Land.Biome is not ("ocean" or "void" or "ethereal"));
                Need(spot.Port != null, "no such shore");
                int x0 = p.MapCursorX, z0 = p.MapCursorZ, d0 = p.MapCursorDistrict; string name = spot.Port.PortName; var vessel = p.Vessel; string gs = Game1.GameState;
                var rafts = p.Architects.SelectMany(a => a.Inventory.Where(o => o.Type == "raft").Select(o => (a, o))).ToList();
                try
                {
                    foreach (var (a, o) in rafts) a.Inventory.Remove(o);
                    p.Vessel = null; p.PortSailing = false;
                    p.MapCursorX = spot.Port.X; p.MapCursorZ = spot.Port.Z; spot.Port.PortName = "";
                    _game.TravelStep(1, 0);
                    Expect(p.MapCursorX == spot.Port.X, "swam out to sea");
                    spot.Port.PortName = "Testport";
                    _game.TravelStep(1, 0);
                    Expect(p.MapCursorX == spot.Sea.X && p.PortSailing, $"couldn't put out from the port (sailing {p.PortSailing})");
                    _game.TravelStep(-1, 0); _game.TravelStep(-1, 0);
                    Expect(p.MapCursorX == spot.Land.X && !p.PortSailing, "didn't land");
                }
                finally
                {
                    spot.Port.PortName = name; p.Vessel = vessel; p.PortSailing = false; p.MapCursorX = x0; p.MapCursorZ = z0; p.MapCursorDistrict = d0;
                    foreach (var (a, o) in rafts) a.Inventory.Add(o);
                    Game1.GameState = gs;
                }
            });

            Test("chronicle: a faction's seal brings the party in and its garrison stands down", () =>
            {
                var f = W.AllFactions.FirstOrDefault(x => x != null && x.Outposts.Prepend(x.Base).Any(l => l != null && FactionGarrison.Owner(l) == x) && DriftSetup.Fit(x));
                Need(f != null, "no faction holds a fort");
                Need(W.GamePlayerAssociation.ActiveParty.Architects.All(a => FactionLife.FactionOf(a) == null), "the party is in a faction already");
                Need(W.Drift == null && FactionJoin.ModeAllows, "this world has a faction already");
                var hold = f.Outposts.Prepend(f.Base).First(l => l != null && FactionGarrison.Owner(l) == f);
                var s = hold.AllStructures.FirstOrDefault(x => x.Type is "fort" or "bastion");
                Need(s != null, "no fort building");
                var room = new Room { Structure = s }; var (r0, b0, l0) = (Me.Room, Me.Block, Me.Location);
                Me.Room = room; Me.Location = hold;
                try
                {
                    Expect(FactionJoin.SealHere(Me) == f, "no seal here");
                    FactionJoin.TakeSeal(Me);
                    Expect(W.Drift != null && W.Drift.FactionId == f.ID && W.Drift.Joined, "didn't join");
                    Expect(FactionJoin.SealHere(Me) == null, "the seal is still offered");
                }
                finally { Me.Room = r0; Me.Block = b0; Me.Location = l0; W.Drift = null; }
            });
        }
    }
}
