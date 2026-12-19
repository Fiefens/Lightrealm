using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lightrealm.Realms.Creator
{
    public static class CreatorModel
    {
        public static string MineFolder => RealmLibrary.Folder(RealmList.Mine);
        public static string PathFor(RealmBlueprint r) => Path.Combine(MineFolder, new string((r.Id ?? "realm").Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray()) + ".json");

        public static readonly string[] Biomes = RealmValidator.KnownBiomes.OrderBy(b => b).ToArray();
        public static readonly string[] LocationTypes = { "camp", "village", "town", "city" };
        public static readonly string[] StructureTypes = { "house", "big house", "shrine", "keep", "tower" };
        public static readonly string[] Roles = { "peasant", "merchant", "tailor", "scribe", "elder", "craftsman", "mason", "miner", "musician", "trader", "mercenary", "soldier", "sentry", "hunter", "knight", "scout", "thief", "mage", "bard", "commander" };
        public static readonly string[] Difficulties = { "easy", "normal", "hard", "brutal" };
        public static readonly string[] BuildingMaterials = { "granite", "marble", "basalt", "sandstone", "slate", "oak", "birch", "maple", "cedar", "spruce" };

        // files

        public static readonly HashSet<string> FurnitureTypes = new() { "altar", "armor stand", "barrel", "bed", "bin", "bookcase", "bush", "chair", "chest", "chromaweaver", "console", "door", "downstaircase", "exit door", "forge", "keg", "magma channel", "pedestal", "pillar", "plant", "raft", "rug", "shadow fountain", "staircase", "statue", "pylon", "table", "target board", "tool rack", "tree", "weapon rack", "well", "device:shield ward", "device:water pump", "device:beacon", "device:tomb seal", "device:signal relay", "device:ember forge", "device:lightning rod", "device:pylon link" };
        public static bool IsFurniture(string type) => FurnitureTypes.Contains(type ?? "");

        public static void Normalize(RealmBlueprint r)
        {
            foreach (var x in Architects(r)) x.a.Boss = x.a.Level > r.Level;
        }

        public static RealmBlueprint NewRealm(string name, int seed = 0)
        {
            string id = Slug(name) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            var r = new RealmBlueprint
            {
                Id = id, Name = name, Description = "", Level = 1, Seed = seed != 0 ? seed : Math.Abs(id.GetHashCode()) % 900000 + 1000,
                Map = new RealmMap { Width = 24, Length = 24, DefaultBiome = "void" },
            };
            // all void except a hexagon of plains around the gateway
            for (int z = 0; z < r.Map.Length; z++)
                for (int x = 0; x < r.Map.Width; x++)
                    if (RealmValidator.HexDistance(x, z, 12, 12) <= StartingLandRadius)
                    {
                        Paint(r, x, z, "plains");
                    }
            r.Civilizations.Add(new RealmCivilization { Id = "civ1", Name = "", Race = "luminarch" });
            var gate = new RealmLocation { Id = "gateway", Name = "The Gateway", Type = "camp", X = 12, Z = 12, Civilization = "civ1" };
            gate.Districts.Add(new RealmDistrict { Id = "gateway-d1", Name = "" });
            r.Locations.Add(gate);
            r.Gateway = "gateway";
            return r;
        }

        public const int StartingLandRadius = 5;

        public static string Slug(string s)
        {
            var chars = (s ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray();
            var slug = string.Join("-", new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
            if (slug.Length > 24)
            {
                slug = slug.Substring(0, 24);
            }
            return slug.Length == 0 ? "realm" : slug;
        }

        public static void Save(RealmBlueprint r)
        {
            r.GameVersion = Game1.Version;
            RealmPackage.Save(r, PathFor(r));
        }

        public static RealmBlueprint Copy(RealmBlueprint src)
        {
            var c = RealmPackage.Parse(RealmPackage.ToJson(src));
            c.Id = Slug(src.Name) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
            c.Name = (Loc.En("creator_model.copy_of") + " ") + src.Name;
            c.Version = 1;
            Save(c);
            return c;
        }

        public static void Delete(RealmEntry e)
        {
            if (e.List != RealmList.Mine)
            {
                throw new InvalidOperationException(Loc.En("creator_model.only_your_own_realms_can_be"));
            }
            File.Delete(e.Path);
        }

        public static RealmBlueprint Clone(RealmBlueprint r) => RealmPackage.Parse(RealmPackage.ToJson(r));

        // IDs and lookups

        public static IEnumerable<string> AllIds(RealmBlueprint r)
        {
            foreach (var x in r.Civilizations) yield return x.Id;
            foreach (var x in r.Races) yield return x.Id;
            foreach (var x in r.Materials) yield return x.Id;
            foreach (var x in r.Factions) yield return x.Id;
            foreach (var x in r.Groups) yield return x.Id;
            foreach (var x in r.Quests) yield return x.Id;
            foreach (var x in r.Dialogues) yield return x.Id;
            foreach (var x in r.Books) yield return x.Id;
            foreach (var x in r.Cutscenes) yield return x.Id;
            foreach (var x in r.Sounds) yield return x.Id;
            foreach (var x in r.Textures) yield return x.Id;
            foreach (var l in r.Locations)
            {
                yield return l.Id;
                foreach (var d in l.Districts)
                {
                    yield return d.Id;
                    foreach (var a in d.Architects) { yield return a.Id; foreach (var o in a.Inventory) yield return o.Id; }
                    foreach (var o in d.Objects) yield return o.Id;
                    foreach (var s in d.Structures)
                    {
                        yield return s.Id;
                        foreach (var room in s.Rooms)
                        {
                            yield return room.Id;
                            foreach (var o in room.Objects) yield return o.Id;
                            foreach (var a in room.Architects) { yield return a.Id; foreach (var o in a.Inventory) yield return o.Id; }
                        }
                    }
                }
            }
        }

        public static string NewId(RealmBlueprint r, string prefix)
        {
            var used = new HashSet<string>(AllIds(r).Where(x => x != null));
            for (int i = 1; ; i++)
            {
                string id = prefix + i;
                if (!used.Contains(id))
                {
                    return id;
                }
            }
        }

        public static IEnumerable<(RealmArchitect a, RealmLocation l, RealmDistrict d, RealmStructure s, RealmRoom room)> Architects(RealmBlueprint r)
        {
            foreach (var l in r.Locations)
                foreach (var d in l.Districts)
                {
                    foreach (var a in d.Architects) yield return (a, l, d, null, null);
                    foreach (var s in d.Structures) foreach (var room in s.Rooms) foreach (var a in room.Architects) yield return (a, l, d, s, room);
                }
        }

        public static IEnumerable<(RealmObject o, string where, IList<RealmObject> owner)> Objects(RealmBlueprint r)
        {
            foreach (var l in r.Locations)
                foreach (var d in l.Districts)
                {
                    foreach (var o in d.Objects) yield return (o, $"{l.Name} ({o.X},{o.Z})", d.Objects);
                    foreach (var a in d.Architects) foreach (var o in a.Inventory) yield return (o, Loc.En("creator_model.carried_by", ("label", Label(a))), a.Inventory);
                    foreach (var s in d.Structures)
                        foreach (var room in s.Rooms)
                        {
                            foreach (var o in room.Objects) yield return (o, $"{Label(s)} / {room.Id}", room.Objects);
                            foreach (var a in room.Architects) foreach (var o in a.Inventory) yield return (o, Loc.En("creator_model.carried_by", ("label", Label(a))), a.Inventory);
                        }
                }
        }

        public static IEnumerable<(RealmStructure s, RealmLocation l, RealmDistrict d)> Structures(RealmBlueprint r) =>
            r.Locations.SelectMany(l => l.Districts.SelectMany(d => d.Structures.Select(s => (s, l, d))));

        public static string Label(RealmArchitect a) => string.IsNullOrWhiteSpace(a.Name) ? $"{a.Id} ({a.Role})" : a.Name;
        public static string Label(RealmStructure s) => string.IsNullOrWhiteSpace(s.Name) ? $"{s.Id} ({s.Type})" : s.Name;
        public static string Label(RealmLocation l) => string.IsNullOrWhiteSpace(l.Name) ? l.Id : l.Name;
        public static string Label(RealmObject o) => (string.IsNullOrWhiteSpace(o.Name) ? o.Type : o.Name) + (o.Count > 1 ? $" x{o.Count}" : "");

        // world

        public static string BiomeAt(RealmBlueprint r, int x, int z) => r.Map.Biomes.FirstOrDefault(t => t.X == x && t.Z == z)?.Biome ?? r.Map.DefaultBiome;

        public static void Paint(RealmBlueprint r, int x, int z, string biome)
        {
            if (x < 0 || z < 0 || x >= r.Map.Width || z >= r.Map.Length)
            {
                return;
            }
            r.Map.Biomes.RemoveAll(t => t.X == x && t.Z == z);
            if (biome != r.Map.DefaultBiome)
            {
                r.Map.Biomes.Add(new RealmBiomeTile { X = x, Z = z, Biome = biome });
            }
        }

        public static RealmLocation LocationAt(RealmBlueprint r, int x, int z) => r.Locations.FirstOrDefault(l => l.X == x && l.Z == z);

        public static RealmLocation AddLocation(RealmBlueprint r, int x, int z, string type = "village")
        {
            if (LocationAt(r, x, z) != null)
            {
                return null;
            }
            if (x < 0 || z < 0 || x >= r.Map.Width || z >= r.Map.Length)
            {
                return null;
            }
            if (RealmValidator.Impassable.Contains(BiomeAt(r, x, z)))
            {
                Paint(r, x, z, "plains"); // a location needs land under it
            }
            var l = new RealmLocation { Id = NewId(r, "loc"), Name = "", Type = type, X = x, Z = z, Civilization = r.Civilizations.FirstOrDefault()?.Id ?? "" };
            l.Districts.Add(new RealmDistrict { Id = NewId(r, l.Id + "-d") });
            r.Locations.Add(l);
            return l;
        }

        public static RealmDistrict AddDistrict(RealmBlueprint r, RealmLocation l)
        {
            var d = new RealmDistrict { Id = NewId(r, l.Id + "-d") };
            l.Districts.Add(d);
            return d;
        }

        public static void Resize(RealmBlueprint r, int w, int l)
        {
            r.Map.Width = Math.Clamp(w, 16, 128); r.Map.Length = Math.Clamp(l, 16, 128);
            r.Map.Biomes.RemoveAll(t => t.X >= r.Map.Width || t.Z >= r.Map.Length);
        }

        // districts

        public static RealmStructure StructureAt(RealmDistrict d, int x, int z) => d.Structures.FirstOrDefault(s => s.X == x && s.Z == z);

        public static RealmStructure AddStructure(RealmBlueprint r, RealmDistrict d, int x, int z, string type = "house")
        {
            var s = new RealmStructure { Id = NewId(r, "struct"), Type = type, X = x, Z = z };
            s.Rooms.Add(new RealmRoom { Id = NewId(r, s.Id + "-room") });
            d.Structures.Add(s);
            return s;
        }

        public static RealmRoom AddRoom(RealmBlueprint r, RealmStructure s, RealmRoom connectTo = null, string direction = "north")
        {
            var room = new RealmRoom { Id = NewId(r, s.Id + "-room") };
            s.Rooms.Add(room);
            connectTo ??= s.Rooms.Count > 1 ? s.Rooms[^2] : null;
            if (connectTo != null)
            {
                connectTo.Doors.Add(new RealmDoor { To = room.Id, Direction = direction });
            }
            return room;
        }

        public static RealmArchitect NewArchitect(RealmBlueprint r, int x = 3, int z = 3, string role = "peasant") =>
            new() { Id = NewId(r, "npc"), Role = role, X = x, Z = z, Race = r.Civilizations.FirstOrDefault()?.Race ?? "luminarch", Level = r.Level };

        public static RealmObject NewObject(RealmBlueprint r, string type = "chest", int x = 3, int z = 3) =>
            new() { Id = NewId(r, "obj"), Type = type, X = x, Z = z };

        public static int Populate(RealmBlueprint r, RealmDistrict d, int houses = 4, int people = 5)
        {
            var rnd = new Random(r.Seed ^ (d.Id ?? "").Aggregate(17, (h, c) => h * 31 + c));
            var free = new List<(int x, int z)>();
            for (int z = 0; z < 7; z++)
            {
                for (int x = 0; x < 7; x++)
                    if ((x, z) != (3, 3) && StructureAt(d, x, z) == null)
                    {
                        free.Add((x, z));
                    }
            }
            int added = 0;
            string[] furniture = { "bed", "table", "chair", "chest", "barrel", "bookcase", "rug", "candle" };
            for (int i = 0; i < houses && free.Count > 0; i++)
            {
                var (x, z) = free[rnd.Next(free.Count)]; free.Remove((x, z));
                var s = AddStructure(r, d, x, z, i == 0 ? "big house" : "house");
                s.Material = BuildingMaterials[rnd.Next(BuildingMaterials.Length)];
                s.Windows = rnd.Next(0, 4);
                int rooms = rnd.Next(1, 4);
                for (int k = 1; k < rooms; k++) AddRoom(r, s, s.Rooms[0], new[] { "north", "east", "west" }[k % 3]);
                foreach (var room in s.Rooms)
                    for (int f = rnd.Next(2, 5); f > 0; f--) room.Objects.Add(NewObject(r, furniture[rnd.Next(furniture.Length)]));
                var host = NewArchitect(r, x, z, i == 0 ? "merchant" : Roles[rnd.Next(Roles.Length)]);
                host.Sex = rnd.Next(2) == 0 ? "male" : "female"; host.Age = rnd.Next(18, 70);
                s.Rooms[0].Architects.Add(host);
                added++;
            }
            for (int i = 0; i < people && free.Count > 0; i++)
            {
                var (x, z) = free[rnd.Next(free.Count)];
                var a = NewArchitect(r, x, z, Roles[rnd.Next(Roles.Length)]);
                a.Sex = rnd.Next(2) == 0 ? "male" : "female"; a.Age = rnd.Next(16, 80);
                d.Architects.Add(a);
                added++;
            }
            return added;
        }

        public static bool Remove(RealmBlueprint r, object thing)
        {
            switch (thing)
            {
                case RealmLocation l:
                    if (l.Id == r.Gateway)
                    {
                        return false;
                    }
                    return r.Locations.Remove(l);
                case RealmDistrict d: return r.Locations.Any(l => l.Districts.Count > 1 && l.Districts.Remove(d));
                case RealmStructure s: return r.Locations.SelectMany(l => l.Districts).Any(d => d.Structures.Remove(s));
                case RealmRoom room: return Structures(r).Any(x => x.s.Rooms.Count > 1 && RemoveRoom(x.s, room));
                case RealmArchitect a: return Architects(r).ToList().Any(x => x.room != null ? x.room.Architects.Remove(a) : x.d.Architects.Remove(a));
                case RealmObject o: return Objects(r).ToList().Any(x => x.o == o && x.owner.Remove(o));
                case RealmCivilization c: return r.Civilizations.Count > 1 && !r.Locations.Any(l => l.Civilization == c.Id) && r.Civilizations.Remove(c);
                case RealmRace x: return r.Races.Remove(x);
                case RealmMaterial x: return r.Materials.Remove(x);
                case RealmFaction x: return r.Factions.Remove(x);
                case RealmGroup x: return r.Groups.Remove(x);
                case RealmQuest x: return r.Quests.Remove(x);
                case RealmDialogue x: return r.Dialogues.Remove(x);
                case RealmBook x: return r.Books.Remove(x);
                case RealmCutscene x: return r.Cutscenes.Remove(x);
                case RealmSound x: { foreach (var fr in r.Cutscenes.SelectMany(c => c.Frames).Where(fr => fr.Sound == x.Id)) fr.Sound = ""; return r.Sounds.Remove(x); }
                case RealmTextureData x: return r.Textures.Remove(x);
            }
            return false;
        }

        static bool RemoveRoom(RealmStructure s, RealmRoom room)
        {
            if (!s.Rooms.Remove(room))
            {
                return false;
            }
            foreach (var other in s.Rooms) other.Doors.RemoveAll(d => d.To == room.Id);
            return true;
        }

        // textures

        public static RealmTextureData AddTexture(RealmBlueprint r, TextureKind kind)
        {
            var t = RgbaTexture.Blank(kind).ToData(NewId(r, "tex"), kind);
            r.Textures.Add(t);
            return t;
        }

        public static void StoreTexture(RealmTextureData data, RgbaTexture pixels)
        {
            var d = pixels.ToData(data.Id, data.Kind);
            data.Width = d.Width; data.Height = d.Height; data.Data = d.Data;
        }

        public static RgbaTexture ImportImage(string path, int w, int h)
        {
            using var bmp = new System.Drawing.Bitmap(path);
            var t = new RgbaTexture(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = bmp.GetPixel(Math.Min(bmp.Width - 1, x * bmp.Width / w), Math.Min(bmp.Height - 1, y * bmp.Height / h));
                    t.SetPixel(x, y, new Microsoft.Xna.Framework.Color(c.R, c.G, c.B, c.A));
                }
            return t;
        }

        public static string ClipboardImageToFile()
        {
            string tmp = Path.Combine(Path.GetTempPath(), $"lightrealm_clip_{Environment.ProcessId}.png");
            try
            {
                if (File.Exists(tmp))
                {
                    File.Delete(tmp);
                }
                var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe",
                    $"-NoProfile -Command \"Add-Type -AssemblyName System.Windows.Forms; $i=[System.Windows.Forms.Clipboard]::GetImage(); if($i){{$i.Save('{tmp}')}}\"")
                    { UseShellExecute = false, CreateNoWindow = true };
                using var p = System.Diagnostics.Process.Start(psi);
                p.WaitForExit(5000);
                return File.Exists(tmp) ? tmp : null;
            }
            catch { return null; }
        }
    }
}
