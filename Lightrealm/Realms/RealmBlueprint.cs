using System.Collections.Generic;
using Newtonsoft.Json;

namespace Lightrealm.Realms
{
    // the realm blueprint

    public sealed class RealmBlueprint
    {
        // Version of this file format (see RealmPackage.CurrentSchemaVersion)
        public int SchemaVersion { get; set; } = RealmPackage.CurrentSchemaVersion;
        public string GameVersion { get; set; } = Game1.Version;

        public string Id { get; set; } = "";
        // the realm's own revision number, raised by every upload
        public int Version { get; set; } = 1;
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Difficulty { get; set; } = "normal";
        public int PowerLevel { get; set; } = 1;
        public int Level { get; set; } = 1;
        public List<string> Tags { get; set; } = new();
        public int Seed { get; set; } = 1;

        public RealmMap Map { get; set; } = new();
        public string Gateway { get; set; } = "";

        public List<RealmCivilization> Civilizations { get; set; } = new();
        public List<RealmLocation> Locations { get; set; } = new();
        public List<RealmTextureData> Textures { get; set; } = new();

        // schema 2: the depth editors
        // Custom races (for non-player characters only)
        public List<RealmRace> Races { get; set; } = new();
        public List<RealmMaterial> Materials { get; set; } = new();
        public List<RealmFaction> Factions { get; set; } = new();
        public List<RealmGroup> Groups { get; set; } = new();
        public List<RealmQuest> Quests { get; set; } = new();
        public List<RealmDialogue> Dialogues { get; set; } = new();
        public List<RealmBook> Books { get; set; } = new();
        public List<RealmCutscene> Cutscenes { get; set; } = new();
        // Sound effects the realm brings (WAV), for cutscenes
        public List<RealmSound> Sounds { get; set; } = new();
        public string Author { get; set; } = "";
    }

    public sealed class RealmStory
    {
        public List<RealmQuest> Quests { get; set; } = new();
        public List<RealmDialogue> Dialogues { get; set; } = new();
        public List<RealmBook> Books { get; set; } = new();
        public List<RealmCutscene> Cutscenes { get; set; } = new();
        public List<RealmSound> Sounds { get; set; } = new();
        public List<RealmTextureData> CutsceneTextures { get; set; } = new();
    }

