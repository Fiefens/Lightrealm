using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Realms
{
    public enum Severity { Info, Warning, Error, Flag }

    public sealed record RealmIssue(Severity Severity, string Code, string Where, string Message)
    {
        public override string ToString() => $"{Severity.ToString().ToUpperInvariant()} [{Code}] {Where}: {Message}";
    }

    public sealed class RealmReport
    {
        public List<RealmIssue> Issues { get; } = new();
        public bool Ok => !Issues.Any(i => i.Severity == Severity.Error);
        public IEnumerable<RealmIssue> Errors => Issues.Where(i => i.Severity == Severity.Error);
        public void Add(Severity s, string code, string where, string msg) => Issues.Add(new RealmIssue(s, code, where, msg));
        public override string ToString() => string.Join(Environment.NewLine, Issues);
    }

    public static partial class RealmValidator
    {
        public const int MinLevel = 1, MaxRatedLevel = 11;

        public static readonly HashSet<string> KnownRaces = new()
        {
            "luminarch", "nightfell", "archaix", "moari", "cassartrae", "shiba", "felae", "isofractal", "photonexus", "shade",
            "cnidriarch", "quetzal", "serpent", "wyrm", "shadebeast", Loc.En("world.guardian"), "hypernexus", "icosidodecahedron", "shadeheart", "shobe"
        };

        // Races a player character may be (the character creator's three)
        public static readonly HashSet<string> PlayerRaces = new() { "luminarch", "nightfell", "archaix" };

        public static readonly HashSet<string> KnownBiomes = new()
        {
            "plains", "forest", "lightforest", "desert", "mountain", "snowpeak", "taiga", "tundra", "ocean", "ethereal", "water", "void"
        };

        public static readonly HashSet<string> Impassable = new() { "ocean", "water", "void", "ethereal" };

        public static readonly string[] BodyPartChoices = new[] { "head", "body", "core", "tail", "bell", "mantle" }
            .Concat(new[] { "left", "right" }.SelectMany(s => new[] { $"{s} leg", $"{s} arm", $"{s} wing", $"{s} eye", $"{s} horn", $"{s} tusk", $"{s} antenna", $"{s} fin", $"{s} tentacle" }))
            .Concat(new[] { Loc.En("realm_validator.front_left"), Loc.En("realm_validator.front_right"), Loc.En("realm_validator.back_left"), Loc.En("realm_validator.back_right"), Loc.En("realm_validator.front_center"), Loc.En("realm_validator.back_center") }.Select(s => $"{s} leg"))
            .Concat(Enumerable.Range(1, 12).SelectMany(i => new[] { $"eye {i}", $"leg {i}", $"arm {i}", $"wing {i}", $"horn {i}", $"tentacle {i}", $"spike {i}", $"hump {i}", $"fin {i}", $"tooth {i}", $"shard {i}", $"sphere {i}", $"sludge {i}" }))
            .Distinct().ToArray();
        public static readonly string[] ConstructPowers = { "energybolts", "cloaking", "magneticfield", "shockwave", "slowray", "pulsebash", "harvest" };
        public static readonly string[] BodySizes = { "miniscule", "smaller", "small", "medium", "average", "large", "huge", "colossal" };

        public static IEnumerable<(int x, int z)> HexNeighbours(int x, int z)
        {
            var steps = z % 2 == 0
                ? new[] { (-1, -1), (0, -1), (-1, 0), (1, 0), (-1, 1), (0, 1) }
                : new[] { (0, -1), (1, -1), (-1, 0), (1, 0), (0, 1), (1, 1) };
            foreach (var (dx, dz) in steps) yield return (x + dx, z + dz);
        }

        // Steps between two map tiles on the hexagon grid
        public static int HexDistance(int x1, int z1, int x2, int z2)
        {
            static (int q, int r) Axial(int x, int z) => (x - (z - (z & 1)) / 2, z);
            var (q1, r1) = Axial(x1, z1); var (q2, r2) = Axial(x2, z2);
            int dq = q1 - q2, dr = r1 - r2;
            return (Math.Abs(dq) + Math.Abs(dr) + Math.Abs(dq + dr)) / 2;
        }

        public static readonly HashSet<string> KnownObjectTypes = new()
        {
            "altar", "amulet", "armor stand", "bandage", "bar", "barrel", "battle axe", "bed", "big bowl", "big chalice",
            "big cup", "big mug", "big pot", "big urn", "bin", "block", "bolt", "book", "bookcase", "bottle",
            "brassiere", "brick", "bunch", "bush", "candle", "cape", "chain", "chair", "chest", "chestplate", "console", "pylon",
            "chromaweaver", "coffee crate", "cube", "cut gem", "dagger", "drink", "dye", "flail", "flair", "forge",
            "fragment", "gem", "greataxe", "helmet", "hood", "isodust pouch", "jar", "keg", "kilt", "knife", "large hat",
            "left boot", "left gauntlet", "left glove", "left shoe", "left wristwrap", "leggings", "lightning grenade",
            "log", "longsleeve shirt", "longsword", "mace", "magma channel", "map", "orb", "ore", "pants",
            "paprika pouch", "pedestal", "pepper pouch", "pickaxe", "pike", "pile", "pillar", "plant", "portion",
            "prism", "pylon", "raft", "rapier", "right boot", "right gauntlet", "right glove", "right shoe",
            "right wristwrap", "robe", "roll", "rope trap", "banner", "key", "caltrops", "flash trap", "snare pit", "noise trap", "gas trap", "spark trap", "rug", "salt pouch", "salve", "scourge", "scroll", "scythe",
            "shadow fountain", "sheet", "shield", "shock mine", "shorts", "shortsleeve shirt", "shortsword", "shovel",
            "skill scroll", "skirt", "small bowl", "small chalice", "small cup", "small hat", "small mug", "small pot",
            "small urn", "spark", "spatial grenade", "spear", "spice", "staff", "star", "statue", "stone", "straps",
            "table", "target board", "tea crate", "tool rack", "tree", "undergarment", "uppershirt", "urn", "vial",
            "war hammer", "wave", "wax tablet", "weapon rack", "whip", "work axe", "wraps"
        };

        static readonly HashSet<string> Directions = new() { "north", "south", "east", "west" };

        public static string ExpectedGameVersion => _expected ?? Game1.Version;
        [System.ThreadStatic] static string _expected;

        public static RealmReport Validate(RealmBlueprint r, string gameVersion)
        {
            var old = _expected; _expected = gameVersion;
            try { return Validate(r); } finally { _expected = old; }
        }

        public static RealmReport Validate(RealmBlueprint r)
        {
            var rep = new RealmReport();
            if (r == null)
            {
                rep.Add(Severity.Error, "empty", "realm", Loc.En("realm_validator.no_realm"));
                return rep;
            }

            // settings
            if (r.SchemaVersion != RealmPackage.CurrentSchemaVersion)
            {
                rep.Add(Severity.Error, "schema", "realm", Loc.En("realm_validator.schemaversion_expected", ("schemaVersion", r.SchemaVersion), ("currentSchemaVersion", RealmPackage.CurrentSchemaVersion)));
            }
            if (string.IsNullOrWhiteSpace(r.Id))
            {
                rep.Add(Severity.Error, "id", "realm", Loc.En("realm_validator.realm_has_no_id"));
            }
            if (string.IsNullOrWhiteSpace(r.Name))
            {
                rep.Add(Severity.Error, "name", "realm", Loc.En("realm_validator.realm_has_no_name"));
            }
            if (r.GameVersion != ExpectedGameVersion)
            {
                rep.Add(Severity.Error, "version", "realm", Loc.En("realm_validator.made_for_game_version_this_is", ("gameVersion", r.GameVersion), ("expectedGameVersion", ExpectedGameVersion)));
            }
            if (r.Level < MinLevel)
            {
                rep.Add(Severity.Error, "level", "realm", Loc.En("realm_validator.level_is_below", ("level", r.Level), ("minLevel", MinLevel)));
            }
            else if (r.Level > MaxRatedLevel)
            {
                rep.Add(Severity.Warning, "level", "realm", Loc.En("realm_validator.level_is_above_so_it_can", ("level", r.Level), ("maxRatedLevel", MaxRatedLevel)));
            }
            if (r.Seed == 0)
            {
                rep.Add(Severity.Error, "seed", "realm", Loc.En("realm_validator.seed_must_not_be_0"));
            }
            if (r.Map == null || r.Map.Width < 16 || r.Map.Length < 16 || r.Map.Width > 128 || r.Map.Length > 128)
            {
                rep.Add(Severity.Error, "map", "map", Loc.En("realm_validator.map_must_be_between_16_x"));
            }
            int mw = r.Map?.Width ?? 0, ml = r.Map?.Length ?? 0;
            if (r.Map != null)
            {
                if (!KnownBiomes.Contains(r.Map.DefaultBiome ?? ""))
                {
                    rep.Add(Severity.Error, "biome", "map", Loc.En("realm_validator.unknown_biome", ("defaultBiome", r.Map.DefaultBiome)));
                }
                foreach (var t in r.Map.Biomes ?? new())
                {
                    if (t.X < 0 || t.Z < 0 || t.X >= mw || t.Z >= ml)
                    {
                        rep.Add(Severity.Error, "bounds", $"map ({t.X},{t.Z})", Loc.En("realm_validator.painted_tile_is_off_the_map"));
                    }
                    if (!KnownBiomes.Contains(t.Biome ?? ""))
                    {
                        rep.Add(Severity.Error, "biome", $"map ({t.X},{t.Z})", Loc.En("realm_validator.unknown_biome_2", ("biome", t.Biome)));
                    }
                }
            }

            // IDs: unique inside the realm
            var ids = new Dictionary<string, string>();
            void Id(string id, string what)
            {
                if (string.IsNullOrWhiteSpace(id))
                {
                    rep.Add(Severity.Error, "id", what, Loc.En("realm_validator.missing_id"));
                    return;
                }
                if (ids.TryGetValue(id, out var prev))
                {
                    rep.Add(Severity.Error, "duplicate-id", what, Loc.En("realm_validator.id_is_also_used_by", ("id", id), ("prev", prev)));
                }
                else
                {
                    ids[id] = what;
                }
            }

            var textures = new Dictionary<string, RealmTextureData>();
            foreach (var t in r.Textures ?? new())
            {
                Id(t.Id, $"texture {t.Id}");
                textures[t.Id ?? ""] = t;
                var (w, h) = RgbaTexture.SizeFor(t.Kind);
                if (t.Width != w || t.Height != h)
                {
                    rep.Add(Severity.Error, "texture-size", $"texture {t.Id}", Loc.En("realm_validator.textures_must_be_x_this_is", ("kind", t.Kind), ("w", w), ("h", h), ("width", t.Width), ("height", t.Height)));
                }
                else
                {
                    try { _ = t.Decoded; }
                    catch (Exception ex) { rep.Add(Severity.Error, "texture-data", $"texture {t.Id}", (Loc.En("realm_validator.texture_data_is_unreadable") + " ") + ex.Message); }
                }
            }
            void Tex(string id, string where, params TextureKind[] kinds)
            {
                if (string.IsNullOrEmpty(id))
                {
                    return;
                }
                if (!textures.TryGetValue(id, out var t))
                {
                    rep.Add(Severity.Error, "missing-texture", where, Loc.En("realm_validator.texture_does_not_exist", ("id", id)));
                }
                else if (!kinds.Contains(t.Kind))
                {
                    rep.Add(Severity.Error, "texture-kind", where, Loc.En("realm_validator.texture_is_a_texture_expected", ("id", id), ("kind", t.Kind), ("T", string.Join(" or ", kinds))));
                }
            }

            // cutscenes and sounds
            var soundIds = new HashSet<string>((r.Sounds ?? new()).Select(x => x.Id ?? ""));
            foreach (var snd in r.Sounds ?? new())
            {
                Id(snd.Id, $"sound {snd.Id}");
                if (string.IsNullOrEmpty(snd.Data))
                {
                    rep.Add(Severity.Error, "sound", $"sound {snd.Id}", Loc.En("realm_validator.no_sound_imported_yet"));
                }
                else if (snd.Data.Length > 2_800_000)
                {
                    rep.Add(Severity.Error, "sound", $"sound {snd.Id}", Loc.En("realm_validator.too_long_sounds_are_at_most"));
                }
                else
                {
                    try
                    {
                        var head = Convert.FromBase64String(snd.Data.Substring(0, 16));
                        if (head[0] != 'R' || head[1] != 'I' || head[2] != 'F' || head[3] != 'F')
                        {
                            rep.Add(Severity.Error, "sound", $"sound {snd.Id}", Loc.En("realm_validator.not_a_wav_file"));
                        }
                    }
                    catch
                    {
                        rep.Add(Severity.Error, "sound", $"sound {snd.Id}", Loc.En("realm_validator.the_sound_data_is_damaged"));
                    }
                }
            }
            foreach (var cs in r.Cutscenes ?? new())
            {
                Id(cs.Id, $"cutscene {cs.Id}");
                if (cs.Frames == null || cs.Frames.Count == 0)
                {
                    rep.Add(Severity.Warning, "cutscene", $"cutscene {cs.Id}", Loc.En("realm_validator.it_has_no_frames"));
                }
                foreach (var f in cs.Frames ?? new())
                {
                    Tex(f.Texture, $"cutscene {cs.Id}", TextureKind.Cutscene, TextureKind.Structure, TextureKind.Race, TextureKind.Architect, TextureKind.Furniture, TextureKind.Item);
                    if (!string.IsNullOrEmpty(f.Sound) && !soundIds.Contains(f.Sound))
                    {
                        rep.Add(Severity.Error, "cutscene", $"cutscene {cs.Id}", Loc.En("realm_validator.unknown_sound", ("sound", f.Sound)));
                    }
                    if (f.Tenths < 1 || f.Tenths > 600)
                    {
                        rep.Add(Severity.Error, "cutscene", $"cutscene {cs.Id}", Loc.En("realm_validator.a_frame_shows_for_0_1"));
                    }
                    if (f.Transition is not ("cut" or "fade" or "flash" or "crossfade"))
                    {
                        rep.Add(Severity.Error, "cutscene", $"cutscene {cs.Id}", Loc.En("realm_validator.unknown_transition", ("transition", f.Transition)));
                    }
                    if (f.Motion is not ("still" or "pan left" or "pan right" or "pan up" or "pan down" or "zoom in" or "zoom out" or "shake"))
                    {
                        rep.Add(Severity.Error, "cutscene", $"cutscene {cs.Id}", Loc.En("realm_validator.unknown_motion", ("motion", f.Motion)));
                    }
                }
            }

            var customRaces = new HashSet<string>((r.Races ?? new()).Select(x => x.Id ?? ""));
            var customHumanoid = new HashSet<string>((r.Races ?? new()).Where(x => (x.Body ?? "base") == "base" && PlayerRaces.Contains(x.Base ?? "")).Select(x => x.Id ?? ""));
            foreach (var rc in r.Races ?? new())
            {
                if ((rc.Body ?? "base") == "base")
                {
                    continue;
                }
                if (rc.Body is not ("beast" or "construct"))
                {
                    rep.Add(Severity.Error, "race", $"race {rc.Id}", Loc.En("realm_validator.body_must_be_base_beast_or", ("body", rc.Body)));
                }
                if (rc.Parts == null || rc.Parts.Count == 0)
                {
                    rep.Add(Severity.Error, "race", $"race {rc.Id}", Loc.En("realm_validator.a_body_of_its_own_needs"));
                }
                foreach (var part in rc.Parts ?? new())
                {
                    if (!BodyPartChoices.Contains(part))
                    {
                        rep.Add(Severity.Warning, "race", $"race {rc.Id}", Loc.En("realm_validator.isn_t_a_body_part_the", ("part", part)));
                    }
                }
                if (!BodySizes.Contains(rc.Size ?? ""))
                {
                    rep.Add(Severity.Error, "race", $"race {rc.Id}", Loc.En("realm_validator.unknown_size", ("size", rc.Size)));
                }
                if (rc.Drawing == "texture" && string.IsNullOrEmpty(rc.Texture))
                {
                    rep.Add(Severity.Error, "race", $"race {rc.Id}", Loc.En("realm_validator.drawn_with_a_texture_but_no"));
                }
            }
            var civs = new HashSet<string>();
            foreach (var c in r.Civilizations ?? new())
            {
                Id(c.Id, $"civilization {c.Id}");
                civs.Add(c.Id ?? "");
                if (!PlayerRaces.Contains(c.Race ?? "") && !customHumanoid.Contains(c.Race ?? ""))
                {
                    rep.Add(Severity.Error, "race", $"civilization {c.Id}", Loc.En("realm_validator.civilizations_must_be_luminarch_nightfell_or", ("race", c.Race)));
                }
            }
            if (civs.Count == 0)
            {
                rep.Add(Severity.Error, "civilization", "realm", Loc.En("realm_validator.a_realm_needs_at_least_one"));
            }

            int architects = 0, objects = 0, structures = 0, rooms = 0;
            var bosses = new List<(RealmArchitect a, string where)>();
            var hostiles = new List<(RealmArchitect a, string where)>();
            var tiles = new Dictionary<(int, int), string>();

            void Obj(RealmObject o, string where)
            {
                objects++;
                Id(o.Id, $"object {o.Id} ({where})");
                if (!KnownObjectTypes.Contains(o.Type ?? ""))
                {
                    rep.Add(Severity.Error, "object-type", $"object {o.Id}", Loc.En("realm_validator.unknown_object_type", ("type", o.Type)));
                }
                if (o.Count < 1 || o.Count > 999)
                {
                    rep.Add(Severity.Error, "count", $"object {o.Id}", Loc.En("realm_validator.count_must_be_1_999"));
                }
                Tex(o.Texture, $"object {o.Id}", TextureKind.Item, TextureKind.Furniture);
                foreach (var (k, v) in o.Advanced ?? new Dictionary<string, string>())
                    if (ObjectOptions.Problem(k, v) is string bad)
                    {
                        rep.Add(Severity.Error, "object-setting", $"object {o.Id}", bad);
                    }
            }
            void Arch(RealmArchitect a, string where)
            {
                architects++;
                string w = $"architect {a.Id} ({where})";
                Id(a.Id, w);
                if (!KnownRaces.Contains(a.Race ?? "") && !customRaces.Contains(a.Race ?? ""))
                {
                    rep.Add(Severity.Error, "race", w, Loc.En("realm_validator.unknown_race", ("race", a.Race)));
                }
                if (a.Sex != "male" && a.Sex != "female")
                {
                    rep.Add(Severity.Error, "sex", w, Loc.En("realm_validator.sex_must_be_male_or_female"));
                }
                if (a.Level < 1 || a.Level > 30)
                {
                    rep.Add(Severity.Error, "level", w, Loc.En("realm_validator.level_must_be_1_30"));
                }
                if (a.Age < 1 || a.Age > 10000)
                {
                    rep.Add(Severity.Error, "age", w, Loc.En("realm_validator.age_out_of_range"));
                }
                foreach (var o in a.Inventory ?? new()) Obj(o, w);
                if (!string.IsNullOrEmpty(a.Held) && !(a.Inventory ?? new()).Any(o => o.Id == a.Held))
                {
                    rep.Add(Severity.Error, "missing-ref", w, Loc.En("realm_validator.held_item_is_not_in_their", ("held", a.Held)));
                }
                Tex(a.Texture, w, TextureKind.Architect, TextureKind.Race);
                if (a.Boss)
                {
                    bosses.Add((a, w));
                }
                else if (a.Hostile)
                {
                    hostiles.Add((a, w));
                }
            }
            bool InDistrict(int x, int z) => x >= 0 && z >= 0 && x < 7 && z < 7;

            RealmLocation gateway = null;
            foreach (var l in r.Locations ?? new())
            {
                string lw = $"location {l.Id}";
                Id(l.Id, lw);
                if (l.Id == r.Gateway)
                {
                    gateway = l;
                }
                if (!civs.Contains(l.Civilization ?? ""))
                {
                    rep.Add(Severity.Error, "missing-ref", lw, Loc.En("realm_validator.civilization_does_not_exist", ("civilization", l.Civilization)));
                }
                if (l.X < 0 || l.Z < 0 || l.X >= mw || l.Z >= ml)
                {
                    rep.Add(Severity.Error, "bounds", lw, Loc.En("realm_validator.is_off_the_map", ("X", l.X), ("Z", l.Z)));
                }
                if (tiles.TryGetValue((l.X, l.Z), out var other))
                {
                    rep.Add(Severity.Error, "overlap", lw, Loc.En("realm_validator.shares_its_map_tile_with", ("other", other)));
                }
                else
                {
                    tiles[(l.X, l.Z)] = lw;
                }
                if (!string.IsNullOrEmpty(l.Biome) && !KnownBiomes.Contains(l.Biome))
                {
                    rep.Add(Severity.Error, "biome", lw, Loc.En("realm_validator.unknown_biome_2", ("biome", l.Biome)));
                }
                if (l.Biome == "ocean")
                {
                    rep.Add(Severity.Error, "biome", lw, Loc.En("realm_validator.locations_can_t_be_in_the"));
                }
                string under = !string.IsNullOrEmpty(l.Biome) ? l.Biome : (r.Map?.Biomes?.FirstOrDefault(t => t.X == l.X && t.Z == l.Z)?.Biome ?? r.Map?.DefaultBiome);
                if (under == "void")
                {
                    rep.Add(Severity.Error, "biome", lw, Loc.En("realm_validator.locations_can_t_be_in_the_2"));
                }
                if (string.IsNullOrWhiteSpace(l.Type))
                {
                    rep.Add(Severity.Error, "location-type", lw, Loc.En("realm_validator.location_has_no_type"));
                }
                if ((l.Districts?.Count ?? 0) == 0)
                {
                    rep.Add(Severity.Error, "district", lw, Loc.En("realm_validator.a_location_needs_at_least_one"));
                }

                foreach (var d in l.Districts ?? new())
                {
                    string dw = Loc.En("realm_validator.district_in", ("id", d.Id), ("idB", l.Id));
                    Id(d.Id, dw);
                    if (d.Width != 7 || d.Length != 7)
                    {
                        rep.Add(Severity.Error, "district-size", dw, Loc.En("realm_validator.districts_are_7_x_7_in"));
                    }
                    foreach (var b in d.Blocks ?? new())
                    {
                        if (!InDistrict(b.X, b.Z))
                        {
                            rep.Add(Severity.Error, "bounds", dw, Loc.En("realm_validator.block_is_outside_the_district", ("X", b.X), ("Z", b.Z)));
                        }
                        if (!string.IsNullOrEmpty(b.Biome) && !KnownBiomes.Contains(b.Biome))
                        {
                            rep.Add(Severity.Error, "biome", dw, Loc.En("realm_validator.unknown_biome_2", ("biome", b.Biome)));
                        }
                    }
                    foreach (var o in d.Objects ?? new())
                    {
                        Obj(o, dw);
                        if (!InDistrict(o.X, o.Z))
                        {
                            rep.Add(Severity.Error, "bounds", $"object {o.Id}", Loc.En("realm_validator.outside_the_district"));
                        }
                    }
                    foreach (var a in d.Architects ?? new())
                    {
                        Arch(a, dw);
                        if (!InDistrict(a.X, a.Z))
                        {
                            rep.Add(Severity.Error, "bounds", $"architect {a.Id}", Loc.En("realm_validator.outside_the_district"));
                        }
                    }
                    foreach (var s in d.Structures ?? new())
                    {
                        structures++;
                        string sw = Loc.En("realm_validator.structure_in", ("id", s.Id), ("idB", d.Id));
                        Id(s.Id, sw);
                        if (!InDistrict(s.X, s.Z))
                        {
                            rep.Add(Severity.Error, "bounds", sw, Loc.En("realm_validator.outside_the_district"));
                        }
                        if (string.IsNullOrWhiteSpace(s.Type))
                        {
                            rep.Add(Severity.Error, "structure-type", sw, Loc.En("realm_validator.structure_has_no_type"));
                        }
                        if (s.LightLevel < 0 || s.LightLevel > 5)
                        {
                            rep.Add(Severity.Error, "light", sw, Loc.En("realm_validator.light_level_must_be_0_5"));
                        }
                        if ((s.Rooms?.Count ?? 0) == 0)
                        {
                            rep.Add(Severity.Error, "rooms", sw, Loc.En("realm_validator.a_structure_needs_at_least_one"));
                        }
                        Tex(s.Texture, sw, TextureKind.Structure);
                        var roomIds = new HashSet<string>((s.Rooms ?? new()).Select(x => x.Id ?? ""));
                        foreach (var room in s.Rooms ?? new())
                        {
                            rooms++;
                            string rw = Loc.En("realm_validator.room_in", ("id", room.Id), ("idB", s.Id));
                            Id(room.Id, rw);
                            foreach (var door in room.Doors ?? new())
                            {
                                if (!roomIds.Contains(door.To ?? ""))
                                {
                                    rep.Add(Severity.Error, "missing-ref", rw, Loc.En("realm_validator.door_leads_to_which_is_not", ("to", door.To)));
                                }
                                if (door.To == room.Id)
                                {
                                    rep.Add(Severity.Error, "door", rw, Loc.En("realm_validator.door_leads_to_its_own_room"));
                                }
                                if (!Directions.Contains(door.Direction ?? ""))
                                {
                                    rep.Add(Severity.Error, "door", rw, Loc.En("realm_validator.direction_must_be_north_south_east", ("direction", door.Direction)));
                                }
                            }
                            foreach (var o in room.Objects ?? new()) Obj(o, rw);
                            foreach (var a in room.Architects ?? new()) Arch(a, rw);
                        }
                    }
                }
            }

            // gateway
            if (string.IsNullOrWhiteSpace(r.Gateway))
            {
                rep.Add(Severity.Error, "gateway", "realm", Loc.En("realm_validator.no_gateway_location_set"));
            }
            else if (gateway == null)
            {
                rep.Add(Severity.Error, "gateway", "realm", Loc.En("realm_validator.gateway_is_not_a_location", ("gateway", r.Gateway)));
            }
            else
            {
                bool empty = gateway.Districts.All(d => (d.Structures?.Count ?? 0) == 0 && (d.Architects?.Count ?? 0) == 0 && (d.Objects?.Count ?? 0) == 0);
                if (!empty)
                {
                    rep.Add(Severity.Error, "gateway", $"location {gateway.Id}", Loc.En("realm_validator.the_gateway_must_be_empty_no"));
                }
                if (gateway.Districts.Count != 1)
                {
                    rep.Add(Severity.Error, "gateway", $"location {gateway.Id}", Loc.En("realm_validator.the_gateway_must_have_exactly_one"));
                }
            }
            if ((r.Locations?.Count ?? 0) < 2)
            {
                rep.Add(Severity.Warning, "content", "realm", Loc.En("realm_validator.the_realm_has_nothing_but_its"));
            }

            // levels (advice, not rules)
            if (!bosses.Any(b => b.a.Level == r.Level + 1))
            {
                rep.Add(Severity.Warning, "boss", "realm", Loc.En("realm_validator.no_boss_at_level_realm_level", ("level", r.Level + 1)));
            }
            foreach (var (a, w) in bosses.Where(b => b.a.Level != r.Level + 1))
                rep.Add(Severity.Warning, "boss-level", w, Loc.En("realm_validator.boss_is_level_a_level_realm", ("level", a.Level), ("levelB", r.Level), ("levelC", r.Level + 1)));
            foreach (var (a, w) in hostiles.Where(h => h.a.Level > r.Level + 1))
                rep.Add(Severity.Warning, "enemy-level", w, Loc.En("realm_validator.level_enemy_in_a_level_realm", ("level", a.Level), ("levelB", r.Level)));

            Deep(r, rep, (id, what, _) => { Id(id, what); return null; });
            Balance(r, rep);

            // size instrumentation (no limits yet)
            int bytes = System.Text.Encoding.UTF8.GetByteCount(RealmPackage.ToJson(r, indented: false));
            rep.Add(Severity.Info, "size", "realm", Loc.En("realm_validator.bytes_locations_structures_rooms_architects_objects", ("bytes", bytes), ("locations", r.Locations?.Count ?? 0), ("structures", structures), ("rooms", rooms), ("architects", architects), ("objects", objects), ("textures", r.Textures?.Count ?? 0)));
            return rep;
        }
    }
}
