using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Lightrealm.Realms
{
    public static class RealmTest
    {
        static bool _done;
        static readonly StringBuilder _log = new();
        static int _pass, _fail;

        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "realm_check.txt";
        static string RealmPath => Environment.GetEnvironmentVariable("LIGHTREALM_REALM") ?? Path.Combine("Content", "realms", "test_valley.json");

        public static void Tick(Game1 game)
        {
            if (_done || Game1.GameState != "mainscreen")
            {
                return;
            }
            _done = true;
            try { File.Delete(LogPath + ".progress"); } catch { }
            try { game.Window.Position = new Microsoft.Xna.Framework.Point(-6000, 40); } catch { }
            try { RunAll(); }
            catch (Exception ex) { Fail("harness", ex.ToString()); }
            _log.Insert(0, $"realmcheck: {_pass} passed, {_fail} failed{Environment.NewLine}");
            File.WriteAllText(LogPath, _log.ToString());
            Environment.ExitCode = _fail == 0 ? 0 : 1;
            game.Exit();
        }

        static void Pass(string name, string detail = "") { _pass++; _log.AppendLine($"PASS {name}{(detail == "" ? "" : "  " + detail)}"); }
        static void Fail(string name, string detail) { _fail++; _log.AppendLine($"FAIL {name}: {detail}"); }
        static void Check(string name, bool ok, string detail = "")
        {
            if (ok)
            {
                Pass(name);
            }
            else
            {
                Fail(name, detail);
            }
        }

        static void Test(string name, Action body)
        {
            File.AppendAllText(LogPath + ".progress", name + Environment.NewLine);   // shows where a hang happened
            try { body(); }
            catch (Exception ex) { Fail(name, ex.GetType().Name + ": " + ex.Message); }
        }

        static RealmBlueprint Sample() => RealmPackage.Load(RealmPath);
        static bool HasError(RealmBlueprint r, string code) => RealmValidator.Validate(r).Errors.Any(i => i.Code == code);
        static bool Refused(string json) { try { RealmPackage.Parse(json); return false; } catch (RealmFormatException) { return true; } }

        static void RunAll()
        {
            // format
            Test("sample loads and validates", () =>
            {
                var rep = RealmValidator.Validate(Sample());
                Check("sample loads and validates", rep.Ok, rep.ToString());
                _log.AppendLine("      " + string.Join("\n      ", rep.Issues));
            });
            Test("round trip keeps the content hash", () =>
            {
                var a = Sample();
                var b = RealmPackage.Parse(RealmPackage.ToJson(a));
                Check("round trip keeps the content hash", RealmPackage.ContentHash(a) == RealmPackage.ContentHash(b));
            });
            Test("content hash changes with content", () =>
            {
                var a = Sample(); string h = RealmPackage.ContentHash(a);
                a.Description += "!";
                Check("content hash changes with content", h != RealmPackage.ContentHash(a));
            });
            Test("newer schema refused", () =>
            {
                var j = JObject.Parse(RealmPackage.ToJson(Sample())); j["schemaVersion"] = RealmPackage.CurrentSchemaVersion + 1;
                Check("newer schema refused", Refused(j.ToString()));
            });
            Test("missing schema refused", () =>
            {
                var j = JObject.Parse(RealmPackage.ToJson(Sample())); j.Remove("schemaVersion");
                Check("missing schema refused", Refused(j.ToString()));
            });
            Test("unknown fields refused", () =>
            {
                var j = JObject.Parse(RealmPackage.ToJson(Sample())); j["surprise"] = 1;
                Check("unknown fields refused", Refused(j.ToString()));
            });
            Test("type names never followed", () =>
            {
                // A $type pointing at a dangerous type must not be constructed
                var j = JObject.Parse(RealmPackage.ToJson(Sample()));
                j["map"]!["$type"] = "System.IO.FileInfo, System.IO.FileSystem";
                bool refused = Refused(j.ToString());
                Check("type names never followed", refused);
            });
            Test("deep nesting refused", () =>
            {
                string deep = "{\"schemaVersion\":1,\"x\":" + new string('[', 200) + new string(']', 200) + "}";
                Check("deep nesting refused", Refused(deep));
            });
            Test("not JSON refused", () => Check("not JSON refused", Refused("this is not a realm")));

            // validator
            Test("gateway must exist", () => { var r = Sample(); r.Gateway = "nowhere"; Check("gateway must exist", HasError(r, "gateway")); });
            Test("gateway must be empty", () =>
            {
                var r = Sample();
                r.Locations.First(l => l.Id == r.Gateway).Districts[0].Objects.Add(new RealmObject { Id = "intruder", Type = "chest" });
                Check("gateway must be empty", HasError(r, "gateway"));
            });
            Test("duplicate IDs", () => { var r = Sample(); r.Locations[1].Id = r.Locations[0].Id; Check("duplicate IDs", HasError(r, "duplicate-id")); });
            Test("dangling door", () =>
            {
                var r = Sample();
                var room = r.Locations.SelectMany(l => l.Districts).SelectMany(d => d.Structures).SelectMany(s => s.Rooms).First();
                room.Doors.Add(new RealmDoor { To = "nowhere", Direction = "east" });
                Check("dangling door", HasError(r, "missing-ref"));
            });
            Test("missing civilization", () => { var r = Sample(); r.Locations[1].Civilization = "nobody"; Check("missing civilization", HasError(r, "missing-ref")); });
            Test("district size", () => { var r = Sample(); r.Locations[1].Districts[0].Width = 9; Check("district size", HasError(r, "district-size")); });
            Test("level range", () =>
            {
                var r = Sample(); r.Level = 0; bool low = HasError(r, "level");
                r.Level = 12; bool high = RealmValidator.Validate(r).Issues.Any(i => i.Code == "level" && i.Severity == Severity.Warning);
                Check("level range", low && high, $"low {low} high {high}");
            });
            Test("wrong game version", () => { var r = Sample(); r.GameVersion = "alpha1"; Check("wrong game version", HasError(r, "version")); });
            Test("boss warning", () =>
            {
                var r = Sample();
                foreach (var a in AllArchitects(r)) a.Boss = false;
                Check("boss warning", RealmValidator.Validate(r).Issues.Any(i => i.Code == "boss" && i.Severity == Severity.Warning));
            });
            Test("size instrumentation", () => Check("size instrumentation", RealmValidator.Validate(Sample()).Issues.Any(i => i.Code == "size" && i.Severity == Severity.Info)));

            // textures
            Test("texture round trip", () =>
            {
                var t = RgbaTexture.Blank(TextureKind.Item);
                t.SetPixel(3, 4, new Microsoft.Xna.Framework.Color(10, 20, 30, 40));
                var back = t.ToData("x", TextureKind.Item).Decoded;
                Check("texture round trip", back.GetPixel(3, 4) == new Microsoft.Xna.Framework.Color(10, 20, 30, 40) && back.Pixels.SequenceEqual(t.Pixels));
            });
            Test("texture sizes", () => Check("texture sizes",
                RgbaTexture.SizeFor(TextureKind.Architect) == (51, 50) && RgbaTexture.SizeFor(TextureKind.Race) == (55, 55) &&
                RgbaTexture.SizeFor(TextureKind.Furniture) == (48, 48) && RgbaTexture.SizeFor(TextureKind.Item) == (16, 16) &&
                RgbaTexture.SizeFor(TextureKind.Structure) == (80, 80)));
            Test("wrong texture size", () =>
            {
                var r = Sample(); var t = RgbaTexture.Blank(TextureKind.Furniture).ToData("big", TextureKind.Item);
                r.Textures.Add(t);
                Check("wrong texture size", HasError(r, "texture-size"));
            });
            Test("corrupt texture", () =>
            {
                var r = Sample(); r.Textures[0].Data = Convert.ToBase64String(new byte[] { 1, 2, 3, 4, 5 });
                Check("corrupt texture", HasError(r, "texture-data"));
            });
            Test("copy and paste between textures", () =>
            {
                var a = RgbaTexture.Blank(TextureKind.Item); a.SetPixel(1, 1, Microsoft.Xna.Framework.Color.Red);
                var b = RgbaTexture.Blank(TextureKind.Furniture); b.Paste(a.Crop(0, 0, 4, 4), 10, 10);
                Check("copy and paste between textures", b.GetPixel(11, 11) == Microsoft.Xna.Framework.Color.Red);
            });

            // autosave
            Test("autosave every N", () =>
            {
                var w = new World(); int keep = Autosave.EveryNLocations;
                Autosave.EveryNLocations = 3;
                var saves = Enumerable.Range(0, 7).Select(_ => Autosave.LeftLocation(w)).ToList();
                Autosave.EveryNLocations = 0;
                bool never = !Enumerable.Range(0, 10).Any(_ => Autosave.LeftLocation(w));
                Autosave.EveryNLocations = keep;
                Check("autosave every N", saves.SequenceEqual(new[] { false, false, true, false, false, true, false }) && never, string.Join(",", saves));
            });
            Test("autosave setting parse", () => Check("autosave setting parse",
                Autosave.ParseSetting("5") == 5 && Autosave.ParseSetting("junk") == Autosave.DefaultEveryNLocations && Autosave.ParseSetting("-1") == Autosave.DefaultEveryNLocations));

            // builder
            string hash1 = null;
            Test("realm builds", () =>
            {
                var bp = Sample();
                var w = RealmBuilder.Build(bp);
                hash1 = DeterminismTest.WorldHash(w);
                _log.AppendLine("      " + RealmBuilder.LastBuildMetrics);
                var gate = (Location)w.EntityLedger[w.Realm.GatewayLocationId];
                bool gateOk = gate.Name == "The Gateway" && w.WorldMap[gate.X + gate.Z * w.Width].Location == gate;
                bool allPlaced = AllIds(bp).All(id => w.Realm.Entities.ContainsKey(id));
                var boss = (Architect)w.EntityLedger[w.Realm.Entities["boss"]];
                var keep = (Structure)w.EntityLedger[w.Realm.Entities["keep-hall"]];
                bool bossOk = boss.Name == "Vesk the Thorn" && boss.Level == 2 && boss.Control == ControlMode.Authored && boss.MainHeldObject?.Type == "shortsword"
                              && boss.Room != null && keep.Rooms.Contains(boss.Room);
                var gem = (Object)w.EntityLedger[w.Realm.Entities["sunstone"]];
                bool gemOk = gem.CustomTexture != null && gem.CustomTexture.Width == 16;
                bool doorsOk = keep.Rooms.All(r => r.Objects.Any(o => o is Door)) && keep.Rooms[0].Objects.Any(o => o.Type == "exit door");
                bool noHistory = w.Civilizations.Count == bp.Civilizations.Count && w.AllLocations.Count == bp.Locations.Count;
                Check("realm builds", gateOk && allPlaced && bossOk && gemOk && doorsOk && noHistory,
                    $"gate {gateOk} placed {allPlaced} boss {bossOk} gem {gemOk} doors {doorsOk} onlyAuthored {noHistory} ({w.Civilizations.Count} civs, {w.AllLocations.Count} locations)");
            });
            Test("realm builds identically", () =>
            {
                var w2 = RealmBuilder.Build(Sample());
                string hash2 = DeterminismTest.WorldHash(w2);
                Check("realm builds identically", hash1 != null && hash1 == hash2, $"{hash1} vs {hash2}");
            });
            Test("different seed, different world", () =>
            {
                var bp = Sample(); bp.Seed += 1;
                Check("different seed, different world", DeterminismTest.WorldHash(RealmBuilder.Build(bp)) != hash1);
            });
            Test("every known object type builds", () =>
            {
                RealmBuilder.Build(Sample());
                var bad = new List<string>();
                foreach (var t in RealmValidator.KnownObjectTypes)
                    try { new Object(null, t, new EntityList<Material> { Game1.GameWorld.Stones[0] }, null); }
                    catch (Exception ex) { bad.Add(t + " (" + ex.Message + ")"); }
                Check("every known object type builds", bad.Count == 0, string.Join(", ", bad));
            });
            Test("unknown object type", () =>
            {
                var r = Sample(); r.Locations[1].Districts[0].Objects[0].Type = "well";
                Check("unknown object type", HasError(r, "object-type"));
            });
            Test("invalid realm not built", () =>
            {
                var bp = Sample(); bp.Gateway = "";
                try { RealmBuilder.Build(bp); Fail("invalid realm not built", "built anyway"); }
                catch (RealmBuildException) { Pass("invalid realm not built"); }
            });
            Test("starter party at the gateway", () =>
            {
                var w = RealmBuilder.Build(Sample());
                var me = RealmBuilder.SpawnStarterParty(w, "nightfell", "female");
                bool ok = me.Level == 1 && me.Location.ID == w.Realm.GatewayLocationId && w.GamePlayerAssociation.ActiveParty.Architects.Contains(me)
                          && me.MainHeldObject != null && (me.MainHeldObject.Materials[0].Name == "copper" || me.MainHeldObject.Materials[0].Name == "tin");
                Check("starter party at the gateway", ok, $"level {me.Level} at {me.Location?.Name} weapon {me.MainHeldObject?.Materials[0].Name}");
            });
            CampaignRules();
            Test("time passes in a realm", () =>
            {
                var w = RealmBuilder.Build(Sample());
                RealmBuilder.SpawnStarterParty(w);
                foreach (var days in new[] { 1, 1, 7, 28, 28 * 12 })
                {
                    try { w.ProgressDays(days, true); }
                    catch (Exception ex) { Fail("time passes in a realm", $"{days} days: {ex}"); return; }
                }
                var bp = Sample();
                Check("time passes in a realm", w.AllLocations.Count == bp.Locations.Count && w.Civilizations.Count == bp.Civilizations.Count && w.Calamity.Count() == 0 && w.Colossals.Count() == 0,
                    $"after a year: {w.AllLocations.Count} locations, {w.Civilizations.Count} civilizations, {w.Calamity.Count()} calamities (authored: {bp.Locations.Count}, {bp.Civilizations.Count}, 0); new: {string.Join(", ", w.AllLocations.Where(l => !w.Realm.Entities.ContainsValue(l.ID)).Select(l => l.Type + " of " + l.HomeCivilization?.Name))}");
            });
            Test("realm world survives save and load", () =>
            {
                var w = RealmBuilder.Build(Sample());
                RealmBuilder.SpawnStarterParty(w);
                string saveRoot = Path.Combine(Path.GetTempPath(), "lightrealm_realmcheck_" + Environment.ProcessId);
                string keepDir = Environment.GetEnvironmentVariable("LIGHTREALM_SAVE_DIR");
                Environment.SetEnvironmentVariable("LIGHTREALM_SAVE_DIR", saveRoot);
                try
                {
                    Game1.SaveGame(w, false);
                    if (Game1.LastSaveError != null)
                    {
                        Fail("realm world survives save and load", "save failed: " + Game1.LastSaveError);
                        return;
                    }
                    string dir = Directory.GetDirectories(Path.Combine(saveRoot, ".LightrealmData")).First(d => !d.EndsWith("_backup") && !d.EndsWith("_incomplete"));
                    string before = DeterminismTest.WorldHash(w);
                    Game1.GameWorld = null;
                    Game1.LoadGame(dir);
                    var back = Game1.GameWorld;
                    var gem = (Object)back.EntityLedger[back.Realm.Entities["sunstone"]];
                    var boss = (Architect)back.EntityLedger[back.Realm.Entities["boss"]];
                    Check("realm world survives save and load",
                        back.Realm?.RealmId == "test-valley" && gem.CustomTexture?.GetPixel(8, 8).A == 255 && boss.Control == ControlMode.Authored,
                        $"realm {back.Realm?.RealmId} gem {gem.CustomTexture != null} control {boss.Control}; hash {before} -> {DeterminismTest.WorldHash(back)}");
                }
                finally
                {
                    Environment.SetEnvironmentVariable("LIGHTREALM_SAVE_DIR", keepDir);
                    try { Directory.Delete(saveRoot, true); } catch { }
                }
            });
        }

        // campaign rules (phase 2)

        static (Campaign c, Architect a, Architect b) TwoCharacterCampaign()
        {
            Realmwalker.SkipAutosaveForTests = true;
            var c = new Campaign { Mode = CampaignMode.Stepwise };
            var first = CampaignRealm.From(RealmLibrary.Find("test-valley").Load());
            Realmwalker.Start(c, first, new List<CharacterSpec>
            {
                new CharacterSpec { Name = "Ash", Player = "p1" },
                new CharacterSpec { Name = "Bryn", Player = "p2", Race = "archaix", Sex = "female", WeaponMetal = "tin" },
            });
            var w = Game1.GameWorld;
            var a = Realmwalker.Get(c.Characters[0]); var b = Realmwalker.Get(c.Characters[1]);
            foreach (var x in new[] { a, b })
            {
                x.Block = x.District.DistrictMap[3 + 3 * 7];
                if (!x.Block.Architects.Contains(x))
                {
                    x.Block.Architects.Add(x);
                }
            }
            return (c, a, b);
        }

        static void CampaignRules()
        {
            Test("eligibility", () =>
            {
                bool ok = RealmRules.Check(1, Game1.Version, true, new[] { 1 }) == Eligibility.Ok
                       && RealmRules.Check(2, Game1.Version, true, new[] { 1 }) == Eligibility.AboveLevel
                       && RealmRules.Check(1, Game1.Version, true, new[] { 3, 1 }) == Eligibility.Ok          // lowest level taking part
                       && RealmRules.Check(2, Game1.Version, true, new[] { 3, 1 }) == Eligibility.AboveLevel
                       && RealmRules.Check(1, "alpha1", true, new[] { 5 }) == Eligibility.WrongGameVersion
                       && RealmRules.Check(1, Game1.Version, false, new[] { 5 }) == Eligibility.Removed
                       && RealmRules.MaxLevelIn(3) == 4;
                Check("eligibility", ok);
            });
            Test("character creator: vanilla only", () =>
            {
                bool refused = CharacterCreator.Validate(new CharacterSpec { Race = "shade" }).Count > 0
                            && CharacterCreator.Validate(new CharacterSpec { WeaponMetal = "iron" }).Count > 0
                            && CharacterCreator.Validate(new CharacterSpec { Inspirations = new List<string> { "Become a god." } }).Count > 0
                            && CharacterCreator.Validate(new CharacterSpec { Clothing = Enumerable.Range(0, 11).Select(_ => new ClothingChoice()).ToList() }).Count > 0;
                var (c, a, b) = TwoCharacterCampaign();
                bool made = a.Level == 1 && b.Race.Name == "archaix" && b.MainHeldObject.Materials[0].Name == "tin" && a.MainHeldObject.Materials[0].Name == "copper"
                         && a.Inventory.Count(o => o.Type == "dagger") == 0;
                Check("character creator: vanilla only", refused && made, $"refused {refused}, made {made}");
            });
            Test("gateway: wait, step out, everyone in ends the realm", () =>
            {
                var (c, a, b) = TwoCharacterCampaign();
                Realmwalker.EnterGateway(a);
                bool waiting = c.Character(a).InGateway && !a.Block.Architects.Contains(a) && !c.RealmEndPending;
                Realmwalker.LeaveGateway(a);
                bool back = !c.Character(a).InGateway && a.Block.Architects.Contains(a);
                Realmwalker.EnterGateway(a);
                Realmwalker.EnterGateway(b);
                bool ended = c.RealmEndPending;
                bool cantLeaveNow = true;
                Realmwalker.LeaveGateway(b);
                cantLeaveNow = c.Character(b).InGateway;
                Check("gateway: wait, step out, everyone in ends the realm", waiting && back && ended && cantLeaveNow, $"waiting {waiting} back {back} ended {ended} locked {cantLeaveNow}");
            });
            Test("gateway: unconscious can't enter, and is abandoned", () =>
            {
                var (c, a, b) = TwoCharacterCampaign();
                b.UnconsciousCycles = 50;
                bool cant = !Realmwalker.CanEnterGateway(b);
                Realmwalker.EnterGateway(a);                       // a is the only conscious one: the realm ends
                bool ended = c.RealmEndPending;
                Realmwalker.EndRealm();
                bool abandoned = c.Character(b).State == CampaignCharacterState.Abandoned && c.CurrentRealm.State == CampaignRealmState.LeftEarly;
                int bItems = b.Inventory.Count(); int bParts = b.BodyParts.Count();
                Realmwalker.TravelTo(CampaignRealm.From(RealmLibrary.Find("test-valley").Load()));   // a copy of the same realm
                var b2 = Realmwalker.Get(c.Characters[1]);
                bool rejoined = c.Character(b2)?.State == CampaignCharacterState.Active && b2.Inventory.Count() == bItems && b2.BodyParts.Count() == bParts
                                && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(b2);
                Check("gateway: unconscious can't enter, and is abandoned", cant && ended && abandoned && rejoined, $"cant {cant} ended {ended} abandoned {abandoned} rejoined {rejoined}");
            });
            Test("frozen (disconnected) characters can't die", () =>
            {
                var (c, a, b) = TwoCharacterCampaign();
                Realmwalker.Freeze("p2");
                b.Energy = -50; b.Bleeding = 5; b.Pain = 90;
                Realmwalker.HoldFrozen(b);
                bool held = b.Energy == 10 && b.Bleeding == 0 && b.Pain == 0 && b.UnconsciousCycles > 0;
                a.Energy = -50; Realmwalker.HoldFrozen(a);
                bool onlyDisconnected = a.Energy == -50;           // knocked out in play: normal rules
                Realmwalker.Unfreeze("p2");
                bool back = !c.Character(b).Frozen && b.UnconsciousCycles == 0;
                Check("frozen (disconnected) characters can't die", held && onlyDisconnected && back, $"held {held} onlyDisconnected {onlyDisconnected} back {back}");
            });
            Test("partial party and level rules", () =>
            {
                var (c, a, b) = TwoCharacterCampaign();
                a.Level = 2;                                       // A levelled up here; B did not
                Realmwalker.EnterGateway(a); Realmwalker.EnterGateway(b); Realmwalker.EndRealm();
                // both taking part: the lowest level (1) rules, so a level 2 realm is locked
                bool locked = false;
                try { Realmwalker.TravelTo(CampaignRealm.From(RealmLibrary.Find("test-ridge").Load())); } catch (RealmBuildException) { locked = true; }
                // A goes alone
                Realmwalker.SetTakingPart(new[] { "Ash" });
                Realmwalker.TravelTo(CampaignRealm.From(RealmLibrary.Find("test-ridge").Load()));
                var w = Game1.GameWorld;
                var a2 = Realmwalker.Get(c.Characters[0]); var b2 = Realmwalker.Get(c.Characters[1]);
                bool alone = w.GamePlayerAssociation.ActiveParty.Architects.Count() == 1 && w.GamePlayerAssociation.ActiveParty.Architects.Contains(a2)
                             && b2 != null && b2.Level == 1 && b2.Block == null;
                // in a level 2 realm a level 2 character may reach 3
                bool capOk = RealmRules.MayLevelUp(a2) && RealmRules.MaxLevelIn(w.Realm.Level) == 3;
                a2.Level = 3;
                bool capped = !RealmRules.MayLevelUp(a2);
                Check("partial party and level rules", locked && alone && capOk && capped, $"locked {locked} alone {alone} capOk {capOk} capped {capped}");
            });
            Test("transplant is deterministic", () =>
            {
                string Move()
                {
                    var (c, a, b) = TwoCharacterCampaign();
                    c.Id = "deterministic-test";
                    Game1.GameWorld.Name = "The Continent of Realmwalk test";
                    Realmwalker.EnterGateway(a); Realmwalker.EnterGateway(b); Realmwalker.EndRealm();
                    Realmwalker.TravelTo(CampaignRealm.From(RealmLibrary.Find("test-valley").Load()));
                    return DeterminismTest.WorldHash(Game1.GameWorld) + " " + string.Join(",", c.Characters.Select(x => x.EntityId));
                }
                string one = Move(), two = Move();
                Check("transplant is deterministic", one == two, $"{one} vs {two}");
            });
            Realmwalker.SkipAutosaveForTests = false;
        }

        static IEnumerable<RealmArchitect> AllArchitects(RealmBlueprint r) =>
            r.Locations.SelectMany(l => l.Districts).SelectMany(d => d.Architects.Concat(d.Structures.SelectMany(s => s.Rooms).SelectMany(x => x.Architects)));

        static IEnumerable<string> AllIds(RealmBlueprint r)
        {
            foreach (var c in r.Civilizations) yield return c.Id;
            foreach (var l in r.Locations)
            {
                yield return l.Id;
                foreach (var d in l.Districts)
                {
                    yield return d.Id;
                    foreach (var o in d.Objects) yield return o.Id;
                    foreach (var s in d.Structures) { yield return s.Id; foreach (var room in s.Rooms) { yield return room.Id; foreach (var o in room.Objects) yield return o.Id; } }
                    foreach (var a in AllArchitects(r)) { yield return a.Id; foreach (var o in a.Inventory) yield return o.Id; }
                }
            }
        }
    }
}
