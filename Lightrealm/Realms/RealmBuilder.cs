using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Realms
{
    [Serializable]
    public sealed class RealmRunInfo
    {
        public string RealmId;
        public int RealmVersion;
        public string ContentHash;
        public string GameVersion;
        public int Level;
        public string Name;
        // Entity ID of the gateway location
        public int GatewayLocationId;
        public Dictionary<string, int> Entities = new();

        // schema 2 (null in worlds built before it; RealmRuntime fills them in)
        // Entity ID → its Lumen scripts
        [System.Runtime.Serialization.OptionalField] public Dictionary<int, List<RunScript>> Scripts = new();
        [System.Runtime.Serialization.OptionalField] public Dictionary<int, string> ArchitectDialogue = new();
        [System.Runtime.Serialization.OptionalField] public Dictionary<int, string> ObjectBooks = new();
        // Quests, conversations and books (RealmStory as JSON)
        [System.Runtime.Serialization.OptionalField] public string StoryJson;
        [System.Runtime.Serialization.OptionalField] public Dictionary<string, string> Flags = new();
        [System.Runtime.Serialization.OptionalField] public Dictionary<string, string> QuestStates = new();
        [System.Runtime.Serialization.OptionalField] public List<string> ObjectivesDone = new();
        [System.Runtime.Serialization.OptionalField] public List<string> Talked = new();
        [System.Runtime.Serialization.OptionalField] public Dictionary<string, Quests.QuestStep> QuestSteps = new();
    }

    public sealed class RealmBuildException : Exception
    {
        public RealmReport Report { get; }
        public RealmBuildException(string message, RealmReport report = null) : base(message) { Report = report; }
    }

    public static class RealmBuilder
    {
        public static World Build(RealmBlueprint bp)
        {
            var report = RealmValidator.Validate(bp);
            if (!report.Ok)
            {
                throw new RealmBuildException((Loc.En("realm_builder.the_realm_has_errors") + "\n") + string.Join("\n", report.Errors), report);
            }

            var started = DateTime.UtcNow;
            World w = BuildBase(bp);
            var info = new RealmRunInfo
            {
                RealmId = bp.Id, RealmVersion = bp.Version, ContentHash = RealmPackage.ContentHash(bp),
                GameVersion = bp.GameVersion, Level = bp.Level, Name = bp.Name
            };
            w.Realm = info;
            new Overlay(w, bp, info).Run();
            w.GameMode = "chronicle";
            LastBuildMetrics = Loc.En("realm_builder.realm_v_entities_built_in_ms", ("id", bp.Id), ("version", bp.Version), ("entityLedger", w.EntityLedger.Count), ("totalMilliseconds", $"{(DateTime.UtcNow - started).TotalMilliseconds:0}"));
            return w;
        }

        public const string GatewayStructureType = "gateway";

        public static string LastBuildMetrics { get; private set; } = "";

        // base

        static World BuildBase(RealmBlueprint bp)
        {
            // Same steps as the "generatingworld" state, minus civilizations and history.
            Game1.GameWorld = null;
            Game1.TemporaryEntityLedger.Clear();
            Game1.TemporaryNextUniqueID = 100;
            Game1.TemporaryRand = new SerializableRandom(bp.Seed);
            WorldRandom.Generating = Game1.TemporaryRand;
            World w;
            try
            {
                // Size variant 0
                w = new World(bp.Map.Width, bp.Map.Length, 0, 0, Game1.ThreatTypes[0], 1, 0, bp.Seed, false);
            }
            finally { WorldRandom.Generating = null; }
            w.NextUniqueID = Game1.TemporaryNextUniqueID;
            foreach (var e in Game1.TemporaryEntityLedger) w.EntityLedger.Add(e.Key, e.Value);
            Game1.TemporaryEntityLedger.Clear();
            w.InitialCivCount = 0;
            Game1.GameWorld = w;

            // A realm holds only what its creator made
            w.FirstNewCivPlaced = w.SecondNewCivPlaced = w.ThirdNewCivPlaced = true;
            w.FirstOutcastCivPlaced = w.SecondOutcastCivPlaced = w.ThirdOutcastCivPlaced = true;

            // the realm's map replaces the generated biomes
            var painted = bp.Map.Biomes.ToDictionary(t => (t.X, t.Z), t => t.Biome);
            for (int z = 0; z < w.Length; z++)
                for (int x = 0; x < w.Width; x++)
                {
                    var region = w.WorldMap[x + z * w.Width];
                    if (region == null)
                    {
                        continue;
                    }
                    region.Biome = painted.TryGetValue((x, z), out var b) ? b : bp.Map.DefaultBiome;
                }
            return w;
        }

        // overlay

        sealed class Overlay
        {
            readonly World W;
            readonly RealmBlueprint Bp;
            readonly RealmRunInfo Info;
            readonly Dictionary<string, Civilization> _civs = new();
            readonly Dictionary<string, RgbaTexture> _textures = new();
            readonly Dictionary<string, Race> _races = new();
            readonly Dictionary<string, (Race race, RgbaTexture tex)> _raceTex = new();
            readonly Dictionary<string, Material> _materials = new();
            readonly Dictionary<Architect, Civilization> _homeCiv = new();

            public Overlay(World w, RealmBlueprint bp, RealmRunInfo info) { W = w; Bp = bp; Info = info; }

            void Record(string id, Entity e)
            {
                if (!string.IsNullOrEmpty(id) && e != null)
                {
                    Info.Entities[id] = e.ID;
                }
            }

            public void Run()
            {
                foreach (var t in Bp.Textures) _textures[t.Id] = t.Decoded;
                foreach (var r in Bp.Races) BuildRace(r);
                foreach (var m in Bp.Materials) BuildMaterial(m);

                foreach (var c in Bp.Civilizations)
                {
                    var home = Bp.Locations.FirstOrDefault(l => l.Civilization == c.Id);
                    Race race = GetRace(c.Race);
                    var civ = new Civilization(race, race.Name, home?.X ?? 0, home?.Z ?? 0, W);
                    if (!string.IsNullOrWhiteSpace(c.Name))
                    {
                        Rename(civ, c.Name);
                    }
                    W.Civilizations.Add(civ);
                    _civs[c.Id] = civ;
                    Record(c.Id, civ);
                }

                foreach (var l in Bp.Locations) BuildLocation(l);
                foreach (var l in Bp.Locations) AddScripts(l.Id, l.Scripts);

                // civilization attire: the clothing its people wear
                foreach (var (a, civ) in _homeCiv)
                {
                    var bc = Bp.Civilizations.FirstOrDefault(c => _civs[c.Id] == civ);
                    if (bc == null)
                    {
                        continue;
                    }
                    foreach (var at in bc.Attire)
                    {
                        if (a.Clothing.Any(o => o.Type == at.Type))
                        {
                            continue;
                        }
                        var o = new Object(null, at.Type, new EntityList<Material> { civ.CulturalCloth ?? W.Cloths[0] }, null);
                        if (!string.IsNullOrEmpty(at.Dye) && at.Dye != "none")
                        {
                            o.DyedColor = at.Dye;
                        }
                        a.Clothing.Add(o);
                    }
                }

                foreach (var f in Bp.Factions) BuildFaction(f);
                foreach (var g in Bp.Groups) BuildGroup(g);

                var cutTex = new HashSet<string>(Bp.Cutscenes.SelectMany(c => c.Frames).Select(f => f.Texture));
                Info.StoryJson = RealmPackage.StoryToJson(new RealmStory { Quests = Bp.Quests, Dialogues = Bp.Dialogues, Books = Bp.Books,
                    Cutscenes = Bp.Cutscenes, Sounds = Bp.Sounds, CutsceneTextures = Bp.Textures.Where(t => cutTex.Contains(t.Id)).ToList() });
                Info.GatewayLocationId = Info.Entities[Bp.Gateway];
                BuildGatewayStructure();
            }

            void BuildGatewayStructure()
            {
                var loc = (Location)W.EntityLedger[Info.GatewayLocationId];
                var d = loc.Districts[0];
                var block = d.DistrictMap[3 + 3 * 7];
                var mat = loc.HomeCivilization?.CulturalStone ?? W.Stones[0];
                var s = new Structure(GatewayStructureType, new EntityList<Object>(), new EntityList<Room>(), block, new EntityList<Material> { mat },
                    new List<string>(), new List<string> { "candles" }, 5, 0, 0);
                s.Regenerate = false;
                Rename(s, "the Gateway");
                block.Structures.Add(s);
                var chamber = new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>());
                s.Rooms.Add(chamber);
                chamber.Objects.Add(new Object(null, "exit door", new EntityList<Material> { mat }, null));
            }

            Race GetRace(string id)
            {
                if (_races.TryGetValue(id ?? "", out var r))
                {
                    return r;
                }
                return W.GetRace(id);
            }

            void BuildRace(RealmRace br)
            {
                if (br.Body is "beast" or "construct" && br.Parts.Count > 0)
                {
                    BuildOwnBody(br);
                    return;
                }
                var b = W.GetRace(br.Base) ?? W.GetRace("luminarch");
                var r = new Race
                {
                    Name = string.IsNullOrWhiteSpace(br.Name) ? br.Id : br.Name,
                    Size = b.Size, BodyPartNames = new List<string>(b.BodyPartNames), BodyPartMaterials = new List<string>(b.BodyPartMaterials),
                    Color = b.Color, NecessaryBodyParts = new List<string>(b.NecessaryBodyParts), RaceLetter = b.RaceLetter,
                    OppositionTags = new List<string>(b.OppositionTags), NaturalArmor = b.NaturalArmor, Powers = new List<string>(b.Powers),
                    MainInteractionAppendage = b.MainInteractionAppendage, OffInteractionAppendage = b.OffInteractionAppendage,
                    Description = string.IsNullOrWhiteSpace(br.Description) ? b.Description : br.Description,
                };
                r.AddReferredToName(r.Name);
                W.Races.Add(r);
                if (W.HumanoidRaces.Contains(b))
                {
                    W.ExtraRaces.Add(r);
                }
                _races[br.Id] = r;
                if (!string.IsNullOrEmpty(br.Texture))
                {
                    _raceTex[br.Id] = (r, _textures[br.Texture]);
                }
                Record(br.Id, r);
            }

            void BuildOwnBody(RealmRace br)
            {
                bool construct = br.Body == "construct";
                string mat = construct ? (W.Metals.FirstOrDefault()?.Name ?? "iron")
                                       : (W.WildRaces.FirstOrDefault(x => x.BodyPartMaterials.Count > 0)?.BodyPartMaterials[0] ?? W.GetRace("luminarch")?.BodyPartMaterials.FirstOrDefault() ?? "flesh");
                var parts = br.Parts.Distinct().ToList();
                var r = new Race
                {
                    Name = string.IsNullOrWhiteSpace(br.Name) ? br.Id : br.Name,
                    Size = string.IsNullOrEmpty(br.Size) ? "average" : br.Size,
                    BodyPartNames = parts, BodyPartMaterials = parts.Select(_ => mat).ToList(),
                    Color = "white",
                    NecessaryBodyParts = parts.Where(p => p is "head" or "body" or "core").DefaultIfEmpty(parts[0]).ToList(),
                    OppositionTags = new List<string>(), NaturalArmor = construct ? 40 : 10,
                    Powers = construct ? br.Powers.Where(p => RealmValidator.ConstructPowers.Contains(p)).ToList() : new List<string>(),
                    MainInteractionAppendage = "findforme", OffInteractionAppendage = "findforme",
                    Description = string.IsNullOrWhiteSpace(br.Description) ? (construct ? Loc.En("realm_builder.a_construct") : Loc.En("realm_builder.a_creature")) : br.Description,
                };
                r.AddReferredToName(r.Name);
                W.Races.Add(r);
                if (construct)
                {
                    W.ConstructRaces.Add(r);
                }
                else
                {
                    W.WildRaces.Add(r);
                }
                _races[br.Id] = r;
                if (br.Drawing == "texture" && !string.IsNullOrEmpty(br.Texture))
                {
                    _raceTex[br.Id] = (r, _textures[br.Texture]);
                }
                Record(br.Id, r);
            }

            void BuildMaterial(RealmMaterial bm)
            {
                var b = Material(bm.Base);
                var m = new Material(string.IsNullOrWhiteSpace(bm.Name) ? bm.Id : bm.Name, b.Type, bm.Toughness ?? b.Toughness, bm.Rarity ?? b.Rarity,
                    string.IsNullOrEmpty(bm.Color) ? b.Color : bm.Color);
                Game1.MaterialsToAddToWorld.Remove(m);
                W.Materials[m.Name] = m;
                _materials[bm.Id] = m;
                Record(bm.Id, m);
            }

            Architect Placed(string id) => Info.Entities.TryGetValue(id ?? "", out int e) ? W.EntityLedger[e] as Architect : null;

            void BuildFaction(RealmFaction bf)
            {
                var members = bf.Members.Select(Placed).Where(a => a != null).ToList();
                if (members.Count == 0)
                {
                    return;
                }
                var f = new Faction(members[0], bf.Organized);
                if (!string.IsNullOrWhiteSpace(bf.Name))
                {
                    Rename(f, bf.Name);
                }
                var g = f.SatelliteGroups[0];
                foreach (var a in members.Skip(1))
                {
                    if (!g.Architects.Contains(a))
                    {
                        g.Architects.Add(a);
                    }
                }
                foreach (var a in members) a.Group = g;
                if (_civs.TryGetValue(bf.Civilization ?? "", out var civ))
                {
                    g.Base = civ.Capitol;
                }
                W.AllFactions.Add(f);
                Record(bf.Id, f);
            }

            void BuildGroup(RealmGroup bg)
            {
                var members = bg.Members.Select(Placed).Where(a => a != null).ToList();
                if (members.Count == 0)
                {
                    return;
                }
                var g = new Group(new EntityList<Architect>(members), "squad", members[0], members[0].Location);
                if (!string.IsNullOrWhiteSpace(bg.Name))
                {
                    Rename(g, bg.Name);
                }
                foreach (var a in members) a.Group = g;
                Record(bg.Id, g);
            }

            void AddScripts(string blueprintId, List<RealmScript> scripts, Entity e = null)
            {
                if (scripts == null || scripts.Count == 0)
                {
                    return;
                }
                int id = e?.ID ?? Info.Entities[blueprintId];
                if (!Info.Scripts.TryGetValue(id, out var list))
                {
                    Info.Scripts[id] = list = new List<RunScript>();
                }
                foreach (var s in scripts) list.Add(new RunScript { Hook = s.Hook, Source = s.Source });
            }

            void BuildLocation(RealmLocation bl)
            {
                var civ = _civs[bl.Civilization];
                var region = W.WorldMap[bl.X + bl.Z * W.Width];
                if (!string.IsNullOrEmpty(bl.Biome))
                {
                    region.Biome = bl.Biome;
                }
                region.Explored = true;

                var loc = new Location(bl.Type, civ.PrimaryInhabitantRace, 0, 100, 0, bl.X, bl.Z, civ, region, "none");
                if (!string.IsNullOrWhiteSpace(bl.Name))
                {
                    Rename(loc, bl.Name);
                }
                region.Location = loc;
                region.Owner = civ;
                W.AllLocations.Add(loc);
                civ.Capitol ??= loc;
                Record(bl.Id, loc);

                for (int i = 0; i < bl.Districts.Count; i++)
                {
                    var bd = bl.Districts[i];
                    District d = i == 0 ? loc.Districts[0] : AddDistrict(loc);
                    if (!string.IsNullOrWhiteSpace(bd.Name))
                    {
                        Rename(d, bd.Name);
                    }
                    Record(bd.Id, d);
                    BuildDistrict(loc, d, bd);
                }
            }

            District AddDistrict(Location loc)
            {
                var d = new District(false, loc, 0);
                loc.Districts.Add(d);
                return d;
            }

            Block BlockAt(District d, int x, int z) => d.DistrictMap[x + z * 7];

            void BuildDistrict(Location loc, District d, RealmDistrict bd)
            {
                foreach (var b in bd.Blocks)
                    if (!string.IsNullOrEmpty(b.Biome))
                    {
                        BlockAt(d, b.X, b.Z).Biome = b.Biome;
                    }

                foreach (var bo in bd.Objects)
                {
                    var block = BlockAt(d, bo.X, bo.Z);
                    foreach (var o in MakeObjects(bo)) block.Objects.Add(o);
                }

                foreach (var bs in bd.Structures) BuildStructure(loc, d, bs);

                foreach (var ba in bd.Architects)
                {
                    var block = BlockAt(d, ba.X, ba.Z);
                    var a = MakeArchitect(ba, loc, d, block);
                    block.Architects.Add(a);
                }
            }

            void BuildStructure(Location loc, District d, RealmStructure bs)
            {
                var block = BlockAt(d, bs.X, bs.Z);
                var mat = Material(bs.Material);
                var s = new Structure(bs.Type, new EntityList<Object>(), new EntityList<Room>(), block, new EntityList<Material> { mat },
                    new List<string>(bs.Smells), new List<string>(bs.Lighting), bs.LightLevel, bs.Windows, 0);
                s.Regenerate = false;          // authored rooms: the district never rebuilds them
                if (!string.IsNullOrWhiteSpace(bs.Name))
                {
                    Rename(s, bs.Name);
                }
                block.Structures.Add(s);
                Record(bs.Id, s);
                AddScripts(bs.Id, bs.Scripts, s);

                var rooms = new Dictionary<string, Room>();
                foreach (var br in bs.Rooms)
                {
                    var room = new Room(s, new EntityList<Object>(), new EntityList<Architect>(), new EntityList<Architect>());
                    s.Rooms.Add(room);
                    rooms[br.Id] = room;
                    Record(br.Id, room);
                }
                // the first room opens onto the block
                s.Rooms[0].Objects.Add(new Object(null, "exit door", new EntityList<Material> { mat }, null));

                // doors are two-way; a pair listed from both sides is built once
                var built = new HashSet<(string, string)>();
                foreach (var br in bs.Rooms)
                    foreach (var door in br.Doors)
                    {
                        if (!built.Add((br.Id, door.To)) || !built.Add((door.To, br.Id)))
                        {
                            continue;
                        }
                        var from = rooms[br.Id]; var to = rooms[door.To];
                        var dmat = new EntityList<Material> { string.IsNullOrEmpty(door.Material) ? mat : Material(door.Material) };
                        from.Objects.Add(new Door(from, to, door.Direction, null, "door", dmat, false, false, null, null, 10000, false, 0, block, s, from));
                        to.Objects.Add(new Door(to, from, door.Direction switch { "north" => "south", "south" => "north", "east" => "west", _ => "east" }, null, "door", dmat, false, false, null, null, 10000, false, 0, block, s, to));
                    }

                foreach (var br in bs.Rooms)
                {
                    var room = rooms[br.Id];
                    foreach (var bo in br.Objects)
                        foreach (var o in MakeObjects(bo)) room.Objects.Add(o);
                    foreach (var ba in br.Architects)
                    {
                        var a = MakeArchitect(ba, loc, d, block);
                        room.Architects.Add(a);
                        a.Room = room;
                    }
                }
            }

            IEnumerable<Object> MakeObjects(RealmObject bo)
            {
                var mats = new EntityList<Material>();
                foreach (var m in bo.Materials) mats.Add(Material(m));
                if (mats.Count() == 0)
                {
                    mats.Add(W.Stones[0]);
                }
                for (int i = 0; i < Math.Max(1, bo.Count); i++)
                {
                    var o = bo.Type == "console" ? new Object(null, "console", mats, false, false, null, null, 9999999, false, null, null, null, false) { ConsoleOn = false } : new Object(null, bo.Type, mats, null);
                    if (!string.IsNullOrWhiteSpace(bo.Name))
                    {
                        o.Name = bo.Name;
                    }
                    if (!string.IsNullOrEmpty(bo.Texture))
                    {
                        o.CustomTexture = _textures[bo.Texture];
                    }
                    if (i == 0)
                    {
                        Record(bo.Id, o);
                    }
                    AddScripts(bo.Id, bo.Scripts, o);
                    if (!string.IsNullOrEmpty(bo.Book))
                    {
                        Info.ObjectBooks[o.ID] = bo.Book;
                    }
                    ObjectOptions.Apply(o, bo.Advanced);   // the creator's Advanced settings
                    yield return o;
                }
            }

            Architect MakeArchitect(RealmArchitect ba, Location loc, District d, Block block)
            {
                Race race = GetRace(ba.Race);
                var a = new Architect(null, ba.Sex, race, ba.Age, ba.Role, new EntityList<Object>(), loc, d, block, "", Math.Max(1, ba.Level), false);
                a.Name = string.IsNullOrWhiteSpace(ba.Name) ? W.GenerateUniqueArchitectName(a) : ba.Name;
                a.Block = block;
                a.Control = ba.Control;
                if (ba.Hostile || ba.Boss)
                {
                    a.OppositionTags.Add("alllife");
                }
                a.PopulateSelf(W.HumanoidRaces.Contains(race) || (_races.ContainsValue(race) && W.ExtraRaces.Contains(race)));
                if (ba.Clothing.Count > 0)
                {
                    Dress(a, ba.Clothing, loc.HomeCivilization);
                }
                if (!string.IsNullOrEmpty(ba.Texture))
                {
                    a.CustomTexture = _textures[ba.Texture];
                }
                else if (_raceTex.TryGetValue(ba.Race ?? "", out var rt))
                {
                    a.CustomTexture = rt.tex;
                }
                if (!string.IsNullOrEmpty(ba.Dialogue))
                {
                    Info.ArchitectDialogue[a.ID] = ba.Dialogue;
                }
                AddScripts(ba.Id, ba.Scripts, a);
                if (loc.HomeCivilization != null)
                {
                    _homeCiv[a] = loc.HomeCivilization;
                }
                foreach (var bo in ba.Inventory)
                    foreach (var o in MakeObjects(bo))
                    {
                        a.Inventory.Add(o);
                        if (bo.Id == ba.Held && a.MainHeldObject == null)
                        {
                            a.Inventory.Remove(o);
                            a.MainHeldObject = o;
                        }
                    }
                Record(ba.Id, a);
                return a;
            }

            readonly HashSet<Architect> _dressed = new();

            // the creator's outfit replaces what the game put on them
            void Dress(Architect a, List<RealmAttire> outfit, Civilization civ)
            {
                a.Clothing.Clear();
                foreach (var at in outfit)
                {
                    var o = new Object(null, at.Type, new EntityList<Material> { civ?.CulturalCloth ?? W.Cloths[0] }, null);
                    if (!string.IsNullOrEmpty(at.Dye) && at.Dye != "none")
                    {
                        o.DyedColor = at.Dye;
                    }
                    a.Clothing.Add(o);
                }
                _dressed.Add(a);
            }

            Material Material(string name)
            {
                if (string.IsNullOrEmpty(name))
                {
                    return W.Stones[0];
                }
                if (_materials.TryGetValue(name, out var custom))
                {
                    return custom;
                }
                if (W.Materials.TryGetValue(name, out var m))
                {
                    return m;
                }
                foreach (var list in new[] { W.Woods, W.Stones, W.Metals, W.Gemstones, W.Cloths, W.Sheets })
                {
                    var found = list.FirstOrDefault(x => x.Name == name);
                    if (found != null)
                    {
                        return found;
                    }
                }
                throw new RealmBuildException(Loc.En("realm_validator_deep.unknown_material", ("name", name)));
            }

            void Rename(Entity e, string name)
            {
                foreach (var key in W.UniqueNameCatalogue.Where(p => p.Value == e).Select(p => p.Key).ToList())
                    W.UniqueNameCatalogue.Remove(key);
                e.Name = name;
                e._referredToNames.Clear();
                e.AddReferredToName(name);
                e.AddReferredToName(e.ID.ToString());
                W.UniqueNameCatalogue.TryAdd(name, e);
            }
        }

        // party

        public static Architect SpawnStarterParty(World w, string race = "luminarch", string sex = "male")
        {
            if (!RealmValidator.PlayerRaces.Contains(race))
            {
                throw new ArgumentException(Loc.En("realm_builder.player_characters_are_luminarch_nightfell_or"));
            }
            var gateway = (Location)w.EntityLedger[w.Realm.GatewayLocationId];
            var district = gateway.Districts[0];
            var block = district.DistrictMap[3 + 3 * 7];
            var a = new Architect(null, sex, w.GetRace(race), 20, "adventurer", new EntityList<Object>(), gateway, district, block, "", 1, true);
            a.Name = w.GenerateUniqueArchitectName(a);
            a.PopulateSelf(true);
            a.Level = 1;
            var metal = w.Metals.FirstOrDefault(m => m.Name == "copper") ?? w.Metals.FirstOrDefault(m => m.Name == "tin") ?? w.Metals.OrderBy(m => m.Toughness).First();
            a.MainHeldObject ??= new Object(null, "dagger", new EntityList<Material> { metal }, null);

            w.GamePlayerAssociation = new Association(new EntityList<Architect> { a }, "adventurer", a, gateway, true);
            w.GamePlayerAssociation.Associates.Add(a);
            a.Group = w.GamePlayerAssociation.ActiveParty;
            Game1.TheChosenOne = a;
            Game1.MostRecentPartyTurnArchitect = a;
            return a;
        }
    }
}