    public sealed class RealmCutscene
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public List<RealmCutsceneFrame> Frames { get; set; } = new();
    }

    public sealed class RealmCutsceneFrame
    {
        // Texture ID (a Cutscene texture: imported from a PNG or painted)
        public string Texture { get; set; } = "";
        // How long it shows, in tenths of a second (a click moves on sooner)
        public int Tenths { get; set; } = 30;
        public string Caption { get; set; } = "";
        // cut, fade, flash or crossfade
        public string Transition { get; set; } = "fade";
        public string Motion { get; set; } = "still";
        // Sound ID played as the frame starts (empty: none)
        public string Sound { get; set; } = "";
    }

    public sealed class RealmSound
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        // base64 of a .wav file
        public string Data { get; set; } = "";
    }

    public sealed class RealmScript
    {
        public string Hook { get; set; } = "use";
        public string Source { get; set; } = "";
    }

    public sealed class RealmRace
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        // the built-in race whose body and abilities it uses
        public string Base { get; set; } = "luminarch";
        public string Description { get; set; } = "";
        // Single flat texture (55 x 55, kind Race)
        public string Texture { get; set; } = "";
        public string Body { get; set; } = "base";
        public List<string> Parts { get; set; } = new();
        // miniscule, smaller, small, medium, average, large, huge, colossal
        public string Size { get; set; } = "average";
        public string Drawing { get; set; } = "procgen";
        public List<string> Powers { get; set; } = new();
    }

    public sealed class RealmMaterial
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        // the built-in material it starts from (any material the game knows)
        public string Base { get; set; } = "granite";
        // overrides; null keeps the base material's value
        public int? Toughness { get; set; }
        public int? Rarity { get; set; }
        // colour name the game knows (empty keeps the base material's)
        public string Color { get; set; } = "";
    }

    public sealed class RealmFaction
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Civilization { get; set; } = "";
        // Architect IDs; the first is the leader
        public List<string> Members { get; set; } = new();
        public bool Organized { get; set; } = true;
        public string Plan { get; set; } = "";
    }

    public sealed class RealmGroup
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public List<string> Members { get; set; } = new();
    }

    public sealed class RealmQuest
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Giver { get; set; } = "";
        public List<RealmObjective> Objectives { get; set; } = new();
        // Items every party member present gets on completion
        public List<RealmObject> Rewards { get; set; } = new();
        // start / complete hooks
        public List<RealmScript> Scripts { get; set; } = new();
    }

    public sealed class RealmObjective
    {
        public string Id { get; set; } = "";
        public string Kind { get; set; } = "reach";
        public string Target { get; set; } = "";
        public int Count { get; set; } = 1;
        public string Text { get; set; } = "";
        public Dictionary<string, string> Params { get; set; } = new();
        public List<RealmObstacle> Obstacles { get; set; } = new();
    }

    public sealed class RealmObstacle
    {
        public string Module { get; set; } = "knowingguards";
        public Dictionary<string, string> Params { get; set; } = new();
    }

    public sealed class RealmDialogue
    {
        public string Id { get; set; } = "";
        // ID of the first node
        public string Start { get; set; } = "";
        public List<RealmDialogueNode> Nodes { get; set; } = new();
    }

    public sealed class RealmDialogueNode
    {
        public string Id { get; set; } = "";
        public string Text { get; set; } = "";
        // No choices: the conversation ends after this line
        public List<RealmDialogueChoice> Choices { get; set; } = new();
    }

    public sealed class RealmDialogueChoice
    {
        public string Text { get; set; } = "";
        // Node to go to; empty ends the conversation
        public string Next { get; set; } = "";
        public string Condition { get; set; } = "";
        // Lumen statements run when the choice is taken
        public string Effect { get; set; } = "";
    }

    public sealed class RealmBook
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public sealed class RealmAttire
    {
        // A clothing type (robe, cape, hood, ...)
        public string Type { get; set; } = "robe";
        // colour name, or "none"
        public string Dye { get; set; } = "none";
    }

    public sealed class RealmMap
    {
        public int Width { get; set; } = 24;
        public int Length { get; set; } = 24;
        // Biome for every map tile that is not painted
        public string DefaultBiome { get; set; } = "plains";
        public List<RealmBiomeTile> Biomes { get; set; } = new();
    }

    public sealed class RealmBiomeTile
    {
        public int X { get; set; }
        public int Z { get; set; }
        public string Biome { get; set; } = "plains";
    }

    public sealed class RealmCivilization
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        // Built-in race name (luminarch, nightfell, archaix, ...)
        public string Race { get; set; } = "luminarch";
        public string Description { get; set; } = "";
        public List<RealmAttire> Attire { get; set; } = new();
    }

    public sealed class RealmLocation
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Type { get; set; } = "camp";
        public int X { get; set; }
        public int Z { get; set; }
        // Biome of the location's own map tile; empty keeps the map's
        public string Biome { get; set; } = "";
        // ID of the civilization this location belongs to (required)
        public string Civilization { get; set; } = "";
        public List<RealmDistrict> Districts { get; set; } = new();
        public bool Required { get; set; } = true;
        // enter hook
        public List<RealmScript> Scripts { get; set; } = new();
    }

    public sealed class RealmDistrict
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public int Width { get; set; } = 7;
        public int Length { get; set; } = 7;
        public List<RealmBlock> Blocks { get; set; } = new();
        public List<RealmStructure> Structures { get; set; } = new();
        // Architects standing on blocks (outside any structure)
        public List<RealmArchitect> Architects { get; set; } = new();
        // Objects lying on blocks (outside any structure)
        public List<RealmObject> Objects { get; set; } = new();
    }

    public sealed class RealmBlock
    {
        public int X { get; set; }
        public int Z { get; set; }
        public string Biome { get; set; } = "";
    }

    public sealed class RealmStructure
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        // Structure type (house, shrine, tower, ...)
        public string Type { get; set; } = "house";
        public int X { get; set; }
        public int Z { get; set; }
        public string Material { get; set; } = "granite";
        // 0..5
        public int LightLevel { get; set; } = 3;
        public int Windows { get; set; }
        public List<string> Smells { get; set; } = new();
        public List<string> Lighting { get; set; } = new() { "candles" };
        public List<RealmRoom> Rooms { get; set; } = new();
        // optional custom structure texture (80 x 80)
        public string Texture { get; set; } = "";
        // enter hook
        public List<RealmScript> Scripts { get; set; } = new();
    }

    public sealed class RealmRoom
    {
        public string Id { get; set; } = "";
        public List<RealmDoor> Doors { get; set; } = new();
        public List<RealmObject> Objects { get; set; } = new();
        public List<RealmArchitect> Architects { get; set; } = new();
    }

    public sealed class RealmDoor
    {
        public string To { get; set; } = "";
        // north, south, east or west (the way back faces the other way)
        public string Direction { get; set; } = "north";
        public string Material { get; set; } = "";
    }

    public sealed class RealmObject
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        // Object type the game knows (shortsword, vial, chest, ...)
        public string Type { get; set; } = "";
        public List<string> Materials { get; set; } = new();
        // Block coordinates (district-level objects only)
        public int X { get; set; }
        public int Z { get; set; }
        public float Rotation { get; set; }
        public float Distance { get; set; }
        public int Count { get; set; } = 1;
        // optional custom texture (item 16 x 16, furniture 48 x 48)
        public string Texture { get; set; } = "";
        // Book ID: reading this item shows that book
        public string Book { get; set; } = "";
        public List<RealmScript> Scripts { get; set; } = new();
        public Dictionary<string, string> Advanced { get; set; } = new();
    }

    public sealed class RealmArchitect
    {
        public string Id { get; set; } = "";
        // Empty: the game names them
        public string Name { get; set; } = "";
        public string Race { get; set; } = "luminarch";
        public string Sex { get; set; } = "male";
        public int Age { get; set; } = 30;
        // Profession / role (mercenary, tailor, scholar, ...)
        public string Role { get; set; } = "peasant";
        public int Level { get; set; } = 1;
        // Free, Scripted or Authored (see ControlMode)
        public ControlMode Control { get; set; } = ControlMode.Authored;
        // attacks the party on sight
        public bool Hostile { get; set; }
        public bool Boss { get; set; }
        // Block coordinates (district-level architects only)
        public int X { get; set; }
        public int Z { get; set; }
        public List<RealmObject> Inventory { get; set; } = new();
        // ID of an inventory object to hold in the main hand
        public string Held { get; set; } = "";
        // optional custom texture (architect 51 x 50, other race 55 x 55)
        public string Texture { get; set; } = "";
        // Dialogue ID: talking to them opens this conversation
        public string Dialogue { get; set; } = "";
        // talk, turn (Scripted control only) and death hooks
        public List<RealmScript> Scripts { get; set; } = new();
        public List<RealmAttire> Clothing { get; set; } = new();
    }

    public sealed class RealmTextureData
    {
        public string Id { get; set; } = "";
        public TextureKind Kind { get; set; } = TextureKind.Item;
        public int Width { get; set; }
        public int Height { get; set; }
        // base64 of deflate(RGBA bytes, row-major, 4 bytes per pixel)
        public string Data { get; set; } = "";

        [JsonIgnore] public RgbaTexture Decoded => RgbaTexture.FromCompressed(Width, Height, System.Convert.FromBase64String(Data ?? ""));
    }
}
