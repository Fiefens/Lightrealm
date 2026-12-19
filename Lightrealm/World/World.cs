using Lightrealm;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Reflection.Metadata.Ecma335;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Transactions;
using System.Xml.Linq;
using static System.Net.Mime.MediaTypeNames;
using Color = Microsoft.Xna.Framework.Color;

namespace Lightrealm
{
    [Serializable]

    public class World : Entity
    {
        public static string ToRoman(int number)
        {
            if (number < 1)
            {
                return string.Empty;
            }
            if (number >= 1000)
            {
                return "M" + ToRoman(number - 1000);
            }
            if (number >= 900)
            {
                return Loc.En("world.cm") + ToRoman(number - 900);
            }
            if (number >= 500)
            {
                return "D" + ToRoman(number - 500);
            }
            if (number >= 400)
            {
                return Loc.En("world.cd") + ToRoman(number - 400);
            }
            if (number >= 100)
            {
                return "C" + ToRoman(number - 100);
            }
            if (number >= 90)
            {
                return Loc.En("world.xc") + ToRoman(number - 90);
            }
            if (number >= 50)
            {
                return "L" + ToRoman(number - 50);
            }
            if (number >= 40)
            {
                return Loc.En("world.xl") + ToRoman(number - 40);
            }
            if (number >= 10)
            {
                return "X" + ToRoman(number - 10);
            }
            if (number >= 9)
            {
                return "IX" + ToRoman(number - 9);
            }
            if (number >= 5)
            {
                return "V" + ToRoman(number - 5);
            }
            if (number >= 4)
            {
                return Loc.En("world.iv") + ToRoman(number - 4);
            }
            if (number >= 1)
            {
                return "I" + ToRoman(number - 1);
            }
            return string.Empty;
        }

        public SerializableRandom rnd;

        public List<string> ItemTypesInCirculation { get; set; } = new List<string>();

        public int BirthProbabilityMod = 100; // higher is less likely, decrease the chance of procreation
        public int HousingValue = 4;
        public int ArchitectConstant = 75;

        public bool ConsolesDropped = false;


        public int DuplicateLegThrees()
        {
            int shibe = 0;
            foreach(Entity e in Game1.TemporaryEntityLedger.Values)
            {
                if (e != null && e.Name != null && e.Name == "leg 3")
                {
                    shibe++;
                }
            }
            return shibe;
        }


        public EntityList<Object> QuestConsoles = new EntityList<Object>();

        public EntityHashSet<Entity> SubjectsToWriteAbout = new EntityHashSet<Entity>();

        public EntityList<Entity> Hireables = new EntityList<Entity>();

        public EntityList<Material> CoreMaterials = new EntityList<Material>();

        public int FailedQuests = 0;
        public int SuccessfulQuests = 0;

        public List<int> RndTracker = new List<int>();
        public string RndString
        {
            get
            {
                return string.Join(" ", RndTracker);
            }
        }
        public Location StoredLocation;

        public EntityList<Object> AllArtifacts = new EntityList<Object>();

        public EntityList<Architect> RegularMessengers = new EntityList<Architect>();
        public EntityList<Architect> UndergroundMessengers = new EntityList<Architect>();
        public EntityList<Letter> RegularLetters = new EntityList<Letter>();
        public EntityList<Letter> UndergroundLetters = new EntityList<Letter>();

        public EntityList<Entity> StructureTypes = new EntityList<Entity>();

        public int NextUniqueID { get; set; } = 0;

        public Dictionary<string, Material> Materials { get; set; } = new Dictionary<string, Material>();
        public List<string> DupeMats { get; set; } = new List<string>();

        public EntityList<Hyperregion> HyperRegions = new EntityList<Hyperregion>();
        public int RealmsCount = 0;

        public void SummonNewDivision(Location l)
        {
            int Month = ((int)Math.Round((decimal)(Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(Cycle / 290304000), MidpointRounding.ToZero);

            string Date = $"({Month}/{Year})";
            // Find fit men/maybe women
            EntityList<Architect> allArchitects = new EntityList<Architect>();

            // Iterate over all districts and add their architects to the new list
            foreach (var district in l.Districts)
            {
                allArchitects.AddRange(district.DistrictArchitects.Where(a => a != null && a.Division == null && a.IsAlive && !a.Bound && !a.IsCalamity && a.Age >= 16 && a.Age <= 60
                                                                            && HumanoidRaces.Contains(a.Race) && a.Profession != "trader" && a.Group is not Party));
            }

            // Sort the architects by Strength * Dexterity * Agility
            allArchitects = allArchitects
                .OrderByDescending(a => a.Strength * a.Dexterity * a.Agility);


            // decide a size in both regulars and named
            int totalSoldiers = Math.Clamp(6 + l.TruePopulation() / 60, 6, 16);
            int importantSoldiers = Math.Max(2, (int)(totalSoldiers * 0.35));

            EntityList<Architect> selectedArchitects = new EntityList<Architect>();


            // Iterate through the sorted list of architects and select important people
            foreach (var architect in allArchitects)
            {
                if (selectedArchitects.Count() >= importantSoldiers)
                {
                    break;
                }

                if (architect.Sex == "male" && rnd.Next(2) == 0)
                {
                    selectedArchitects.Add(architect);
                }
                else if (architect.Sex == "female" && rnd.Next(5) == 0)
                {
                    selectedArchitects.Add(architect);
                }
            }

            foreach (var architect in allArchitects)
            {
                if (selectedArchitects.Count() >= importantSoldiers)
                {
                    break;
                }
                if (!selectedArchitects.Contains(architect))
                {
                    selectedArchitects.Add(architect);
                }
            }

            if (selectedArchitects.Count() > 0)
            {
                Division u = new Division(selectedArchitects[0], selectedArchitects, totalSoldiers - selectedArchitects.Count(), l.HomeCivilization);

                l.Divisions.Add(u);

                HistoricalEvents.Add(new Event(String.Concat(Date, (" " + Loc.En("world.a_new_division_called") + " "), u.Name, (Loc.En("world_subgroup_manager.led_by") + " "), u.Leader.Name, (Loc.En("world.was_forged_in") + " "), l.Name, "."), l.Region, new EntityList<Entity> { }));

                foreach (Architect a in u.Architects)
                {
                    HistoricalEvents.Add(new Event(String.Concat(Date, " ", a.Name, (" " + Loc.En("world.joined") + " "), u.Name, "."), l.Region, new EntityList<Entity> { }));
                }
            }
            else if (l.TruePopulation() >= 30)
            {
                // nobody of note to lead it
                Division u = new Division(null, new EntityList<Architect>(), totalSoldiers, l.HomeCivilization);
                l.Divisions.Add(u);
                HistoricalEvents.Add(new Event(Loc.En("world.raised_a_levy_of", ("date", Date), ("l", l.Name), ("totalSoldiers", totalSoldiers), ("u", u.Name)), l.Region, new EntityList<Entity> { u, l }));
            }

        }


        // Function to select a frontline region with bias towards the center
        public Region SelectFrontlineRegion(List<Region> frontline)
        {
            // If no regions exist in the frontline, return null
            if (frontline == null || frontline.Count == 0)
            {
                return null;
            }

            // Calculate bias weight for center
            int midIndex = frontline.Count / 2;


            List<Region> weightedFrontline = new List<Region>();
            for (int i = 0; i < frontline.Count; i++)
            {
                // The closer to the center, the higher the weight (we'll add more instances of the region)
                int weight = frontline.Count - Math.Abs(midIndex - i);
                for (int j = 0; j < weight; j++)
                {
                    weightedFrontline.Add(frontline[i]);
                }
            }

            // Select a random region from the weighted list
            return weightedFrontline[rnd.Next(weightedFrontline.Count)];
        }


        public Association GamePlayerAssociation;
        public Structure GamePlayerTavern;

        public Dictionary<int, Entity> EntityLedger { get; set; } = new Dictionary<int, Entity>
        {
            { 0, null }
        };

        public Dictionary<string, string> GroupTypes { get; set; } = new Dictionary<string, string>
    {
        { "anarchist", Loc.En("world.noticed_the_anarchistic_similarities_of_both") },
        { "guild", Loc.En("world.recognized_their_mutual_goals_and_merged") },
        { "scholarly", Loc.En("world.found_their_scholarly_pursuits_aligned_and") },
        { "military", Loc.En("world.saw_the_strategic_advantage_in_uniting") },
        { "political", Loc.En("world.realized_their_political_ambitions_were_better") },
        { "entertainment", Loc.En("world.decided_that_merging_their_talents_would") }
    };
        public EntityList<Entity> Domains { get; set; } = new EntityList<Entity>
{
    new Entity("shadows"),
    new Entity("life"),
    new Entity("death"),
    new Entity("time"),
    new Entity("stars"),
    new Entity("heat"),
    new Entity("void"),
    new Entity("storms"),
    new Entity("lore"),
    new Entity("mind"),
    new Entity("soul"),
    new Entity("body"),
    new Entity("space"),
    new Entity("reality"),
    new Entity("chaos"),
    new Entity("nature"),
    new Entity("coffee"),
    new Entity("tea"),
    new Entity("earth"),
    new Entity("water"),
    new Entity("fire"),
    new Entity("air"),
    new Entity("dreams"),
    new Entity("music"),
    new Entity("war"),
    new Entity("peace"),
    new Entity("fate"),
    new Entity("luck"),
    new Entity("craftsmanship"),
    new Entity("wisdom"),
    new Entity("mountains"),
    new Entity("forests"),
    new Entity("seas"),
    new Entity("rivers"),
    new Entity("deserts"),
    new Entity("skies"),
    new Entity("twilight"),
    new Entity("dusk"),
    new Entity("dawn"),
    new Entity("justice"),
    new Entity("mercy"),
    new Entity("vengeance"),
    new Entity("joy"),
    new Entity("beauty"),
    new Entity("fear"),
    new Entity("courage"),
    new Entity("mystery"),
    new Entity("knowledge"),
    new Entity("exploration"),
    new Entity("civilization"),
    new Entity("wilderness"),
    new Entity(Loc.En("game1.magic")),
    new Entity("art"),
    new Entity("celebration"),
    new Entity("silence"),
    new Entity("echoes"),
    new Entity("decay"),
    new Entity("balance"),
    new Entity("creation"),
    new Entity("destruction"),
    new Entity("power"),
    new Entity("eternity"),
    new Entity("nightmares"),
    new Entity("stability"),
    new Entity("change"),
    new Entity("harmony"),
    new Entity("discord"),
    new Entity("vision"),
    new Entity("memory"),
    new Entity("truth"),
    new Entity("deception"),
    new Entity("hope"),
    new Entity("despair"),
    new Entity("wealth"),
    new Entity("poverty"),
    new Entity("disease"),
    new Entity("youth"),
    new Entity("beginnings"),
    new Entity("endings"),
    new Entity("exile"),
    new Entity("theft"),
    new Entity("victory"),
    new Entity("defeat"),
    new Entity("secrets"),
    new Entity("ruin")
};
        public EntityList<Entity> AllSpells { get; set; } = new EntityList<Entity>
    {
        new Entity("water bolt"),
        new Entity("chaos flare"),
        new Entity("flash flame"),
        new Entity("tremor"),
        new Entity("ice shock"),
        new Entity("truthfulness"),
        new Entity("rise"),
        new Entity("hold"),
        new Entity("force throw"),
        new Entity("shatter"),
        new Entity("intercept"),
        new Entity("expel"),
        new Entity("extract"),
        new Entity("emergent growth"),
        new Entity("animate"),
        new Entity("immortalize"),
        new Entity("revive"),
        new Entity("resurrect")
    };

        public EntityList<Entity> AllBodyParts { get; set; } = new EntityList<Entity>();

        public EntityList<Entity> TimeLengths { get; set; } = new EntityList<Entity>
        {
            new Entity(Loc.En("command_processor.a_cycle")),
            new Entity(Loc.En("command_processor.one_cycle")),
            new Entity(Loc.En("command_processor.two_cycles")),
            new Entity(Loc.En("command_processor.three_cycles")),
            new Entity(Loc.En("command_processor.four_cycles")),
            new Entity(Loc.En("command_processor.five_cycles")),
            new Entity(Loc.En("command_processor.six_cycles")),
            new Entity(Loc.En("command_processor.seven_cycles")),
            new Entity(Loc.En("command_processor.eight_cycles")),
            new Entity(Loc.En("command_processor.nine_cycles")),
            new Entity(Loc.En("command_processor.a_second")),
            new Entity(Loc.En("command_processor.one_second")),
            new Entity(Loc.En("command_processor.two_seconds")),
            new Entity(Loc.En("command_processor.three_seconds")),
            new Entity(Loc.En("command_processor.four_seconds")),
            new Entity(Loc.En("command_processor.five_seconds")),
            new Entity(Loc.En("command_processor.six_seconds")),
            new Entity(Loc.En("command_processor.seven_seconds")),
            new Entity(Loc.En("command_processor.eight_seconds")),
            new Entity(Loc.En("command_processor.nine_seconds")),
            new Entity(Loc.En("command_processor.ten_seconds")),
            new Entity(Loc.En("command_processor.eleven_seconds")),
            new Entity(Loc.En("command_processor.twelve_seconds")),
            new Entity(Loc.En("command_processor.thirteen_seconds")),
            new Entity(Loc.En("command_processor.fourteen_seconds")),
            new Entity(Loc.En("command_processor.fifteen_seconds")),
            new Entity(Loc.En("command_processor.sixteen_seconds")),
            new Entity(Loc.En("command_processor.seventeen_seconds")),
            new Entity(Loc.En("command_processor.eighteen_seconds")),
            new Entity(Loc.En("command_processor.nineteen_seconds")),
            new Entity(Loc.En("command_processor.twenty_seconds")),
            new Entity(Loc.En("command_processor.twenty_one_seconds")),
            new Entity(Loc.En("command_processor.twenty_two_seconds")),
            new Entity(Loc.En("command_processor.twenty_three_seconds")),
            new Entity(Loc.En("command_processor.twenty_four_seconds")),
            new Entity(Loc.En("command_processor.twenty_five_seconds")),
            new Entity(Loc.En("command_processor.thirty_seconds")),
            new Entity(Loc.En("command_processor.thirty_five_seconds")),
            new Entity(Loc.En("command_processor.forty_seconds")),
            new Entity(Loc.En("command_processor.forty_five_seconds")),
            new Entity(Loc.En("command_processor.fifty_seconds")),
            new Entity(Loc.En("command_processor.fifty_five_seconds")),
            new Entity(Loc.En("command_processor.sixty_seconds")),
            new Entity(Loc.En("command_processor.a_minute")),
            new Entity(Loc.En("command_processor.one_minute")),
            new Entity(Loc.En("command_processor.two_minutes")),
            new Entity(Loc.En("command_processor.three_minutes")),
            new Entity(Loc.En("command_processor.four_minutes")),
            new Entity(Loc.En("command_processor.five_minutes")),
            new Entity(Loc.En("command_processor.six_minutes")),
            new Entity(Loc.En("command_processor.seven_minutes")),
            new Entity(Loc.En("command_processor.eight_minutes")),
            new Entity(Loc.En("command_processor.nine_minutes")),
            new Entity(Loc.En("command_processor.ten_minutes")),
            new Entity(Loc.En("command_processor.fifteen_minutes")),
            new Entity(Loc.En("command_processor.twenty_minutes")),
            new Entity(Loc.En("command_processor.thirty_minutes")),
            new Entity(Loc.En("command_processor.forty_five_minutes")),
            new Entity(Loc.En("command_processor.one_hour")),
            new Entity(Loc.En("command_processor.an_hour"))
        };


        public EntityList<Entity> AllSkills { get; set; } = new EntityList<Entity>
        {
            new Entity("dropkick"),
            new Entity(Loc.En("fight_log.double_strike")),
            new Entity(Loc.En("fight_log.quick_strike")),
            new Entity(Loc.En("fight_log.severing_strike")),
            new Entity("backflip"),
            new Entity("escape"),
            new Entity("finale"),
            new Entity("concentration"),
            new Entity("body slam"),
            new Entity("leg sweep"),
            new Entity("dash")
        };

        public EntityList<Entity> AllLegendarySpells { get; set; } = new EntityList<Entity>
        {
            new Entity("ethereal rupture"),
            new Entity("emergence"),
            new Entity("eternal bind"),
            new Entity("expunge"),
            new Entity("echo")
        };

        public int ConvertLevelToToughness(int level)
        {
            if (level < 1 || level > 10)
            {
                throw new ArgumentOutOfRangeException(nameof(level), Loc.En("world.level_must_be_between_1_and"));
            }

            int minLevel = 1;
            int maxLevel = 10;
            int minToughness = 2;
            int maxToughness = 16;

            int toughness = minToughness + (level - minLevel) * (maxToughness - minToughness) / (maxLevel - minLevel);
            return toughness;
        }

        public Dictionary<string, string> GenericHatredDictionary { get; set; } = new Dictionary<string, string>
        {
            {"civilized", ""},
            {"archaix", "shade"},
            {"shade", "druid"},
            {"druid", "scavenger"},
            {"scavenger", "photonexus"},
            {"photonexus", "anarchist"},
            {"anarchist", "cultist"},
            {"cultist", "isofractal"},
            {"isofractal", "pirate"},
            {"pirate", "civilized"}
        };

        public Dictionary<string, EntityList<Material>> MaterialsFromColors { get; set; } = new Dictionary<string, EntityList<Material>>
        {
            { "maroon", new EntityList<Material>{ new Material("mahogany", "organic", 1, 1, "maroon"), new Material("beetroot", "organic", 1, 1, "maroon"), new Material("rustleaf", "organic", 1, 1, "maroon") } },
            { "red", new EntityList<Material>{ new Material("rose", "organic", 1, 1, "red"), new Material("tulip", "organic", 1, 1, "red"), new Material("poppy", "organic", 1, 1, "red") } },
            { "orange", new EntityList<Material>{ new Material("citrus", "organic", 1, 1, "orange"), new Material("ambervine", "organic", 1, 1, "orange"), new Material("brimroot", "organic", 1, 1, "orange") } },
            { "yellow", new EntityList<Material>{ new Material("emberleaf", "organic", 1, 1, "yellow"), new Material("dandelion", "organic", 1, 1, "yellow"), new Material("lemon", "organic", 1, 1, "yellow") } },
            { "limegreen", new EntityList<Material>{ new Material("lime", "organic", 1, 1, "limegreen"), new Material("grass", "organic", 1, 1, "limegreen"), new Material("verdantleaf", "organic", 1, 1, "limegreen") } },
            { "green", new EntityList<Material>{ new Material("lichen", "organic", 1, 1, "green"), new Material("cactus", "organic", 1, 1, "green"), new Material("moss", "organic", 1, 1, "green") } },
            { "lightblue", new EntityList<Material>{ new Material("skybud", "organic", 1, 1, "lightblue"), new Material("orchid", "organic", 1, 1, "lightblue"), new Material("slushroot", "organic", 1, 1, "lightblue") } },
            { "cyan", new EntityList<Material>{ new Material("algae", "organic", 1, 1, "cyan"), new Material("seagrass", "organic", 1, 1, "cyan"), new Material("vividling", "organic", 1, 1, "cyan") } },
            { "blue", new EntityList<Material>{ new Material("orchid", "organic", 1, 1, "blue"), new Material("crystalvine", "organic", 1, 1, "blue"), new Material("silkweed", "organic", 1, 1, "blue") } },
            { "purple", new EntityList<Material>{ new Material("allium", "organic", 1, 1, "purple"), new Material("lilac", "organic", 1, 1, "purple"), new Material("mythrial", "organic", 1, 1, "purple") } },
            { "magenta", new EntityList<Material>{ new Material("berry", "organic", 1, 1, "magenta"), new Material("phlox", "organic", 1, 1, "magenta"), new Material("petunia", "organic", 1, 1, "magenta") } },
            { "coral", new EntityList<Material>{ new Material("coral", "organic", 1, 1, "coral"), new Material("seaweed", "organic", 1, 1, "coral"), new Material("begonia", "organic", 1, 1, "coral") } },
            { "white", new EntityList<Material>{ new Material("snowbud", "organic", 1, 1, "white"), new Material("moonvine", "organic", 1, 1, "white"), new Material("cloudleaf", "organic", 1, 1, "white") } },
            { "gray", new EntityList<Material>{ new Material("ash", "organic", 1, 1, "gray"), new Material("smokebud", "organic", 1, 1, "gray"), new Material("tearvine", "organic", 1, 1, "gray") } },
            { "black", new EntityList<Material>{ new Material("obsidian", "organic", 1, 1, "black"), new Material("scarshade", "organic", 1, 1, "black"), new Material("silkbud", "organic", 1, 1, "black") } },
            { "brown", new EntityList<Material>{ new Material("bark", "organic", 1, 1, "brown"), new Material("cocoa", "organic", 1, 1, "brown"), new Material("hazelbud", "organic", 1, 1, "brown") } }
        };


        public EntityList<Entity> ExtraEntities { get; set; } = new EntityList<Entity>
        {
            new Entity("tavern"), new Entity("prism"), new Entity("well"), new Entity("shrine"),
            new Entity("library"), new Entity("watchtower"), new Entity("forge"), new Entity("market"),
            new Entity("north"), new Entity("south"), new Entity("east"), new Entity("west"),
            new Entity("up"), new Entity("down"), new Entity("southeast"), new Entity("southwest"),
            new Entity("northeast"), new Entity("northwest"), new Entity("shadow fountain"),
            new Entity("mining"), new Entity("combat"),
            new Entity("crafting"), new Entity("stealth"), new Entity("alchemy"),
            new Entity("hunting"),
            new Entity("gathering"), new Entity("imbuement"), new Entity("navigation"),
            new Entity("tactics"), new Entity("survival"), new Entity("diplomacy"),
            new Entity("blacksmithing"),
            new Entity("tailoring"), new Entity("carpentry"),
            new Entity("sailing"), new Entity("brewing"), new Entity("divination"),
            new Entity("spellcasting"), new Entity("negotiation"),
            new Entity("astronomy"), new Entity("necromancy"), new Entity("spatiomancy"),
            new Entity("conjuromancy"), new Entity("fractalmancy"), new Entity("perceptomancy"),
            new Entity("beasts"), new Entity("divinity"), new Entity("illusion"),
            new Entity("engineering"), new Entity("book"), new Entity("poem"), new Entity("song"),
            new Entity("spells"), new Entity("skills"), new Entity("invocations"), new Entity("all")
        };

        public bool LostPlaced { get; set; } = false;
        public bool FirstNewCivPlaced { get; set; } = false;
        public bool SecondNewCivPlaced { get; set; } = false;
        public bool ThirdNewCivPlaced { get; set; } = false;

        public bool FirstOutcastCivPlaced { get; set; } = false;
        public bool SecondOutcastCivPlaced { get; set; } = false;
        public bool ThirdOutcastCivPlaced { get; set; } = false;
        public int FirstOutcastCivStartYear { get; set; } = 0;
        public int SecondOutcastCivStartYear { get; set; } = 0;
        public int ThirdOutcastCivStartYear { get; set; } = 0;

        public List<List<Region>> Islands { get; set; } = new List<List<Region>>();
        public List<List<Region>> PortLocations { get; set; } = new List<List<Region>>();
        public List<List<Region>> PotentialPorts { get; set; } = new List<List<Region>>();
        public bool AllPortsBuilt { get; set; } = false;

        public HashSet<Architect> AllHistoricalArchitects { get; set; } = new HashSet<Architect>();
        public void AddHistorical(Architect a)
        {
            if (AllHistoricalArchitects.Count != _historicalClean)
            {
                AllHistoricalArchitects = AllHistoricalArchitects.Count == 0 ? new HashSet<Architect>() : new HashSet<Architect>(AllHistoricalArchitects.ToArray());
            }
            AllHistoricalArchitects.Add(a);
            _historicalClean = AllHistoricalArchitects.Count;
        }
        [NonSerialized] private int _historicalClean = -1;
        public List<Unit> AllUnits { get; set; } = new List<Unit>();
        public List<Architect> Legends { get; set; } = new List<Architect>();
        public List<Location> AllLocations { get; set; } = new List<Location>();
        public List<string> UnusedCivColors { get; set; } = new List<string>();

        public EntityList<Object> AllWrittenContent { get; set; } = new EntityList<Object>();

        public List<string> CalamityStructures { get; set; } = new List<string> { "tower", "keep", "monument", "fortress", "stronghold" };
        public List<string> ProcgenStructures { get; set; } = new List<string>
    {
        "observatory",
        "library",
        "conservatory",
        "prison",
        "tomb",
        "gallery",
        "armory"
    };

        public int ContinentalPortMaximum { get; set; } = 0;




        public Object GenerateRandomWeapon(Material material, string Rarity)
        {
            // Array of possible weapon types
            string[] weaponTypes = { "shortsword", "longsword", "battle axe", "greataxe", "rapier", "spear", "pike", "mace", "war hammer", "whip", "scourge" };

            // Randomly select a weapon type
            string selectedWeapon = weaponTypes[rnd.Next(weaponTypes.Length)];

            // Randomly select a metal Material from the world's Metals list

            // Create and return the new weapon Object
            Object o = new Object(null, selectedWeapon, new EntityList<Material>() { material }, null);
            o.Rarity = Rarity;
            o.ApplyImbuements(0);
            return o;
        }


        public List<string> OutcastCivTypes { get; set; } = new List<string> { "druid", "pirate", "cultist", "anarchist", "scavenger" };
        public List<string> DecidedOutcastCivs { get; set; } = new List<string>();
        public EntityList<Civilization> OutcastCivs { get; set; } = new EntityList<Civilization>();

        private int _hypernexus;

        public Architect Hypernexus
        {
            get => EntityGet<Architect>(_hypernexus);
            set => _hypernexus = value?.ID ?? 0;
        }

        private int _icosidodecahedron;

        public Architect Icosidodecahedron
        {
            get => EntityGet<Architect>(_icosidodecahedron);
            set => _icosidodecahedron = value?.ID ?? 0;
        }

        private int _shadeheart;

        public Architect Shadeheart
        {
            get => EntityGet<Architect>(_shadeheart);
            set => _shadeheart = value?.ID ?? 0;
        }

        // Set when a sovereign falls
        public bool ShadeheartSlain { get; set; }
        public bool IcosidodecahedronSlain { get; set; }
        public bool HypernexusSlain { get; set; }

        public void NoteSovereignDeath(Architect a)
        {
            if (a == null)
            {
                return;
            }
            if (a == Shadeheart || a.Race?.Name == "shadeheart")
            {
                ShadeheartSlain = true;
            }
            if (a == Icosidodecahedron || a.Race?.Name == "icosidodecahedron")
            {
                IcosidodecahedronSlain = true;
            }
            if (a == Hypernexus || a.Race?.Name == "hypernexus")
            {
                HypernexusSlain = true;
            }
        }

        public bool ExtraRaceCoreSlain(Race r) => r?.Name switch
        {
            "shade" or "shadebeast" => ShadeheartSlain,
            "isofractal" => IcosidodecahedronSlain,
            "photonexus" => HypernexusSlain,
            _ => false
        };

        public List<War> Wars { get; set; } = new List<War>();


        public string GameMode = "unknown";

        private int _purity;

        public Blight Purity
        {
            get => EntityGet<Blight>(_purity);
            set => _purity = value?.ID ?? 0;
        }

        public EntityList<Architect> Calamity { get; set; } = new EntityList<Architect>();
        public string CalamityReasoning { get; set; } = "";
        public int CalamityStartingYear { get; set; } = 0;
        public bool CalamityRenounced { get; set; }
        // Side quests waiting to be made, one per step (ProgressDays)
        public int QuestsQueued { get; set; }
        public List<string> CalamityLore { get; set; } = new List<string>();
        public string CalamityIdeologicalObsession { get; set; } = "";

        public int ReactionModifierInt { get; set; } = 0;

        public EntityList<Race> Races { get; set; } = new EntityList<Race>();
        public EntityList<Race> HumanoidRaces { get; set; } = new EntityList<Race>();
        public EntityList<Race> ExtraRaces { get; set; } = new EntityList<Race>();
        public EntityList<Race> ConstructRaces { get; set; } = new EntityList<Race>();
        public EntityList<Race> WildRaces { get; set; } = new EntityList<Race>();

        public Dictionary<string, Entity> UniqueNameCatalogue { get; set; } = new Dictionary<string, Entity>();

        public int SeaLevel { get; set; }

        public EntityList<Blight> Blights { get; set; } = new EntityList<Blight>();

        private int _unknown;

        public Architect Unknown
        {
            get => EntityGet<Architect>(_unknown);
            set => _unknown = value?.ID ?? 0;
        }

        public List<string> SettlementTypes { get; set; } = new List<string> { "camp", "village", "town", "city" };
        public List<string> GlobalResidenceTypes { get; set; } = new List<string> { "camp", "village", "town", "city", "preserve", "hoard", "cove", "commune", "monastery" };

        public List<(int, int, int, int)> ChaosPoints { get; set; } = new List<(int, int, int, int)>();

        public int TotalCrafts { get; set; } = 0;

        public Dictionary<int, List<string>> RarityDistribution { get; set; } = new Dictionary<int, List<string>>
    {
        {1, new List<string> {"common"}},
        {2, new List<string> {"common"}},
        {3, new List<string> {"common", "uncommon"}},
        {4, new List<string> {"common", "uncommon"}},
        {5, new List<string> {"common", "uncommon"}},
        {6, new List<string> {"common", "uncommon", "rare"}},
        {7, new List<string> {"common", "uncommon", "rare"}},
        {8, new List<string> {"uncommon", "rare"}},
        {9, new List<string> {"uncommon", "rare", "epic"}},
        {10, new List<string> {"rare", "epic"}}
    };

        public int Length { get; set; }
        public int Width { get; set; }

        public Region[] WorldMap;
        [System.Runtime.Serialization.OptionalField] public bool ClearingsLive;
        public List<Region> BlightedRegions = new List<Region>();

        public float[] TreeNoiseValues { get; set; }
        public float[,] TrueTreeNoiseValues()
        {
            float[,] TrueTreeNoise = new float[Width, Length];
            int ArrayNum = 0;
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Length; z++)
                {
                    TrueTreeNoise[x, z] = TreeNoiseValues[ArrayNum];
                    ArrayNum++;
                }
            }
            return TrueTreeNoise;
        }

        public float[] ElevationNoiseValues { get; set; }
        public float[,] TrueElevationNoiseValues()
        {
            float[,] TrueElevationNoise = new float[Width, Length];
            int ArrayNum = 0;
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Length; z++)
                {
                    TrueElevationNoise[x, z] = ElevationNoiseValues[ArrayNum];
                    ArrayNum++;
                }
            }
            return TrueElevationNoise;
        }

        public float[] TemperatureNoiseValues { get; set; }
        public float[,] TrueTemperatureNoiseValues()
        {
            float[,] TrueTemperatureNoise = new float[Width, Length];
            int ArrayNum = 0;
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Length; z++)
                {
                    TrueTemperatureNoise[x, z] = TemperatureNoiseValues[ArrayNum];
                    ArrayNum++;
                }
            }
            return TrueTemperatureNoise;
        }

        public float[] RadialArray { get; set; }
        public float[,] TrueRadialArray()
        {
            float[,] TrueRadialArray = new float[Width, Length];
            int ArrayNum = 0;
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Length; z++)
                {
                    TrueRadialArray[x, z] = RadialArray[ArrayNum];
                    ArrayNum++;
                }
            }
            return TrueRadialArray;
        }

        public Race BanditRace(Location l)
        {
            var r = l?.HomeCivilization?.PrimaryInhabitantRace;
            return r != null && HumanoidRaces.Contains(r) ? r : HumanoidRaces[rnd.Next(HumanoidRaces.Count)];
        }

        public Race GetRace(string race)
        {
            foreach (Race r in Races)
            {
                if (r.Name == race)
                {
                    return r;
                }
            }
            return null;
        }

        public int LostFoundingYear { get; set; }


        public List<string> ValidPowers = new List<string>
                                    {
                                        "energybolts",
                                        "cloaking",
                                        "magneticfield",
                                        "shockwave",
                                        "slowray",
                                        "pulsebash",
                                        "harvest"
                                    };
        public EntityList<Quest> AllQuests = new EntityList<Quest>();
        // Drift mode's state (Drift/DriftState.cs); null in any other game
        [System.Runtime.Serialization.OptionalField] public DriftState Drift;

        public void RelinkLostResidents()
        {
            if (AllLocations == null || AllHistoricalArchitects == null)
            {
                return;
            }
            var listed = new HashSet<int>();
            foreach (var l in AllLocations)
                if (l?.Districts != null)
                {
                    foreach (var d in l.Districts)
                    {
                        foreach (var id in d.DistrictArchitects._entityIds) listed.Add(id);
                        foreach (var a in d.ArchitectsToAdd)
                        {
                            if (a != null)
                            {
                                listed.Add(a.ID);
                            }
                        }
                    }
                }
            var loaded = new HashSet<Architect>(Game1.LoadedArchitects.Where(a => a != null));
            var party = GamePlayerAssociation?.ActiveParty?.Architects;
            foreach (var a in AllHistoricalArchitects.Where(a => a != null).OrderBy(a => a.ID).ToList())
            {
                if (!a.IsAlive || a.Transient || a.Location == null || a.Location.Districts == null || a.Location.Districts.Count == 0)
                {
                    continue;
                }
                if (listed.Contains(a.ID) || loaded.Contains(a) || a.NextMigrationLocation != null || a.Unit != null)
                {
                    continue;
                }
                if (party != null && party.Contains(a))
                {
                    continue;
                }
                if (a.FractalCycles > 0)
                {
                    continue; // (between places on purpose)
                }
                if (a.Profession == "trader" || a.IsLoadedTrader)
                {
                    continue; // (caravans keep their own traders)
                }
                var d = a.District != null && a.District.Location == a.Location ? a.District : a.Location.Districts[0];
                a.District = d;
                a.Block = null; a.Room = null;
                d.DistrictArchitects.Add(a);
            }
        }

        public EntityList<Entity> UndiscoveredSpells { get; set; } = new EntityList<Entity>();
        public EntityList<Entity> UndiscoveredLegendarySpells { get; set; } = new EntityList<Entity>();
        public EntityList<Entity> DiscoveredSpells { get; set; } = new EntityList<Entity>();
        public EntityList<Entity> DiscoveredLegendarySpells { get; set; } = new EntityList<Entity>();

        public List<string> WritingStyles { get; set; } = new List<string> { "profound", "poignant", "thought-provoking", "insightful", "captivating", "masterful", "evocative", "compelling", "engaging", "unique", "innovative", "skillful", "artistic", "authentic", "impactful", "riveting", "meticulous", "expressive" };
        public List<string> WritingMoods { get; set; } = new List<string> { "joyful", "melancholic", "humorous", "mysterious", "reflective", "suspenseful", "inspirational", "eloquent", "soothing", "serious", "optimistic", "nostalgic", "intense", "dark", "hopeful", "whimsical", "enthusiastic", "provocative" };
        public List<string> WritingUnderstandings { get; set; } = new List<string> { Loc.En("world.is_incredibly_easy_to_understand"), Loc.En("world.has_some_obscurities_but_is_very"), Loc.En("world.stumbles_over_some_details_but_gets"), Loc.En("world.goes_off_on_many_unnecessary_tangents"), Loc.En("world.floats_around_the_original_subject_matter"), Loc.En("world.is_fairly_informative_but_is_full"), Loc.En("world.seems_very_coherent_but_the_topics"), Loc.En("world.doesn_t_have_a_very_defined"), Loc.En("world.has_absolutely_no_coherence_whatsoever") };
        public List<string> WriterTypes { get; set; } = new List<string> { Loc.En("world.has_no_idea_what_they_re"), Loc.En("world.can_t_pinpoint_many_specific_instances"), Loc.En("world.is_well_informed_on_the_subject"), Loc.En("world.really_enjoys_this_subject"), Loc.En("world.doesn_t_care_that_much_about") };

        public int WorksOfCulture { get; set; }
        public int TotalLetters { get; set; } = 0;

        public int MaxAge { get; set; } = 0;
        public double ProsperityMultiplier { get; set; } = 1.0;
        public string LockedInThreat { get; set; } = "";

        public int LivingArchitects { get; set; }
        public int DeadArchitects { get; set; }

        public EntityList<Architect> Colossals { get; set; } = new EntityList<Architect>();

        public EntityList<Group> Groups { get; set; } = new EntityList<Group>();
        public EntityList<Group> TradingGroups { get; set; } = new EntityList<Group>();
        public EntityList<Group> GroupsToRemove { get; set; } = new EntityList<Group>();

        public bool HasTombBeenBuilt = false;

        public EntityList<Faction> AllFactions { get; set; } = new EntityList<Faction>();

        private int _lightDeity;

        public Deity LightDeity
        {
            get => EntityGet<Deity>(_lightDeity);
            set => _lightDeity = value?.ID ?? 0;
        }

        private int _darkDeity;

        public Deity DarkDeity
        {
            get => EntityGet<Deity>(_darkDeity);
            set => _darkDeity = value?.ID ?? 0;
        }

        public EntityList<Architect> FractalArchitects { get; set; } = new EntityList<Architect>();
        public EntityList<Object> FractalObjects { get; set; } = new EntityList<Object>();

        public EntityList<Material> Woods { get; set; } = new EntityList<Material>();
        public EntityList<Material> Stones { get; set; } = new EntityList<Material>();
        public EntityList<Material> Metals { get; set; } = new EntityList<Material>();
        public EntityList<Material> Cloths { get; set; } = new EntityList<Material>();
        public EntityList<Material> Sheets { get; set; } = new EntityList<Material>();
        public EntityList<Material> Gemstones { get; set; } = new EntityList<Material>();
        public EntityList<Material> Sands { get; set; } = new EntityList<Material>();
        public EntityList<Material> Ices { get; set; } = new EntityList<Material>();
        public EntityList<Material> Fibers { get; set; } = new EntityList<Material>();
        public Material Enchromalite { get; set; }
        public Material Illuminite { get; set; }
        public Material Darkstone { get; set; }
        public Material Prismite { get; set; }
        public Material Shadesteel { get; set; }
        public Material Archaeon { get; set; }
        public Material Membrane { get; set; }
        public Material RustedMetal { get; set; }
        public Material Biocrystal { get; set; }
        public Material Glass { get; set; }
        public Material Clay { get; set; }
        public Material ShadeSludge { get; set; }
        public Material Coffee { get; set; }
        public Material Tea { get; set; }
        public Material Vitalium { get; set; }
        public Material Paprika { get; set; }
        public Material Salt { get; set; }
        public Material Pepper { get; set; }
        public Material Isodust { get; set; }
        public Material Spectre { get; set; }
        public Material Energy { get; set; }
        public Material Flame { get; set; }
        public Material Void { get; set; }
        public Material Honey { get; set; }
        public Material Waspwax { get; set; }


        public double Cycle { get; set; }
        public int Seed { get; set; }

        public double LastFunctionRunCycle { get; set; }

        public EntityList<Race> ColossalTypes { get; set; } = new EntityList<Race>();

        public List<Event> HistoricalEvents { get; set; } = new List<Event>();
        public List<Event> SignificantEvents { get; set; } = new List<Event>();
        public List<string> AbridgedHistoricalEvents { get; set; } = new List<string>();

        public List<Ruleset> Games = new List<Ruleset>();

        public EntityList<Civilization> Civilizations { get; set; } = new EntityList<Civilization>();
        public int InitialCivCount { get; set; }

        [System.Runtime.Serialization.OptionalField] public int LocationsSinceAutosave;
        [System.Runtime.Serialization.OptionalField] public int LastHomesYear = -1;
        [System.Runtime.Serialization.OptionalField] public int PirateTreasureLocationID, PirateTreasureBlockID;
        [System.Runtime.Serialization.OptionalField] public int LastPirateDay = -1;
        [System.Runtime.Serialization.OptionalField] HashSet<int> _plotUsed;
        public HashSet<int> PlotUsed => _plotUsed ??= new HashSet<int>();

        [System.Runtime.Serialization.OptionalField] public Realms.RealmRunInfo Realm;

        // the Realmwalker campaign this world is part of (host side), or null
        [System.Runtime.Serialization.OptionalField] public Realms.Campaign Campaign;
        [System.Runtime.Serialization.OptionalField] public double EnemyScale;
        [System.Runtime.Serialization.OptionalField] public bool ConsoleEnabled;


        public EntityHashSet<Entity> Cataclysms = new EntityHashSet<Entity>();

        public bool IsNightTime()
        {
            double cycleDurationInSeconds = 0.1;
            double totalSeconds = Cycle * cycleDurationInSeconds;

            // Calculate hours and minutes from total seconds
            double hours = totalSeconds / 3600.0;
            double minutes = (totalSeconds % 3600) / 60.0;

            // Adjust for 24-hour format
            hours = hours % 24;

            // Determine if it's night time (6:00 PM to 6:00 AM)
            return hours >= 18 || hours < 6;
        }


        public EntityList<Object> LootTableMachine(string TableName, bool Abstract, Architect AbstractionArchitect)
        {
            EntityList<Object> Loot = new EntityList<Object>();

            switch (TableName)
            {
                case "general": // found VERY commonly in any building really
                    Loot.AddRange(MisplacedLoot(1, 2, Abstract, AbstractionArchitect));
                    break;
                case "bosstreasure1": //found for <=lvl2 bosses, contains one super loot
                    Loot.AddRange(MisplacedLoot(1, 2, Abstract, AbstractionArchitect));
                    Loot.Add(SuperLoot(2));
                    break;
                case "bosstreasure2": //found for <=lvl4 bosses , contains one super loot
                    Loot.AddRange(MisplacedLoot(1, 4, Abstract, AbstractionArchitect));
                    Loot.Add(SuperLoot(4));
                    break;
                case "bosstreasure3": //found for <=lvl6 bosses , contains one super loot
                    Loot.AddRange(MisplacedLoot(2, 6, Abstract, AbstractionArchitect));
                    Loot.Add(SuperLoot(6));
                    break;
                case "bosstreasure4": //found for <=lvl8 bosses, contains one super loot
                    Loot.AddRange(MisplacedLoot(3, 8, Abstract, AbstractionArchitect));
                    Loot.Add(SuperLoot(8));
                    break;
                case "bosstreasure5": //found for <=lvl10 bosses, contains one super loot
                    Loot.AddRange(MisplacedLoot(5, 10, Abstract, AbstractionArchitect));
                    Loot.Add(SuperLoot(10));
                    break;
                case "magictreasure12": // found uncommonly as a powerful reward
                    Loot.AddRange(MisplacedLoot(1, 2, Abstract, AbstractionArchitect));
                    Loot.Add(MagicalSuperLoot(2));
                    break;
                case "magictreasure34": // found uncommonly as a powerful reward
                    Loot.AddRange(MisplacedLoot(1, 4, Abstract, AbstractionArchitect));
                    Loot.Add(MagicalSuperLoot(4));
                    break;
                case "magictreasure56": // found uncommonly as a powerful reward
                    Loot.AddRange(MisplacedLoot(1, 6, Abstract, AbstractionArchitect));
                    Loot.Add(MagicalSuperLoot(6));
                    break;
                case "magictreasure78": // found uncommonly as a powerful reward
                    Loot.AddRange(MisplacedLoot(1, 8, Abstract, AbstractionArchitect));
                    Loot.Add(MagicalSuperLoot(8));
                    break;
                case "magictreasure910": // found uncommonly as a powerful reward
                    Loot.AddRange(MisplacedLoot(1, 10, Abstract, AbstractionArchitect));
                    Loot.Add(MagicalSuperLoot(10));
                    break;
            }

            return Loot;
        }

        public void TriggerRupture(int X, int Z, Architect Activator, int radius)
        {
            int Month = ((int)Math.Round((decimal)(Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(Cycle / 290304000), MidpointRounding.ToZero);

            string Date = $"({Month}/{Year})";

            Vector2 activationPoint = new Vector2(X, Z);

            HistoricalEvents.Add(new Event(Loc.En("world.decimated_the_landscape_of_the_world", ("date", Date), ("activator", Activator.Name)), Activator.Location.Region, new EntityList<Entity>() { Activator }));

            foreach (var currentRegion in WorldMap)
            {
                // Skip regions that are void or have specific structures and conditions
                if (currentRegion.Biome == "void" ||
                    (Calamity.Contains(Activator) && currentRegion.Location != null && CalamityStructures.Contains(currentRegion.Location.Type)))
                {
                    continue;
                }

                Vector2 currentRegionCenter = new Vector2(currentRegion.X, currentRegion.Z);
                float distance = Vector2.Distance(activationPoint, currentRegionCenter);

                // Only consider regions within the radius
                if (distance <= radius)
                {
                    // Calculate the chance of the tile not being struck
                    float strikeChance = 1 - (distance / radius);

                    // Determine if the tile is struck based on the calculated chance
                    if (rnd.NextDouble() <= strikeChance) // Random.NextDouble() generates a value between 0.0 and 1.0
                    {
                        // Trigger the rupture for this region
                        currentRegion.Biome = "ethereal";
                        currentRegion.Blight = Game1.GameWorld.Purity;

                        if (currentRegion.Location != null)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.was_consumed_in_the_rupture", ("date", Date), ("location", currentRegion.Location.Name)), currentRegion, new EntityList<Entity>() { currentRegion.Location }));

                            foreach (District d in currentRegion.Location.Districts)
                            {
                                foreach (Architect a in d.DistrictArchitects)
                                {
                                    HistoricalEvents.Add(new Event(Loc.En("world.was_consumed_in_the_rupture_2", ("date", Date), ("a", a.Name)), currentRegion, new EntityList<Entity>() { a }));
                                    a.IsAlive = false;
                                }
                            }

                            AllLocations.Remove(currentRegion.Location);
                            currentRegion.Location = null;
                        }
                    }
                }
            }
        }


        public int CalculateDistance(int x1, int z1, int x2, int z2)
        {
            Vector2 p1 = new Vector2(x1, z1);
            Vector2 p2 = new Vector2(x2, z2);
            return (int)Math.Round(Vector2.Distance(p1, p2));
        }


        public Material LevelGatedMaterial(EntityList<Material> pool, int level)
        {
            if (pool == null || pool.Count() == 0)
            {
                return null;
            }
            int maxToughness = ConvertLevelToToughness(Math.Clamp(level, 1, 10)) + 2;
            var allowed = pool.Where(m => m.Toughness <= maxToughness);
            if (allowed.Count() == 0)
            {
                int min = pool.Min(m => m.Toughness);
                allowed = pool.Where(m => m.Toughness == min);
            }
            return allowed[rnd.Next(allowed.Count())];
        }

        public Material GetRandomMaterialByStrength(EntityList<Material> materials, int targetStrength)
        {
            // Filter the materials to those within the strength range
            EntityList<Material> filteredMaterials = materials.Where(m => m.Toughness >= targetStrength - 2 && m.Toughness <= targetStrength + 2);

            // If no materials match the criteria, return null or handle appropriately
            if (filteredMaterials.Count() == 0)
            {
                return null;
            }

            // Select a random material from the filtered list

            int index = rnd.Next(filteredMaterials.Count());

            return filteredMaterials[index];
        }

        public World()
        {
            // Default constructor with no parameters
        }

        public void ClaimSwathOfTerritory(Civilization c, int X, int Z, int Radius)
        {
            List<(int, int)> BannedCoords = new List<(int, int)>
    {
        ((-1 * Radius), (-1 * Radius)),
        (Radius, Radius),
        ((-1 * Radius), Radius),
        (Radius, (-1 * Radius))
    };

            for (int x = Math.Max(0, X - Radius); x <= Math.Min(Width - 1, X + Radius); x++)
            {
                for (int z = Math.Max(0, Z - Radius); z <= Math.Min(Length - 1, Z + Radius); z++)
                {
                    if (!BannedCoords.Contains((x - X, z - Z)))
                    {
                        int index = x + z * Width;
                        if (index < Width * Length && index >= 0)
                        {
                            var tile = WorldMap[index];
                            if (tile.Biome != "void" && tile.Owner == null && (tile.Location == null || tile.Location.Type != "spire"))
                            {
                                tile.Owner = c;
                            }
                        }
                    }
                }
            }
        }

        public void RevealNearbyTiles(int centerX, int centerZ, int radius, bool Hexagonal)
        {
            // Convert hex coordinates to cube coordinates
            int ConvertToCubeX(int x, int z) => x - (z - (z & 1)) / 2;
            int ConvertToCubeY(int x, int z) => -x - z;
            int ConvertToCubeZ(int z) => z;

            // Calculate the distance between two points in cube coordinates
            int CubeDistance(int x1, int y1, int z1, int x2, int y2, int z2)
                => (Math.Abs(x1 - x2) + Math.Abs(y1 - y2) + Math.Abs(z1 - z2)) / 2;

            // Calculate the distance between two points in square grid
            int SquareDistance(int x1, int z1, int x2, int z2)
                => (int)Math.Sqrt(Math.Pow(x1 - x2, 2) + Math.Pow(z1 - z2, 2));

            // Iterate over all tiles within the game world
            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Length; z++)
                {
                    int distance;

                    if (Hexagonal)
                    {
                        int cubeX = ConvertToCubeX(x, z);
                        int cubeY = ConvertToCubeY(cubeX, z);
                        int cubeZ = ConvertToCubeZ(z);

                        int centerX_cube = ConvertToCubeX(centerX, centerZ);
                        int centerY_cube = ConvertToCubeY(centerX_cube, centerZ);
                        int centerZ_cube = ConvertToCubeZ(centerZ);

                        // Calculate distance in cube coordinates
                        distance = CubeDistance(cubeX, cubeY, cubeZ, centerX_cube, centerY_cube, centerZ_cube);
                    }
                    else
                    {
                        // Calculate distance in square grid
                        distance = SquareDistance(x, z, centerX, centerZ);
                    }

                    if (distance <= radius)
                    {
                        WorldMap[x + z * Width].Explored = true;

                        // Check if there's a location at this tile and determine if it should be revealed
                        var location = WorldMap[x + z * Width].Location;
                        if (location != null)
                        {
                            //if ascendant always reveal

                            if (Game1.GameState == "ascendant" && rnd.Next(3) != 0)
                            {
                                location.Explored = true;
                            }



                            // Category: Never revealed
                            if (Game1.ReqExploreLocations.Contains(location.Type))
                            {
                                // Do not reveal
                            }
                            // Category: Revealed when walked onto
                            else if (new[] { "hoard", "sanctum" }.Contains(location.Type) && distance == 0)
                            {
                                location.Explored = true;
                            }
                            // Category: Revealed within one tile
                            else if (location.Type == "keep" && distance <= 1)   // keeps: one tile, like the other outposts
                            {
                                location.Explored = true;
                            }
                            else if (new[] { "hallway", "outpost", "toroid", "pyramid" }.Contains(location.Type) && distance <= 1)
                            {
                                location.Explored = true;
                            }
                            // Category: Revealed in explored radius
                            else if (!Game1.ReqExploreLocations.Contains(location.Type) && !new[] { "hoard", "sanctum", "hallway", "outpost", "toroid", "pyramid", "keep" }.Contains(location.Type))
                            {
                                location.Explored = true;
                            }
                        }
                    }
                }
            }
        }


        public void CheckAllPortsBuilt(int continentalPortMaximum)
        {
            int totalPorts = 0;
            foreach (var ports in PortLocations)
            {
                totalPorts += ports.Count(port => !string.IsNullOrEmpty(port.PortName));
            }

            bool eachIslandHasPort = Islands.All(island => PortLocations[Islands.IndexOf(island)].Any(port => !string.IsNullOrEmpty(port.PortName)));

            AllPortsBuilt = totalPorts >= continentalPortMaximum && eachIslandHasPort;
        }

        public string GetFormattedDateTime()
        {
            long totalCycles = (long)Cycle;

            // Calculate the year
            int year = (int)(totalCycles / 290304000);
            totalCycles %= 290304000;

            // Calculate the month
            int month = (int)(totalCycles / 24192000) + 1;
            totalCycles %= 24192000;

            // Calculate the day
            int day = (int)(totalCycles / 864000) + 1;
            totalCycles %= 864000;

            // Calculate the hour
            int hour = (int)(totalCycles / 36000);
            totalCycles %= 36000;

            // Calculate the minute
            int minute = (int)(totalCycles / 600);
            totalCycles %= 600;

            // Calculate the second
            int second = (int)(totalCycles / 10);

            return $"{month}/{day}/{year} {hour:D2}:{minute:D2}:{second:D2}";
        }
        public string GetFormattedTime()
        {
            long totalCycles = (long)Cycle;

            // Skip the year, month, and day calculations
            totalCycles %= 864000;

            // Calculate the hour
            int hour = (int)(totalCycles / 36000);
            totalCycles %= 36000;

            // Calculate the minute
            int minute = (int)(totalCycles / 600);
            totalCycles %= 600;

            // Calculate the second
            int second = (int)(totalCycles / 10);

            // Return the formatted time
            return $"{hour:D2}:{minute:D2}:{second:D2}";
        }


        public string GetFormattedDate()
        {
            long totalCycles = (long)Cycle;

            // Calculate the year
            int year = (int)(totalCycles / 290304000);
            totalCycles %= 290304000;

            // Calculate the month
            int month = (int)(totalCycles / 24192000) + 1;
            totalCycles %= 24192000;

            // Calculate the day
            int day = (int)(totalCycles / 864000) + 1;

            // Return the formatted date
            return $"{month}/{day}/{year}";
        }


        public void ProgressToNextMorning()
        {
            double cycleDurationInSeconds = 0.1;
            int totalSeconds = (int)Math.Round(Cycle * cycleDurationInSeconds);

            // Calculate the current hour
            int currentHour = (totalSeconds / 3600) % 24;

            int hoursUntilNext8AM;

            if (currentHour < 8)
            {
                hoursUntilNext8AM = 8 - currentHour;
            }
            else
            {
                hoursUntilNext8AM = 32 - currentHour; // 24 hours to next day + 8 hours
            }

            long cyclesToNext8AM = hoursUntilNext8AM * 36000;
            Cycle += cyclesToNext8AM;
        }

        public int SizeMod;
        [System.Runtime.Serialization.OptionalField] public double WedgeAngle = double.NaN;
        [NonSerialized] public Dictionary<int, (int X, int Z)> LairSpots = new Dictionary<int, (int X, int Z)>();
        // the tile of
        public (int X, int Z)? LairSpotOf(Architect a)
        {
            if (a == null)
            {
                return null;
            }
            LairSpots ??= new Dictionary<int, (int X, int Z)>();
            if (LairSpots.TryGetValue(a.ID, out var s))
            {
                return s;
            }
            var ruled = AllLocations.FirstOrDefault(l => l != null && l.Government == a && CalamityStructures.Contains(l.Type));
            return ruled != null ? (ruled.X, ruled.Z) : null;
        }
        double _landFraction = -1;
        public double LandFraction
        {
            get
            {
                if (_landFraction >= 0 || WorldMap == null || WorldMap.Length == 0)
                {
                    return _landFraction < 0 ? 1 : _landFraction;
                }
                int n = 0;
                foreach (var r in WorldMap)
                {
                    if (r != null && r.Biome != "ocean" && r.Biome != "void" && r.Biome != "ethereal")
                    {
                        n++;
                    }
                }
                return _landFraction = n / (double)WorldMap.Length;
            }
        }
        public const double TypicalLandFraction = 0.22;   // measured 2026-11-28: seeds 101-606 and 777 range 0.18-0.25
        public int OGCivCount;

        public bool AllowSideQuests;

        public World(int width, int length, int civCount, int maxAge, string dedicatedThreat, double prosperityMultiplier, int SizeVariant, int seed, bool AllowSideQuests)
        {
            Seed = seed;
            SizeMod = SizeVariant;

            OGCivCount = civCount;

            this.AllowSideQuests = AllowSideQuests;

            FirstOutcastCivStartYear = 75 + Game1.TemporaryRand.Next(-10, 11);
            SecondOutcastCivStartYear = 100 + Game1.TemporaryRand.Next(-10, 11);
            ThirdOutcastCivStartYear = 125 + Game1.TemporaryRand.Next(-10, 11);
            CalamityStartingYear = Game1.TemporaryRand.Next(30, 80);
            ReactionModifierInt = Game1.TemporaryRand.Next(1, 100000);
            RealmsCount = Game1.TemporaryRand.Next(5, 8);
            ContinentalPortMaximum = Game1.TemporaryRand.Next(9, 16);

            Enchromalite = new Material("enchromalite", "cloth", 3, 4, "white");
            Materials["enchromalite"] = Enchromalite;

            Illuminite = new Material("illuminite", "metal", 12, 4, "white");
            Materials["illuminite"] = Illuminite;

            Darkstone = new Material("darkstone", "metal", 12, 4, "gray");
            Materials["darkstone"] = Darkstone;

            Prismite = new Material("prismite", "metal", 14, 4, "white");
            Materials["prismite"] = Prismite;

            Shadesteel = new Material("shadesteel", "metal", 14, 4, "gray");
            Materials["shadesteel"] = Shadesteel;

            Archaeon = new Material("archaeon", "glass", 5, 4, "white");
            Materials["archaeon"] = Archaeon;

            Membrane = new Material("membrane", "organic", 1, 4, "white");
            Materials["membrane"] = Membrane;

            Biocrystal = new Material("biocrystal", "organic", 3, 4, "white");
            Materials["biocrystal"] = Biocrystal;

            RustedMetal = new Material("tarnished", "metal", 3, 4, "maroon");
            Materials["tarnished"] = RustedMetal;

            Glass = new Material("glass", "glass", 3, 4, "white");
            Materials["glass"] = Glass;

            Clay = new Material("clay", "stone", 3, 4, "maroon");
            Materials["clay"] = Clay;

            ShadeSludge = new Material("shadesludge", "organic", 3, 4, "gray");
            Materials["shadesludge"] = ShadeSludge;

            Coffee = new Material("coffee", "organic", 3, 4, "brown");
            Materials["coffee"] = Coffee;

            Tea = new Material("tea", "organic", 3, 4, "green");
            Materials["tea"] = Tea;

            Vitalium = new Material("vitalium", "stone", 3, 2, "magenta");
            Materials["vitalium"] = Vitalium;

            Paprika = new Material("paprika", "organic", 3, 4, "maroon");
            Materials["paprika"] = Paprika;

            Salt = new Material("salt", "stone", 3, 4, "white");
            Materials["salt"] = Salt;

            Pepper = new Material("pepper", "organic", 3, 4, "gray");
            Materials["pepper"] = Pepper;

            Isodust = new Material("isodust", "stone", 3, 4, "purple");
            Materials["isodust"] = Isodust;

            Spectre = new Material("spectre", "metaphysic", 3, 4, "cyan");
            Materials["spectre"] = Spectre;

            Energy = new Material("energy", "metaphysic", 3, 4, "white");
            Materials["energy"] = Energy;

            Flame = new Material("flame", "metaphysic", 3, 4, "orange");
            Materials["flame"] = Flame;

            Void = new Material("void", "metaphysic", 0, 0, "purple");
            Materials["void"] = Void;

            Honey = new Material("honey", "organic", 3, 4, "orange");
            Materials["honey"] = Honey;

            Waspwax = new Material("waspwax", "organic", 3, 4, "yellow");
            Materials["waspwax"] = Waspwax;

            foreach (string c in Game1.Colors)
            {
                UnusedCivColors.Add(c);
            }

            string baseName = Naming.Unique(this, Naming.Kind.Realm, this, Game1.TemporaryRand);

            Name = (Loc.En("world.the_continent_of") + " ") + baseName;
            AddReferredToName(Name);
            AddReferredToName(baseName);
            Purity = new Blight(this);

            LockedInThreat = dedicatedThreat;
            MaxAge = maxAge;
            ProsperityMultiplier = prosperityMultiplier;


            for (int i = 0; i < 3; i++)
            {
                int Index = Game1.TemporaryRand.Next(OutcastCivTypes.Count());
                DecidedOutcastCivs.Add(OutcastCivTypes[Index]);
                OutcastCivTypes.RemoveAt(Index);
            }

            //add materials, collapsed
            {

                //ADD IN ORDER OF STRENGTH


                // Woods (Rarity: 1)
                Woods.Add(new Material("oak", "wood", 3, 1, "brown"));
                Woods.Add(new Material("spruce", "wood", 3, 1, "brown"));
                Woods.Add(new Material("birch", "wood", 3, 1, "white"));
                Woods.Add(new Material("palm", "wood", 3, 1, "brown"));
                Woods.Add(new Material("maple", "wood", 3, 1, "brown"));
                Woods.Add(new Material("walnut", "wood", 3, 1, "brown"));
                Woods.Add(new Material("cedar", "wood", 3, 1, "brown"));
                Woods.Add(new Material("hickory", "wood", 3, 1, "brown"));
                Woods.Add(new Material("ash", "wood", 3, 1, "gray"));
                Woods.Add(new Material("fir", "wood", 3, 1, "brown"));

                // Stones (Rarity: 1)
                Stones.Add(new Material("granite", "stone", 3, 1, "gray"));
                Stones.Add(new Material("marble", "stone", 3, 1, "white"));
                Stones.Add(new Material("slate", "stone", 3, 1, "gray"));
                Stones.Add(new Material("sandstone", "stone", 3, 1, "yellow"));
                Stones.Add(new Material("basalt", "stone", 3, 1, "black"));
                Stones.Add(new Material("gneiss", "stone", 3, 1, "gray"));
                Stones.Add(new Material("soapstone", "stone", 3, 1, "gray"));
                Stones.Add(new Material("diorite", "stone", 3, 1, "white"));
                Stones.Add(new Material("mudstone", "stone", 3, 1, "brown"));

                // Cloths (Adjusted scaling)
                Cloths.Add(new Material("fleece", "cloth", 3, 2, "white"));
                Cloths.Add(new Material("silk", "cloth", 3, 5, "white"));
                Cloths.Add(new Material("cotton", "cloth", 3, 3, "white"));
                Cloths.Add(new Material("linen", "cloth", 3, 3, "white"));
                Cloths.Add(new Material("wool", "cloth", 3, 2, "white"));
                Cloths.Add(new Material("leather", "cloth", 3, 2, "brown"));
                Cloths.Add(new Material("hemp", "cloth", 3, 2, "brown"));
                Cloths.Add(new Material("jute", "cloth", 3, 2, "brown"));

                // Sheets (Lowered rarity)
                Sheets.Add(new Material("parchment", "cloth", 3, 3, "white"));
                Sheets.Add(new Material("papyrus", "cloth", 3, 3, "white"));
                Sheets.Add(new Material("enchromalite", "cloth", 3, 3, "white"));

                // Gemstones (No change)
                Gemstones.Add(new Material("ruby", "gemstone", 3, 4, "red"));
                Gemstones.Add(new Material("diamond", "gemstone", 3, 4, "white"));
                Gemstones.Add(new Material("emerald", "gemstone", 3, 4, "green"));
                Gemstones.Add(new Material("sapphire", "gemstone", 3, 4, "blue"));
                Gemstones.Add(new Material("aquamarine", "gemstone", 3, 4, "lightblue"));
                Gemstones.Add(new Material("peridot", "gemstone", 3, 4, "green"));
                Gemstones.Add(new Material("tanzanite", "gemstone", 3, 4, "purple"));
                Gemstones.Add(new Material("turquoise", "gemstone", 3, 4, "cyan"));
                Gemstones.Add(new Material("topaz", "gemstone", 3, 4, "yellow"));
                Gemstones.Add(new Material("opal", "gemstone", 3, 4, "white"));
                Gemstones.Add(new Material(Loc.En("world.lapis_lazuli"), "gemstone", 3, 4, "blue"));
                Gemstones.Add(new Material("amethyst", "gemstone", 3, 4, "purple"));

                // Sands (Rarity: 2)
                Sands.Add(new Material(Loc.En("world.red_sand"), "sand", 3, 2, "red"));
                Sands.Add(new Material("sand", "sand", 3, 2, "yellow"));
                Sands.Add(new Material(Loc.En("world.rocky_sand"), "sand", 3, 2, "brown"));

                // Fibers (Rarity: 2)
                Fibers.Add(new Material(Loc.En("world.raw_hemp"), "fiber", 3, 2, "brown"));
                Fibers.Add(new Material("flax", "fiber", 3, 2, "brown"));
                Fibers.Add(new Material(Loc.En("world.raw_jute"), "fiber", 3, 2, "brown"));

                // Ices (Rarity: 3, except Clear Ice: 1)
                Ices.Add(new Material(Loc.En("world.blue_ice"), "ice", 3, 3, "lightblue"));
                Ices.Add(new Material(Loc.En("world.crystal_ice"), "ice", 3, 3, "white"));
                Ices.Add(new Material(Loc.En("world.clear_ice"), "ice", 3, 1, "white"));

                Metals.Add(new Material("lead", "metal", 2, 1, "black"));
                Metals.Add(new Material("zinc", "metal", 2, 1, "white"));
                Metals.Add(new Material("tin", "metal", 4, 2, "gray"));
                Metals.Add(new Material("copper", "metal", 4, 2, "brown"));
                Metals.Add(new Material("silver", "metal", 6, 3, "white"));
                Metals.Add(new Material("gold", "metal", 6, 4, "yellow"));
                Metals.Add(new Material("nickel", "metal", 8, 2, "gray"));
                Metals.Add(new Material("iron", "metal", 8, 2, "gray"));

                Metals.Add(new Material("brass", "metal", 10, 3, "orange"));
                Metals.Add(new Material("bronze", "metal", 10, 3, "orange"));
                Metals.Add(new Material("platinum", "metal", 12, 4, "gray"));
                Metals.Add(new Material("palladium", "metal", 12, 4, "gray"));
                Metals.Add(new Material("chromium", "metal", 14, 5, "gray"));
                Metals.Add(new Material("tungsten", "metal", 14, 5, "gray"));
                Metals.Add(new Material("titanium", "metal", 16, 5, "white"));
                Metals.Add(new Material("steel", "metal", 16, 4, "gray"));
            }


            Game1.Shuffle(ExtraRaces);

            LostFoundingYear = Game1.TemporaryRand.Next(35, 65);

            Races = new EntityList<Race>();

            List<(string, Material)> LuminarchBodyParts = new List<(string, Material)>
            {
                ("head", Membrane), (Loc.En("object.left_eye"), Membrane), (Loc.En("object.right_eye"), Membrane), ("neck", Membrane),
                ("left shoulder", Membrane), ("right shoulder", Membrane),
                ("left arm", Membrane), ("right arm", Membrane),
                ("left hand", Membrane), ("right hand", Membrane),
                ("left leg", Membrane), ("right leg", Membrane),
                ("left foot", Membrane), ("right foot", Membrane),
                ("torso", Membrane)
            };

            List<(string, Material)> NightfellBodyParts = new List<(string, Material)>
            {
                ("head", Membrane), (Loc.En("object.left_eye"), Membrane), (Loc.En("object.right_eye"), Membrane), ("neck", Membrane),
                ("left shoulder", Membrane), ("right shoulder", Membrane),
                ("left arm", Membrane), ("right arm", Membrane),
                ("left hand", Membrane), ("right hand", Membrane),
                ("left leg", Membrane), ("right leg", Membrane),
                ("left foot", Membrane), ("right foot", Membrane),
                ("torso", Membrane)
            };

            List<(string, Material)> LostBodyParts = new List<(string, Material)>
            {
                ("head", Membrane), (Loc.En("object.left_eye"), Membrane), (Loc.En("object.right_eye"), Membrane), ("neck", Membrane),
                ("left shoulder", Membrane), ("right shoulder", Membrane),
                ("left arm", Membrane), ("right arm", Membrane),
                ("left hand", Membrane), ("right hand", Membrane),
                ("left leg", Membrane), ("right leg", Membrane),
                ("left foot", Membrane), ("right foot", Membrane),
                ("torso", Membrane)
            };

            List<(string, Material)> IsofractalBodyParts = new List<(string, Material)>
            {
                ("core", Glass), ("shard 1", Glass), ("shard 2", Glass), ("shard 3", Glass), ("shard 4", Glass), ("shard 5", Glass), ("shard 6", Glass), ("shard 7", Glass), ("shard 8", Glass), ("shard 9", Glass)
            };
            List<(string, Material)> PhotonexusBodyParts = new List<(string, Material)>
            {
                ("core", Metals[15]), ("sphere 1", Metals[15]), ("sphere 2", Metals[15]), ("sphere 3", Metals[15]), ("sphere 4", Metals[15]), ("sphere 5", Metals[15]), ("sphere 6", Metals[15])
            };
            List<(string, Material)> ShadeBodyParts = new List<(string, Material)>
            {
                ("sludge 1", ShadeSludge),
                ("sludge 2", ShadeSludge),
                ("sludge 3", ShadeSludge),
                ("sludge 4", ShadeSludge)
            };

            List<(string, Material)> MoariBodyParts = new List<(string, Material)>
            {
                ("head", Membrane), ("eye", Membrane), ("neck", Membrane),
                (Loc.En("game1.left_front_leg"), Membrane), (Loc.En("game1.right_front_leg"), Membrane),
                (Loc.En("creature_matrix.left_back_leg"), Membrane), (Loc.En("creature_matrix.right_back_leg"), Membrane),
                ("torso", Membrane)
            };

            List<(string, Material)> ShibaBodyParts = new List<(string, Material)>
            {
                ("head", Membrane), (Loc.En("object.left_eye"), Membrane), (Loc.En("object.right_eye"), Membrane), ("neck", Membrane),
                (Loc.En("game1.left_front_leg"), Membrane), (Loc.En("game1.right_front_leg"), Membrane),
                (Loc.En("creature_matrix.left_back_leg"), Membrane), (Loc.En("creature_matrix.right_back_leg"), Membrane),
                ("torso", Membrane), ("tail", Membrane)

            };

            List<(string, Material)> CassartraeBodyParts = new List<(string, Material)>
            {
                ("core", Metals[15])
            };

            Races.Add(new Race("", "average", new List<(string, Material)>(), "white", new List<string>() { }, new List<string>() { }, 0, "", "", this));


            Races.Add(new Race("luminarch", "average", LuminarchBodyParts, "white", new List<string>() { "head", "torso", "neck" }, new List<string>() { "allevil" }, 0, "right hand", "left hand", this));
            Races.Add(new Race("nightfell", "average", NightfellBodyParts, "black", new List<string>() { "head", "torso", "neck" }, new List<string>() { "allevil" }, 0, "right hand", "left hand", this));
            Races.Add(new Race("archaix", "average", LostBodyParts, "gray", new List<string>() { "head", "torso", "neck" }, new List<string>() { "allevil" }, 0, "right hand", "left hand", this));
            HumanoidRaces.AddRange(new EntityList<Race>() { Races[1], Races[2], Races[3] });

            Races.Add(new Race("moari", "large", MoariBodyParts, "white", new List<string>() { "head", "torso", "neck" }, new List<string>() { }, 30, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), this));
            Races.Add(new Race("cassartrae", "smaller", CassartraeBodyParts, "black", new List<string>() { "core" }, new List<string>() { "allevil" }, 30, "core", "core", this));
            Races.Add(new Race("debtshiba", "medium", ShibaBodyParts, "white", new List<string>() { "head", "torso" }, new List<string>() { "indebted" }, 1337, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), this));

            Races.Add(new Race("shiba", "medium", ShibaBodyParts, "white", new List<string>() { "head", "torso" }, new List<string>() { "allevil" }, 1337, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), this));
            Races.Add(new Race("felae", "small", ShibaBodyParts, "black", new List<string>() { "head", "torso" }, new List<string>() { "allevil" }, 1337, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), this));

            Races.Add(new Race("isofractal", "average", IsofractalBodyParts, "gray", new List<string>() { "core" }, new List<string>() { "allevil" }, 15, "shard 1", "shard 2", this));
            Races.Add(new Race("photonexus", "small", PhotonexusBodyParts, "gray", new List<string>() { "core" }, new List<string>() { "allunalike" }, 25, "sphere 1", "sphere 2", this));
            Races.Add(new Race("shade", "average", ShadeBodyParts, "black", new List<string>() { "sludge" }, new List<string>() { "alllife" }, 5, "sludge 1", "sludge 2", this));
            ExtraRaces.Add(GetRace("isofractal"));
            ExtraRaces.Add(GetRace("photonexus"));
            ExtraRaces.Add(GetRace("shade"));


            CoreMaterials.AddRange(new[]
        {
            Enchromalite, Illuminite, Darkstone, Prismite, Shadesteel, Archaeon,
            Membrane, Biocrystal, Glass, ShadeSludge, Coffee, Tea, Vitalium,
            Spectre, Energy, Flame
        });

            CoreMaterials.AddRange(Woods);
            CoreMaterials.AddRange(Stones);
            CoreMaterials.AddRange(Metals);
            CoreMaterials.AddRange(Cloths);
            CoreMaterials.AddRange(Sheets);
            CoreMaterials.AddRange(Gemstones);
            CoreMaterials.AddRange(Sands);
            CoreMaterials.AddRange(Ices);
            CoreMaterials.AddRange(Fibers);


            List<(string, Material)> IcosidodecahedronParts = new List<(string, Material)>
            {
                ("core", Glass), ("shard 1", Glass), ("shard 2", Glass), ("shard 3", Glass), ("shard 4", Glass), ("shard 5", Glass), ("shard 6", Glass), ("shard 7", Glass), ("shard 8", Glass), ("shard 9", Glass), ("shard 10", Glass), ("shard 11", Glass), ("shard 12", Glass), ("shard 13", Glass), ("shard 14", Glass), ("shard 15", Glass), ("shard 16", Glass), ("shard 17", Glass), ("shard 18", Glass), ("shard 19", Glass), ("shard 20", Glass),
("shard 21", Glass), ("shard 22", Glass), ("shard 23", Glass), ("shard 24", Glass),
("shard 25", Glass), ("shard 26", Glass), ("shard 27", Glass), ("shard 28", Glass),
("shard 29", Glass), ("shard 30", Glass), ("shard 31", Glass), ("shard 32", Glass),
("shard 33", Glass)
            };
            List<(string, Material)> HypernexusBodyParts = new List<(string, Material)>
{
    ("core", Metals[15]),
    ("sphere 1", Metals[15]),
    ("sphere 2", Metals[15]),
    ("sphere 3", Metals[15]),
    ("sphere 4", Metals[15]),
    ("sphere 5", Metals[15]),
    ("sphere 6", Metals[15])
};

            List<(string, Material)> ShadeheartBodyParts = new List<(string, Material)>
{
    ("sludge 1", ShadeSludge),
    ("sludge 2", ShadeSludge),
    ("sludge 3", ShadeSludge),
    ("sludge 4", ShadeSludge),
    ("sludge 5", ShadeSludge),
    ("sludge 6", ShadeSludge),
    ("sludge 7", ShadeSludge),
    ("sludge 8", ShadeSludge),
    ("sludge 9", ShadeSludge),
    ("sludge 10", ShadeSludge),
    ("sludge 11", ShadeSludge)
};


            //WE ARENT GIVING THEM OPPOSITION TAGS BECUASE THEY HAVE SPECIAL ATTACK CONDITIONS

            Races.Add(new Race("icosidodecahedron", "huge", IcosidodecahedronParts, "white", new List<string>() { "core" }, new List<string>() { }, 110, "shard 1", "shard 2", this));
            Races.Add(new Race("hypernexus", "huge", HypernexusBodyParts, "gray", new List<string>() { "core" }, new List<string>() { "allunalike" }, 125, "sphere 1", "sphere 2", this));
            Races.Add(new Race("shadeheart", "huge", ShadeheartBodyParts, "black", new List<string>() { "sludge" }, new List<string>() { "alllife" }, 80, "sludge 1", "sludge 2", this));

            Races.Add(new Race("shadebeast", "large", ShadeBodyParts, "black", new List<string>() { "sludge" }, new List<string>() { "alllife" }, 30, "sludge 1", "sludge 2", this));

            var mechanicalParts = new List<string>
            {
                "head",
                "body",
                "tail"
            };

            var pairableParts = new List<string>
            {
                "leg",
                "arm",
                "wing",
                "fin",
                "tentacle"
            };

            for (int i = Game1.TemporaryRand.Next(10, 20); i != 0; i--)
            {
                Material ChosenMetal = Metals[Game1.TemporaryRand.Next(Metals.Count())];
                List<(string, Material)> selectedParts = new List<(string, Material)>();

                // Add non-pairable parts
                foreach (var part in mechanicalParts)
                {
                    selectedParts.Add((part, ChosenMetal));
                }

                // Add pairable parts
                foreach (var part in pairableParts)
                {
                    int count = Game1.TemporaryRand.Next(0, 6); // Randomly decide to add 0-5 different pairable parts
                    if (count == 0)
                    {
                        continue;
                    }

                    int quantity = (new int[] { 1, 2, 3, 4, 6, 8 })[Game1.TemporaryRand.Next(6)]; // Randomly select the quantity of each part
                    for (int j = 1; j <= quantity; j++)
                    {
                        string label = part;
                        if (quantity == 2)
                        {
                            label = (j == 1) ? $"left {part}" : $"right {part}";
                        }
                        else if (quantity == 3)
                        {
                            label = (j == 1) ? $"front {part}" : (j == 2) ? Loc.En("world.left_back", ("part", part)) : Loc.En("world.right_back", ("part", part));
                        }
                        else if (quantity == 4)
                        {
                            label = (j == 1) ? Loc.En("world.front_left", ("part", part)) : (j == 2) ? Loc.En("world.front_right", ("part", part)) : (j == 3) ? Loc.En("world.back_left", ("part", part)) : Loc.En("world.back_right", ("part", part));
                        }
                        else if (quantity == 6 || quantity == 8)
                        {
                            label = $"{part} {j}";
                        }
                        selectedParts.Add((label, ChosenMetal));
                    }
                }

                Race r = new Race(Loc.En("world.guardian"), new List<string> { "medium", "average", "large" }[Game1.TemporaryRand.Next(3)], selectedParts, Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string> { "head", "body" }, new List<string> { "intruders" }, 40, "findforme", "findforme", this);
                r.Name = GenerateUniqueName(Game1.TemporaryRand.Next(1, 6) + "s", r, Game1.TemporaryRand) + (" " + Loc.En("world.guardian"));
                Races.Add(r);
                ConstructRaces.Add(r);
            }


            ColossalTypes.Add(new Race("quetzal", "colossal", new List<(string, Material)>() { ("head", Membrane), ("body", Membrane), (Loc.En("world.left_wing"), Membrane), (Loc.En("world.right_wing"), Membrane), ("tail", Membrane), ("left leg", Biocrystal), ("right leg", Biocrystal) }, Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string>() { "head", "body" }, new List<string>() { "allunalikeignoreconstructs" }, 50, "right leg", "left leg", this));
            ColossalTypes.Add(new Race("wyrm", "colossal", new List<(string, Material)>() { ("head", Membrane), ("body", Membrane), (Loc.En("world.front_left_fin"), Membrane), (Loc.En("world.front_right_fin"), Membrane), (Loc.En("world.back_left_fin"), Membrane), (Loc.En("world.back_right_fin"), Membrane), ("tail", Membrane) }, Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string>() { "head", "body" }, new List<string>() { "allunalikeignoreconstructs" }, 60, Loc.En("world.front_right_fin"), Loc.En("world.front_left_fin"), this));
            ColossalTypes.Add(new Race("serpent", "colossal", new List<(string, Material)>() { ("head", Membrane), ("body", Membrane), (Loc.En("game1.left_front_leg"), Membrane), (Loc.En("game1.right_front_leg"), Membrane), (Loc.En("creature_matrix.left_back_leg"), Membrane), (Loc.En("creature_matrix.right_back_leg"), Membrane), ("tail", Membrane) }, Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string>() { "head", "body" }, new List<string>() { "allunalikeignoreconstructs" }, 70, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), this));
            ColossalTypes.Add(new Race("shobe", "colossal", new List<(string, Material)>() { ("head", Membrane), ("body", Membrane), (Loc.En("game1.left_front_leg"), Membrane), (Loc.En("game1.right_front_leg"), Membrane), (Loc.En("creature_matrix.left_back_leg"), Membrane), (Loc.En("creature_matrix.right_back_leg"), Membrane), ("tail", Membrane) }, Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string>() { "head", "body" }, new List<string>() { "allunalikeignoreconstructs" }, 80, Loc.En("game1.right_front_leg"), Loc.En("game1.left_front_leg"), this));
            ColossalTypes.Add(new Race("cnidriarch", "colossal", new List<(string, Material)>() { ("bell", Membrane), ("mantle", Membrane) }.Concat(Enumerable.Range(1, 12).Select(i => ($"tentacle{i}", Membrane))).ToList(), Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string>() { "bell", "mantle" }, new List<string>() { "allunalikeignoreconstructs" }, 50, "tentacle1", "tentacle2", this));
            Races.AddRange(ColossalTypes);

            //generate random animal races

            for (int i = Game1.TemporaryRand.Next(15, 25); i != 0; i--)
            {
                List<(string, Material)> BodyParts = new List<(string, Material)>();

                // Randomizing the number of various body parts
                Dictionary<string, int> PartCounts = new Dictionary<string, int>
                {
                    { "leg", Game1.TemporaryRand.Next(1, 6) * 2 },
                    { "wing", Game1.TemporaryRand.Next(0, 3) },
                    { "horn", RandomChance(10) ? Game1.TemporaryRand.Next(1, 3) : 0 },
                    { "eye", Game1.TemporaryRand.Next(1, 6) },
                    { "antenna", RandomChance(10) ? Game1.TemporaryRand.Next(1, 3) : 0 },
                    { "tentacle", RandomChance(10) ? Game1.TemporaryRand.Next(1, 5) : 0 },
                    { "tail", RandomChance(10) ? Game1.TemporaryRand.Next(1, 3) : 0 },
                    { "hump", RandomChance(10) ? Game1.TemporaryRand.Next(1, 3) : 0 },
                    { "fin", RandomChance(10) ? Game1.TemporaryRand.Next(1, 4) : 0 },
                    { "tusk", RandomChance(10) ? Game1.TemporaryRand.Next(1, 3) : 0 },
                    { "spike", RandomChance(10) ? Game1.TemporaryRand.Next(1, 6) : 0 },
                    { "tooth", RandomChance(80) ? Game1.TemporaryRand.Next(12, 48) : 0 }
                };

                // Always include head and body
                BodyParts.Add(("head", Membrane));
                BodyParts.Add(("body", Membrane));

                foreach (var part in PartCounts)
                {
                    int count = part.Value;
                    if (count == 0)
                    {
                        continue;
                    }

                    if (count == 2)
                    {
                        BodyParts.Add(($"left {part.Key}", Membrane));
                        BodyParts.Add(($"right {part.Key}", Membrane));
                    }
                    else if (count == 4)
                    {
                        BodyParts.Add((Loc.En("world.front_left_2", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.front_right_2", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.back_left_2", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.back_right_2", ("key", part.Key)), Membrane));
                    }
                    else if (count == 6)
                    {
                        BodyParts.Add((Loc.En("world.front_left_2", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.front_center", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.front_right_2", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.back_left_2", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.back_center", ("key", part.Key)), Membrane));
                        BodyParts.Add((Loc.En("world.back_right_2", ("key", part.Key)), Membrane));
                    }
                    else
                    {
                        for (int j = 1; j <= count; j++)
                        {
                            BodyParts.Add(($"{part.Key} {j}", Membrane));
                        }
                    }
                }

                // Create the race
                string Size = Game1.AnimalSizes[Game1.TemporaryRand.Next(Game1.AnimalSizes.Count())];
                Race r = new Race("", Size, BodyParts, Game1.Colors[Game1.TemporaryRand.Next(Game1.Colors.Count())], new List<string> { "head", "body" }, new List<string>() { "allunalike" }, Game1.TemporaryRand.Next(0, 4), "findforme", "findforme", this);
                r.Name = GenerateUniqueName("1S" + Game1.TemporaryRand.Next(5) + "s", r, Game1.TemporaryRand);
                WildRaces.Add(r);
            }


            foreach (Race r in Races)
                r.RaceLetter = Race.GenerateUniqueAbbreviation(r.Name, this.Races);
            // every part name a strike can aim at
            foreach (Race r in Races.Concat(WildRaces))
            {
                foreach (string s in r.BodyPartNames)
                {
                    if (!AllBodyParts.Any(e => e.Name == s))
                    {
                        AllBodyParts.Add(new Entity(s));
                    }
                }
            }


            //utilize elevation map

            // Helper method to determine if a feature is present based on a percentage chance
            bool RandomChance(int percent)
            {
                return Game1.TemporaryRand.Next(0, 100) < percent;
            }

            // Add the RandomSize method and other necessary components as per your game's requirements
            for (int i = Game1.TemporaryRand.Next(3, 6); i != 0; i--)
            {
                Blights.Add(new Blight(this));
            }

            Length = length;
            Width = width;

            WorldMap = new Region[(length * width)];

            float scale;

            //deities are LITERRALLY light and dark themselvers
            LightDeity = new Deity("Light", "light");
            DarkDeity = new Deity(Loc.En("world.darkness"), "dark");

            InitialCivCount = civCount;

            ElevationNoiseValues = new float[Width * Length];

            int HeightIncrease = 0;
            bool HasTallMountain = false;
            int MinTallMountains = 25; // <-- set your desired number here

            while (!HasTallMountain)
            {
                scale = 0.01f;
                SimplexNoise.Noise.Seed = seed + 1337;
                float[,] Array1 = SimplexNoise.Noise.Calc2D(width, length, scale);
                scale = 0.02f;
                SimplexNoise.Noise.Seed = seed + 1337 * 2;
                float[,] Array2 = SimplexNoise.Noise.Calc2D(width, length, scale);
                scale = 0.08f;
                SimplexNoise.Noise.Seed = seed + 1337 * 3;
                float[,] Array3 = SimplexNoise.Noise.Calc2D(width, length, scale);

                int snowpeakThreshold = 70 - HeightIncrease;

                RadialArray = new float[Width * Length];
                float GreatestArrayValue = 0;
                for (int x = 0; x < Width; x++)
                {
                    for (int z = 0; z < Length; z++)
                    {
                        float Distance = CalculateDistance(Width / 2, Length / 2, x, z);
                        RadialArray[x + z * Width] = Distance;
                        if (Distance > GreatestArrayValue)
                        {
                            GreatestArrayValue = Distance;
                        }
                    }
                }

                for (int x = 0; x < Width; x++)
                {
                    for (int z = 0; z < Length; z++)
                    {
                        RadialArray[x + z * Width] += 15 * SizeVariant;
                        RadialArray[x + z * Width] = (((1 - (RadialArray[x + z * Width] / GreatestArrayValue)) * 256));
                    }
                }

                for (int x = 0; x < Width; x++)
                {
                    for (int z = 0; z < Length; z++)
                    {
                        ElevationNoiseValues[x + z * Width] =
                            (
                                (
                                    (Array1[x, z] + Array2[x, z] + Array3[x, z]) / 3
                                ) + RadialArray[x + z * Width]
                            ) / 2;
                    }
                }

                float[] ConvertTo1DArray(float[,] array2D)
                {
                    int length = array2D.GetLength(1);
                    int width = array2D.GetLength(0);
                    float[] array1D = new float[length * width];

                    int index = 0;
                    for (int x = 0; x < width; x++)
                    {
                        for (int z = 0; z < length; z++)
                        {
                            array1D[index++] = array2D[x, z];
                        }
                    }

                    return array1D;
                }

                scale = 0.08f;
                SimplexNoise.Noise.Seed = seed + 1337 * 4;
                float[,] treeNoise2D = SimplexNoise.Noise.Calc2D(width, length, scale);
                TreeNoiseValues = ConvertTo1DArray(treeNoise2D);

                scale = 0.05f;
                SimplexNoise.Noise.Seed = seed + 1337 * 5;
                float[,] temperatureNoise2D = SimplexNoise.Noise.Calc2D(width, length, scale);
                TemperatureNoiseValues = ConvertTo1DArray(temperatureNoise2D);

                int tallMountainCount = 0;

                for (int x = 0; x < width; x++)
                {
                    for (int z = 0; z < length; z++)
                    {
                        int Elevation = (int)Math.Round(ElevationNoiseValues[x + z * Width] / 2.56);
                        int Temperature = (int)Math.Round(TemperatureNoiseValues[x + z * Width] / 2.56);
                        int Trees = (int)Math.Round(TreeNoiseValues[x + z * Width] / 2.56);

                        string Biome = "";

                        if (RadialArray[x + z * Width] < 76)
                        {
                            Biome = "void";
                        }
                        else if (Elevation > 70 - HeightIncrease)
                        {
                            Biome = "snowpeak";
                            tallMountainCount++;
                        }
                        else if (Elevation > 65)
                        {
                            Biome = "mountain";
                        }
                        else if (Elevation < 50)
                        {
                            Biome = "ocean";
                        }
                        else
                        {
                            if (Temperature > 70)
                            {
                                Biome = "desert";
                            }
                            else if (Temperature < 30)
                            {
                                Biome = (Trees > 50) ? "taiga" : "tundra";
                            }
                            else
                            {
                                if (Trees > 60)
                                {
                                    Biome = "forest";
                                }
                                else if (Trees > 50)
                                {
                                    Biome = "lightforest";
                                }
                                else
                                {
                                    Biome = "plains";
                                }
                            }
                        }


                        Region region = new Region(Biome, Elevation, Temperature, x, z, this);
                        WorldMap[x + z * Width] = region;
                        region.Blight = Purity;
                    }
                }

                HasTallMountain = tallMountainCount >= MinTallMountains;
                HeightIncrease++;
            }



            rnd = Game1.TemporaryRand;
            Game1.TemporaryRand = null;
        }

        public void DetectIslandsAndPorts(Region[] worldMap, int width, List<List<Region>> islands, List<List<Region>> portLocations)
        {
            int length = worldMap.Count() / width; // Assuming worldMap.Length is a multiple of width
            bool[] visited = new bool[worldMap.Count()];

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < length; y++)
                {
                    if (!visited[x + y * width] && worldMap[x + y * width].Biome != "ocean" && worldMap[x + y * width].Biome != "void" && worldMap[x + y * width].Biome != "ethereal")
                    {
                        List<Region> currentIsland = new List<Region>();
                        DFS(worldMap, x, y, width, visited, currentIsland);
                        islands.Add(currentIsland);

                        // Find potential port locations for this island
                        List<Region> currentPorts = FindPotentialPorts(worldMap, width, currentIsland);
                        portLocations.Add(currentPorts);
                    }
                }
            }
        }

        public void DFS(Region[] worldMap, int x, int y, int width, bool[] visited, List<Region> currentIsland)
        {
            int length = worldMap.Count() / width; // Calculate length based on total size and width
            if (x < 0 || y < 0 || x >= width || y >= length || visited[x + y * width] || worldMap[x + y * width].Biome == "ocean" || worldMap[x + y * width].Biome == "void")
            {
                return;
            }

            visited[x + y * width] = true; // Mark this region as visited
            currentIsland.Add(worldMap[x + y * width]);

            // Explore neighbors (up, down, left, right)
            DFS(worldMap, x + 1, y, width, visited, currentIsland);
            DFS(worldMap, x - 1, y, width, visited, currentIsland);
            DFS(worldMap, x, y + 1, width, visited, currentIsland);
            DFS(worldMap, x, y - 1, width, visited, currentIsland);
        }

        public List<Region> FindPotentialPorts(Region[] worldMap, int width, List<Region> island)
        {
            List<Region> ports = new List<Region>();
            int length = worldMap.Count() / width;
            foreach (Region region in island)
            {
                int x = region.X;
                int y = region.Z;
                // Check all four directions for ocean biomes
                foreach (var (dx, dy) in new (int, int)[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int newX = x + dx;
                    int newY = y + dy;

                    if (newX >= 0 && newY >= 0 && newX < width && newY < length && worldMap[newX + newY * width].Biome == "ocean")
                    {
                        if (!ports.Contains(worldMap[newX + newY * width]))
                        {
                            ports.Add(worldMap[newX + newY * width]);
                        }
                    }
                }
            }
            return ports;
        }


        public void PlaceFancyCiv(Race race)
        {
            int Month = ((int)Math.Round((decimal)(Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(Cycle / 290304000), MidpointRounding.ToZero);


            string Date = "(" + Month + "/" + Year + ")";

            //find a location to start at

            int FoundX = 0;
            int FoundZ = 0;
            List<(int x, int z)> validLocations = new List<(int x, int z)>();

            for (int x = 0; x < Width; x++)
            {
                for (int z = 0; z < Length; z++)
                {
                    bool valid = true;

                    for (int i = x - 3; i <= x + 3 && valid; i++)
                    {
                        for (int j = z - 3; j <= z + 3 && valid; j++)
                        {
                            if (i < 0 || i >= Width || j < 0 || j >= Length ||
                                WorldMap[i + j * Width].Biome == "ocean" ||
                                WorldMap[i + j * Width].Biome == "void" ||
                                WorldMap[i + j * Width].Location != null)
                            {
                                valid = false;
                            }
                        }
                    }

                    if (valid)
                    {
                        validLocations.Add((x, z));
                    }
                }
            }

            // Pick one if any were found: likelier in the fringe wedge of the world (WorldWedges.cs)
            if (validLocations.Count > 0)
            {
                var chosen = WorldWedges.Pick(this, validLocations, p => (p.x, p.z), WorldWedges.Fringe);
                FoundX = chosen.x;
                FoundZ = chosen.z;
            }


            if (FoundX != 0 && FoundZ != 0)
            {

                Civilization c = new Civilization(race, race.Name, FoundX, FoundZ, this);
                Civilizations.Add(c);

                if (race.Name == "photonexus" || race.Name == "shade" || race.Name == "isofractal")
                {
                    Location l = new Location("core", race, rnd.Next(50, 100), 1000, rnd.Next(1, 5), c.StartX, c.StartZ, c, WorldMap[c.StartX + c.StartZ * Width], "none");
                    l.IsCapitol = true;
                    c.Capitol = l;
                    AllLocations.Add(l);
                    ClaimSwathOfTerritory(c, l.X, l.Z, 2);

                    if (race.Name == "shade")
                    {
                        Block chosenBlock = l.Districts[0].DistrictMap[rnd.Next(0, 49)];
                        Structure heart = new Structure("heart", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { ShadeSludge }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "veins" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                        chosenBlock.Structures.Add(heart);
                        l.Prism = heart;

                        for (int i = 0; i < rnd.Next(10, 20); i++)
                        {
                            chosenBlock = l.Districts[0].DistrictMap[rnd.Next(0, 49)];
                            Structure scum = new Structure("scum", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { ShadeSludge }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "veins" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                            chosenBlock.Structures.Add(scum);
                        }
                    }
                    else if (race.Name == "isofractal" || race.Name == "photonexus")
                    {
                        // Place the core structure in the center
                        Block centerBlock = l.Districts[0].DistrictMap[24]; // Center block (3,3 in a 7x7 grid)
                        Structure core = new Structure("core", new EntityList<Object>(), new EntityList<Room>(), centerBlock, new EntityList<Material> { c.CulturalGemstone }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                        centerBlock.Structures.Add(core);
                        l.Prism = core;

                        int scaffoldCount = rnd.Next(3, 5); // Reduce the total number of scaffolds
                        HashSet<int> builtBlocks = new HashSet<int> { 24 }; // To avoid duplicate structures

                        for (int i = 0; i < scaffoldCount; i++)
                        {
                            int x = rnd.Next(0, 7);
                            int z = rnd.Next(0, 7);

                            if (x == 3 && z == 3)
                            {
                                continue; // Skip the center block
                            }

                            // Create and place the initial scaffold structure
                            int index = x + z * 7;
                            if (!builtBlocks.Contains(index))
                            {
                                Block chosenBlock = l.Districts[0].DistrictMap[index];
                                Structure scaffold = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { c.CulturalGemstone }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                chosenBlock.Structures.Add(scaffold);
                                builtBlocks.Add(index);
                            }

                            // Reflect across the X-axis
                            int reflectedX = 6 - x;
                            index = reflectedX + z * 7;
                            if (x != 3 && !builtBlocks.Contains(index))
                            {
                                Block reflectedBlockX = l.Districts[0].DistrictMap[index];
                                Structure reflectedStructureX = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), reflectedBlockX, new EntityList<Material> { c.CulturalGemstone }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                reflectedBlockX.Structures.Add(reflectedStructureX);
                                builtBlocks.Add(index);
                            }

                            // Reflect across the Z-axis
                            int reflectedZ = 6 - z;
                            index = x + reflectedZ * 7;
                            if (z != 3 && !builtBlocks.Contains(index))
                            {
                                Block reflectedBlockZ = l.Districts[0].DistrictMap[index];
                                Structure reflectedStructureZ = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), reflectedBlockZ, new EntityList<Material> { c.CulturalGemstone }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                reflectedBlockZ.Structures.Add(reflectedStructureZ);
                                builtBlocks.Add(index);
                            }

                            // Reflect across both axes
                            if (x != 3 && z != 3)
                            {
                                index = reflectedX + reflectedZ * 7;
                                if (!builtBlocks.Contains(index))
                                {
                                    Block reflectedBlockBoth = l.Districts[0].DistrictMap[index];
                                    Structure reflectedStructureBoth = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), reflectedBlockBoth, new EntityList<Material> { c.CulturalGemstone }, new List<string> { c.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                    reflectedBlockBoth.Structures.Add(reflectedStructureBoth);
                                    builtBlocks.Add(index);
                                }
                            }
                        }
                    }


                    WorldMap[c.StartX + c.StartZ * Width].Location = l;

                    if (race.Name == "photonexus")
                    {
                        l.HomeCivilization.Citizens.Add(Hypernexus);
                        l.Government = Hypernexus;
                        l.Districts[0].DistrictArchitects.Add(Hypernexus);
                        Hypernexus.District = l.Districts[0];
                        Hypernexus.Location = l;
                        HistoricalEvents.Add(new Event(Loc.En("world.the_nexus_of_perfection_fell_to", ("date", Date), ("l", l.Name), ("hypernexus", Hypernexus.Name)), l.Region, new EntityList<Entity>() { l, Hypernexus }));
                    }
                    else if (race.Name == "isofractal")
                    {
                        l.HomeCivilization.Citizens.Add(Icosidodecahedron);
                        l.Government = Icosidodecahedron;
                        l.Districts[0].DistrictArchitects.Add(Icosidodecahedron);
                        Icosidodecahedron.District = l.Districts[0];
                        Icosidodecahedron.Location = l;
                        HistoricalEvents.Add(new Event(Loc.En("world.the_prism_of_expression_was_forged", ("date", Date), ("l", l.Name), ("icosidodecahedron", Icosidodecahedron.Name)), l.Region, new EntityList<Entity>() { l, Icosidodecahedron }));
                    }
                    else if (race.Name == "shade")
                    {
                        l.HomeCivilization.Citizens.Add(Shadeheart);
                        l.Government = Shadeheart;
                        Shadeheart.District = l.Districts[0];
                        Shadeheart.Location = l;
                        l.Districts[0].DistrictArchitects.Add(Shadeheart);
                        HistoricalEvents.Add(new Event(Loc.En("world.the_heart_of_corruption_erupted_from", ("date", Date), ("l", l.Name), ("shadeheart", Shadeheart.Name)), l.Region, new EntityList<Entity>() { l, Shadeheart }));
                    }
                }
            }
            else
            {
                HistoricalEvents.Add(new Event(Loc.En("world.the_could_not_arise", ("date", Date), ("race", race.Name)), null, new EntityList<Entity>() { race }));

            }
        }

        public void PlaceOutcastCiv(string Type, EntityList<LocationBuilderPacket> LocationBuilderPackets)
        {
            int Month = ((int)Math.Round((decimal)(Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(Cycle / 290304000), MidpointRounding.ToZero);


            string Date = "(" + Month + "/" + Year + ")";

            // List to store all valid locations
            List<(int X, int Z, string Dockside)> validLocations = new List<(int X, int Z, string Dockside)>();

            // Iterate over every spot in the world grid
            for (int TryX = 0; TryX < Width; TryX++)
            {
                for (int TryZ = 0; TryZ < Length; TryZ++)
                {
                    // Check a square of size 5 centered around (TryX, TryZ)
                    bool validLocation = true;
                    for (int i = TryX - 3; i <= TryX + 3 && validLocation; i++)
                    {
                        for (int j = TryZ - 3; j <= TryZ + 3 && validLocation; j++)
                        {
                            // Check if any region inside the area's Region.Location is not equal to null
                            if (i <= 0 || i >= Width || j <= 0 || j >= Length ||
                                WorldMap[i + j * Width].Biome == "void" ||
                                WorldMap[i + j * Width].Location != null)
                            {
                                validLocation = false;
                            }
                        }
                    }

                    if (validLocation)
                    {
                        bool SpecificConditionsMet = false;
                        string dockside = null;

                        if (Type == "druid")
                        {
                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "forest");
                        }
                        else if (Type == "pirate")
                        {
                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "ocean" &&
                                ((WorldMap[(TryX) + (TryZ + 1) * Width].Biome != "ocean") ||
                                 (WorldMap[(TryX) + (TryZ - 1) * Width].Biome != "ocean") ||
                                 (WorldMap[(TryX - 1) + (TryZ) * Width].Biome != "ocean") ||
                                 (WorldMap[(TryX + 1) + (TryZ) * Width].Biome != "ocean")));

                            if (SpecificConditionsMet)
                            {
                                List<string> docksideOptions = new List<string>();
                                if (WorldMap[(TryX) + (TryZ + 1) * Width].Biome != "ocean")
                                {
                                    docksideOptions.Add("south");
                                }
                                if (WorldMap[(TryX) + (TryZ - 1) * Width].Biome != "ocean")
                                {
                                    docksideOptions.Add("north");
                                }
                                if (WorldMap[(TryX - 1) + (TryZ) * Width].Biome != "ocean")
                                {
                                    docksideOptions.Add("west");
                                }
                                if (WorldMap[(TryX + 1) + (TryZ) * Width].Biome != "ocean")
                                {
                                    docksideOptions.Add("east");
                                }

                                if (docksideOptions.Count() > 0)
                                {
                                    dockside = docksideOptions[rnd.Next(docksideOptions.Count())];
                                }
                            }
                        }
                        else if (Type == "cultist")
                        {
                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "snowpeak");
                        }
                        else if (Type == "anarchist")
                        {
                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "desert");
                        }
                        else if (Type == "scavenger")
                        {
                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome != "ocean");
                        }

                        if (SpecificConditionsMet)
                        {
                            validLocations.Add((TryX, TryZ, dockside));
                        }
                    }
                }
            }

            if (validLocations.Count() > 0)
            {
                // Pick a location from the valid ones
                var (FoundX, FoundZ, FoundDockside) = WorldWedges.Pick(this, validLocations, p => (p.X, p.Z), WorldWedges.Fringe);

                Civilization c = new Civilization(GetRace(""), Type, FoundX, FoundZ, this);

                // Find the perfect specimen
                EntityList<Architect> PossibleArch = new EntityList<Architect>();
                foreach (Architect a in AllHistoricalArchitects)
                {
                    if (a.Group == null && !Calamity.Contains(a) && !a.Incapacitated && a.Profession != "sorcerer" && a.Profession != "warlock" && a.IsColossal == false)
                    {
                        PossibleArch.Add(a);
                        break;
                    }
                }

                c.Alpha = PossibleArch[rnd.Next(PossibleArch.Count())];
                c.EntityColor = "black";

                Dictionary<string, string> OutcastCivToStructure = new Dictionary<string, string>
        {
            { "druid", "preserve" },
            { "pirate", "cove" },
            { "cultist", "monastery" },
            { "anarchist", "commune" },
            { "scavenger", "hoard" }
        };

                Civilizations.Add(c);

                LocationBuilderPacket l = new LocationBuilderPacket(c.Alpha, FoundX, FoundZ, OutcastCivToStructure[Type], GetRace(""), 20, 2, c, new EntityList<Object>(), c.Alpha.HomeLocation, FoundDockside);
                LocationBuilderPackets.Add(l);
            }
            else
            {
                HistoricalEvents.Add(new Event(Loc.En("world.the_world_was_too_chaotic_for", ("date", Date), ("type", Type)), null, new EntityList<Entity>() { }));
            }
        }





        // True for a squad (Party) of the player's Ascendant association
        public bool IsPlayerSquad(Group g) => GamePlayerAssociation != null && g is Party p && GamePlayerAssociation.Parties.Contains(p);

        // "strip the barren" candidates
        static List<Architect> _stripCands;
        static HashSet<Architect> _stripSet;
        static int _stripVer;
        static readonly FieldInfo HashSetVersion = typeof(HashSet<Architect>).GetField("_version", BindingFlags.NonPublic | BindingFlags.Instance);

        List<Architect> StripCandidates()
        {
            int ver = HashSetVersion != null ? (int)HashSetVersion.GetValue(AllHistoricalArchitects) : -1;
            if (_stripCands == null || HashSetVersion == null || !ReferenceEquals(_stripSet, AllHistoricalArchitects) || ver != _stripVer)
            {
                _stripCands = AllHistoricalArchitects.Where(a => a.IsAlive || !a.DeathProcessedStripped).ToList();
                _stripSet = AllHistoricalArchitects; _stripVer = ver;
            }
            return _stripCands;
        }

        public void ProgressDays(decimal Days, bool IncreaseCycle)
        {
            GenProfile.Begin();   // test aid (LIGHTREALM_GENPROFILE): section timings
            try { ProgressDaysCore(Days, IncreaseCycle); } finally { GenProfile.End(Cycle); }
        }

        void ProgressDaysCore(decimal Days, bool IncreaseCycle)
        {
            int Month = ((int)Math.Round((decimal)(Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(Cycle / 290304000), MidpointRounding.ToZero);

            string Date = "(" + Month + "/" + Year + ")";

            // Handle the first month
            if (Cycle == 0)
            {
                foreach (Material m in Game1.MaterialsToAddToWorld)
                {
                    bool Added = Materials.TryAdd(m.Name, m);

                    if (!Added)
                    {
                        DupeMats.Add(m.Name);
                    }
                }

                Unknown = new Architect(Loc.En("world.someone_lost_to_time"), null, GetRace(""), 0, null, null, null, null, null, null, 0, false);
                UniqueNameCatalogue.Add(Loc.En("world.someone_lost_to_time"), Unknown);

                UndiscoveredSpells.AddRange(Game1.GameWorld.AllSpells);
                UndiscoveredLegendarySpells.AddRange(Game1.GameWorld.AllLegendarySpells);

                // A realm's civilizations already have their authored locations
                foreach (Civilization c in Realm == null ? Civilizations : new EntityList<Civilization>())
                {
                    Location l = new Location("village", c.PrimaryInhabitantRace, rnd.Next(50, 100), 1000, rnd.Next(5, 8 + ((int)Math.Round(ProsperityMultiplier))), c.StartX, c.StartZ, c, WorldMap[c.StartX + c.StartZ * Width], "none");
                    AllLocations.Add(l);
                    l.IsCapitol = true;
                    c.Capitol = l;
                    ClaimSwathOfTerritory(c, l.X, l.Z, 2);

                    HistoricalEvents.Add(new Event(Loc.En("world.sprung_forth_into_the_world_as", ("date", Date), ("c", c.Name), ("l", l.Name)), l.Region, new EntityList<Entity>() { c, l }));

                    Block chosenBlock = l.Districts[0].DistrictMap[rnd.Next(0, 49)];
                    Structure Prism = new Structure("prism", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { c.CulturalStone }, new List<string>(), new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));

                    chosenBlock.Structures.Add(Prism);
                    l.Prism = Prism;

                    for (int i = 0; i < rnd.Next(10, 20); i++)
                    {
                        Block ChosenBlock = l.Districts[0].DistrictMap[rnd.Next(0, 49)];
                        Structure s = new Structure("house", new EntityList<Object>(), new EntityList<Room>(), ChosenBlock, new EntityList<Material> { c.CulturalWood }, new List<string> { c.CulturalWood.Name }, new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));

                        ChosenBlock.Structures.Add(s);
                    }

                    Block b = l.Districts[0].DistrictMap[rnd.Next(2, 6) + rnd.Next(2, 5) * 7];

                    b.Objects.Add(new Object(null, "well", new EntityList<Material> { l.HomeCivilization.CulturalStone }, true, true, null, null, 10000000, false, null, null, null, false));
                    b.Objects.Add(new Object(null, "shadow fountain", new EntityList<Material>() { Shadesteel }, DarkDeity));

                    WorldMap[c.StartX + c.StartZ * Width].Location = l;
                }

                AssignRealms();

                //generate the legendary colossals

                int ColossalCount = Realm == null ? rnd.Next(8, 12) : 0;   // realms have no wandering colossals

                for (int i = 0; i < ColossalCount; i++)
                {

                    Architect a = new Architect("", Game1.Sexes[rnd.Next(Game1.Sexes.Count())], ColossalTypes[rnd.Next(ColossalTypes.Count())], 0, "end", new EntityList<Object>(), null, null, null, null, 7, true);

                    string Name = "";

                    if (rnd.Next(1, 3) == 1)
                    {
                        Name = GenerateUniqueName(String.Concat("1S", rnd.Next(2, 10), "s"), a, Game1.GameWorld.rnd);
                    }
                    else
                    {
                        Name = GenerateUniqueName(String.Concat("1S", rnd.Next(2, 5), Loc.En("world.s_1s"), rnd.Next(2, 5), "s"), a, Game1.GameWorld.rnd);
                    }


                    a.Name = Name;
                    a.IsColossal = true;

                    while (WorldMap[a.ColossalMinefieldX + a.ColossalMinefieldZ * Width].Biome == "ocean" || WorldMap[a.ColossalMinefieldX + a.ColossalMinefieldZ * Width].Biome == "void")
                    {
                        a.ColossalMinefieldX = rnd.Next(0, Length);
                        a.ColossalMinefieldZ = rnd.Next(0, Width);
                    }

                    Colossals.Add(a);

                    Unit e = new Unit(WorldMap[a.ColossalMinefieldX + a.ColossalMinefieldZ * Width], false, "colossal", new EntityList<Architect>() { a });
                    WorldMap[a.ColossalMinefieldX + a.ColossalMinefieldZ * Width].Units.Add(e);

                    a.Unit = e;

                    a.MigrationReason = Loc.En("world.i_have_been_wandering_the_earth");

                    AllUnits.Add(e);
                    HistoricalEvents.Add(new Event(Loc.En("world.a_colossal_began_lying_in_wait", ("date", Date), ("a", a.Name), ("race", a.Race.Name), ("determinePointLocati", Game1.DeterminePointLocation(Width, Length, a.ColossalMinefieldX, a.ColossalMinefieldZ))), WorldMap[a.ColossalMinefieldX + a.ColossalMinefieldZ * Width], new EntityList<Entity>() { a }));

                }

                //superlords or whatever

                Hypernexus = new Architect("", "female", GetRace("hypernexus"), rnd.Next(5000, 20000), "sovereign", new EntityList<Object>(), null, null, null, null, 9, true);
                Hypernexus.Name = GenerateUniqueArchitectName(Hypernexus);
                Icosidodecahedron = new Architect("", "female", GetRace("icosidodecahedron"), rnd.Next(5000, 20000), "sovereign", new EntityList<Object>(), null, null, null, null, 9, true);
                Icosidodecahedron.Name = GenerateUniqueArchitectName(Icosidodecahedron);
                Shadeheart = new Architect("", "female", GetRace("shadeheart"), rnd.Next(5000, 20000), "heart", new EntityList<Object>(), null, null, null, null, 9, true);
                Shadeheart.Name = GenerateUniqueArchitectName(Shadeheart);


                // Initialize lists for islands and port locations
                List<List<Region>> islands = new List<List<Region>>();
                List<List<Region>> portLocations = new List<List<Region>>();
                List<List<Region>> potentialPorts = new List<List<Region>>();

                // Detect islands and potential port locations
                DetectIslandsAndPorts(WorldMap, Width, islands, portLocations);

                foreach (var island in islands)
                {
                    potentialPorts.Add(FindPotentialPorts(WorldMap, Width, island));
                }

                // Assign the detected data to the static variables
                Islands = islands;
                PortLocations = portLocations;
                PotentialPorts = potentialPorts;


            }
            else
            {
                EntityList<LocationBuilderPacket> LocationBuilderPackets = new EntityList<LocationBuilderPacket>();


                //add historical abridged events

                GenProfile.Mark("history log");
                if (AbridgedHistoricalEvents.Count() * 10 < Math.Round(Cycle / 290304000, 0, MidpointRounding.ToNegativeInfinity))
                {
                    AbridgedHistoricalEvents.Add(HistoricalEvents[HistoricalEvents.Count() - rnd.Next(1, 5)].EventData);
                }


                int MonthToDayConstant = Math.Max(1, (int)Math.Round(28 / Days));   // 0 for steps over 56 days broke rnd.Next(1, 50 * this)

                // Writers pick from this at random, and picking a deleted subject throws.
                SubjectsToWriteAbout._entityIds.RemoveWhere(id => !EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id));

                //place civilizations that need to be placed.


                GenProfile.Mark("new civs");
                if (Cycle / 290304000 > LostFoundingYear && LostPlaced == false)
                {
                    int StartX = 0;
                    int StartZ = 0;

                    while (WorldMap[StartX + StartZ * Width].Biome == "ocean" || WorldMap[StartX + StartZ * Width].Biome == "void" || WorldMap[StartX + StartZ * Width].Location != null)
                    {
                        StartX = rnd.Next(Width);
                        StartZ = rnd.Next(Length);
                    }

                    Civilization c = new Civilization(GetRace("archaix"), "archaix", StartX, StartZ, this);
                    Civilizations.Add(c);
                    LostPlaced = true;

                    Location l = new Location("village", GetRace("archaix"), rnd.Next(50, 100), 1000, rnd.Next(4, 8), c.StartX, c.StartZ, c, WorldMap[c.StartX + c.StartZ * Width], "none");
                    AllLocations.Add(l);
                    l.IsCapitol = true;
                    c.Capitol = l;
                    ClaimSwathOfTerritory(c, l.X, l.Z, 2);

                    Block chosenBlock = l.Districts[0].DistrictMap[rnd.Next(0, 49)];
                    Structure Prism = new Structure("prism", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { c.CulturalStone }, new List<string>(), new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));

                    chosenBlock.Structures.Add(Prism);
                    l.Prism = Prism;

                    for (int i = 0; i < rnd.Next(10, 20); i++)
                    {
                        Block ChosenBlock = l.Districts[0].DistrictMap[rnd.Next(0, 49)];
                        Structure s = new Structure("house", new EntityList<Object>(), new EntityList<Room>(), ChosenBlock, new EntityList<Material> { c.CulturalWood }, new List<string> { c.CulturalWood.Name }, new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));

                        ChosenBlock.Structures.Add(s);
                    }

                    Block b = l.Districts[0].DistrictMap[rnd.Next(2, 6) + rnd.Next(2, 5) * 7];

                    b.Objects.Add(new Object(null, "well", new EntityList<Material> { l.HomeCivilization.CulturalStone }, true, true, null, null, 10000000, false, null, null, null, false));
                    b.Objects.Add(new Object(null, "shadow fountain", new EntityList<Material>() { Shadesteel }, DarkDeity));

                    WorldMap[c.StartX + c.StartZ * Width].Location = l;
                }

                long quarterCycle = (MaxAge * 290304000L) / 4;

                if (Cycle > quarterCycle && FirstNewCivPlaced == false)
                {
                    FirstNewCivPlaced = true;
                    PlaceFancyCiv(ExtraRaces[0]);
                }
                else if (Cycle > (quarterCycle * 2) && SecondNewCivPlaced == false)
                {
                    SecondNewCivPlaced = true;
                    PlaceFancyCiv(ExtraRaces[1]);
                }
                else if (Cycle > (quarterCycle * 3) && ThirdNewCivPlaced == false)
                {
                    ThirdNewCivPlaced = true;
                    PlaceFancyCiv(ExtraRaces[2]);
                }




                if (Cycle / 290304000 > FirstOutcastCivStartYear && FirstOutcastCivPlaced == false)
                {
                    FirstOutcastCivPlaced = true;
                    PlaceOutcastCiv(DecidedOutcastCivs[0], LocationBuilderPackets);
                }
                else if (Cycle / 290304000 > SecondOutcastCivStartYear && SecondOutcastCivPlaced == false)
                {
                    SecondOutcastCivPlaced = true;
                    PlaceOutcastCiv(DecidedOutcastCivs[1], LocationBuilderPackets);
                }
                else if (Cycle / 290304000 > ThirdOutcastCivStartYear && ThirdOutcastCivPlaced == false)
                {
                    ThirdOutcastCivPlaced = true;
                    PlaceOutcastCiv(DecidedOutcastCivs[2], LocationBuilderPackets);
                }

                //THE ADVERSARY RISES

                double currentYear = (int)Math.Round((decimal)(Cycle / 290304000)); // Current year
                double lastRunYear = (int)Math.Round((decimal)(LastFunctionRunCycle / 290304000)); // Last year the function was run



                // 290304000.0
                GenProfile.Mark("calamity rise");
                if (Realm == null && Cycle > 290304000.0 * CalamityStartingYear && Calamity.Count() == 0 && !CalamityRenounced)
                {
                    List<string> FirstPartNames = new List<string>()
                    {
                        Loc.En("world.dusk"), "Dark", Loc.En("blight.blight"), "Day", Loc.En("world.dawn"), Loc.En("world.gloom"), "Storm",
                        "Frost", Loc.En("world.mist"), "Moon",
                        "Rain", "Star", "Sun", "Thorn", "Wind"
                    };
                    List<string> SecondPartNames = new List<string>()
                    {
                        "fall", "fell", "rise", "veil", "thorn", "blaze", "void", "flame", "tide", "wrath", "bane"
                    };

                    List<string> Adjectives = new List<string>()
                    {
                        Loc.En("world.promised"), Loc.En("world.inevitable"), Loc.En("world.glorified"), Loc.En("world.eternal"), Loc.En("world.forsaken"), Loc.En("world.unseen"), "Sacred", Loc.En("world.fallen"),
                        Loc.En("world.cursed"), Loc.En("world.hallowed"), Loc.En("world.forbidden"), "Lost", "Ancient", Loc.En("world.endless"), "Silent", Loc.En("world.bound"), Loc.En("world.veiled"),
                        Loc.En("world.doomed"), Loc.En("world.cathartic"), Loc.En("world.chosen"), "Dark", Loc.En("world.collapsing"), Loc.En("world.primeval"), Loc.En("world.mystic")
                    };

                    var ideologicalReasonings = new Dictionary<string, List<string>>()
                    {
                        {"disease", new List<string>() {"restorebalance", "popcontrol", "revengesomething"}},
                        {"dominator", new List<string>() {"uniteorder", "enforceutopia", "endconflict"}},
                        {"purifier", new List<string>() {"startanew", "ultimatetranquility", "naturesupremacy", "eliminatecorruption"}},
                        {"killer", new List<string>() {"misguidedmercy", "freedomtodo", "notbelonging"}},
                        {"kidnapper", new List<string>() {"divinedeal", "createnewsociety", "harnesstalent"}},
                        {"corruptor", new List<string>() {"toppleorder", "spreadchaos", "newideology"}},
                        {"diplomancer", new List<string>() {"forfun", "personalhatred", "publicwrong"}},
                        {"inciter", new List<string>() {"forgestrongerworld", "profitconflict"}},
                        {"harvester", new List<string>() {"supremerule", "transcendmorality", "infinitewisdom"}}
                    };

                    if (LockedInThreat == "non-cataclysmic")
                    {
                        CalamityIdeologicalObsession = new List<string>() { "dominator", "killer", "kidnapper", "corruptor", "diplomancer", "inciter", "harvester" }[rnd.Next(7)]; //MAKE SURE WE CHANGE THIS BACK rnd.Next(0,9)
                    }
                    else if (LockedInThreat == "random")
                    {
                        CalamityIdeologicalObsession = new List<string>() { "disease", "dominator", "purifier", "killer", "kidnapper", "corruptor", "diplomancer", "inciter", "harvester" }[rnd.Next(9)]; //MAKE SURE WE CHANGE THIS BACK rnd.Next(0,9)
                    }
                    else
                    {
                        CalamityIdeologicalObsession = LockedInThreat;
                    }

                    if (ideologicalReasonings.ContainsKey(CalamityIdeologicalObsession))
                    {
                        var reasoningsList = ideologicalReasonings[CalamityIdeologicalObsession];
                        CalamityReasoning = reasoningsList[rnd.Next(reasoningsList.Count())]; // Select a random reasoning ID from the list
                    }

                    var codeNameThemes = new Dictionary<string, List<string>>
                    {
                        { "disease", new List<string> { Loc.En("world.plague"), Loc.En("world.corruption"), Loc.En("world.disaster") } },
                        { "dominator", new List<string> { Loc.En("world.tyrant"), Loc.En("world.overlord"), Loc.En("world.conqueror") } },
                        { "killer", new List<string> { Loc.En("world.exterminator"), Loc.En("world.assassin"), Loc.En("world.destroyer") } },
                        { "purifier", new List<string> { Loc.En("world.cleanser"), Loc.En("world.annihilator"), Loc.En("world.eradicator") } },
                        { "kidnapper", new List<string> { Loc.En("world.abductor"), Loc.En("world.snatcher"), Loc.En("world.harvester") } },
                        { "corruptor", new List<string> { Loc.En("world.defiler"), Loc.En("world.degrader"), Loc.En("world.influencer") } },
                        { "diplomancer", new List<string> { Loc.En("world.propagandist"), Loc.En("world.misinformer"), Loc.En("world.deceiver") } },
                        { "inciter", new List<string> { Loc.En("world.agitator"), Loc.En("world.provoker"), Loc.En("world.instigator"), Loc.En("world.accuser") } },
                        { "harvester", new List<string> { Loc.En("world.beacon"), "End", Loc.En("world.monolith") } }
                    };

                    Dictionary<string, string> motivationsExposition = new Dictionary<string, string>
                    {
                        {"restorebalance", Loc.En("world.after_discovering_the_terrible_imbalance_of")},
                        {"popcontrol", Loc.En("world.after_realizing_that_life_was_destroying")},
                        {"revengesomething", Loc.En("world.fueled_by_a_personal_vendetta_against")},
                        {"uniteorder", Loc.En("world.with_a_vision_to_unite_the")},
                        {"enforceutopia", Loc.En("world.driven_by_the_belief_in_creating")},
                        {"endconflict", Loc.En("world.seeking_to_end_all_conflicts_and")},
                        {"startanew", Loc.En("world.desiring_to_erase_the_past_and")},
                        {"ultimatetranquility", Loc.En("world.chasing_the_dream_of_ultimate_tranquility")},
                        {"naturesupremacy", Loc.En("world.believing_in_the_supremacy_of_nature")},
                        {"eliminatecorruption", Loc.En("world.determined_to_eliminate_corruption_and_purify")},
                        {"misguidedmercy", Loc.En("world.convinced_that_their_actions_are_a")},
                        {"freedomtodo", Loc.En("world.embracing_the_freedom_to_do_anything")},
                        {"notbelonging", Loc.En("world.feeling_an_intense_sense_of_not")},
                        {"divinedeal", Loc.En("world.believing_they_have_struck_a_divine")},
                        {"createnewsociety", Loc.En("world.with_the_ambition_to_create_a")},
                        {"harnesstalent", Loc.En("world.seeing_the_potential_to_harness_talent")},
                        {"toppleorder", Loc.En("world.intent_on_toppling_the_existing_order")},
                        {"spreadchaos", Loc.En("world.thriving_in_the_spread_of_chaos")},
                        {"newideology", Loc.En("world.promoting_a_new_ideology_believed_to")},
                        {"forfun", Loc.En("world.engaging_in_manipulation_and_deceit_for")},
                        {"personalhatred", Loc.En("world.driven_by_a_deep_seated_personal")},
                        {"publicwrong", Loc.En("world.seeking_justice_for_a_public_wrong")},
                        {"forgestrongerworld", Loc.En("world.believing_that_conflict_and_challenge_forge")},
                        {"profitconflict", Loc.En("world.seeing_opportunity_for_profit_in_the")},
                        {"supremerule", Loc.En("world.aspiring_to_supreme_rule_and_unchecked")},
                        {"transcendmorality", Loc.En("world.believing_themselves_above_the_constraints_of")},
                        {"infinitewisdom", Loc.En("world.convinced_of_their_own_infinite_wisdom")}
                    };

                    Dictionary<string, List<string>> motivationGoals = new Dictionary<string, List<string>>
                    {
                        { "disease", new List<string> { Loc.En("world.sought_to_flood_the_world_in"), Loc.En("world.aimed_to_unleash_a_devastating_epidemic"), Loc.En("world.planned_to_spread_a_lethal_contagion") } },
                        { "dominator", new List<string> { Loc.En("world.dreamed_of_ruling_with_an_iron"), Loc.En("world.sought_to_bring_all_under_their"), Loc.En("world.aimed_to_conquer_and_subjugate_the") } },
                        { "purifier", new List<string> { Loc.En("world.intended_to_cleanse_the_world_of"), Loc.En("world.sought_to_purge_the_island_of"), Loc.En("world.aimed_to_eradicate_all_that_existed") } },
                        { "killer", new List<string> { Loc.En("world.desired_to_destroy_all_life"), Loc.En("world.chose_to_execute_all_life"), Loc.En("world.sought_to_deliver_their_version_of") } },
                        { "kidnapper", new List<string> { Loc.En("world.planned_a_terrible_abduction_spree"), Loc.En("world.aimed_to_capture_those_of_value"), Loc.En("world.sought_to_steal_people_from_their") } },
                        { "corruptor", new List<string> { Loc.En("world.intended_to_undermine_the_very_fabric"), Loc.En("world.dreamed_of_spreading_chaos_to_rebuild"), Loc.En("world.sought_to_corrupt_those_he_deemed") } },
                        { "diplomancer", new List<string> { Loc.En("world.manipulated_the_world_for_their_personal"), Loc.En("world.sought_to_deceive_and_misinform_for"), Loc.En("world.aimed_to_twist_the_fabric_of") } },
                        { "inciter", new List<string> { Loc.En("world.fueled_the_flames_of_conflict_for"), Loc.En("world.sought_to_provoke_war_and_pain"), Loc.En("world.aimed_to_instigate_a_great_turmoil") } },
                        { "harvester", new List<string> { Loc.En("world.aspired_to_attain_ultimate_power"), Loc.En("world.dreamed_of_transcending_their_current_limitations"), Loc.En("world.sought_to_wield_supreme_unchallenged_magical") } }
                    };

                    string name = String.Concat(
                        FirstPartNames[rnd.Next(FirstPartNames.Count())],
                        SecondPartNames[rnd.Next(SecondPartNames.Count())],
                        " the ",
                        Adjectives[rnd.Next(Adjectives.Count())],
                        " ",
                        (codeNameThemes[CalamityIdeologicalObsession])[rnd.Next(codeNameThemes[CalamityIdeologicalObsession].Count())]
                    );

                    var eligibleCivilizations = Civilizations.Where(c => HumanoidRaces.Contains(c.PrimaryInhabitantRace)).ToList();
                    if (eligibleCivilizations.Count > 0)
                    {
                        var selectedCivilization = eligibleCivilizations[rnd.Next(eligibleCivilizations.Count)];
                        Calamity.Add(new Architect(
                            name,
                            Game1.Sexes[rnd.Next(2)],
                            HumanoidRaces[rnd.Next(HumanoidRaces.Count)],
                            rnd.Next(13, 34),
                            "calamity",
                            new EntityList<Object>(),
                            selectedCivilization.Capitol,
                            null,
                            null,
                            "",
                            10, true
                        ));

                        Calamity[0].Expertise = true;
                    }
                    Calamity[0].HomeLocation = Calamity[0].Location;
                    Calamity[0].InteractionLocation = Calamity[0].Location;
                    CalamityLore.Add(Calamity[0].Name + (" " + Loc.En("world.was_a") + " ") + Calamity[0].Race.Name + " from " + Calamity[0].HomeLocation.Name + ".");

                    Calamity[0].OppositionTags.Add("intruders");

                    Calamity[0].Strength = 12;
                    Calamity[0].Dexterity = 12;
                    Calamity[0].Agility = 12;
                    Calamity[0].Charisma = 12;
                    Calamity[0].Focus = 12;
                    Calamity[0].Creativity = 12;
                    Calamity[0].Endurance = 12;



                    List<string> expositions = new List<string>()
                    {
                        Loc.En("world.grew_up_in_a_broken_home"),
                        Loc.En("world.was_dealt_the_bad_card_of"),
                        Loc.En("world.lived_through_a_painful_parental_divorce"),
                        Loc.En("world.witnessed_injustice_and_corruption_from_a"),
                        Loc.En("world.felt_isolated_and_misunderstood_by_peers"),
                        Loc.En("world.experienced_betrayal_by_a_trusted_friend"),
                        Loc.En("world.suffered_from_chronic_poverty_and_lack"),
                        Loc.En("world.endured_bullying_and_discrimination"),
                        Loc.En("world.lost_loved_ones_to_a_senseless"),
                        Loc.En("world.faced_rejection_and_failure_repeatedly"),
                        Loc.En("world.had_dreams_and_aspirations_crushed_by"),
                        Loc.En("world.was_indoctrinated_with_radical_views_from"),
                        Loc.En("world.felt_powerless_in_the_face_of")
                    };

                    List<string> DeterminedExpositions = new List<string>();
                    for (int i = rnd.Next(2, 5); i != 0; i--)
                    {
                        int Index = rnd.Next(expositions.Count());
                        DeterminedExpositions.Add(expositions[Index]);
                        expositions.RemoveAt(Index);
                    }

                    CalamityLore.Add(Game1.Capitalize(Calamity[0].Pronoun + " " + Game1.FormatAndList(DeterminedExpositions) + "."));
                    CalamityLore.Add(motivationsExposition[CalamityReasoning] + " " + Calamity[0].Pronoun + " " + motivationGoals[CalamityIdeologicalObsession][rnd.Next(3)] + ".");

                    //find a spot to build a base

                    // in the calamity's wedge of the world, well out from the centre (WorldWedges.cs)
                    var strongholdSpot = WorldWedges.Stronghold(this);
                    bool FoundSpot = false;
                    while (!FoundSpot)
                    {
                        int X = strongholdSpot?.X ?? rnd.Next(Width);
                        int Z = strongholdSpot?.Z ?? rnd.Next(Length);
                        strongholdSpot = null;   // (taken after all? then a random spot as before)
                        if (WorldMap[X + Z * Width].Biome != "ocean" && WorldMap[X + Z * Width].Biome != "void" && WorldMap[X + Z * Width].Location == null)
                        {
                            FoundSpot = true;
                            LairSpots ??= new Dictionary<int, (int X, int Z)>();
                            LairSpots[Calamity[0].ID] = (X, Z);
                            LocationBuilderPacket l = new LocationBuilderPacket(Calamity[0], X, Z, "stronghold", GetRace(""), 0, 0, Calamity[0].HomeLocation.HomeCivilization, new EntityList<Object>(), null, "none");
                            LocationBuilderPackets.Add(l);
                            foreach (string s in CalamityLore)
                            {
                                HistoricalEvents.Add(new Event($"{Date} {s}", WorldMap[X + Z * Width], new EntityList<Entity>() { Calamity[0] }));
                            }
                            HistoricalEvents.Add(new Event(Loc.En("world.calamity_has_risen_is_upon_you", ("date", Date), ("calamity", Calamity[0].Name)), WorldMap[X + Z * Width], new EntityList<Entity>() { Calamity[0] }));
                        }
                    }

                    Calamity[0].IsCalamity = true;
                    Calamity[0].Level = 10;
                    Calamity[0].UpdateProficienciesToCurrentLevel();

                    //set some important vars

                    if (CalamityIdeologicalObsession == "disease")
                    {
                        Calamity[0].BlightManipulated = Blights[rnd.Next(Blights.Count())];

                        if (Calamity[0].BlightManipulated.FoundingYear > Cycle / 290304000)
                        {
                            Calamity[0].BlightManipulated.FoundingYear = (int)(Math.Round(Cycle / 290304000));
                            Calamity[0].BlightManipulated.Spawned = true;

                            HistoricalEvents.Add(new Event(Loc.En("world.unleashed_in", ("date", Date), ("calamity", Calamity[0].Name), ("blightManipulated", Calamity[0].BlightManipulated), ("location", Calamity[0].Location)), Calamity[0].Location.Region, new EntityList<Entity>() { Calamity[0], Calamity[0].BlightManipulated, Calamity[0].Location }));
                            Calamity[0].Location.Region.Blight = Calamity[0].BlightManipulated;
                            BlightedRegions.Add(Calamity[0].Location.Region);
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.began_assisting_the_spread_of_in", ("date", Date), ("calamity", Calamity[0].Name), ("blightManipulated", Calamity[0].BlightManipulated), ("location", Calamity[0].Location)), Calamity[0].Location.Region, new EntityList<Entity>() { Calamity[0], Calamity[0].BlightManipulated, Calamity[0].Location }));
                            Calamity[0].Location.Region.Blight = Calamity[0].BlightManipulated;
                            BlightedRegions.Add(Calamity[0].Location.Region);
                        }
                    }


                    //leave society

                    Calamity[0].Contacts.Clear();

                }


                //THE CALAMITY IS UPON YOU. WHAT IS IT DOING?

                GenProfile.Mark("calamity recruiting/actions");
                if (Calamity != null)
                {
                    EntityList<Architect> CalamitiesToAdd = new EntityList<Architect>();

                    foreach (Architect Calamitizer in Calamity)
                    {
                        //age

                        Calamitizer.TerminalAge = 999999;

                        Calamitizer.CalamityAge += (1.0 / 12.0);

                        //recruit peoples


                        // recruit peoples

                        if (Calamitizer.CalamityAge >= Calamitizer.CalamitySpawnTime && Calamitizer.Level >= 4 && Calamitizer.IsAlive && !Calamitizer.Bound)   // recruits once free
                        {
                            Calamitizer.CalamitySpawnTime = 2140000000; // Prevent future spawns

                            int Count = 0;
                            List<string> Types = new List<string>();

                            // determine Count and Types based on Calamitizer.Level
                            int lo = 1, hi = 2;


                            // A recruiter's rank is its lair level (10 calamity, 8 monument, 6 fortress, 4 tower). Ranks are always even;
                            // the snap only guards against a level changed by something else
                            int tier = Math.Clamp((Calamitizer.Level - 2) / 2 * 2, 2, 8);
                            switch (tier)
                            {
                                case 8:
                                    lo = 4 - SizeMod; hi = 7 - SizeMod; // Adjusts for world size
                                    Types.AddRange(new[] { "archbard", "archluminary", "archartificer", "archduelist", "warlock", "sorcerer", "elemental", "hypernexus", "icosidodecahedron", "shadeheart", "necromancer", "spatiomancer", "perceptomancer", "conjumancer", "fractalmancer" });
                                    break;
                                case 6:
                                    lo = 3 - SizeMod; hi = 6 - SizeMod; // Adjusts for world size
                                    Types.AddRange(new[] { "necromancer", "spatiomancer", "perceptomancer", "conjumancer", "fractalmancer", "embezzler", "beast", "knight", "thief", "archmage", "beastmaster", "duelist", "luminary", "artificer", "bard", "mage", Loc.En("architect.large_beast"), "spy", "diplomancer" });
                                    break;

                                case 4:
                                    lo = 2; hi = 4;
                                    Types.AddRange(new List<string> { "scout", "animal", "hunter", "mercenary", "magician", "embezzler", "beast", "knight", "thief", "duelist", "luminary", "artificer", "bard", "mage", Loc.En("architect.large_beast"), "spy", "diplomancer" });
                                    break;
                                case 2:
                                    lo = 1; hi = 3;   // 1-2 keeps a tower
                                    Types.AddRange(new List<string> { "scout", "animal", "hunter", "mercenary", "embezzler", "beast", "knight", "thief", "magician" });
                                    break;
                            }

                            lo = Math.Max(1, lo); hi = Math.Max(lo + 1, hi);

                            // normalized branching
                            double target = (lo + hi - 1) / 2.0 * Calamitizer.CalamityRecruitScale;
                            if (tier == 2)
                            {
                                target *= Math.Min(1.0, LandFraction / TypicalLandFraction); // keeps: normalized by land
                            }
                            double spread = (hi - 1 - lo) / 2.0;
                            Count = Math.Max(1, (int)Math.Round(target + (rnd.NextDouble() * 2 - 1) * spread));
                            double childScale = target / Count;

                            List<string> SearchTheWorldTypes = new List<string> { "archartificer", "archbard", "archluminary", "archmage", "artificer", "bard", "luminary", "mage", "sorcerer", "warlock" };
                            List<string> CreateYourOwnTypes = new List<string> { "animal", "beast", "beastmaster", "conjumancer", "diplomancer", "duelist", "elemental", "embezzler", "fractalmancer", "hunter", "knight", Loc.En("architect.large_beast"), "magician", "mercenary", "necromancer", "perceptomancer", "scout", "spatiomancer", "spy", "thief", "archduelist" };

                            for (int i = Count; i != 0; i--)
                            {
                                Architect FoundGuy = null;
                                bool foundInWorld = false;
                                string ChosenType = Types[rnd.Next(Types.Count)];

                                if (SearchTheWorldTypes.Contains(ChosenType))
                                {
                                    // Try to find an existing architect of the chosen type
                                    int searchAttempts = 3;

                                    while (searchAttempts > 0 && !foundInWorld)
                                    {
                                        bool Breaking = false;

                                        foreach (Location l in AllLocations)
                                        {
                                            foreach (District d in l.Districts)
                                            {
                                                foreach (Architect a in d.DistrictArchitects)
                                                {
                                                    if (a.Profession == ChosenType && !Calamity.Contains(a))
                                                    {
                                                        FoundGuy = a;
                                                        d.DistrictArchitects.Remove(a);
                                                        a.Level = Calamitizer.Level - 2;
                                                        a.UpdateProficienciesToCurrentLevel();
                                                        Breaking = true;
                                                        foundInWorld = true;
                                                        break;
                                                    }
                                                }
                                                if (Breaking)
                                                {
                                                    break;
                                                }
                                            }
                                            if (Breaking)
                                            {
                                                break;
                                            }
                                        }

                                        searchAttempts--;
                                    }
                                }

                                if (!foundInWorld)
                                {
                                    // If not found, create a new architect from CreateYourOwnTypes
                                    List<string> filteredCreateYourOwnTypes = Types.Intersect(CreateYourOwnTypes).ToList();

                                    if (filteredCreateYourOwnTypes.Count == 0)
                                    {
                                        // Default to any CreateYourOwnType if none match the Types list
                                        filteredCreateYourOwnTypes = CreateYourOwnTypes;
                                    }

                                    ChosenType = filteredCreateYourOwnTypes[rnd.Next(filteredCreateYourOwnTypes.Count)];

                                    Race R = null;
                                    if (ChosenType == "animal" || ChosenType == "beast" || ChosenType == Loc.En("architect.large_beast"))
                                    {
                                        R = WildRaces[rnd.Next(WildRaces.Count)];
                                    }
                                    else if (ChosenType == "elemental")
                                    {
                                        R = ConstructRaces[rnd.Next(ConstructRaces.Count)];
                                    }

                                    FoundGuy = new Architect("", Game1.Sexes[rnd.Next(Game1.Sexes.Count)], R ?? HumanoidRaces[rnd.Next(HumanoidRaces.Count)], rnd.Next(10, 80), ChosenType, new EntityList<Object>(), null, null, null, "", Calamitizer.Level - 2, true);
                                    FoundGuy.Name = GenerateUniqueArchitectName(FoundGuy);
                                }
                                if (FoundGuy != null)
                                {
                                    FoundGuy.Level = tier;   // one rank below the recruiter
                                    FoundGuy.UpdateProficienciesToCurrentLevel();
                                    string Type = tier switch { 8 => "monument", 6 => "fortress", 4 => "tower", _ => "keep" };

                                    if (Calamitizer.BlightManipulated != null)
                                    {
                                        FoundGuy.BlightManipulated = Calamitizer.BlightManipulated;
                                    }

                                    // around the recruiter's own lair
                                    var (X, Z) = WorldWedges.Lair(this, tier, LairSpotOf(Calamitizer));
                                    LairSpots ??= new Dictionary<int, (int X, int Z)>();
                                    LairSpots[FoundGuy.ID] = (X, Z);

                                    FoundGuy.Inventory.AddRange(LootTableMachine(Loc.En("lair_succession.bosstreasure") + Math.Round((double)(FoundGuy.Level / 2), MidpointRounding.ToPositiveInfinity), true, FoundGuy));

                                    FoundGuy.AssignSpells();

                                    FoundGuy.Master = Calamitizer;
                                    FoundGuy.CalamityRecruitScale = childScale;


                                    //temporarily assign your location to your master's location
                                    FoundGuy.Location = Calamitizer.Location;
                                    FoundGuy.HomeLocation = Calamitizer.HomeLocation;


                                    List<string> Relations = new List<string>
            {
                "vanguard",
                "emissary",
                "disciple",
                "informant",
                "conspirator",
                "spy",
                "supplier",
                "strategist",
                Loc.En("world.guardian"),
                "harbinger",
                "mediator",
                "ally",
                "scout",
                "representative",
                "protector",
                "mentor",
                "liaison",
                "ambassador",
                "negotiator",
                "steward",
                "herald"
            };

                                    FoundGuy.MasterRelation = Relations[rnd.Next(Relations.Count)];

                                    // the lair's hoard: real treasures plundered from notables nearby (Homes.Plunder), then loot
                                    var hoard = new EntityList<Object>(Homes.Plunder(FoundGuy, X, Z, FoundGuy.Level >= 6 ? 3 : FoundGuy.Level >= 4 ? 2 : 1));
                                    hoard.AddRange(LootTableMachine(Loc.En("lair_succession.bosstreasure") + Math.Round((double)(FoundGuy.Level / 2), MidpointRounding.ToPositiveInfinity), false, null));
                                    LocationBuilderPacket l = new LocationBuilderPacket(FoundGuy, X, Z, Type, GetRace(""), 0, 0, Civilizations[rnd.Next(Civilizations.Count)], hoard, AllLocations[rnd.Next(AllLocations.Count)], "none");
                                    LocationBuilderPackets.Add(l);

                                    FoundGuy.Strength = Math.Max(FoundGuy.Strength, FoundGuy.Level - 1);
                                    FoundGuy.Dexterity = Math.Max(FoundGuy.Dexterity, FoundGuy.Level - 1);
                                    FoundGuy.Agility = Math.Max(FoundGuy.Agility, FoundGuy.Level - 1);
                                    FoundGuy.Endurance = Math.Max(FoundGuy.Endurance, FoundGuy.Level - 1);
                                    FoundGuy.Creativity = Math.Max(FoundGuy.Creativity, FoundGuy.Level - 1);
                                    FoundGuy.Charisma = Math.Max(FoundGuy.Charisma, FoundGuy.Level - 1);
                                    FoundGuy.Focus = Math.Max(FoundGuy.Focus, FoundGuy.Level - 1);

                                    FoundGuy.IsCalamity = true;

                                    HistoricalEvents.Add(new Event(Loc.En("world.recruited_as_a_to_serve_and", ("date", Date), ("calamitizer", Calamitizer.Name), ("foundGuy", FoundGuy.Name), ("masterRelation", FoundGuy.MasterRelation), ("objectivePronoun", Calamitizer.ObjectivePronoun), ("calamity", Calamity[0].Name)), FoundGuy.Location != null ? FoundGuy.Location.Region : Calamitizer.HomeLocation.Region, new EntityList<Entity>() { Calamitizer, FoundGuy, Calamity[0] }));

                                    FoundGuy.Contacts.Clear();
                                    Calamitizer.Contacts.Add(FoundGuy);
                                    FoundGuy.Contacts.Add(Calamitizer);

                                    CalamitiesToAdd.Add(FoundGuy);
                                }
                            }
                        }

                        // do actions

                        if (rnd.Next(Math.Max(1, 30 - (Calamitizer.Level * 2)) * MonthToDayConstant) == 0 && Calamitizer.IsAlive && !Calamitizer.Bound)
                        {
                            // A focus that vanished
                            if (Calamitizer.InteractionLocation == null || !AllLocations.Contains(Calamitizer.InteractionLocation))
                            {
                                Calamitizer.InteractionLocation = Calamitizer.HomeLocation ?? Calamitizer.Location ?? AllLocations.FirstOrDefault();
                            }

                            // determine whether you want to move

                            if (rnd.Next(10 * MonthToDayConstant) == 1 ||
    (CalamityIdeologicalObsession == "killer" && Calamitizer.InteractionLocation.TruePopulation() == 0) ||
    (CalamityIdeologicalObsession == "dominator" && Calamitizer.InteractionLocation.Government is Architect a && a.IsCalamity))
                            {
                                int tries = 10;
                                int radius = 10;

                                while (tries > 0)
                                {
                                    List<Location> validLocations = new List<Location>();

                                    for (int x = -radius; x <= radius; x++)
                                    {
                                        for (int z = -radius; z <= radius; z++)
                                        {
                                            int newX = Calamitizer.InteractionLocation.X + x;
                                            int newZ = Calamitizer.InteractionLocation.Z + z;

                                            if (newX < 0 || newX >= Width || newZ < 0 || newZ >= Length)
                                            {
                                                continue;
                                            }

                                            var region = WorldMap[newX + newZ * Width];
                                            if (region.Location != null && SettlementTypes.Contains(region.Location.Type) && Calamitizer.InteractionLocation != region.Location && !(CalamityIdeologicalObsession == "dominator" && region.Location.Government is Architect A && A.IsCalamity))
                                            {
                                                validLocations.Add(region.Location);
                                            }
                                        }
                                    }

                                    if (validLocations.Count > 0)
                                    {
                                        Location chosen = validLocations[rnd.Next(validLocations.Count)];
                                        HistoricalEvents.Add(new Event(Loc.En("world.shifted_their_focus_to", ("date", Date), ("calamitizer", Calamitizer.Name), ("chosen", chosen.Name)), chosen.Region, new EntityList<Entity>() { Calamitizer, chosen }));
                                        Calamitizer.InteractionLocation = chosen;
                                        tries = 0; // Stop trying
                                    }
                                    else
                                    {
                                        tries--;
                                        radius++;
                                    }
                                }
                            }

                            else if (!CalamityStructures.Contains(Calamitizer.InteractionLocation.Type) && Calamitizer.InteractionLocation != null)
                            {
                                // inflict pain and suffering

                                District ChosenDistrict = Calamitizer.InteractionLocation.Districts[rnd.Next(Calamitizer.InteractionLocation.Districts.Count())];

                                // 1 in 15 chance to override obsession with a random one from four key types
                                string actualObsession = CalamityIdeologicalObsession;
                                if (rnd.Next(15) == 0)
                                {
                                    string[] overrideObsession = new[] { "corruptor", "kidnapper", "killer", "dominator" };
                                    actualObsession = overrideObsession[rnd.Next(overrideObsession.Length)];
                                }


                                if (ChosenDistrict.Population() > 0)
                                {
                                    // Use InitiateAction for spreading disease
                                    if (actualObsession == "disease")
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "spreaddisease", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                    // Use InitiateAction for taking over
                                    else if (actualObsession == "dominator")
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "takeover", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                    // Use InitiateAction for killing
                                    else if (actualObsession == "killer" && rnd.Next(6) == 1)
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "killassorted", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                    // Use InitiateAction for kidnapping
                                    else if (actualObsession == "kidnapper" && rnd.Next(5) == 1)   // was 1 in 2
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "kidnapassorted", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                    // Use InitiateAction for corrupting
                                    else if (actualObsession == "corruptor" && ChosenDistrict.DistrictArchitects.Count > 0)
                                    {
                                        Architect targetArchitect = ChosenDistrict.DistrictArchitects.GetRandomItem();

                                        if (targetArchitect.IsCalamity == false)
                                        {
                                            WorldActionInitiator.InitiateAction(Game1.GameWorld, "corrupt", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict, targetArchitect }, false);
                                        }

                                    }

                                    // Use InitiateAction for diplomacy
                                    else if (actualObsession == "diplomancer" && ChosenDistrict.DistrictArchitects.Count > 0)
                                    {
                                        Architect targetArchitect = ChosenDistrict.DistrictArchitects.GetRandomItem();
                                        if (targetArchitect.IsCalamity == false)
                                        {
                                            WorldActionInitiator.InitiateAction(Game1.GameWorld, "diplomance", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict, targetArchitect }, false);
                                        }
                                    }

                                    // Use InitiateAction for inciting violence
                                    else if (actualObsession == "inciter")
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "incite", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                    // Use InitiateAction for harvesting energy
                                    else if (actualObsession == "harvester")
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "harvest", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                    // Handle rupturing the area
                                    else if (actualObsession == "purifier")
                                    {
                                        WorldActionInitiator.InitiateAction(Game1.GameWorld, "rupture", Calamitizer, new EntityList<Entity> { Calamitizer.InteractionLocation, ChosenDistrict }, false);
                                    }
                                }
                            }

                        }
                    }

                    foreach (Architect a in CalamitiesToAdd)
                    {
                        if (!a.OppositionTags.Contains("intruders"))
                        {
                            a.OppositionTags.Add("intruders");
                        }

                        Calamity.Add(a);
                        a.Expertise = true;

                        if (Hireables.Contains(a))
                        {
                            Hireables.Remove(a);
                        }
                    }
                }


                //drop consoles in year 97


                // once a year, every town's big houses find their owners and heirs (Homes.cs)
                GenProfile.Mark("homes");
                if (Year != LastHomesYear)
                {
                    LastHomesYear = Year;
                    foreach (var hl in AllLocations.ToList()) Homes.Assign(hl);
                    Relations.Yearly();   // mentors, rivals, debts coming due (Relations.cs)
                    Rebuild.Yearly(Date);   // burned buildings in living towns rebuilt
                }
                Pirates.Daily(this);   // pirate units on the water near each cove

                GenProfile.Mark("consoles");
                if (Year >= 97 && !ConsolesDropped)
                {
                    int Consoles = rnd.Next(32, 65);

                    HistoricalEvents.Add(new Event(Loc.En("world.mysterious_consoles_dropped_to_the_earth", ("date", Date), ("consoles", Consoles), ("toWords", Humanizer.NumberToWordsExtension.ToWords(rnd.Next(1, 7)))), null, new EntityList<Entity>() { }));

                    for (int i = 0; i < Consoles; i++)
                    {
                        Object o = new Object("", "console", new EntityList<Material>() { Archaeon }, false, false, null, null, 9999999, false, null, null, null, false);

                        o.Name = GenerateUniqueName("1W1s", o, rnd);

                        // never at the calamity's great bases
                        var dropSpots = AllLocations.Where(x => x.Type != "fortress" && x.Type != "monument" && x.Type != "stronghold").ToList();
                        Location l = dropSpots.Count > 0 ? dropSpots[rnd.Next(dropSpots.Count)] : AllLocations[rnd.Next(AllLocations.Count)];

                        l.Districts[0].DistrictMap[rnd.Next(49)].Objects.Add(o);

                        o.ConsoleDropLocation = l;

                        o.UpdateNames(true, null, false);

                        QuestConsoles.Add(o);
                    }

                    ConsolesDropped = true;
                }

                //lets do letters

                GenProfile.Mark("letters/messengers");
                if (rnd.Next(1, 50 * MonthToDayConstant) == 1)
                {
                    Architect msg = null;

                    foreach (Architect a in AllHistoricalArchitects)
                    {
                        if (a.Group == null && !Calamity.Contains(a) && !a.Incapacitated)
                        {
                            msg = a;
                        }
                    }

                    if (msg != null)
                    {
                        if (rnd.Next(2) == 1)
                        {
                            UndergroundMessengers.Add(msg);
                            HistoricalEvents.Add(new Event(Loc.En("world.became_an_underground_messenger_and_began", ("date", Date), ("msg", msg.Name)), (msg.Location != null ? msg.Location : (msg.HomeLocation != null ? msg.HomeLocation : AllLocations[rnd.Next(AllLocations.Count)])).Region, new EntityList<Entity>() { msg }));
                        }
                        else
                        {
                            RegularMessengers.Add(msg);
                            HistoricalEvents.Add(new Event(Loc.En("world.became_a_regular_messenger_and_began", ("date", Date), ("msg", msg.Name)), (msg.Location != null ? msg.Location : (msg.HomeLocation != null ? msg.HomeLocation : AllLocations[rnd.Next(AllLocations.Count)])).Region, new EntityList<Entity>() { msg }));
                        }
                    }
                }

                //start delivering letters


                RegularMessengers.RemoveWhere(a => a.Incapacitated == false);
                UndergroundMessengers.RemoveWhere(a => a.IsAlive == false);



                List<(EntityList<Letter> Letters, EntityList<Architect> Messengers, string MessengerType)> messengerGroups = new()
{
    (RegularLetters, RegularMessengers, "regular"),
    (UndergroundLetters, UndergroundMessengers, "underground")
};

                foreach (var (Letters, Messengers, MessengerType) in messengerGroups)
                {
                    foreach (Architect Messenger in Messengers)
                    {
                        if (rnd.Next(1, 330 * MonthToDayConstant) == 1 && Letters.Count > 0 && !Messenger.Incapacitated)
                        {
                            // determine how many letters to retrieve
                            int letterCount = rnd.Next(1, Math.Min(5, Letters.Count) + 1); // Pick up to 5 letters if available
                            List<Letter> selectedLetters = Letters.Take(letterCount).ToList();
                            Letters.RemoveRange(0, letterCount);

                            // Prepare lists for historical event details
                            List<string> senders = new();
                            List<string> recipients = new();

                            foreach (Letter letter in selectedLetters)
                            {
                                // Add to historical event details
                                senders.Add(letter.Author.Name);
                                recipients.Add(letter.Recipient.Name);

                                // Find the location or home location of the recipient
                                Location targetLocation = letter.Recipient is Architect architectRecipient
                                    ? architectRecipient.Location ?? architectRecipient.HomeLocation
                                    : null;

                                letter.Recipient.LettersReceived++;

                                // Create the object for the letter
                                Object o = new Object(
                                Loc.En("world.letter_to", ("recipient", letter.Recipient.Name), ("toRoman", ToRoman(letter.Recipient.LettersReceived))),
                                "scroll",
                                new EntityList<Material>() { Cloths[rnd.Next(Cloths.Count)] },
                                letter.Author
                            );


                                // Set the letter content to the object Set the letter content to the object
                                o.LetterContent = letter;

                                // Try to store the object in a structure
                                bool stored = false;

                                if (targetLocation != null && rnd.Next(1, 11) != 1 && targetLocation.AllStructures.Count > 0)
                                {
                                    var eligibleStructures = targetLocation.AllStructures
                                        .Where(s => s.Type != "house" && s.Type != "big house" && s.Type != "scum" && s.Type != "scaffold")
                                        .ToList();

                                    if (eligibleStructures.Count > 0)
                                    {
                                        var structure = eligibleStructures[rnd.Next(eligibleStructures.Count)];
                                        structure.HistoricalObjects.Add(o);
                                        stored = true;
                                    }
                                }

                                // Fallback: store in recipient's inventory if not stored already
                                if (!stored)
                                {
                                    EntityList<Object> recipientInventory = null;

                                    if (letter.Recipient is Architect recipientArchitect)
                                    {
                                        recipientInventory = recipientArchitect.Inventory;
                                    }
                                    else if (letter.Recipient is Group recipientGroup)
                                    {
                                        recipientInventory = recipientGroup.Leader.Inventory;
                                    }
                                    else if (letter.Recipient is Faction recipientFaction)
                                    {
                                        var randomSatelliteGroup = recipientFaction.SatelliteGroups[rnd.Next(recipientFaction.SatelliteGroups.Count)];
                                        recipientInventory = randomSatelliteGroup.Leader.Inventory;
                                    }

                                    recipientInventory?.Add(o);
                                }

                            }

                            senders = senders.Distinct().ToList();
                            recipients = recipients.Distinct().ToList();

                            // Create historical event
                            string sendersSample = string.Join(", ", senders.Take(3)) + (senders.Count > 3 ? Loc.En("world.and_others") : "");
                            string recipientsSample = string.Join(", ", recipients.Take(3)) + (recipients.Count > 3 ? Loc.En("world.and_others") : "");
                            HistoricalEvents.Add(new Event(
                                (Loc.En("world.an_messenger_delivered_letters", ("date", Date), ("messenger", Messenger.Name), ("messengerType", MessengerType), ("letterCount", letterCount)) + " ") +
                                Loc.En("world.notable_senders_included_while_notable_recipients", ("sendersSample", sendersSample), ("recipientsSample", recipientsSample)),
                                Messenger.Location?.Region ?? (Messenger.HomeLocation?.Region ?? AllLocations[rnd.Next(AllLocations.Count)].Region),
                                new EntityList<Entity>() { Messenger }
                            ));
                        }
                    }
                }



                //quests


                //pick a random location

                GenProfile.Mark("quests");
                // a wave of side quests is queued, then made one a step
                if (rnd.Next((20 + AllQuests.Count) * MonthToDayConstant) == 1 && AllowSideQuests && Year > 50)
                {
                    QuestsQueued += rnd.Next(24);
                }
                if (QuestsQueued > 0)
                {
                    QuestsQueued--;
                    for (int i = 0; i < 1; i++)
                    {
                        // a story the world itself holds (Quests/QuestGen.cs); nothing fits = no quest
                        Quest q = Lightrealm.Quests.QuestGen.TryMake(this);

                        if (q != null && !q.Failed)
                        {
                            SuccessfulQuests++;
                            AllQuests.Add(q);
                        }
                        else
                        {
                            FailedQuests++;
                        }
                    }
                }

                GenProfile.Mark("quests obsolete check");
                //test if quests are obsolete



                using (Lightrealm.Quests.QuestLocate.Batch())   // (only looking: one index of where things are)
                for (int i = 0; i < AllQuests.Count;)
                {


                    Quest q = AllQuests[i];
                    long tq = GenProfile.Stamp();
                    var obsoleteResult = q.Obsolete();
                    GenProfile.Detail(q.Plan != null ? "obsolete (plot quest, " + (q.Plan.State ?? "") + ")" : "obsolete (old quest)", tq);
                    if (obsoleteResult.Item1)
                    {
                        q.Dissolve(obsoleteResult.Item2);
                        Lightrealm.Quests.QuestLocate.Invalidate();   // (dissolving can move things)
                        // don't increment i
                    }
                    else
                    {
                        i++; // only move forward if nothing was removed
                    }

                }



                GenProfile.Mark("civilizations 1");
                foreach (Civilization c in Civilizations)
                {
                    //abdicate if dead lul

                    if (c.Alpha != null && c.Alpha.IsAlive == false)
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.s_death_led_to_put_a", ("date", Date), ("alpha", c.Alpha.Name), ("c", c.Name)), c.Capitol.Region, new EntityList<Entity>() { c.Alpha, c }));

                        c.Alpha = null;
                    }

                    if (HumanoidRaces.Contains(c.PrimaryInhabitantRace))
                    {
                        c.CyclesTillElection -= (int)Math.Round(864000 * Days);
                        if ((c.Alpha == null || c.CyclesTillElection < 0) && c.Citizens.Count() > 0)
                        {
                            int highestReputation = int.MinValue;
                            List<Architect> topCandidates = new();

                            foreach (var citizen in c.Citizens)
                            {
                                if (citizen.Incapacitated || citizen.Profession == "trader" || citizen.Location == null || !SettlementTypes.Contains(citizen.Location.Type))
                                {
                                    continue;
                                }

                                if (citizen.Reputation > highestReputation)
                                {
                                    highestReputation = citizen.Reputation;
                                    topCandidates.Clear();
                                    topCandidates.Add(citizen);
                                }
                                else if (citizen.Reputation == highestReputation)
                                {
                                    topCandidates.Add(citizen);
                                }
                            }

                            Architect selectedAlpha = topCandidates.Count > 0 ? topCandidates[rnd.Next(topCandidates.Count)] : null;


                            if (selectedAlpha != null)
                            {
                                Architect OldAlpha = c.Alpha;
                                if (OldAlpha != null)
                                {
                                    OldAlpha.Profession = "prestiged";
                                }
                                c.Alpha = selectedAlpha;

                                if (OldAlpha != selectedAlpha)
                                {
                                    if (OldAlpha != null)
                                    {
                                        HistoricalEvents.Add(new Event(Loc.En("world.ended_their_service_as_the_alpha", ("date", Date), ("oldAlpha", OldAlpha.Name), ("c", c.Name)), c.Capitol.Region, new EntityList<Entity>() { OldAlpha, c }));
                                    }


                                    HistoricalEvents.Add(new Event(Loc.En("world.the_civilization_of_elected_a_new", ("date", Date), ("c", c.Name), ("alpha", c.Alpha.Name)), c.Capitol.Region, new EntityList<Entity>() { c, c.Alpha }));


                                    if (RegularMessengers.Contains(c.Alpha))
                                    {
                                        RegularMessengers.Remove(c.Alpha);
                                        HistoricalEvents.Add(new Event(Loc.En("world.ceased_their_messaging_work", ("date", Date), ("alpha", c.Alpha.Name)), c.Capitol.Region, new EntityList<Entity>() { c }));
                                    }

                                    if (UndergroundMessengers.Contains(c.Alpha))
                                    {
                                        UndergroundMessengers.Remove(c.Alpha);
                                        HistoricalEvents.Add(new Event(Loc.En("world.ceased_their_messaging_work", ("date", Date), ("alpha", c.Alpha.Name)), c.Capitol.Region, new EntityList<Entity>() { c }));
                                    }



                                    c.Alpha.Profession = "alpha";

                                    if (c.Alpha.Location != c.Capitol)
                                    {
                                        c.Alpha.NextMigrationLocation = c.Capitol;
                                        c.Alpha.MigrationReason = (Loc.En("world.i_am_the_alpha_of") + " ") + c.Name + (Loc.En("world.and_i_am_traveling_to_its") + " ") + c.Capitol.Name + ".";
                                    }
                                }

                                c.CyclesTillElection = c.ElectionFrequency;
                            }
                        }
                    }
                }


                //summon blight

                GenProfile.Mark("blights");
                foreach (Blight b in Blights)
                {
                    if (!b.Spawned && Cycle > (double)((double)b.FoundingYear * (double)290304000))
                    {
                        while (!b.Spawned)
                        {
                            // 35% chance to try spawning at a spire
                            if (rnd.Next(1, 101) <= 35)
                            {
                                for (int x = 0; x < Width; x++)
                                {
                                    for (int z = 0; z < Length; z++)
                                    {
                                        // Check for spire and suitable conditions
                                        if (WorldMap[x + z * Width].Biome != "void" &&
                                            WorldMap[x + z * Width].Biome != "ocean" &&
                                            WorldMap[x + z * Width].Location != null &&
                                            WorldMap[x + z * Width].Location.Type == "spire" &&
                                            WorldMap[x + z * Width].Location.Government != null)
                                        {
                                            b.Spawned = true;
                                            WorldMap[x + z * Width].Blight = b;
                                            BlightedRegions.Add(WorldMap[x + z * Width]);

                                            var relevantEntities = new EntityList<Entity>() { WorldMap[x + z * Width].Location.Government, b, WorldMap[x + z * Width].Location };

                                            if (((Architect)(WorldMap[x + z * Width].Location.Government)).Profession == "sorcerer")
                                            {
                                                relevantEntities.Add(LightDeity);
                                                HistoricalEvents.Add(new Event(Loc.En("world.sorcerer_of_blessed_the_land_with", ("date", Date), ("government", WorldMap[x + z * Width].Location.Government.Name), ("lightDeity", LightDeity.Name), ("b", b.Name), ("location", WorldMap[x + z * Width].Location.Name)), WorldMap[x + z * Width], relevantEntities));
                                            }
                                            else
                                            {
                                                relevantEntities.Add(DarkDeity);
                                                HistoricalEvents.Add(new Event(Loc.En("world.warlock_of_cursed_the_land_with", ("date", Date), ("government", WorldMap[x + z * Width].Location.Government.Name), ("darkDeity", DarkDeity.Name), ("b", b.Name), ("location", WorldMap[x + z * Width].Location.Name)), WorldMap[x + z * Width], relevantEntities));
                                            }
                                            break;
                                        }
                                    }
                                    if (b.Spawned)
                                    {
                                        break;
                                    }
                                }
                            }

                            // If not spawned at a spire, default to random location
                            if (!b.Spawned)
                            {
                                int SpawnTryX = rnd.Next(Width);
                                int SpawnTryZ = rnd.Next(Length);

                                // Existing logic for spawning at a random location
                                if (WorldMap[SpawnTryX + SpawnTryZ * Width].Biome != "void" &&
                                    WorldMap[SpawnTryX + SpawnTryZ * Width].Biome != "ocean")
                                {
                                    b.Spawned = true;
                                    WorldMap[SpawnTryX + SpawnTryZ * Width].Blight = b;
                                    BlightedRegions.Add(WorldMap[SpawnTryX + SpawnTryZ * Width]);

                                    // Keep history logic just in case it just so happens to start there.
                                    var relevantEntities = new EntityList<Entity>() { b };

                                    if (WorldMap[SpawnTryX + SpawnTryZ * Width].Location != null)
                                    {
                                        relevantEntities.Add(WorldMap[SpawnTryX + SpawnTryZ * Width].Location);

                                        if (WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Type == "spire")
                                        {
                                            relevantEntities.Add(WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Government);

                                            if (((Architect)(WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Government)).Profession == "sorcerer")
                                            {
                                                relevantEntities.Add(LightDeity);
                                                HistoricalEvents.Add(new Event(Loc.En("world.sorcerer_of_blessed_the_land_with", ("date", Date), ("government", WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Government.Name), ("lightDeity", LightDeity.Name), ("b", b.Name), ("location", WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Name)), WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Region, relevantEntities));
                                            }
                                            else
                                            {
                                                relevantEntities.Add(DarkDeity);
                                                HistoricalEvents.Add(new Event(Loc.En("world.warlock_of_cursed_the_land_with_2", ("date", Date), ("government", WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Government.Name), ("darkDeity", DarkDeity.Name), ("b", b.Name), ("location", WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Name)), WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Region, relevantEntities));
                                            }
                                        }
                                        else
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.something_began_to_spread_in_corrupting", ("date", Date), ("location", WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Name), ("b", b.Name)), WorldMap[SpawnTryX + SpawnTryZ * Width].Location.Region, relevantEntities));
                                        }
                                    }
                                    else
                                    {
                                        HistoricalEvents.Add(new Event(Loc.En("world.a_terrible_force_of_nature_brought", ("date", Date), ("b", b.Name)), WorldMap[SpawnTryX + SpawnTryZ * Width], relevantEntities));
                                    }
                                }
                            }
                        }
                    }
                }




                //spread blight


                // Create a list to store regions to be added after the iteration
                GenProfile.Mark("blighted regions");
                List<Region> regionsToAdd = new List<Region>();

                foreach (Region R in BlightedRegions)
                {
                    if (rnd.Next(1, 400 * MonthToDayConstant) == 1)
                    {
                        if (R.Blight != Purity)
                        {
                            // pick a random number between 1-4 and spread cardinally
                            int Spread = rnd.Next(4);
                            if (Spread == 1)
                            {
                                // spread north if available
                                if (R.Z > 0)
                                {
                                    WorldMap[(R.X) + (R.Z - 1) * Width].Blight = WorldMap[R.X + R.Z * Width].Blight;
                                    regionsToAdd.Add(WorldMap[(R.X) + (R.Z - 1) * Width]);
                                }
                            }
                            else if (Spread == 2)
                            {
                                // spread east if available
                                if (R.X < Width - 1)
                                {
                                    WorldMap[(R.X + 1) + (R.Z) * Width].Blight = WorldMap[R.X + R.Z * Width].Blight;
                                    regionsToAdd.Add(WorldMap[(R.X + 1) + (R.Z) * Width]);
                                }
                            }
                            else if (Spread == 3)
                            {
                                // spread south if available
                                if (R.Z < Length - 1)
                                {
                                    WorldMap[(R.X) + (R.Z + 1) * Width].Blight = WorldMap[R.X + R.Z * Width].Blight;
                                    regionsToAdd.Add(WorldMap[(R.X) + (R.Z + 1) * Width]);
                                }
                            }
                            else
                            {
                                // spread west if available
                                if (R.X > 0)
                                {
                                    WorldMap[(R.X - 1) + (R.Z) * Width].Blight = WorldMap[R.X + R.Z * Width].Blight;
                                    regionsToAdd.Add(WorldMap[(R.X - 1) + (R.Z) * Width]);
                                }
                            }
                        }
                    }
                }

                // Add new regions to BlightedRegions after the loop
                BlightedRegions.AddRange(regionsToAdd);

                //try to merge a group together

                // 2% chance to pick a group type
                GenProfile.Mark("random events");
                if (rnd.Next(1, 50 * MonthToDayConstant) == 1)
                {
                    string selectedGroupType = GroupTypes.Keys.ElementAt(rnd.Next(GroupTypes.Count));

                    var mergeableGroups = Groups
                        .Where(g => g.Type == selectedGroupType && g.Leader?.Location != null && !IsPlayerSquad(g))
                        .GroupBy(g => g.Leader.Location)
                        .Where(g => g.Count() > 1)
                        .SelectMany(g => g)
                        .OrderBy(_ => rnd.Next())
                        .ToList();

                    for (int i = 0; i < mergeableGroups.Count - 1; i++)
                    {
                        Group g1 = mergeableGroups[i];
                        Group g2 = mergeableGroups[i + 1];

                        if (g1.Leader.Location == g2.Leader.Location)
                        {
                            // Log the intent to merge
                            HistoricalEvents.Add(new Event(Loc.En("world.and_started_talking_about_merging_their", ("date", Date), ("g", g1.Name), ("gB", g2.Name)), g1.Leader.Location.Region, new EntityList<Entity> { g1, g2 }));

                            // Create merged group
                            Group mergedGroup = new Group(new EntityList<Architect>(), g1.Type, g2.Leader, g1.Leader.Location);
                            EntityList<Architect> joiners = new EntityList<Architect>();
                            EntityList<Architect> leavers = new EntityList<Architect>();

                            foreach (var architect in g1.Architects.Union(g2.Architects))
                            {
                                if (rnd.Next(1, 10) == 1 && architect != mergedGroup.Leader)
                                {
                                    HistoricalEvents.Add(new Event(Loc.En("world.disagreed_with_the_idea_of_merging", ("date", Date), ("architect", architect.Name)), g1.Leader.Location.Region, new EntityList<Entity> { architect }));
                                    leavers.Add(architect);
                                }
                                else
                                {
                                    joiners.Add(architect);
                                }
                            }

                            foreach (var architect in joiners)
                            {
                                architect.Group = mergedGroup;
                                mergedGroup.Architects.Add(architect);
                            }

                            foreach (var architect in leavers)
                            {
                                architect.Group = null;
                            }

                            mergedGroup.Reputation = (g1.Reputation + g2.Reputation) / 2;

                            HistoricalEvents.Add(new Event(Loc.En("world.and_going_under_the_name", ("date", Date), ("g", g1.Name), ("gB", g2.Name), ("groupTypes", GroupTypes[g1.Type]), ("mergedGroup", mergedGroup.Name)), g1.Leader.Location.Region, new EntityList<Entity> { g1, g2, mergedGroup }));

                            Groups.Remove(g1);
                            Groups.Remove(g2);
                            g1.Leader.Location.GroupsAtThisLocation.Remove(g1);
                            g1.Leader.Location.GroupsAtThisLocation.Remove(g2);
                            g1.Leader.Location.GroupsAtThisLocation.Add(mergedGroup);

                            break;
                        }
                    }
                }


                //age groups

                GenProfile.Mark("groups 1");
                foreach (Group g in Groups)
                {
                    g.DaysOld += (double)Days;

                    if (g.WaitingForCooldownToTrade == true && /*don't progress trade if the player JUST got here*/ GamePlayerAssociation != null && GamePlayerAssociation.Associates.Count > 0 && GamePlayerAssociation.Associates[0].StepsTaken == 0 && GameMode == "chronicle")
                    {
                        if (rnd.Next(1, 10 * MonthToDayConstant) == 1)
                        {
                            g.WaitingForCooldownToTrade = false;
                        }
                    }
                }




                //in peace



                GenProfile.Mark("locations 1");
                foreach (Location l in AllLocations)
                {
                    //develop millitary divisions
                    if (SettlementTypes.Contains(l.Type))
                    {
                        if (rnd.Next(1, 1000 * MonthToDayConstant) < (l.TruePopulation() - (l.Divisions.Count() * 250)))
                        {
                            SummonNewDivision(l);
                        }
                    }
                }

                //declare WAR

                Location GetCapitol(Civilization civilization, List<Location> allLocations)
                {
                    return civilization.Capitol ?? allLocations.FirstOrDefault(l => l.IsCapitol && l.HomeCivilization == civilization);
                }

                GenProfile.Mark("civilizations 2");
                foreach (Civilization c in Civilizations)
                {
                    string PrimaryHaterType = GenericHatredDictionary[c.WarType];
                    Location currentCapitol = GetCapitol(c, AllLocations);

                    if (c.WarType == "civilized")
                    {
                        continue;
                    }

                    if (currentCapitol == null)
                    {
                        continue;
                    }

                    foreach (Civilization hatedCivilization in Civilizations)
                    {
                        // Skip self, those already at war, and anyone already fighting two wars
                        if (!WarSim.CanDeclare(c, hatedCivilization))
                        {
                            continue;
                        }

                        if (hatedCivilization.WarType == PrimaryHaterType)
                        {
                            Location hatedCapitol = GetCapitol(hatedCivilization, AllLocations);

                            if (hatedCapitol == null)
                            {
                                continue;
                            }

                            // Calculate the distance between the capitols
                            double distance = Vector2.Distance(
                                new Vector2(currentCapitol.Region.X, currentCapitol.Region.Z),
                                new Vector2(hatedCapitol.Region.X, hatedCapitol.Region.Z)
                            );

                            // If distance is too far, skip this civilization (you can adjust this threshold)
                            if (distance >= 25)
                            {
                                continue;
                            }

                            // Increment hatred points based on distance
                            int hatredPoints = distance < 5 ? 5 : (distance < 10 ? 4 : (distance < 15 ? 3 : 2));
                            int initialHatredPoints = c.HatredPoints.ContainsKey(hatedCivilization.Type) ? c.HatredPoints[hatedCivilization.Type] : 0;

                            if (c.HatredPoints.ContainsKey(hatedCivilization.Type))
                            {
                                c.HatredPoints[hatedCivilization.Type] += hatredPoints;
                            }
                            else
                            {
                                c.HatredPoints[hatedCivilization.Type] = hatredPoints;
                            }

                            // Check for historical events and war declarations based on accumulated hatred points
                            int totalHatredPoints = c.HatredPoints[hatedCivilization.Type];
                            if (initialHatredPoints < 1000 && totalHatredPoints >= 1000)
                            {
                                // Declare war if hatred points exceed threshold
                                WarSim.Declare(c, hatedCivilization, null, Date, "hatred");

                                c.HatredPoints.Clear();

                                // Log the war as a historical event
                                HistoricalEvents.Add(new Event(Loc.En("world.a_society_declared_war_on_a", ("date", Date), ("c", c.Name), ("type", c.Type), ("hatedCivilization", hatedCivilization.Name), ("typeB", hatedCivilization.Type), ("T", (WarSim.Grievance.TryGetValue(c.WarType ?? "", out var why) ? " (" + why + ")" : "")), ("wars", Wars.Last().Name)), currentCapitol.Region, new EntityList<Entity>() { c, hatedCivilization, Wars.Last() }).Typed("war", c));
                            }
                        }
                    }
                }



                // wars: recruiting, named battles, the fallen, aftermath, peace (WarSim.cs)
                GenProfile.Mark("war sim");
                WarSim.Step(Date, MonthToDayConstant);

                //age

                GenProfile.Mark("architects 1");
                foreach (Architect V in AllHistoricalArchitects)
                {
                    if (V.Age > V.TerminalAge && !V.IsImmortal && V.IsAlive)
                    {
                        V.IsAlive = false;

                        if (V.DoIDieOfOldAge)
                        {
                            if (V.Location != null)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.died_of_old_age_at_in", ("date", Date), ("V", V.Name), ("age", V.Age), ("location", V.Location.Name)), V.Location.Region, new EntityList<Entity>() { V, V.Location }));
                            }
                            else
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.died_of_old_age_at", ("date", Date), ("V", V.Name), ("age", V.Age)), null, new EntityList<Entity>() { V }));
                            }
                        }
                        else
                        {
                            if (V.Location != null)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.at_in", ("date", Date), ("V", V.Name), ("deathCauses", Game1.DeathCauses[rnd.Next(Game1.DeathCauses.Count())]), ("age", V.Age), ("location", V.Location.Name)), V.Location.Region, new EntityList<Entity>() { V, V.Location }));
                            }
                            else
                            {
                                HistoricalEvents.Add(new Event($"{Date} {V.Name} {Game1.DeathCauses[rnd.Next(Game1.DeathCauses.Count())]} at {V.Age}.", null, new EntityList<Entity>() { V }));
                            }
                        }

                        if (V.Group != null)
                        {
                            V.Group.ArchitectsToRemove.Add(V);
                        }
                    }
                }



                //go save your GOOD citizens

                GenProfile.Mark("civilizations 3");
                foreach (Civilization c in Civilizations)
                {
                    if (rnd.Next(100 * MonthToDayConstant) == 1 && c.MillitaryDivisions.Count > 0)
                    {
                        // Sort the units by CombatStrength in descending order (strongest first)
                        c.MillitaryDivisions.Sort((x, y) => y.CombatStrength().CompareTo(x.CombatStrength()));

                        Division u;

                        if (c.MillitaryDivisions.Count > 3)
                        {
                            // Take the top 3 strongest units and pick a random one
                            var topThreeUnits = c.MillitaryDivisions.Take(3).ToList();
                            u = topThreeUnits[rnd.Next(topThreeUnits.Count)];
                        }
                        else
                        {
                            // If there are 3 or fewer units, take the strongest one
                            u = c.MillitaryDivisions.First();
                        }


                        foreach (Architect a in c.Citizens)
                        {
                            if (a.Reputation > 0 && a.Bound)
                            {
                                WorldActionInitiator.InitiateAction(this, "free", u, new EntityList<Entity>() { a, a.Location, a.District }, false);
                            }
                        }
                    }
                }

                //free your friends

                GenProfile.Mark("factions");
                // forts and bastions are manned in history too
                if (Realm == null && rnd.Next(4 * MonthToDayConstant) == 0)
                {
                    foreach (var held in AllFactions.Where(x => x != null).SelectMany(x => x.Outposts.Prepend(x.Base)).Where(x => x != null && (x.Type == "fort" || x.Type == "bastion")).Distinct().OrderBy(x => x.ID).ToList())
                        if (held.Districts.Count > 0 && !held.Districts[0].IsLoaded)
                        {
                            FactionGarrison.Ensure(held.Districts[0]);
                        }
                }
                // calamity lairs that lost their ruler get a new one in time (LairSuccession.cs)
                if (Realm == null && rnd.Next(4 * MonthToDayConstant) == 0)
                {
                    LairSuccession.Step(this, Date);
                }
                foreach (Faction f in AllFactions)
                {
                    if (rnd.Next(100 * MonthToDayConstant) == 1)
                    {
                        List<Architect> farchitects = new List<Architect>();

                        foreach (Group g in f.SatelliteGroups)
                        {
                            farchitects.AddRange(g.Architects);
                        }

                        foreach (Architect a in farchitects)
                        {
                            if (a.Bound && a.IsAlive && f.SatelliteGroups.Any(g => !g.Incapacitated))
                            {
                                // Find a group within the faction that is not incapacitated
                                Group rescuingGroup = f.SatelliteGroups.FirstOrDefault(g => !g.Incapacitated);

                                if (rescuingGroup != null)
                                {
                                    // Initiate the action to free the bound Architect
                                    WorldActionInitiator.InitiateAction(this, "free", rescuingGroup, new EntityList<Entity>() { a.Location, a.District, a }, false);
                                }
                            }
                        }
                    }
                }

                //save friends in  groups

                GenProfile.Mark("groups 2");
                foreach (Group g in this.Groups)
                {
                    if (rnd.Next(100 * MonthToDayConstant) == 1)
                    {
                        EntityList<Architect> groupArchitects = g.Architects;

                        foreach (Architect a in groupArchitects.ToList())
                        {
                            if (a.Bound && a.IsAlive && !g.Incapacitated)
                            {
                                // their own group comes for them
                                Group rescuingGroup = g;

                                if (rescuingGroup != null)
                                {
                                    // Initiate the action to free the bound Architect
                                    WorldActionInitiator.InitiateAction(this, "free", rescuingGroup, new EntityList<Entity>() { a.Location, a.District, a }, false);
                                }
                            }
                        }
                    }
                }

                //hire mommy to free you

                GenProfile.Mark("calamity follow");
                foreach (Architect a in Calamity)
                {
                    if (a.Master != null && rnd.Next(10 * MonthToDayConstant) == 0)
                    {
                        if (a.Bound && !a.Master.Incapacitated)
                        {
                            if (rnd.Next(40 * MonthToDayConstant) == 0)
                            {
                                string[] messageAttempts = new string[]
                                {
                                    Loc.En("world.captured_scribbled_a_coded_message_for", ("a", a.Name), ("master", a.Master.Name)),
                                    Loc.En("world.captured_whispered_a_warning_for", ("a", a.Name), ("master", a.Master.Name)),
                                    Loc.En("world.captured_attached_a_note_to_something", ("a", a.Name)),
                                    Loc.En("world.captured_inscribed_a_code_only_would", ("a", a.Name), ("master", a.Master.Name)),
                                    Loc.En("world.captured_whistled_a_short_signal_for", ("a", a.Name)),
                                    Loc.En("world.captured_etched_a_message_into_a", ("a", a.Name))
                                };

                                string selectedMessage = messageAttempts[rnd.Next(messageAttempts.Length)];
                                HistoricalEvents.Add(new Event($"{Date} {selectedMessage}", a.Location.Region, new EntityList<Entity>() { a, a.Master }));

                                if (rnd.Next(3) == 0)
                                {
                                    WorldActionInitiator.InitiateAction(this, "free", a.Master, new EntityList<Entity>() { a.Location, a.District, a }, false);
                                }
                            }
                        }
                    }
                }



                // Helper method to format the list of names
                string FormatList(List<string> names)
                {
                    return names.Count switch
                    {
                        0 => "",
                        1 => names[0],
                        2 => $"{names[0]} and {names[1]}",
                        _ => string.Join(", ", names.Take(names.Count - 1)) + $", and {names.Last()}"
                    };
                }



                // Counter-Evil operations

                // Civilizations will litterally hire people to take out other people

                GenProfile.Mark("cataclysms/hireables");
                if (rnd.Next(10 * MonthToDayConstant) == 0 && Cataclysms.Count > 0 && Hireables.Count > 0)
                {

                    Civilization c = Civilizations[rnd.Next(Civilizations.Count)];

                    bool Success = true;

                    Entity e = (Hireables)[rnd.Next(Hireables.Count)];
                    Entity HyperThreat = Cataclysms.GetRandomItem();

                    Location location = null;
                    District district = null;
                    Architect harassedArchitect = null;
                    bool isLocationAssault = false;
                    string reasonForAttack = "";

                    if (HyperThreat is Group group && group.Architects.Count > 0)
                    {
                        Location PossibleLocation = group.Leader.HomeLocation;

                        if (PossibleLocation == null)
                        {
                            foreach (Architect a in group.Architects)
                            {
                                if (a.Location != null)
                                {
                                    PossibleLocation = (a.Location);
                                    break;
                                }
                            }
                        }

                        if (PossibleLocation != null && rnd.Next(100) < 80) // 80% chance for Location Assault
                        {
                            isLocationAssault = true;
                            location = PossibleLocation;
                            district = location.Districts[rnd.Next(location.Districts.Count)];
                            reasonForAttack = Loc.En("world.controlled_by_a_declared_enemy", ("group", group.Name));
                        }
                        else if (group.Architects.Count > 0)
                        {
                            harassedArchitect = group.Architects[rnd.Next(group.Architects.Count)];
                            location = harassedArchitect.Location;
                            district = harassedArchitect.District;
                            reasonForAttack = Loc.En("world.due_to_their_membership_in_the", ("group", group.Name));
                        }
                    }
                    else if (HyperThreat is Architect architect)
                    {
                        if (architect.HomeLocation != null && rnd.Next(100) < 20) // 20% chance for Location Assault
                        {
                            isLocationAssault = true;
                            location = architect.HomeLocation;
                            district = location.Districts[rnd.Next(location.Districts.Count)];
                            reasonForAttack = Loc.En("world.as_they_govern_a_declared_enemy", ("location", location.Name));
                        }
                        else
                        {
                            harassedArchitect = architect;
                            location = architect.Location;
                            district = architect.District;
                            reasonForAttack = Loc.En("world.a_declared_enemy");
                        }
                    }
                    else if (HyperThreat is Faction faction)
                    {
                        if (faction.Organized)
                        {
                            var possibleLocations = faction.Outposts.Where(loc => loc.TruePopulation() > 0).ToList();
                            if (possibleLocations.Count > 0)
                            {
                                isLocationAssault = true;
                                location = possibleLocations[rnd.Next(possibleLocations.Count)];
                                district = location.Districts[rnd.Next(location.Districts.Count)];
                                reasonForAttack = Loc.En("world.as_an_outpost_of", ("faction", faction.Name));
                            }
                            else
                            {
                                var allArchitects = faction.SatelliteGroups.SelectMany(g => g.Architects).ToList();
                                harassedArchitect = allArchitects[rnd.Next(allArchitects.Count)];
                                reasonForAttack = Loc.En("world.due_to_their_affiliation_with", ("faction", faction.Name));
                            }
                        }
                    }
                    else if (HyperThreat is Location hyperLocation)
                    {
                        isLocationAssault = true; // Directly attack the location
                        location = hyperLocation;
                        district = location.Districts[rnd.Next(location.Districts.Count)];
                        reasonForAttack = Loc.En("world.a_believed_nexus_of_evil");
                    }
                    else if (HyperThreat is Association association)
                    {
                        var possibleLocations = AllLocations.Where(loc => loc.Government != null && association.Parties.Contains(loc.Government)).ToList();
                        if (possibleLocations.Count > 0 && rnd.Next(100) < 80) // 80% chance for Location Assault
                        {
                            isLocationAssault = true;
                            location = possibleLocations[rnd.Next(possibleLocations.Count)];
                            district = location.Districts[rnd.Next(location.Districts.Count)];
                            reasonForAttack = Loc.En("world.due_to_their_association_with_a", ("association", association.Name));
                        }
                        else
                        {
                            harassedArchitect = association.Associates[rnd.Next(association.Associates.Count)];
                            reasonForAttack = Loc.En("world.due_to_their_association_with_a", ("association", association.Name));
                        }
                    }
                    else
                    {
                        Success = false;
                    }

                    if (Success)
                    {
                        if (location != null)
                        {
                            if (isLocationAssault)
                            {
                                // Log the initial event
                                HistoricalEvents.Add(new Event(String.Concat(Date, " ", c.Name, (" " + Loc.En("world.hired") + " "), e.Name, (" " + Loc.En("world.to_launch_an_assault_on") + " "), location.Name, reasonForAttack, "."), location.Region, new EntityList<Entity>() { c, e, location }));

                                // Perform the Generic Attack
                                WorldActionInitiator.InitiateAction(this, "genericattack", e, new EntityList<Entity> { location, district }, false);
                            }
                            else
                            {
                                // Log the initial event for Direct Harassment
                                HistoricalEvents.Add(new Event(String.Concat(Date, " ", c.Name, (" " + Loc.En("world.hired") + " "), e.Name, (" " + Loc.En("world.to_put_an_end_to") + " "), harassedArchitect.Name, reasonForAttack, "."), location.Region, new EntityList<Entity>() { c, e, harassedArchitect }));

                                // Determine the type of harassment action: Kidnap or Kill
                                string harassmentAction = rnd.Next(2) == 0 ? "kidnaptarget" : "killtarget";

                                if (rnd.Next(2) == 0)
                                {
                                    harassmentAction = "kidnaptarget";
                                }
                                else
                                {
                                    harassmentAction = "killtarget";
                                }

                                // Set up the related entities for the harassment action
                                EntityList<Entity> harassmentEntities = new EntityList<Entity>() { location, location.Districts[rnd.Next(location.Districts.Count)], harassedArchitect };

                                WorldActionInitiator.InitiateAction(this, harassmentAction, e, harassmentEntities, false);
                            }
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(String.Concat(Date, " ", c.Name, (" " + Loc.En("world.wanted_to_hire") + " "), e.Name, (" " + Loc.En("world.to_put_an_end_to") + " "), harassedArchitect.Name, reasonForAttack, Loc.En("world.but_could_not_locate_them_at")), c.Capitol.Region, new EntityList<Entity>() { c, e, harassedArchitect }));

                        }
                    }
                }

                // LEGENDS


                GenProfile.Mark("hireables cleanup");
                Hireables.RemoveWhere(h => h.Incapacitated);


                GenProfile.Mark("legends");
                WorldSubgroupManager.ManageLegends(this, Days);

                // FACTIONS

                GenProfile.Mark("faction spawn");
                decimal NumberOfFactions = 8.0m;

                int FractionOfMaxAge = Math.Max(1, (int)Math.Round(MaxAge / NumberOfFactions));  // Calculate one fraction of the maximum age, rounded.
                int numSixthsPassed = Year / FractionOfMaxAge;  // Determine how many sixths of time have passed.

                if (Realm == null && Year % FractionOfMaxAge == 0 && Year != MaxAge && AllFactions.Count(x => !x.Dissolved) < (Year / FractionOfMaxAge) && AllFactions.Count < (Year / FractionOfMaxAge) + 3)   // (a dissolved faction can be replaced, a few times)
                {
                    // Ensure 3 factions are organized and 2 are unorganized
                    int organizedCount = AllFactions.Count(f => f.Organized);
                    int unorganizedCount = AllFactions.Count(f => !f.Organized);

                    bool isOrganized;
                    if (organizedCount >= 3)
                    {
                        isOrganized = false;  // If 3 organized factions already exist, make this unorganized
                    }
                    else if (unorganizedCount >= 2)
                    {
                        isOrganized = true;  // If 2 unorganized factions already exist, make this organized
                    }
                    else
                    {
                        isOrganized = rnd.Next(2) == 0;  // Otherwise, randomly choose 50/50
                    }

                    var validArchitects = AllHistoricalArchitects.Where(arch =>
                        arch.IsAlive && !arch.Bound && FactionLife.FactionOf(arch) == null &&
                        arch.HomeLocation != null &&
                        SettlementTypes.Contains(arch.HomeLocation.Type) &&
                        !(
                            (arch.HomeLocation.Government is Architect && arch.HomeLocation.Government == arch) ||
                            (arch.HomeLocation.Government is Group && ((Group)(arch.HomeLocation.Government)).Architects.Contains(arch))
                        ) &&
                        HumanoidRaces.Contains(arch.Race)
                    ).ToList();

                    if (validArchitects.Count == 0)
                    {
                        goto NoFounder;
                    }
                    Architect selectedArchitect = validArchitects[rnd.Next(validArchitects.Count)];

                    // Create the new faction

                    Faction f = new Faction(selectedArchitect, isOrganized);

                    HistoricalEvents.Add(new Event(String.Concat(Date, " An ", (isOrganized ? "organized" : "unorganized"), " ", f.CoreValue, (" " + Loc.En("world.faction_emerged_named") + " "), f.Name, "."),
                        selectedArchitect.Location != null ? selectedArchitect.Location.Region : selectedArchitect.HomeLocation.Region,
                        new EntityList<Entity> { f }));

                    AllFactions.Add(f);
                    NoFounder:;
                }

                // Ok bjut now theyre gonna do stuff lool

                GenProfile.Mark("faction manage");
                LocationBuilderPackets.AddRange(WorldSubgroupManager.ManageFactions(this, Days));

                // Loop through the world map and update locations


                GenProfile.Mark("locations main loop");
                GenProfile.SubStart();
                foreach (Location location in AllLocations)
                {
                    GenProfile.Sub("loc: districts to add + loop");
                    // Government-related conditions
                    if (location.Government is Architect z && z.Incapacitated)
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.lost_their_government", ("date", Date), ("location", location.Name), ("government", location.Government.Name)), location.Region, new EntityList<Entity>() { location, location.Government }));
                        location.Government = null;
                    }

                    if (location.Government is Group G && G.Incapacitated && location.Type != "outpost")
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.lost_their_leader", ("date", Date), ("location", location.Name), ("government", location.Government.Name)), location.Region, new EntityList<Entity>() { location, location.Government }));
                        location.Government = null;
                    }


                    // Set the base wealth increase for the location (use double for more precise calculations)
                    double WealthIncrease = 50;

                    // Adjust wealth gain based on the MonthToDayConstant
                    WealthIncrease = WealthIncrease / MonthToDayConstant;

                    // Only proceed if the location is core or garrison
                    if ((location.Type == "core" || location.Type == "garrison") && location.Wealth > 10000 && !ExtraRaceCoreSlain(location.PrimaryRace) && rnd.Next(1, 500) == 1)
                    {
                        int direction = rnd.Next(4); // Random direction for expansion

                        // Calculate new position based on direction
                        int NewX = location.X + (direction == 0 ? 1 : direction == 1 ? -1 : 0);
                        int NewZ = location.Z + (direction == 2 ? 1 : direction == 3 ? -1 : 0);

                        // Check if the new position is within bounds and not a "void" biome
                        bool isValidPosition = NewX > 0 && NewX < Width && NewZ > 0 && NewZ < Length;
                        bool isNotVoid = isValidPosition && WorldMap[NewX + NewZ * Width].Location == null && WorldMap[NewX + NewZ * Width].Biome != "void";

                        if (isValidPosition && isNotVoid)
                        {
                            // Create and add the new location if conditions are met
                            LocationBuilderPacket l = new LocationBuilderPacket(
                                location.Government, NewX, NewZ, "garrison", location.PrimaryRace,
                                rnd.Next(5, 10), 0, location.HomeCivilization, new EntityList<Object>(), location, "none"
                            );
                            LocationBuilderPackets.Add(l);
                            location.Wealth -= 10000; // Deduct wealth for the expansion
                        }
                    }

                    if (SettlementTypes.Contains(location.Type))
                    {
                        // Increase passive structural income
                        WealthIncrease += (double)location.PassiveStructuralIncome / MonthToDayConstant;

                        foreach (District d in location.Districts)
                        {
                            if (d.Industry == null && location.Type != "camp")
                            {
                                d.Industry = Game1.Industries[rnd.Next(Game1.Industries.Count())];
                                HistoricalEvents.Add(new Event(Loc.En("world.in_dedicated_themselves_to_the_industry", ("d", d.Name), ("location", location.Name), ("industry", d.Industry)), location.Region, new EntityList<Entity>() { d, location }));
                            }
                            if (d.Industry != null && rnd.Next(1, 20) == 1)
                            {
                                d.SupplyLocation(1);
                            }
                        }
                    }

                    double finalWealthIncrease = WealthIncrease * ProsperityMultiplier;

                    // Round the wealth increase (if the result rounds to 0, round it to 1)
                    int wealthToAdd = Math.Max(1, (int)Math.Round(finalWealthIncrease));

                    // Update the location's wealth
                    location.Wealth += wealthToAdd;

                    int IEDecider = rnd.Next(1, 500 * MonthToDayConstant);

                    // Only proceed if IEDecider passes the threshold
                    if (IEDecider < 5 && SettlementTypes.Contains(location.Type) && rnd.Next(5) < 2)   // wandering event units
                    {
                        // Set up location boundaries
                        int LX = location.X + rnd.Next(-5, 6);
                        int LZ = location.Z + rnd.Next(-5, 6);

                        // Check if the location is valid
                        if (LX >= 0 && LX < Width && LZ >= 0 && LZ < Width
                            )
                        {
                            var targetRegion = WorldMap[LX + LZ * Width];

                            if (targetRegion.Location == null &&
                            targetRegion.Biome != "void" &&
                            targetRegion.Biome != "ocean")
                            {
                                // New random decider for more granularity
                                int SecondaryDecider = rnd.Next(1, 11);
                                string DecidedType = "";
                                EntityList<Architect> GuaranteedArch = new EntityList<Architect>();

                                // Determine the event type based on the decider
                                switch (SecondaryDecider)
                                {
                                    case 1:
                                        DecidedType = "bandits";
                                        for (int Arch = rnd.Next(4, 8); Arch != 0; Arch--)
                                        {
                                            Architect AA = new Architect("", Game1.Sexes[rnd.Next(2)], BanditRace(location), rnd.Next(13, 39), "bandit", new EntityList<Object>(), null, null, null, "", 3, false);
                                            AA.KitOutArchitect("generic2");
                                            AA.Name = Game1.GameWorld.GenerateUniqueArchitectName(AA);
                                            AA.OppositionTags.Add("intruders");
                                            GuaranteedArch.Add(AA);
                                        }
                                        break;
                                    case 2:
                                        DecidedType = "shadebeast";
                                        Architect SB = new Architect("", Game1.Sexes[rnd.Next(2)], GetRace("shadebeast"), rnd.Next(Year), "shadebeast", new EntityList<Object>(), null, null, null, "", 3, false);
                                        SB.Name = Game1.GameWorld.GenerateUniqueArchitectName(SB);
                                        GuaranteedArch.Add(SB);
                                        break;
                                    case 3:
                                        DecidedType = "construct";
                                        Architect CN = new Architect("", Game1.Sexes[rnd.Next(2)], ConstructRaces[rnd.Next(ConstructRaces.Count())], rnd.Next(Year), "construct", new EntityList<Object>(), null, null, null, "", 3, false);
                                        CN.Name = Game1.GameWorld.GenerateUniqueArchitectName(CN);
                                        GuaranteedArch.Add(CN);
                                        break;
                                    case 4:
                                        DecidedType = "wildcreatures";
                                        Race DecidedRace = WildRaces[rnd.Next(WildRaces.Count())];
                                        for (int Arch = rnd.Next(4, 8); Arch != 0; Arch--)
                                        {
                                            Architect AA = new Architect("", Game1.Sexes[rnd.Next(2)], DecidedRace, rnd.Next(13, 39), "beast", new EntityList<Object>(), null, null, null, "", 2, false);
                                            AA.Name = Game1.GameWorld.GenerateUniqueArchitectName(AA);
                                            GuaranteedArch.Add(AA);
                                        }
                                        break;
                                    case 6:
                                        DecidedType = "vagabond";
                                        Architect VB = new Architect("", Game1.Sexes[rnd.Next(2)], HumanoidRaces[rnd.Next(HumanoidRaces.Count())], rnd.Next(13, 39), "vagabond", new EntityList<Object>(), null, null, null, "", 3, false);
                                        VB.KitOutArchitect("vagabond");
                                        VB.Name = Game1.GameWorld.GenerateUniqueArchitectName(VB);
                                        GuaranteedArch.Add(VB);
                                        break;
                                    case 7:
                                        DecidedType = "shiba";
                                        Architect SI = new Architect("", Game1.Sexes[rnd.Next(2)], GetRace("shiba"), rnd.Next(13, 39), "shiba", new EntityList<Object>(), null, null, null, "", 3, false);
                                        SI.Name = Game1.GameWorld.GenerateUniqueArchitectName(SI);
                                        GuaranteedArch.Add(SI);
                                        break;
                                    case 8:
                                        DecidedType = "adventurer";
                                        Architect AD = new Architect("", Game1.Sexes[rnd.Next(2)], HumanoidRaces[rnd.Next(HumanoidRaces.Count())], rnd.Next(13, 39), "adventurer", new EntityList<Object>(), null, null, null, "", 3, false);
                                        AD.KitOutArchitect("adventurer");
                                        AD.Name = Game1.GameWorld.GenerateUniqueArchitectName(AD);
                                        GuaranteedArch.Add(AD);
                                        break;
                                    case 9:
                                        DecidedType = "priest";
                                        Architect PR = new Architect("", Game1.Sexes[rnd.Next(2)], HumanoidRaces[rnd.Next(HumanoidRaces.Count())], rnd.Next(13, 39), "priest", new EntityList<Object>(), null, null, null, "", 1, false);
                                        PR.KitOutArchitect("priest");
                                        PR.Name = Game1.GameWorld.GenerateUniqueArchitectName(PR);
                                        GuaranteedArch.Add(PR);
                                        break;
                                }

                                // If an event type was decided, create a unit and assign home location
                                if (DecidedType != "")
                                {
                                    Unit u = new Unit(WorldMap[LX + LZ * Width], false, DecidedType, GuaranteedArch);
                                    AllUnits.Add(u);
                                    WorldMap[LX + LZ * Width].Units.Add(u);


                                    // Set the home location of each architect to the current location
                                    foreach (Architect a in GuaranteedArch)
                                    {
                                        a.HomeLocation = location;
                                        a.Unit = u;
                                        a.MigrationReason = Loc.En("clearings.i_m_not_headed_anywhere_in");
                                    }
                                }
                            }
                        }
                    }

                    GenProfile.Sub("loc: government/wealth/events");
                    //strip the barren

                    EntityList<Object> removedObjects = new EntityList<Object>();

                    bool strippedSomeone = false;
                    foreach (Architect a in StripCandidates())
                    {
                        if (!a.IsAlive && !a.DeathProcessedStripped)
                        {
                            a.DeathProcessedStripped = true;
                            strippedSomeone = true;

                            // Remove named clothing
                            for (int i = a.Clothing.Count - 1; i >= 0; i--)
                            {
                                if (a.Clothing[i].Name != null)
                                {
                                    removedObjects.Add(a.Clothing[i]);
                                    a.Clothing.RemoveAt(i);
                                }
                            }

                            // Remove named inventory items
                            for (int i = a.Inventory.Count - 1; i >= 0; i--)
                            {
                                if (a.Inventory[i].Name != null)
                                {
                                    removedObjects.Add(a.Inventory[i]);
                                    a.Inventory.RemoveAt(i);
                                }
                            }

                            // Remove named MainHeldObject
                            if (a.MainHeldObject != null && a.MainHeldObject.Name != null)
                            {
                                removedObjects.Add(a.MainHeldObject);
                                a.MainHeldObject = null;
                            }

                            // Remove named OffHeldObject
                            if (a.OffHeldObject != null && a.OffHeldObject.Name != null)
                            {
                                removedObjects.Add(a.OffHeldObject);
                                a.OffHeldObject = null;
                            }


                            var eligibleStructures = (a.Location ?? a.HomeLocation)?.AllStructures
                                    .Where(s => s.Type != "house" && s.Type != "big house" && s.Type != "scum" && s.Type != "scaffold")
                                    .ToList() ?? new List<Structure>();   // died on the road: nowhere to leave things

                            if (eligibleStructures.Count > 0)
                            {
                                Structure targetStructure = eligibleStructures[rnd.Next(eligibleStructures.Count)];

                                foreach (Object o in removedObjects)
                                {
                                    targetStructure.HistoricalObjects.Add(o);
                                    HistoricalEvents.Add(new Event(Loc.En("world.was_removed_from_and_placed_in", ("date", Date), ("o", o.Name), ("a", a.Name), ("targetStructure", targetStructure.Name)), targetStructure.Block.District.Location.Region, new EntityList<Entity>() { o, a, targetStructure }));
                                }
                            }

                        }
                        removedObjects.Clear();
                    }
                    if (strippedSomeone)
                    {
                        _stripCands.RemoveAll(a => !a.IsAlive && a.DeathProcessedStripped);
                    }
                    GenProfile.Sub("loc: strip the barren");

                    //clean up dead peoploe


                    if (rnd.Next(40 * MonthToDayConstant) == 1 && location.Districts[0].DistrictArchitects.Where(a => !a.Incapacitated).Count > 0 && (SettlementTypes.Contains(location.Type) || location.Type == "bastion" || location.Type == "fort" || location.Type == "outpost"))
                    {
                        Architect CorpseCarrier = location.Districts[0].DistrictArchitects.Where(a => !a.Incapacitated).GetRandomItem();

                        List<Architect> architectsToDispose = new List<Architect>();

                        foreach (District d in location.Districts)
                        {
                            foreach (Architect A in d.DistrictArchitects)
                            {
                                if (!A.IsAlive && A.HookedObjective == null)
                                {
                                    architectsToDispose.Add(A);

                                    if (architectsToDispose.Count > 4 && rnd.Next(2) == 1)
                                    {
                                        break;
                                    }
                                }
                            }
                        }

                        // Find all tombs
                        List<Location> AllTombs = AllLocations.Where(l => l.Type == "tomb").ToList();

                        if (AllTombs.Count > 0 && architectsToDispose.Count > 0)
                        {
                            Location closestTomb = AllTombs
                                .OrderBy(t => Math.Abs(t.Region.X - location.Region.X) + Math.Abs(t.Region.Z - location.Region.Z))
                                .First();

                            // You can now use `closestTomb` for whatever comes next e.g


                            // Create formatted list of architect names
                            List<string> architectNames = architectsToDispose.Select(a => a.Name).ToList();
                            string formattedNames = Game1.FormatAndList(architectNames);

                            // Add historical event
                            HistoricalEvents.Add(new Event(
                                 Loc.En("world.carried_the_corpses_of_to", ("date", Date), ("corpseCarrier", CorpseCarrier.Name), ("formattedNames", formattedNames), ("closestTomb", closestTomb.Name)),
                                 closestTomb.Region,
                                 new EntityList<Entity>() { CorpseCarrier }.Union(architectsToDispose)));


                            var itemsToDispose = new List<Object>();

                            foreach (Architect a in architectsToDispose)
                            {
                                if (a.District != null)
                                {
                                    a.District.DistrictArchitects.Remove(a);
                                }
                                // the body is taken from where it was found too
                                foreach (District dd in location.Districts) dd.DistrictArchitects.Remove(a);
                                if (a.Unit != null)
                                {
                                    a.Unit.UnitArchitects.Remove(a);
                                }

                                a.District = closestTomb.Districts[0];
                                a.Location = closestTomb;
                                closestTomb.BurialArchitects.Add(a);
                                closestTomb.Districts[0].DistrictArchitects.Add(a);

                                // Collect eligible items
                                itemsToDispose.AddRange(a.Inventory.Where(item => item.Type != "undergarment" && item.Type != "brassiere"));
                                itemsToDispose.AddRange(a.Clothing.Where(item => item.Type != "undergarment" && item.Type != "brassiere"));

                                if (a.MainHeldObject != null && a.MainHeldObject.Type != "undergarment" && a.MainHeldObject.Type != "brassiere")
                                {
                                    itemsToDispose.Add(a.MainHeldObject);
                                }
                                if (a.OffHeldObject != null && a.OffHeldObject.Type != "undergarment" && a.OffHeldObject.Type != "brassiere")
                                {
                                    itemsToDispose.Add(a.OffHeldObject);
                                }

                                // Clear from architect
                                a.Inventory.RemoveAll(item => item.Type != "undergarment" && item.Type != "brassiere");
                                a.Clothing.RemoveAll(item => item.Type != "undergarment" && item.Type != "brassiere");
                                a.MainHeldObject = null;
                                a.OffHeldObject = null;
                            }

                            // the dead's everyday clothes
                            foreach (var o in itemsToDispose.Where(o => o.IsPlainClothing).ToList()) { itemsToDispose.Remove(o); o.Delete(); }

                            // Dispose all collected items in one step
                            foreach (var o in itemsToDispose)
                            {
                                int initialCount = o.Materials.Count;
                                o.Materials.RemoveAll(m => m.Type == "metal");

                                if (o.Materials.Count < initialCount)
                                {
                                    o.Materials.Insert(0, RustedMetal);
                                }
                            }

                            closestTomb.AllStructures[0].HistoricalObjects.AddRange(itemsToDispose);

                            // the truly notable get a headstone: who they were, where they lived, how they died
                            foreach (Architect a in architectsToDispose.Where(Homes.VeryNotable))
                            {
                                var stone = new Object("", "statue", new EntityList<Material> { closestTomb.HomeCivilization?.CulturalStone ?? Stones.FirstOrDefault() }, null);
                                stone.Name = Loc.En("world.the_headstone_of", ("a", a.Name));
                                string home = a.HomeStructure != null ? Homes.Base(a.HomeStructure) + " in " : "";
                                stone.Description = Loc.En("world.here_lies_of_who", ("a", a.Name), ("profession", a.Profession), ("home", home), ("homeLocation", a.HomeLocation?.Name ?? Loc.En("world.no_fixed_home")), ("T", (string.IsNullOrEmpty(a.DeathCause) ? "died" : a.DeathCause)), ("date", Date));
                                stone.AddProvenance(stone.Description);
                                stone.UpdateNames(true, null, false);
                                closestTomb.AllStructures[0].HistoricalObjects.Add(stone);
                            }

                        }
                    }






                    GenProfile.Sub("loc: corpses");
                    // Traders do stuff

                    foreach (Group g in location.TradersAtThisLocation)
                    {
                        Caravans.Refresh(g, location);
                        if (location.Market != null)
                        {
                            double currentCycle = this.Cycle;

                            // Check if it's time for the group to move to the next location
                            double timeSinceLastMoved = currentCycle - g.CycleLastMoved;
                            if (timeSinceLastMoved >= rnd.Next(21600000, 30240000))
                            {
                                // Move to the next location in the trade route
                                if (g.TradeRoute.Count() > 1)
                                {
                                    int travelIndex = (g.TradeRoute.IndexOf(location) + 1) % g.TradeRoute.Count();

                                    location.TradersAtThisLocationToRemove.Add(g);
                                    g.TradeRoute[travelIndex].TradersAtThisLocation.Add(g);

                                    g.Architects.ForEach(A => A.NextMigrationLocation = g.TradeRoute[travelIndex]);
                                    g.Architects.ForEach(A => A.MigrationReason = (Loc.En("world.we_are_headed_to") + " ") + g.TradeRoute[travelIndex].Name + (" " + Loc.En("world.as_part_of_our_trade_route")));

                                    g.CycleLastMoved = currentCycle;
                                }
                            }

                            // Check if it's time for the group to trade at the current location
                            double timeSinceLastTraded = currentCycle - g.CycleLastTraded;
                            if (timeSinceLastTraded >= rnd.Next(12960000, 17280000))
                            {
                                // Trade at the current location
                                int tradeCount = rnd.Next(20, 40);

                                List<string> availableCaravanItems = g.CaravanItems;
                                List<string> availableLocationItems = location.Market.Block.District.GeneralItemsWeHave;

                                if (availableLocationItems.Count >= 5 && availableCaravanItems != null && availableCaravanItems.Count > 0)
                                {
                                    var tradeItems = Enumerable.Range(0, tradeCount)
                                        .Select(_ => new
                                        {
                                            CaravanItem = availableCaravanItems[rnd.Next(availableCaravanItems.Count)],
                                            LocationItem = availableLocationItems[rnd.Next(availableLocationItems.Count)]
                                        })
                                        .ToList();

                                    tradeItems.ForEach(tradeItem =>
                                    {
                                        availableCaravanItems.Remove(tradeItem.CaravanItem);
                                        availableLocationItems.Add(tradeItem.CaravanItem);

                                        availableLocationItems.Remove(tradeItem.LocationItem);
                                        availableCaravanItems.Add(tradeItem.LocationItem);

                                        var caravanItemType = tradeItem.CaravanItem.Split(',')[0];
                                        var locationItemType = tradeItem.LocationItem.Split(',')[0];

                                        if (!ItemTypesInCirculation.Contains(caravanItemType))
                                        {
                                            ItemTypesInCirculation.Add(caravanItemType);
                                        }
                                        if (!ItemTypesInCirculation.Contains(locationItemType))
                                        {
                                            ItemTypesInCirculation.Add(locationItemType);
                                        }
                                    });

                                    g.CycleLastTraded = currentCycle;

                                    double newCycle = Cycle + ((double)Days * 864000);
                                    double newYear = (int)Math.Round((decimal)(newCycle / 290304000));

                                    if ((newYear / 10) > (currentYear / 10))
                                    {
                                        g.WaitingForCooldownToTrade = true;

                                        if (rnd.Next(1, 3) == 1 && g.TradeRoute.Count <= g.MaxTradeRouteLength)
                                        {
                                            var newTradeLocations = AllLocations
                                                .Where(l => Vector2.Distance(new Vector2(l.X, l.Z), new Vector2(location.X, location.Z)) < 20 &&
                                                            !g.TradeRoute.Contains(l) &&
                                                            SettlementTypes.Contains(l.Type))
                                                .ToList();

                                            if (newTradeLocations.Any())
                                            {
                                                var newTradeLocation = newTradeLocations[rnd.Next(newTradeLocations.Count)];
                                                HistoricalEvents.Add(new Event(Loc.En("world.added_to_their_list_of_trading", ("date", Date), ("g", g.Name), ("newTradeLocation", newTradeLocation.Name)), location.Region, new EntityList<Entity>() { g, newTradeLocation }));
                                                g.TradeRoute.Add(newTradeLocation);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    foreach (Group g in location.TradersAtThisLocationToRemove)
                    {
                        location.TradersAtThisLocation.Remove(g);
                    }
                    location.TradersAtThisLocationToRemove = new EntityList<Group>();
                    GenProfile.Sub("loc: traders");


                    if (!AllPortsBuilt && rnd.Next(500 * MonthToDayConstant) == 0 && TradingGroups.Count() > 0 && PortLocations.Count > 0)
                    {
                        // Identify the biggest island
                        List<Region> biggestIsland = Islands.OrderByDescending(island => island.Count()).FirstOrDefault();

                        // Initialize a counter for ports on the biggest island based on current port conditions
                        int biggestIslandIndex = Islands.IndexOf(biggestIsland);
                        int portsOnBiggestIsland = PortLocations[biggestIslandIndex].Count(port => !string.IsNullOrEmpty(port.PortName));

                        bool portBuilt = false;

                        for (int i = 0; i < Islands.Count(); i++)
                        {
                            List<Region> island = Islands[i];
                            List<Region> potentialPorts = PotentialPorts[i];
                            bool islandHasPort = PortLocations[i].Any(port => !string.IsNullOrEmpty(port.PortName));

                            if (island == biggestIsland && portsOnBiggestIsland < ContinentalPortMaximum)
                            {
                                // For the biggest island, allow adding ports until it reaches ContinentalPortMaximum
                                List<Region> availablePorts = potentialPorts.Where(port => string.IsNullOrEmpty(port.PortName)).ToList();
                                if (availablePorts.Any())
                                {
                                    var portLocation = availablePorts[rnd.Next(availablePorts.Count())];
                                    portLocation.PortName = Naming.Unique(this, Naming.Kind.Port, Unknown, rnd);

                                    if (TradingGroups.Count() > 0)
                                    {
                                        Group g = TradingGroups[rnd.Next(TradingGroups.Count())];

                                        HistoricalEvents.Add(new Event(Loc.En("world.a_new_port_named_was_built", ("date", Date), ("portName", portLocation.PortName), ("g", g.Name)), portLocation, new EntityList<Entity>() { g }));
                                    }
                                    else
                                    {
                                        HistoricalEvents.Add(new Event(Loc.En("world.a_new_port_named_was_built_2", ("date", Date), ("portName", portLocation.PortName)), portLocation, new EntityList<Entity>() { }));
                                    }

                                    portBuilt = true;
                                    portsOnBiggestIsland++; // Update the counter for ports on the biggest island
                                    potentialPorts.Remove(portLocation); // Remove the port location from potential ports
                                }
                            }
                            else if (!islandHasPort)
                            {
                                // For other islands, build only one port if there isn't already one
                                List<Region> availablePorts = potentialPorts.Where(port => string.IsNullOrEmpty(port.PortName)).ToList();
                                if (availablePorts.Any())
                                {
                                    Region portLocation = availablePorts[rnd.Next(availablePorts.Count())];
                                    portLocation.PortName = Naming.Unique(this, Naming.Kind.Port, Unknown, rnd);

                                    if (TradingGroups.Count() > 0)
                                    {
                                        Group g = TradingGroups[rnd.Next(TradingGroups.Count())];

                                        HistoricalEvents.Add(new Event(Loc.En("world.a_new_port_named_was_built", ("date", Date), ("portName", portLocation.PortName), ("g", g.Name)), portLocation, new EntityList<Entity>() { g }));
                                    }
                                    else
                                    {
                                        HistoricalEvents.Add(new Event(Loc.En("world.a_new_port_named_was_built_2", ("date", Date), ("portName", portLocation.PortName)), portLocation, new EntityList<Entity>() { }));
                                    }

                                    portBuilt = true;
                                    potentialPorts.Remove(portLocation); // Remove the port location from potential ports
                                }
                            }

                            if (portBuilt)
                            {
                                break; // Exit the loop once a port is built
                            }
                        }

                        // Check if all ports are built
                        CheckAllPortsBuilt(ContinentalPortMaximum);
                    }



                    //Handle architect/architect group actions regardless of district
                    GenProfile.Sub("loc: ports");
                    //this is the meat of the history

                    EntityList<Architect> ArchitectsAtLocation = new EntityList<Architect>();
                    foreach (District d in location.Districts)
                    {
                        ArchitectsAtLocation.AddRange(d.DistrictArchitects.Where(a => a.IsAlive == true));
                    }


                    // other actions favorable or not, based on alignment gather tuples in the location

                    List<(Entity Entity, string Name, string Profession, int MoralCompass, int StabilityCompass, int PropertyValue, int FamilyValue, int PowerValue, int MoneyValue, int KnowledgeValue, int SpiritualityValue, int ProwessValue, int PatriotismValue, int CourageValue, int CreativityValue)> EntityTuples = new List<(Entity, string, string, int, int, int, int, int, int, int, int, int, int, int, int)>();

                    foreach (Architect a in ArchitectsAtLocation)
                    {
                        if (a.Incapacitated)
                        {
                            continue;
                        }

                        // Salary
                        a.Wealth += rnd.Next(0, 3);

                        if (a.Group == null || rnd.Next(1, 3) == 1)
                        {
                            EntityTuples.Add((a, a.Name, a.Profession, a.MoralCompass, a.StabilityCompass, a.PropertyValue, a.FamilyValue, a.PowerValue, a.MoneyValue, a.KnowledgeValue, a.SpiritualityValue, a.ProwessValue, a.PatriotismValue, a.CourageValue, a.CreativityValue));
                        }
                    }

                    foreach (Group g in location.GroupsAtThisLocation)
                    {
                        // Salary
                        g.Wealth += g.Architects.Count() * rnd.Next(0, 4);

                        if (g.Architects.Count() > 0)
                        {
                            // Calculate group values by averaging non-leader values and combining with leader values
                            var leader = g.Leader;
                            var nonLeaders = g.Architects.Where(a => a != leader).ToList();

                            int nonLeaderCount = nonLeaders.Count;

                            int totalMoralCompass = nonLeaders.Sum(a => a.MoralCompass);
                            int totalStabilityCompass = nonLeaders.Sum(a => a.StabilityCompass);
                            int totalPropertyValue = nonLeaders.Sum(a => a.PropertyValue);
                            int totalFamilyValue = nonLeaders.Sum(a => a.FamilyValue);
                            int totalPowerValue = nonLeaders.Sum(a => a.PowerValue);
                            int totalMoneyValue = nonLeaders.Sum(a => a.MoneyValue);
                            int totalKnowledgeValue = nonLeaders.Sum(a => a.KnowledgeValue);
                            int totalSpiritualityValue = nonLeaders.Sum(a => a.SpiritualityValue);
                            int totalProwessValue = nonLeaders.Sum(a => a.ProwessValue);
                            int totalPatriotismValue = nonLeaders.Sum(a => a.PatriotismValue);
                            int totalCourageValue = nonLeaders.Sum(a => a.CourageValue);

                            // Calculate final group values, combining leader's values with non-leader averages
                            int groupMoralCompass = (int)((leader.MoralCompass + (nonLeaderCount > 0 ? (double)totalMoralCompass / nonLeaderCount : 0)) / 2);
                            int groupStabilityCompass = (int)((leader.StabilityCompass + (nonLeaderCount > 0 ? (double)totalStabilityCompass / nonLeaderCount : 0)) / 2);
                            int groupPropertyValue = (int)((leader.PropertyValue + (nonLeaderCount > 0 ? (double)totalPropertyValue / nonLeaderCount : 0)) / 2);
                            int groupFamilyValue = (int)((leader.FamilyValue + (nonLeaderCount > 0 ? (double)totalFamilyValue / nonLeaderCount : 0)) / 2);
                            int groupPowerValue = (int)((leader.PowerValue + (nonLeaderCount > 0 ? (double)totalPowerValue / nonLeaderCount : 0)) / 2);
                            int groupMoneyValue = (int)((leader.MoneyValue + (nonLeaderCount > 0 ? (double)totalMoneyValue / nonLeaderCount : 0)) / 2);
                            int groupKnowledgeValue = (int)((leader.KnowledgeValue + (nonLeaderCount > 0 ? (double)totalKnowledgeValue / nonLeaderCount : 0)) / 2);
                            int groupSpiritualityValue = (int)((leader.SpiritualityValue + (nonLeaderCount > 0 ? (double)totalSpiritualityValue / nonLeaderCount : 0)) / 2);
                            int groupProwessValue = (int)((leader.ProwessValue + (nonLeaderCount > 0 ? (double)totalProwessValue / nonLeaderCount : 0)) / 2);
                            int groupPatriotismValue = (int)((leader.PatriotismValue + (nonLeaderCount > 0 ? (double)totalPatriotismValue / nonLeaderCount : 0)) / 2);
                            int groupCourageValue = (int)((leader.CourageValue + (nonLeaderCount > 0 ? (double)totalCourageValue / nonLeaderCount : 0)) / 2);

                            EntityTuples.Add((g, g.Name, g.Type + " group", groupMoralCompass, groupStabilityCompass, groupPropertyValue, groupFamilyValue, groupPowerValue, groupMoneyValue, groupKnowledgeValue, groupSpiritualityValue, groupProwessValue, groupPatriotismValue, groupCourageValue, leader.CreativityValue));
                        }
                    }




                    // perform actions based on alignmnet, only happens at CERTAIN PLACES.




                    foreach (var entityTuple in EntityTuples)
                    {
                        var (entity, name, profession, moralCompass, stabilityCompass, propertyValue, familyValue, powerValue, moneyValue, knowledgeValue, spiritualityValue, prowessValue, patriotismValue, courageValue, creativityValue) = entityTuple;

                        Location targetLocation = location; // Default to the current location

                        // 80% chance to search for a preferred target location within 20 tiles
                        if (rnd.Next(100 * MonthToDayConstant) < 80)
                        {
                            List<Location> nearbyEnemyLocations = new List<Location>();
                            foreach (var preferredLocation in this.PreferredTargetLocations())
                            {
                                // Calculate distance between current location and preferred location
                                int deltaX = preferredLocation.X - location.X;
                                int deltaZ = preferredLocation.Z - location.Z;
                                double distance = Math.Sqrt(deltaX * deltaX + deltaZ * deltaZ);

                                // Check if the location is within 20 tiles and belongs to an enemy faction
                                if (distance <= 20 && (entity.Enemies.Contains(location.Government) || entity.Enemies.Contains(location) || (location.Government is Group g && g.HomeFaction != null && entity.Enemies.Contains(g.HomeFaction))))
                                {
                                    nearbyEnemyLocations.Add(preferredLocation);
                                }
                            }

                            // If there are any valid nearby enemy locations, pick a random one
                            if (nearbyEnemyLocations.Count > 0)
                            {
                                targetLocation = nearbyEnemyLocations[rnd.Next(nearbyEnemyLocations.Count)];
                            }
                        }

                        // Protection logic
                        bool dontAttackYourself = targetLocation.Government == entityTuple.Entity ||
                                           (targetLocation.Government is Group group && group.Architects.Contains(entityTuple.Entity));


                        // Action initiation logic
                        if (ArchitectsAtLocation.Count() > 0 && GlobalResidenceTypes.Contains(location.Type))
                        {
                            if (!dontAttackYourself && moneyValue >= 2 && stabilityCompass < 40 && rnd.Next(300 * MonthToDayConstant) == 1) // Theft
                            {
                                WorldActionInitiator.InitiateAction(this, "theft", entity, new EntityList<Entity> { targetLocation }, false);
                            }
                            else if (!dontAttackYourself && moneyValue >= 2 && stabilityCompass < 40 && rnd.Next(160 * MonthToDayConstant) == 1) // Embezzlement
                            {
                                WorldActionInitiator.InitiateAction(this, "embezzlement", entity, new EntityList<Entity> { targetLocation }, false);
                            }
                            else if (!dontAttackYourself && targetLocation.Prism != null && targetLocation.Prism.HistoricalObjects.Count > 0 && moneyValue >= 2 && knowledgeValue >= 1 && stabilityCompass < 50 && rnd.Next(500 * MonthToDayConstant) == 1 && SettlementTypes.Contains(targetLocation.Type)) // Artifact Theft
                            {
                                WorldActionInitiator.InitiateAction(this, "artifacttheft", entity, new EntityList<Entity> { targetLocation, targetLocation.Prism.Block.District, targetLocation.Prism, targetLocation.Prism.HistoricalObjects[rnd.Next(targetLocation.Prism.HistoricalObjects.Count())] }, false);
                            }
                            else if (!dontAttackYourself && powerValue >= 3 && rnd.Next(180 * MonthToDayConstant) == 1) // Takeover
                            {
                                District targetDistrict = targetLocation.Districts[rnd.Next(targetLocation.Districts.Count())];
                                WorldActionInitiator.InitiateAction(this, "takeover", entity, new EntityList<Entity> { targetLocation, targetDistrict }, false);
                            }
                            else if (!dontAttackYourself && prowessValue >= 3 && rnd.Next(510 * MonthToDayConstant) == 1 && targetLocation.AllStructures.Count > 0 && targetLocation.Government != entityTuple.Entity && !(targetLocation.Government is Group g && g.Architects.Contains(entityTuple.Entity))) // Raze Building
                            {
                                Structure targetStructure = targetLocation.AllStructures[rnd.Next(targetLocation.AllStructures.Count)];
                                WorldActionInitiator.InitiateAction(this, "razebuilding", entity, new EntityList<Entity> { targetLocation, targetStructure }, false);
                            }
                            else if (!dontAttackYourself && patriotismValue >= 3 && rnd.Next(190 * MonthToDayConstant) == 1 && targetLocation.HomeCivilization != null) // Incite
                            {
                                District targetDistrict = targetLocation.Districts[rnd.Next(targetLocation.Districts.Count())];
                                WorldActionInitiator.InitiateAction(this, "incite", entity, new EntityList<Entity> { targetLocation, targetDistrict }, false);
                            }
                            else if (creativityValue >= 3 && rnd.Next(600 * MonthToDayConstant) == 1 && SettlementTypes.Contains(location.Type)) // Craftsmanship
                            {
                                WorldActionInitiator.InitiateAction(this, "craftsmanship", entity, new EntityList<Entity> { location }, false);
                            }
                            else if (entity is Architect architect && familyValue >= 0 && rnd.Next(180 * MonthToDayConstant) == 1 && (architect.Spouse == null || !architect.Spouse.IsAlive) && architect.Age >= Architect.AdultAge) // Marriage (widows may remarry)
                            {
                                WorldActionInitiator.InitiateAction(this, "marriage", entity, new EntityList<Entity> { location }, false);
                            }
                            // childbirth
                            else if (entity is Architect Arch && Arch.Spouse != null && Arch.Spouse.IsAlive && !Arch.Spouse.Bound && Arch.Age >= Architect.AdultAge && Arch.Spouse.Age >= Architect.AdultAge
                                     && Arch.BirthsHad < 6 && rnd.Next((24 + 12 * Arch.BirthsHad) * MonthToDayConstant) == 1)
                            {
                                WorldActionInitiator.InitiateAction(this, "childbirth", entity, new EntityList<Entity> { location }, false);
                            }
                        }
                    }


                    GenProfile.Sub("loc: meat of history");


                    const int EmbezzlementValue = 5;

                    // Embezzlement processing
                    EntityList<Entity> embezzlToRemove = new EntityList<Entity>();
                    foreach (Entity e in location.Embezzlements)
                    {
                        if (rnd.Next(1, 10 * MonthToDayConstant) == 1)
                        {
                            if (e is Architect architect)
                            {
                                architect.Wealth += EmbezzlementValue;
                                location.Wealth -= EmbezzlementValue;
                            }
                            else if (e is Group group)
                            {
                                group.Wealth += EmbezzlementValue;
                                location.Wealth -= EmbezzlementValue;
                            }
                        }

                        if (rnd.Next(1, 100 * MonthToDayConstant) == 0)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.a_loophole_in_the_governmental_structure", ("location", location.Name), ("e", e.Name)), location.Region, new EntityList<Entity>() { location, e }));
                            embezzlToRemove.Add(e);
                        }
                    }
                    foreach (Entity e in embezzlToRemove)
                    {
                        location.Embezzlements.Remove(e);
                    }


                    GenProfile.Sub("loc: embezzlement");
                    //iterate through districts

                    foreach (District d in location.Districts)
                    {
                        //Handle population increase in the district

                        if (location.Region.Blight != Purity && SettlementTypes.Contains(location.Type))
                        {
                            if (d.UnplacedPopulation != 0)
                            {
                                d.UnplacedPopulation = Math.Max(d.UnplacedPopulation - rnd.Next(0, 4), 0);

                                if (d.UnplacedPopulation == 0 && location.FellPreviously == false)
                                {
                                    location.FellPreviously = true;
                                    HistoricalEvents.Add(new Event(Loc.En("world.fell_to", ("date", Date), ("location", location.Name), ("blight", location.Region.Blight.Name)), location.Region, new EntityList<Entity>() { location, location.Region.Blight }));
                                }
                            }
                            foreach (Architect a in d.DistrictArchitects)
                            {
                                if (rnd.Next(1, 70 * MonthToDayConstant) == 1 && a.IsAlive)
                                {
                                    a.IsAlive = false;

                                    HistoricalEvents.Add(new Event(Loc.En("world.died_to_in", ("date", Date), ("a", a.Name), ("blight", location.Region.Blight.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location.Region.Blight, location }));
                                }
                            }
                        }


                        //was 100 

                        if (d.Population() < d.MaxPopulation && location.TruePopulation() > 4 && SettlementTypes.Contains(location.Type))
                        {
                            // Set base probability for births'

                            double baseProbability = 1.0;

                            // Population factor to reduce birth likelihood as population grows
                            double populationFactor = 1 + (d.Population() / 100.0);

                            // Adjust the birth probability by MTDC
                            double birthProbability = (baseProbability / populationFactor) * (1.0 / MonthToDayConstant);

                            // Apply the BirthProbabilityMod to further adjust
                            birthProbability /= BirthProbabilityMod;

                            int births = 0;

                            // Calculate births based on the adjusted probability
                            for (int i = 0; i < d.Population(); i++)
                            {
                                if (rnd.NextDouble() < birthProbability)
                                {
                                    births++;
                                }
                            }


                            // Update the unplaced population with the calculated births
                            d.UnplacedPopulation += births;
                        }




                        //Designate the Construction of a new District

                        if (d.UnplacedPopulation + d.DistrictArchitects.Count() > 150 && d.UnplacedPopulation > 80)
                        {
                            int Movers = rnd.Next(65, 85);

                            District NewD = new District(false, location, Movers);
                            d.UnplacedPopulation = d.UnplacedPopulation - Movers;

                            foreach (Architect a in d.DistrictArchitects)
                            {
                                if (rnd.Next(1, 4) == 1 && a.Group != location.Government)
                                {
                                    NewD.DistrictArchitects.Add(a);
                                    a.District = NewD;
                                    d.ArchitectsToRemove.Add(a);
                                    Movers--;
                                }
                            }
                            foreach (Architect a in d.ArchitectsToRemove)
                            {
                                d.DistrictArchitects.Remove(a);
                            }
                            d.ArchitectsToRemove.Clear();


                            if (SettlementTypes.Contains(d.Location.Type) || d.Location.Type == "core" || d.Location.Type == "garrison")
                            {
                                for (int i = 0; i < rnd.Next(6, 10); i++)
                                {
                                    Block ChosenBlock = NewD.DistrictMap[rnd.Next(0, 49)];
                                    Structure s = new Structure("house", new EntityList<Object>(), new EntityList<Room>(), ChosenBlock, new EntityList<Material> { location.HomeCivilization.CulturalWood }, new List<string> { location.HomeCivilization.CulturalWood.Name }, new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));

                                    ChosenBlock.Structures.Add(s);
                                }
                            }

                            //well (not for the extra races' cores and garrisons)
                            if (location.Type != "core" && location.Type != "garrison")
                            {
                                NewD.DistrictMap[rnd.Next(2, 6) + rnd.Next(2, 5) * 7].Objects.Add(new Object(null, "well", new EntityList<Material> { location.HomeCivilization.CulturalStone }, true, true, null, null, 10000000, false, null, null, null, false));
                            }

                            HistoricalEvents.Add(new Event(Loc.En("world.segmented_off_a_plot_of_land", ("date", Date), ("location", location.Name), ("newD", NewD.Name), ("industry", NewD.Industry)), location.Region, new EntityList<Entity>() { location, NewD }));

                            location.DistrictsToAdd.Add(NewD);
                        }


                        //Handle elevation of a member of the population to Architect


                        int decider = rnd.Next(1, ArchitectConstant * MonthToDayConstant);

                        if (decider == 1 && d.UnplacedPopulation > 0)
                        {
                            bool Ismale = true;
                            if (rnd.Next(1, 3) == 1)
                            {
                                Ismale = false;
                            }

                            string Role = "";
                            string Destiny = "";
                            Race Race;


                            if (rnd.Next(1, 20) == 1 || location.PrimaryRace == null || location.PrimaryRace == GetRace(""))
                            {
                                Race = HumanoidRaces[rnd.Next(HumanoidRaces.Count())];
                            }
                            else
                            {
                                Race = location.PrimaryRace;
                            }

                            //decide if the creature will be magical

                            int DestinyDecider = rnd.Next(1, 300);

                            if (DestinyDecider < 5 && Race == GetRace("nightfell"))
                            {
                                Destiny = "warlock";
                            }
                            else if (DestinyDecider < 7 && Race == GetRace("luminarch"))
                            {
                                Destiny = "sorcerer";
                            }
                            else if (DestinyDecider < 8)
                            {
                                Destiny = "parasite";
                            }

                            string gender = Ismale ? "male" : "female";

                            string role = Game1.WeightedRandomArchitectProfessions[rnd.Next(Game1.WeightedRandomArchitectProfessions.Count())];
                            Role = role;

                            Architect architect = new Architect("", gender, Race, rnd.Next(14, 60), Role, new EntityList<Object>(), location, d, null, Destiny, 1, true);
                            location.HomeCivilization.Citizens.Add(architect);
                            string Name = GenerateUniqueArchitectName(architect);
                            architect.Name = Name;

                            HistoricalEvents.Add(new Event(Loc.En("world.became_an_influential_in", ("date", Date), ("T", Name), ("role", Role), ("location", location.Name)), location.Region, new EntityList<Entity>() { architect, location }));

                            if (rnd.Next(100) == 1)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.possessed_an_unrivaled_spirit_and_determination", ("date", Date), ("T", Name)), location.Region, new EntityList<Entity>() { architect }));

                                Legends.Add(architect);
                            }

                            d.DistrictArchitects.Add(architect);


                            d.UnplacedPopulation = d.UnplacedPopulation - 1;
                        }

                        //ok so THIS stuff is all gonna happen once per district


                        if (d.DistrictArchitects.Count() > 0 && SettlementTypes.Contains(location.Type))
                        {
                            foreach (Architect a in d.DistrictArchitects)
                            {
                                if (a.Group == null && a.IsAlive && !a.Bound && a.Age >= Architect.AdultAge && !(Calamity.Count != 0 && Calamity[0] == a))
                                {
                                    string groupType = a.Profession != null && Game1.ConvertArchitectToGroupType.TryGetValue(a.Profession, out var gt) ? gt : "none";
                                    if (groupType != "none")
                                    {
                                        int GroupsAlreadyLikeThis = 0;

                                        foreach (Group g in location.GroupsAtThisLocation)
                                        {
                                            if (g.Type == groupType)
                                            {
                                                GroupsAlreadyLikeThis++;
                                            }
                                        }

                                        if (groupType != "trader" && GroupsAlreadyLikeThis <= Math.Round((decimal)location.TruePopulation() / 500, MidpointRounding.ToNegativeInfinity))
                                        {
                                            int chance = (groupType == "trade") ? 3000 * MonthToDayConstant : 1000 * MonthToDayConstant;
                                            if (rnd.Next(1, chance) == 1 && a.Profession != "prophet")
                                            {
                                                if (groupType != "trade" || location.Market != null)
                                                {
                                                    Group g = new Group(new EntityList<Architect>(), groupType, a, location);
                                                    a.Group = g;
                                                    g.Architects.Add(a);

                                                    location.GroupsAtThisLocation.Add(g);
                                                    if (g.Type == "trade")
                                                    {
                                                        // Add a single new item with a random count between 10 and 20
                                                        int itemCount = rnd.Next(10, 20);
                                                        string itemString = $"bar,{itemCount},{location.HomeCivilization.CulturalMetal.Name}";

                                                        g.CaravanItems.Add(itemString);

                                                        location.TradersAtThisLocation.Add(g);
                                                        g.TradeRoute.Add(location);
                                                        TradingGroups.Add(g);
                                                    }

                                                    HistoricalEvents.Add(new Event(Loc.En("world.founded_a_group_in", ("date", Date), ("a", a.Name), ("g", g.Name), ("type", g.Type), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, g, location }));

                                                    a.GroupLoyalty = 5;
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }

                        foreach (Architect a in d.ArchitectsToRemove)
                        {
                            d.DistrictArchitects.Remove(a);
                        }
                        d.ArchitectsToRemove.Clear();


                        //Handle civilization leadership changes


                        if (location.Government == null && SettlementTypes.Contains(location.Type))
                        {
                            foreach (Group g in location.GroupsAtThisLocation)
                            {
                                if (g.Type != "trade")
                                {
                                    HistoricalEvents.Add(new Event(Loc.En("world.took_power_in", ("date", Date), ("g", g.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g, location }));

                                    location.Government = g;

                                    foreach (Architect a in g.Architects)
                                    {
                                        if (a.District != location.Districts[0] && a.Profession != "warlock" && a.Profession != "sorcerer")
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.migrated_to_to_participate_in_its", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g, location }));

                                            a.NextMigrationLocation = location;
                                            a.MigrationReason = (Loc.En("world_subgroup_manager.i_am_traveling_to") + " ") + location.Name + (" " + Loc.En("world.to_participate_in_its_government"));
                                        }
                                    }
                                    break;
                                }
                            }
                        }
                        else if (location.Government == null && SettlementTypes.Contains(location.Type))
                        {

                        }
                        else if (location.Government is Group && SettlementTypes.Contains(location.Type))
                        {
                            if (((Group)location.Government).Type != "political")
                            {
                                foreach (Group g in location.GroupsAtThisLocation)
                                {
                                    if (g.Type == "political")
                                    {
                                        HistoricalEvents.Add(new Event(Loc.En("world.took_power_from_thanks_to_their", ("date", Date), ("g", g.Name), ("government", location.Government.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g, location }));

                                        location.Government = g;

                                        foreach (Architect a in g.Architects)
                                        {
                                            if (a.District != location.Districts[0])
                                            {
                                                HistoricalEvents.Add(new Event(Loc.En("world.migrated_to_to_participate_in_its", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g, location }));

                                                a.NextMigrationLocation = location;
                                                a.MigrationReason = (Loc.En("world_subgroup_manager.i_am_traveling_to") + " ") + location.Name + (" " + Loc.En("world.to_participate_in_its_government"));

                                            }
                                        }
                                        break;
                                    }
                                }
                            }
                        }

                        //Handle architect/architect group actions IN THE DISTRICT

                        // Study and write books
                        int Threshold = 500;

                        foreach (Architect a in d.DistrictArchitects)
                        {

                            if (a.Incapacitated)
                            {
                                continue;
                            }

                            //oh also make games


                            if ((a.CultureStudyPoints > 2000 && rnd.Next(250 * MonthToDayConstant) == 1 && !a.AlreadyMadeAGame) || (rnd.Next(50000 * MonthToDayConstant) == 1 && !a.AlreadyMadeAGame))
                            {
                                a.AlreadyMadeAGame = true;

                                Ruleset g = new Ruleset();

                                HistoricalEvents.Add(new Event(String.Concat(Date, " ", a.Name, (" " + Loc.En("world.designed_a_new_game_called") + " "), g.Name, "."),
                                    d.Location.Region,
                                    new EntityList<Entity>() { a, g }));

                                Games.Add(g);
                            }

                            if (((a.Profession == "scholar" && a.IsStudying) || a.Profession == "warlock" || a.Profession == "sorcerer") && !a.Incapacitated)
                            {
                                switch (a.ScholarType)
                                {
                                    case "mage":
                                        a.MagicStudyPoints += rnd.Next(0, 7);
                                        break;
                                    case "engineer":
                                        a.ScienceStudyPoints += rnd.Next(0, 7);
                                        break;
                                    case "entertainer":
                                        a.CultureStudyPoints += rnd.Next(0, 7);
                                        break;
                                    case "artificer":
                                        a.ScienceStudyPoints += rnd.Next(0, 4);
                                        a.MagicStudyPoints += rnd.Next(0, 4);
                                        break;
                                    case "bard":
                                        a.CultureStudyPoints += rnd.Next(0, 4);
                                        a.MagicStudyPoints += rnd.Next(0, 4);
                                        break;
                                    case "sage":
                                        a.CultureStudyPoints += rnd.Next(0, 4);
                                        a.ScienceStudyPoints += rnd.Next(0, 4);
                                        break;
                                    case "luminary":
                                        a.ScienceStudyPoints += rnd.Next(0, 2);
                                        a.CultureStudyPoints += rnd.Next(0, 2);
                                        a.MagicStudyPoints += rnd.Next(0, 2);
                                        break;
                                    default:
                                        // Handle unknown ScholarType, if needed
                                        break;
                                }

                                // Decide to write
                                if ((a.Profession == "scholar" && rnd.Next(1, (Math.Max(500 - (a.MagicStudyPoints + a.ScienceStudyPoints + a.CultureStudyPoints), 50)) * MonthToDayConstant) == 1) ||
                                    ((a.Profession == "sorcerer" || a.Profession == "warlock") && (rnd.Next(1, 50 * MonthToDayConstant)) == 1))
                                {
                                    string writingType = "";
                                    int totalWeight = a.MagicStudyPoints + a.ScienceStudyPoints + a.CultureStudyPoints;
                                    if (totalWeight == 0)
                                    {
                                        totalWeight = 1; // Prevent division by zero
                                    }

                                    // Calculate probabilities based on relative weight of each study point
                                    int magicWeight = (a.MagicStudyPoints * 100) / totalWeight;
                                    int scienceWeight = (a.ScienceStudyPoints * 100) / totalWeight;
                                    int cultureWeight = (a.CultureStudyPoints * 100) / totalWeight;

                                    // Use a random number to decide based on weights
                                    int randomChoice = rnd.Next(100);

                                    bool shouldWriteBook = (a.SpellsKnown.Count() > 0) && (rnd.Next(2) == 0);

                                    if (shouldWriteBook)
                                    {
                                        // 50 percent chance to ignore and write a book
                                        writingType = "book";
                                    }
                                    else if ((a.Profession == "sorcerer" || a.Profession == "warlock") && (rnd.Next(5) != 0))
                                    {
                                        writingType = "book";
                                    }
                                    else if (randomChoice < magicWeight)
                                    {
                                        writingType = "poem";
                                    }
                                    else if (randomChoice < magicWeight + scienceWeight)
                                    {
                                        writingType = "book";
                                    }
                                    else
                                    {
                                        writingType = "song";
                                    }


                                    Composition newWork = null;

                                    if (writingType == "book" && rnd.NextDouble() < 0.5)
                                    {
                                        // 50% chance to write a history book about a specific subject
                                        Entity subject = SubjectsToWriteAbout.GetRandomItem();
                                        if (subject != null && subject.Name != null && HistoricalEvents.Any(historicalEvent => historicalEvent.EventData.Contains(subject.Name)))
                                        {
                                            newWork = new Composition(writingType, a, subject);
                                        }
                                    }
                                    else
                                    {
                                        // 50% chance to write about a general domain
                                        Entity domainEntity = a.AlignedDomains.GetRandomItem();
                                        newWork = new Composition(writingType, a, domainEntity);
                                    }

                                    if (newWork != null)
                                    {
                                        string Spell = "";

                                        if (writingType == "book")
                                        {
                                            string ObjectType = new List<string>() { "scroll", "scroll", "sheet", "book", "book" }[rnd.Next(5)];

                                            Object o = new Object(newWork.Name, ObjectType, new EntityList<Material>() { d.Location.HomeCivilization != null ? d.Location.HomeCivilization.CulturalCloth : Cloths[rnd.Next(Cloths.Count())] }, a);

                                            if (a.Profession == "sorcerer" || a.Profession == "warlock")
                                            {
                                                a.HomeLocation.AllStructures[0].HistoricalObjects.Add(o);
                                            }
                                            else
                                            {
                                                (a.StudyBuilding != null && !a.StudyBuilding.Burned ? a.StudyBuilding : a.HomeStructure ?? a.StudyBuilding ?? a.HomeLocation.AllStructures.FirstOrDefault())?.HistoricalObjects.Add(o);
                                            }
                                            o.CompositionContent = newWork;
                                            AllWrittenContent.Add(o);

                                            if (a.SpellsKnown.Count() > 0 && rnd.Next(3) == 1)
                                            {
                                                o.SpecialKnowledge = a.SpellsKnown[rnd.Next(a.SpellsKnown.Count())];
                                                Spell = o.SpecialKnowledge.Metadata;

                                                o.Materials.Clear();
                                                o.Materials.Add(Enchromalite);
                                            }
                                        }
                                        else
                                        {
                                            a.CultureBank.Add(newWork); // Storing poems and songs in the CultureBank
                                        }


                                        WorksOfCulture++;

                                        // Log historical event
                                        HistoricalEvents.Add(new Event(Loc.En("world.authored_a_titled_in", ("date", Date), ("a", a.Name), ("writingType", writingType), ("newWork", newWork.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, newWork, location }));

                                        if (Spell != "")
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.contained_the_secret_of", ("date", Date), ("newWork", newWork.Name), ("spell", Spell)), location.Region, new EntityList<Entity>() { newWork }));
                                        }
                                    }
                                }

                                // Archelevation
                                if (!a.ScholarType.StartsWith("arch"))
                                {
                                    if (a.ScholarType == "mage" && a.MagicStudyPoints > Threshold)
                                    {
                                        a.ScholarType = "archmage";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archmage_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                    else if (a.ScholarType == "engineer" && a.ScienceStudyPoints > Threshold)
                                    {
                                        a.ScholarType = "archengineer";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archengineer_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                    else if (a.ScholarType == "entertainer" && a.CultureStudyPoints > Threshold)
                                    {
                                        a.ScholarType = "archentertainer";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archentertainer_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                    else if (a.ScholarType == "artificer" && a.MagicStudyPoints > Threshold / 2 && a.ScienceStudyPoints > Threshold / 2)
                                    {
                                        a.ScholarType = "archartificer";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archartificer_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                    else if (a.ScholarType == "bard" && a.MagicStudyPoints > Threshold / 2 && a.CultureStudyPoints > Threshold / 2)
                                    {
                                        a.ScholarType = "archbard";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archbard_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                    else if (a.ScholarType == "sage" && a.CultureStudyPoints > Threshold / 2 && a.ScienceStudyPoints > Threshold / 2)
                                    {
                                        a.ScholarType = "archsage";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archsage_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                    else if (a.ScholarType == "luminary" && a.CultureStudyPoints > Threshold / 3 && a.ScienceStudyPoints > Threshold / 3 && a.MagicStudyPoints > Threshold / 3)
                                    {
                                        a.ScholarType = "archluminary";
                                        HistoricalEvents.Add(new Event(Loc.En("world.became_an_archluminary_in", ("date", Date), ("a", a.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    }
                                }

                                // mage scholars learn spells
                                if ((a.ScholarType == "mage" || a.ScholarType == "artificer" || a.ScholarType == "luminary" || a.ScholarType == "bard" || a.ScholarType == "archmage" || a.ScholarType == "archartificer" || a.ScholarType == "archluminary" || a.ScholarType == "archbard") && !a.DiscoveredASpell && UndiscoveredSpells.Count() > 0 && a.MagicStudyPoints > 200)
                                {
                                    int SpellID = rnd.Next(UndiscoveredSpells.Count());
                                    a.SpellsKnown.Add(UndiscoveredSpells[SpellID]);
                                    HistoricalEvents.Add(new Event(Loc.En("world.discovered_the_secret_of_in", ("date", Date), ("a", a.Name), ("undiscoveredSpells", UndiscoveredSpells[SpellID].Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                    DiscoveredSpells.Add(UndiscoveredSpells[SpellID]);
                                    UndiscoveredSpells.RemoveAt(SpellID);
                                    a.DiscoveredASpell = true;
                                }
                            }

                            // Destiny
                            List<string> PossibleInfusionSpells = new List<string>();

                            if (a.Age >= a.DestinyArrivalYear && a.Profession != a.Destiny && (a.Destiny == "sorcerer" || a.Destiny == "warlock") && a.IsImmortal == false /*this will prevent multiple infusions from happening*/)
                            {
                                if (a.Destiny == "warlock")
                                {
                                    a.Profession = a.Destiny;
                                    HistoricalEvents.Add(new Event(Loc.En("world.was_infused_with_incredible_power_by", ("date", Date), ("a", a.Name), ("darkDeity", DarkDeity.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, DarkDeity, location }));
                                    a.GroupLoyalty = -10;
                                    a.IsImmortal = true;
                                    a.Level = 6;
                                    a.UpdateProficienciesToCurrentLevel();
                                    a.Inventory.AddRange(LootTableMachine("magictreasure34", true, a));
                                }
                                else if (a.Destiny == "sorcerer")
                                {
                                    a.Profession = a.Destiny;
                                    HistoricalEvents.Add(new Event(Loc.En("world.was_infused_with_incredible_power_by_2", ("date", Date), ("a", a.Name), ("lightDeity", LightDeity.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, LightDeity, location }));
                                    a.GroupLoyalty = -10;
                                    a.Level = 6;
                                    a.UpdateProficienciesToCurrentLevel();
                                    a.Inventory.AddRange(LootTableMachine("magictreasure34", true, a));
                                    a.IsImmortal = true;
                                }

                                if (a.Group != null)
                                {
                                    a.Group.Architects.Remove(a);
                                    HistoricalEvents.Add(new Event(Loc.En("world.mysteriously_disappeared_from", ("date", Date), ("a", a.Name), ("group", a.Group.Name)), location.Region, new EntityList<Entity>() { a, a.Group }));
                                    a.Group = null;
                                }

                                a.AssignSpells();
                            }
                        }



                        //also make sure that architects change their group loyalty based on actions

                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (a.Profession == "scholar" && !a.IsStudying && a.IsAlive && !a.Bound)
                            {
                                bool FoundLibrary = false;

                                // Search for a library within the current district
                                if (d.Location.Library != null && !d.Location.Library.Burned)
                                {
                                    FoundLibrary = true;
                                    a.IsStudying = true;
                                    a.StudyBuilding = d.Location.Library;
                                    HistoricalEvents.Add(new Event(Loc.En("world.began_studying_at_in", ("date", Date), ("a", a.Name), ("library", d.Location.Library.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { a, location }));
                                }

                                // If no library found, search other locations
                                if (!FoundLibrary)
                                {
                                    foreach (var Location in AllLocations)
                                    {
                                        if (Location.HomeCivilization == a.HomeLocation.HomeCivilization && Location.Library != null && !Location.Library.Burned)
                                        {
                                            a.NextMigrationLocation = Location;
                                            a.MigrationReason = (Loc.En("world.i_am_headed_to_the_library") + " ") + Location.Name + ", " + Location.Library.Name + Loc.En("world.to_study");
                                            a.IsStudying = true;
                                            a.StudyBuilding = Location.Library;
                                            string migrationEvent = Loc.En("world.heard_of_a_library_in_and", ("date", Date), ("a", a.Name), ("library", Location.Library.Name), ("location", Location.Name));
                                            string studyEvent = Loc.En("world.began_studying_at_in", ("date", Date), ("a", a.Name), ("library", Location.Library.Name), ("location", Location.Name));
                                            HistoricalEvents.Add(new Event(migrationEvent, location.Region, new EntityList<Entity>() { a, Location.Library, location }));
                                            HistoricalEvents.Add(new Event(studyEvent, location.Region, new EntityList<Entity>() { a, Location.Library, location }));
                                            FoundLibrary = true;
                                            break;
                                        }
                                    }
                                }
                            }
                        }

                        foreach (Architect a in d.ArchitectsToAdd)
                        {
                            d.DistrictArchitects.Add(a);
                        }
                        d.ArchitectsToAdd.Clear();


                        // TODO: Handle architect/architect group stability
                        // also utilize group loyalty


                        // TODO: Handle the disbanding of a Group
                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            // The player's Ascendant squads are run by the player (and AscendantOps.Tidy), not here.
                            if (IsPlayerSquad(g))
                            {
                                continue;
                            }

                            //remove dead people

                            List<Architect> architectsToRemove = new List<Architect>();

                            foreach (Architect a in g.Architects)
                            {
                                if (a.IsAlive == false)
                                {
                                    architectsToRemove.Add(a);
                                }
                            }

                            foreach (Architect a in architectsToRemove)
                            {
                                g.Architects.Remove(a);
                                if (g.Leader == a && g.Architects.Count > 0)
                                {
                                    Architect A = g.Architects[rnd.Next(g.Architects.Count)];

                                    HistoricalEvents.Add(new Event(Loc.En("world.lost_their_leader_and_took_their", ("date", Date), ("g", g.Name), ("a", a.Name), ("A", A.Name)), location.Region, new EntityList<Entity>() { g, a, A }));

                                    g.Leader = A;
                                }
                            }

                            if (g.Architects.Count() == 0)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.collapsed_in_due_to_running_out", ("date", Date), ("g", g.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g, location }));
                                GroupsToRemove.Add(g);
                                if (location.Government == g)
                                {
                                    location.Government = null;
                                }
                            }
                            else if (g.Stability < 1)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.collapsed_in_due_to_a_disagreement", ("date", Date), ("g", g.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g, location }));
                                foreach (Architect a in g.Architects)
                                {
                                    a.Group = null;
                                }
                                GroupsToRemove.Add(g);
                                if (location.Government == g)
                                {
                                    location.Government = null;
                                }
                            }
                            else if (g.MonthsOld > 60 && g.Architects.Count() <= 1 && location.Government != g)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.disbanded_to_become_an_individual_practitioner", ("date", Date), ("leader", g.Leader.Name), ("g", g.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g.Leader, g, location }));
                                g.Leader.Group = null;
                                GroupsToRemove.Add(g);
                            }
                            else if (g.MonthsOld > 180 && g.Architects.Count() == 2 && location.Government != g)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.and_disbanded_and_stopped_traveling_together", ("date", Date), ("architects", g.Architects[0].Name), ("architectsB", g.Architects[1].Name), ("g", g.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { g.Architects[0], g.Architects[1], g, location }));
                                g.Leader.Group = null;
                                GroupsToRemove.Add(g);
                            }

                        }
                        foreach (Group g in GroupsToRemove)
                        {
                            Groups.Remove(g);
                            location.GroupsAtThisLocation.Remove(g);
                        }
                        GroupsToRemove = new EntityList<Group>();

                        foreach (Group GGG in location.GroupsAtThisLocation)
                        {
                            foreach (Architect a in GGG.ArchitectsToRemove)
                            {
                                a.Group = null;
                                GGG.Architects.Remove(a);
                            }
                        }

                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            g.ArchitectsToRemove = new EntityList<Architect>();
                        }

                        //Handle recruiting of Architects to a group


                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            if (IsPlayerSquad(g))
                            {
                                continue; // the player recruits for their own squads
                            }
                            foreach (Architect a in d.DistrictArchitects)
                            {
                                if (a.Group == null && a.Profession != "sorcerer" && a.Profession != "warlock" && !a.Incapacitated && ((a.Profession != null && Game1.ConvertArchitectToGroupType.TryGetValue(a.Profession, out var pgt) ? pgt : "none") == g.Type || rnd.Next(2) == 1) && (!g.ArchitectsWhoDeclined.Contains(a)))
                                {
                                    if (rnd.Next(1, 7) == 1)
                                    {
                                        // denial
                                        if (rnd.Next(1, 5) == 1)
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.requested_to_join_but_was_denied", ("date", Date), ("a", a.Name), ("g", g.Name)), location.Region, new EntityList<Entity>() { a, g }));
                                            g.ArchitectsWhoDeclined.Add(a);
                                        }
                                        else
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.was_invited_to_join_but_decided", ("date", Date), ("a", a.Name), ("g", g.Name)), location.Region, new EntityList<Entity>() { a, g }));
                                            g.ArchitectsWhoDeclined.Add(a);
                                        }
                                    }
                                    else
                                    {
                                        // acceptance
                                        if (rnd.Next(1, 5) == 1)
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.requested_to_join_and_was_accepted", ("date", Date), ("a", a.Name), ("g", g.Name)), location.Region, new EntityList<Entity>() { a, g }));
                                            g.Architects.Add(a);
                                            g.Leader.Contacts.Add(a);
                                            a.Contacts.Add(g.Leader);
                                            a.Group = g;
                                            a.GroupLoyalty = 3;

                                            if (g.Type == "mercenary" && g.Base.Type == "outpost")
                                            {
                                                a.NextMigrationLocation = g.Base;
                                                HistoricalEvents.Add(new Event(Loc.En("world.migrated_to_s_outpost", ("date", Date), ("a", a.Name), ("g", g.Name), ("base", g.Base.Name)), location.Region, new EntityList<Entity>() { a, g, g.Base }));

                                            }
                                        }
                                        else
                                        {
                                            HistoricalEvents.Add(new Event(Loc.En("world.requested_that_join_them_and_accepted", ("date", Date), ("g", g.Name), ("a", a.Name), ("aB", a.Name)), location.Region, new EntityList<Entity>() { a, g }));
                                            g.Architects.Add(a);
                                            g.Leader.Contacts.Add(a);
                                            a.Contacts.Add(g.Leader);
                                            a.Group = g;
                                            a.GroupLoyalty = 3;


                                            if (g.Type == "mercenary" && g.Base.Type == "outpost")
                                            {
                                                a.NextMigrationLocation = g.Base;
                                                HistoricalEvents.Add(new Event(Loc.En("world.migrated_to_s_outpost", ("date", Date), ("a", a.Name), ("g", g.Name), ("base", g.Base.Name)), location.Region, new EntityList<Entity>() { a, g, g.Base }));

                                            }
                                        }
                                    }

                                }
                            }
                        }

                        // TODO: Handle Architects leaving groups due to loyalty loss or low loyalty and boredom

                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (a.Group != null && !IsPlayerSquad(a.Group))   // associates answer to the association, not this roll
                            {
                                if (a.GroupLoyalty <= 0)
                                {
                                    HistoricalEvents.Add(new Event(Loc.En("world.left_due_to_a_disagreement_with", ("date", Date), ("a", a.Name), ("group", a.Group.Name)), location.Region, new EntityList<Entity>() { a, a.Group }));
                                    a.Group.ArchitectsToRemove.Add(a);
                                    a.Group = null;
                                }
                                else if (a.GroupLoyalty <= 2 && rnd.Next(1, 100) == 1)
                                {
                                    HistoricalEvents.Add(new Event(Loc.En("world.left_due_to_lack_of_interest", ("date", Date), ("a", a.Name), ("group", a.Group.Name)), location.Region, new EntityList<Entity>() { a, a.Group }));
                                    a.Group.ArchitectsToRemove.Add(a);
                                    a.Group = null;
                                }
                            }
                        }


                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            foreach (Architect a in g.ArchitectsToRemove)
                            {
                                g.Architects.Remove(a);
                            }
                            g.ArchitectsToRemove.Clear();
                        }


                        d.ArchitectsToAdd.Clear();

                        // TODO: Handle structure building based on population and number of structures, and number of structures city can support.

                        if (!location.IsSavingUpToSettle)
                        {
                            if (location.Wealth > 5000)
                            {
                                if (SettlementTypes.Contains(location.Type))
                                {
                                    int Build = 0;

                                    if (d.IsPrimary)
                                    {
                                        Build = rnd.Next(1, 3);
                                    }
                                    else
                                    {
                                        Build = rnd.Next(1, 7);
                                    }

                                    if (Build == 1)
                                    {
                                        int BuildingDecider = rnd.Next(1, 30);
                                        string BuildingType = "";
                                        int Windows = 0;
                                        int llOf5 = 0;

                                        List<string> LightingMethods = new List<string>();
                                        List<string> PrimarySmells = new List<string>();
                                        EntityList<Material> Materials = new EntityList<Material>();


                                        if (BuildingDecider < 15)
                                        {
                                            BuildingType = "house";
                                            Materials.Add(location.HomeCivilization.CulturalWood);
                                            Windows = rnd.Next(0, 2);
                                            location.Wealth = location.Wealth - 1000;
                                        }
                                        else if (BuildingDecider < 17)
                                        {
                                            BuildingType = "shrine";
                                            Windows = rnd.Next(0, 3);
                                            Materials.Add(location.HomeCivilization.CulturalStone);
                                            location.Wealth = location.Wealth - 2000;
                                        }
                                        else if (BuildingDecider < 19 && location.Districts.IndexOf(d) == 0 && location.Library == null)
                                        {
                                            BuildingType = "library";
                                            Windows = rnd.Next(0, 4);
                                            Materials.Add(location.HomeCivilization.CulturalWood);
                                            location.Wealth = location.Wealth - 2000;
                                        }
                                        else if (BuildingDecider < 21 && d.Taverns.Count < (int)Math.Round((decimal)(d.Population() / 75), 0, MidpointRounding.ToPositiveInfinity))
                                        {
                                            BuildingType = "tavern";
                                            Windows = rnd.Next(0, 2);
                                            Materials.Add(location.HomeCivilization.CulturalWood);
                                            location.Wealth = location.Wealth - 2500;
                                            location.PassiveStructuralIncome += 1;
                                        }
                                        else if (BuildingDecider < 22)
                                        {
                                            BuildingType = "forge";
                                            Windows = rnd.Next(0, 2);
                                            Materials.Add(location.HomeCivilization.CulturalStone);
                                            location.Wealth = location.Wealth - 3000;
                                            location.PassiveStructuralIncome += 1;
                                        }
                                        else if (BuildingDecider < 23)
                                        {
                                            BuildingType = "watchtower";
                                            Windows = 0;
                                            Materials.Add(location.HomeCivilization.CulturalWood);
                                            Materials.Add(location.HomeCivilization.CulturalStone);
                                            location.Wealth = location.Wealth - 2500;
                                        }
                                        else if (location.Market == null && location.Districts.IndexOf(d) == 0)
                                        {
                                            BuildingType = "market";
                                            Windows = 0;
                                            Materials.Add(location.HomeCivilization.CulturalWood);
                                            Materials.Add(location.HomeCivilization.CulturalCloth);
                                            location.Wealth = location.Wealth - 2500;
                                            location.PassiveStructuralIncome += 2;
                                        }
                                        else
                                        {
                                            BuildingType = "big house";
                                            Windows = rnd.Next(0, 5);
                                            Materials.Add(location.HomeCivilization.CulturalWood);
                                            location.Wealth = location.Wealth - 1500;
                                        }

                                        while (LightingMethods.Count() == 0)
                                        {
                                            foreach (string S in location.PrimaryLightingStyles)
                                            {
                                                if (rnd.Next(1, 4) != 1)
                                                {
                                                    LightingMethods.Add(S);
                                                }
                                            }
                                        }


                                        //find an owner if you want lul
                                        EntityList<Group> PotentialGroups = new EntityList<Group>();

                                        if (BuildingType == "shrine")
                                        {
                                            foreach (Group g in location.GroupsAtThisLocation)
                                            {
                                                if (g.Type == "religious")
                                                {
                                                    PotentialGroups.Add(g);
                                                }
                                            }
                                        }
                                        else if (BuildingType == "market")
                                        {
                                            foreach (Group g in location.GroupsAtThisLocation)
                                            {
                                                if (g.Type == "trade")
                                                {
                                                    PotentialGroups.Add(g);
                                                }
                                            }
                                        }
                                        else if (BuildingType == "watchtower")
                                        {
                                            foreach (Group g in location.GroupsAtThisLocation)
                                            {
                                                if (g.Type == "mercenary" || g.Type == "military")
                                                {
                                                    PotentialGroups.Add(g);
                                                }
                                            }
                                        }
                                        else if (BuildingType != "big house")
                                        {
                                            foreach (Group g in location.GroupsAtThisLocation)
                                            {
                                                PotentialGroups.Add(g);
                                            }
                                        }

                                        Block DecidedBlock = d.DistrictMap[rnd.Next(0, 49)];

                                        Structure s = new Structure(BuildingType, new EntityList<Object>(), new EntityList<Room>(), DecidedBlock, Materials, PrimarySmells, LightingMethods, llOf5, Windows, (int)Math.Round(Cycle / 290304000));

                                        if (s.Type == "tavern")
                                        {
                                            d.Taverns.Add(s);
                                        }
                                        else if (s.Type == "market")
                                        {
                                            location.Market = s;
                                        }
                                        else if (s.Type == "library")
                                        {
                                            location.Library = s;
                                        }

                                        if (PotentialGroups.Count() == 0)
                                        {
                                            s.Owner = null;
                                        }
                                        else
                                        {
                                            s.Owner = PotentialGroups[rnd.Next(PotentialGroups.Count())];
                                        }

                                        if (s.Type != "house" && s.Type != "big house")
                                        {
                                            if (s.Owner == null)
                                            {
                                                HistoricalEvents.Add(new Event(Loc.En("world.a_was_founded_by_the_people", ("date", Date), ("s", s.Name), ("type", s.Type), ("location", location.Name)), location.Region, new EntityList<Entity>() { s, location }));
                                            }
                                            else
                                            {
                                                HistoricalEvents.Add(new Event(Loc.En("world.a_was_founded_by", ("date", Date), ("s", s.Name), ("type", s.Type), ("owner", s.Owner.Name)), location.Region, new EntityList<Entity>() { s, s.Owner }));
                                            }
                                        }


                                        DecidedBlock.Structures.Add(s);
                                        if (s.Type == "big house")
                                        {
                                            Homes.Assign(location); // a notable resident moves in (Homes.cs)
                                        }
                                    }
                                }
                            }
                        }

                        // TODO: Handle architect/architect group creating a new location

                        bool breaken = false;

                        //regular architects leaving to go make sites

                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            if (location.Government != g && location.Wealth > 5000 && location.IsSavingUpToSettle && location.TruePopulation() > 100 && location.ColonizationDesire > 0 && new List<string> { "town", "city", "camp", "village" }.Contains(location.Type))
                            {
                                //start looking for a new location to find

                                int Attempts = 0;

                                while (Attempts < 10)
                                {
                                    int XChange = rnd.Next(-5, 6);
                                    int ZChange = rnd.Next(-5, 6);

                                    if (!(location.Region.X + XChange < 0 || location.Region.X + XChange > Width - 1 || location.Region.Z + ZChange < 0 || location.Region.Z + ZChange > Length - 1))
                                    {
                                        if (WorldMap[(location.Region.X + XChange) + (location.Region.Z + ZChange) * Width].Biome != "ocean" && WorldMap[(location.Region.X + XChange) + (location.Region.Z + ZChange) * Width].Biome != "void" && WorldMap[(location.Region.X + XChange) + (location.Region.Z + ZChange) * Width].Biome != "snowpeak" && WorldMap[(location.Region.X + XChange) + (location.Region.Z + ZChange) * Width].Biome != "mountain" && WorldMap[(location.Region.X + XChange) + (location.Region.Z + ZChange) * Width].Location == null && WorldMap[(location.Region.X + XChange) + (location.Region.Z + ZChange) * Width].Blight == Purity)
                                        {
                                            // Check if group has at least one member from the humanoid races
                                            bool hasHumanoid = g.Architects.Any(a => HumanoidRaces.Contains(a.Race));

                                            if (hasHumanoid)
                                            {
                                                // Rest of the existing code for settling..
                                                Race primaryRace = g.Architects.First(a => HumanoidRaces.Contains(a.Race)).Race;

                                                // Code for wealth deduction, race count, and other settlement logic
                                                int PopulationFollowing = rnd.Next(location.TruePopulation() / 10, location.TruePopulation() / 5);

                                                if (g.Architects.Count() * 50 > 5000)
                                                {
                                                    location.Wealth -= 5000;
                                                }
                                                else
                                                {
                                                    location.Wealth -= g.Architects.Count() * 50;
                                                }


                                                // Dictionary to keep track of race counts
                                                Dictionary<Race, int> raceCounts = new Dictionary<Race, int>();

                                                // Counting the races
                                                foreach (Architect a in g.Architects)
                                                {
                                                    if (!raceCounts.ContainsKey(a.Race))
                                                    {
                                                        raceCounts[a.Race] = 0;
                                                    }
                                                    raceCounts[a.Race]++;
                                                }

                                                // Now primaryRace holds the Race object with the highest count

                                                LocationBuilderPacket l = new LocationBuilderPacket(g, location.Region.X + XChange, location.Region.Z + ZChange, "camp", primaryRace, PopulationFollowing, location.MaxColonizationDesire - 1, location.HomeCivilization, new EntityList<Object>(), location, "none");
                                                LocationBuilderPackets.Add(l);

                                                // Adjusting population following the settlement
                                                if (d.UnplacedPopulation > PopulationFollowing)
                                                {
                                                    d.UnplacedPopulation = (d.UnplacedPopulation - PopulationFollowing) + 5;
                                                }
                                                else
                                                {
                                                    d.UnplacedPopulation = 5;
                                                }

                                                location.ColonizationDesire = location.ColonizationDesire - 1;
                                                location.GroupsAtThisLocationToRemove.Add(g);
                                                location.IsSavingUpToSettle = false;

                                                breaken = true;
                                                break;
                                            }
                                            else
                                            {
                                                continue; // Continue to the next iteration if no settlement occurs
                                            }
                                        }
                                    }

                                    Attempts++;
                                }
                                if (breaken == true)
                                {
                                    break;
                                }
                            }
                        }
                        foreach (Group g in location.GroupsAtThisLocationToRemove)
                        {
                            location.GroupsAtThisLocation.Remove(g);
                        }

                        //warlock or sorcerer goes to build a spire

                        foreach (Architect a in d.DistrictArchitects)
                        {
                            if (!a.IsCalamity && (a.Profession == "warlock" || a.Profession == "sorcerer") && location.Type != "spire" && a.BuiltSpire == false)
                            {
                                //hunt an unnoccupied location

                                a.BuiltSpire = true;

                                // an empty spire first
                                var emptySpire = AllLocations.Where(sp => sp != null && sp.Type == "spire" && sp.TruePopulation() == 0
                                                                         && !(sp.Government is Architect sg && sg.IsAlive && !sg.Incapacitated && sg.HomeLocation == sp))
                                                             .OrderBy(sp => Math.Abs(sp.X - location.X) + Math.Abs(sp.Z - location.Z)).ThenBy(sp => sp.ID).FirstOrDefault();
                                if (emptySpire != null)
                                {
                                    var before = emptySpire.Government as Architect;
                                    emptySpire.Government = a;
                                    a.HomeLocation = emptySpire;
                                    if (!a.OppositionTags.Contains("intruders"))
                                    {
                                        a.OppositionTags.Add("intruders");
                                    }
                                    a.InteractionLocation = emptySpire;
                                    a.NextMigrationLocation = emptySpire;
                                    a.MigrationReason = Loc.En("world.i_have_claimed_a_spire_of");
                                    HistoricalEvents.Add(new Event(Loc.En("world.a_claimed_the_abandoned_spire", ("date", Date), ("a", a.Name), ("profession", a.Profession), ("emptySpire", emptySpire.Name), ("T", (before != null ? $", once {before.Name}'s" : ""))), emptySpire.Region, new EntityList<Entity>() { a, emptySpire }));
                                    continue;
                                }

                                bool Found = false;

                                int X = 0;
                                int Z = 0;

                                while (!Found)
                                {
                                    X = rnd.Next(Width);
                                    Z = rnd.Next(Length);

                                    if (WorldMap[X + Z * Width].Location == null && WorldMap[X + Z * Width].Biome != "void")
                                    {
                                        Found = true;
                                    }
                                }

                                LocationBuilderPacket l = new LocationBuilderPacket(a, X, Z, "spire", GetRace(""), 0, 0, a.Location.HomeCivilization, new EntityList<Object>(), location, "none");
                                LocationBuilderPackets.Add(l);
                            }
                        }

                        // adventuring group builds an outpost to store their items
                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            if (g.Type == "mercenary" && g.Architects.Count() >= 3)
                            {
                                // Before building a new outpost, move into an abandoned one nearby (its garrison all dead).
                                if (g.Base.Type != "outpost" && g.Leader?.Location != null)
                                {
                                    var abandoned = AllLocations.FirstOrDefault(al => al != null && al != location && al.Type == "outpost" && al.TruePopulation() == 0
                                        && Math.Abs(al.X - g.Leader.Location.X) <= 10 && Math.Abs(al.Z - g.Leader.Location.Z) <= 10
                                        && !(al.Government is Group og && og != g && og.Architects.Any(x => x != null && x.IsAlive)));
                                    if (abandoned != null)
                                    {
                                        abandoned.Government = g;
                                        g.Base = abandoned;
                                        if (!abandoned.GroupsAtThisLocation.Contains(g))
                                        {
                                            abandoned.GroupsAtThisLocation.Add(g);
                                        }
                                        location.GroupsAtThisLocationToRemove.Add(g);
                                        if (location.Government == g)
                                        {
                                            location.Government = null;
                                        }
                                        if (g.HomeFaction != null && !g.HomeFaction.Outposts.Contains(abandoned))
                                        {
                                            g.HomeFaction.Outposts.Add(abandoned);
                                        }
                                        foreach (Architect a in g.Architects)
                                        {
                                            if (a == null || !a.IsAlive)
                                            {
                                                continue;
                                            }
                                            a.Level = Math.Max(a.Level, 4);
                                            a.UpdateProficienciesToCurrentLevel();
                                            a.Strength = Math.Max(4, a.Strength);
                                            a.NextMigrationLocation = abandoned;
                                            a.HomeLocation = abandoned;
                                        }
                                        HistoricalEvents.Add(new Event(Loc.En("world.took_over_the_abandoned_outpost", ("date", Date), ("g", g.Name), ("abandoned", abandoned.Name)), abandoned.Region, new EntityList<Entity>() { g, abandoned }));
                                        continue;
                                    }
                                }
                                if (g.Base.Type != "outpost")
                                {
                                    //find a location
                                    List<(int, int)> PossibleLocations = new List<(int, int)>();

                                    for (int SearchingX = -10; SearchingX < 10; SearchingX++)
                                    {
                                        for (int SearchingZ = -10; SearchingZ < 10; SearchingZ++)
                                        {
                                            if (g.Leader.Location.X + SearchingX > 0 && g.Leader.Location.X + SearchingX < Width && g.Leader.Location.Z + SearchingZ > 0 && g.Leader.Location.Z + SearchingZ < Length)
                                            {
                                                if (WorldMap[(g.Leader.Location.X + SearchingX) + (g.Leader.Location.Z + SearchingZ) * Length].Location == null && WorldMap[(g.Leader.Location.X + SearchingX) + (g.Leader.Location.Z + SearchingZ) * Length].Biome != "ocean" && WorldMap[(g.Leader.Location.X + SearchingX) + (g.Leader.Location.Z + SearchingZ) * Length].Biome != "void")
                                                {
                                                    PossibleLocations.Add((g.Leader.Location.X + SearchingX, g.Leader.Location.Z + SearchingZ));
                                                }
                                            }
                                        }
                                    }

                                    if (PossibleLocations.Count() > 0)
                                    {
                                        (int, int) Coords = PossibleLocations[rnd.Next(PossibleLocations.Count())];
                                        LocationBuilderPacket l = new LocationBuilderPacket(g, Coords.Item1, Coords.Item2, "outpost", GetRace(""), 0, 0, g.Leader.Location.HomeCivilization, new EntityList<Object>(), location, "none");
                                        location.GroupsAtThisLocationToRemove.Add(g);

                                        foreach (Architect a in g.Architects)
                                        {
                                            a.Level = 4;
                                            a.UpdateProficienciesToCurrentLevel();
                                            a.Strength = Math.Max(4, a.Strength);
                                            a.KitOutArchitect("generic4");
                                        }

                                        if (location.Government == g)
                                        {
                                            location.Government = null;
                                        }
                                        LocationBuilderPackets.Add(l);
                                    }
                                }
                            }
                        }

                        foreach (Group g in location.GroupsAtThisLocationToRemove)
                        {
                            location.GroupsAtThisLocation.Remove(g);
                        }
                        location.GroupsAtThisLocationToRemove = new EntityList<Group>();



                        //colossal creates a legendary artifact and builds a sanctum to protect it

                        foreach (Architect a in Colossals)
                        {
                            if (!a.HasMadeALegendaryArtifact && rnd.Next(1, 10000 * MonthToDayConstant) == 1 && UndiscoveredLegendarySpells.Count() > 1)
                            {
                                Entity Spell = UndiscoveredLegendarySpells[rnd.Next(UndiscoveredLegendarySpells.Count())];
                                UndiscoveredLegendarySpells.Remove(Spell);
                                DiscoveredLegendarySpells.Add(Spell);

                                a.HasMadeALegendaryArtifact = true;

                                Object o = new Object("", Game1.PossibleMagicalItems[rnd.Next(Game1.PossibleMagicalItems.Count())], new EntityList<Material> { Metals[rnd.Next(Metals.Count())] }, false, false, null, a, 5, false, null, null, null, false);
                                o.Name = Naming.Unique(this, Naming.Kind.Item, o, Game1.GameWorld.rnd);
                                o.SpecialKnowledge = Spell;
                                o.Owner = a;

                                string MagicPhrase = "";

                                if (Spell.Metadata == "ethereal rupture")
                                {
                                    MagicPhrase = Loc.En("world.ravaging_the_land_with_fractal_exposure");
                                }
                                else if (Spell.Metadata == "emergence")
                                {
                                    MagicPhrase = Loc.En("world.summoning_the_fallen");
                                }
                                else if (Spell.Metadata == "eternal bind")
                                {
                                    MagicPhrase = Loc.En("world.enslaving_all_to_its_will");
                                }
                                else if (Spell.Metadata == "expunge")
                                {
                                    MagicPhrase = Loc.En("world.banishing_legends_places_and_ideas");
                                }
                                else if (Spell.Metadata == "echo")
                                {
                                    MagicPhrase = Loc.En("world.assembling_an_echo_of_a_legend");
                                }


                                //find a sanctum location

                                bool Found = false;

                                int X = 0;
                                int Z = 0;

                                while (!Found)
                                {
                                    X = rnd.Next(Width);
                                    Z = rnd.Next(Length);

                                    if (WorldMap[X + Z * Width].Location == null && WorldMap[X + Z * Width].Biome != "void" && WorldMap[X + Z * Width].Biome != "ocean")
                                    {
                                        Found = true;
                                    }
                                }


                                HistoricalEvents.Add(new Event(Loc.En("world.created_a_legendary_capable_of", ("date", Date), ("a", a.Name), ("o", o.Name), ("materials", o.Materials[0].Name), ("type", o.Type), ("magicPhrase", MagicPhrase)), WorldMap[X + Z * 128], new EntityList<Entity>() { a, o }));

                                LocationBuilderPacket l = new LocationBuilderPacket(a, X, Z, "sanctum", GetRace(""), 0, 0, null, new EntityList<Object> { o }, location, "none");
                                LocationBuilderPackets.Add(l);
                            }
                        }


                        //start saving up to settle


                        if (rnd.Next(1, 500 * MonthToDayConstant) == 1 && location.TruePopulation() > 150 && location.ColonizationDesire > 0)
                        {
                            location.IsSavingUpToSettle = true;
                        }
                        if (location.TruePopulation() < 100)
                        {
                            location.IsSavingUpToSettle = false;
                        }

                        foreach (Architect a in d.ArchitectsToRemove)
                        {
                            d.DistrictArchitects.Remove(a);
                        }
                        d.ArchitectsToRemove.Clear();

                        //Architects die lul

                        foreach (Architect a in d.DistrictArchitects)
                        {
                            //immortality boons

                            if (a.IsImmortal && a.RecievedImmortalityBuff == false)
                            {
                                a.DoIDieOfOldAge = false;
                                a.RecievedImmortalityBuff = true;
                                a.TerminalAge = a.TerminalAge + (rnd.Next(40, 200));
                            }
                        }

                        foreach (Architect a in d.ArchitectsToRemove)
                        {
                            d.DistrictArchitects.Remove(a);
                        }
                        d.ArchitectsToRemove.Clear();


                        foreach (Group g in location.GroupsAtThisLocation)
                        {
                            foreach (Architect a in g.ArchitectsToRemove)
                            {
                                g.Architects.Remove(a);
                            }
                        }
                        foreach (Group g in GroupsToRemove)
                        {
                            Groups.Remove(g);
                            location.GroupsAtThisLocation.Remove(g);
                        }
                        GroupsToRemove = new EntityList<Group>();



                        // TODO: Handle Architect/architect groups moving into/taking structures.

                        // TODO: Handle craftsmen making stuff and instruments
                        // TODO: Handle musicians creating new musical forms
                        // TODO: Handle travel. Remember to remove the group's leader from the location when the leader moves and do the FIFTY OTHER THING  RWHIOWEH RIHIDSAFBISUOEFWSEY



                    }

                    GenProfile.Sub("loc: districts");
                    //Handle location type changes

                    if (location.Type == "camp" && location.TruePopulation() > 10)
                    {
                        location.Type = "village";
                    }
                    if (location.Type == "village" && location.TruePopulation() > 200)
                    {
                        location.Type = "town";
                    }
                    if (location.Type == "town" && location.TruePopulation() > 500)
                    {
                        location.Type = "city";
                    }



                    //outposts send out calls


                    // Skip quietly when the pieces don't line up
                    if (rnd.Next(1, 20 * MonthToDayConstant) == 1 && location.Type == "outpost" && location.TruePopulation() < 4
                        && (location.Government == null || (location.Government is Group og0 && og0.Base != null)))
                    {
                        var sources = new List<Location>();
                        if (location.HomeCivilization?.Capitol != null && location.HomeCivilization.Capitol != location && location.HomeCivilization.Capitol.Districts.Count > 0)
                        {
                            sources.Add(location.HomeCivilization.Capitol);
                        }
                        sources.AddRange(AllLocations.Where(al => al != null && al != location && SettlementTypes.Contains(al.Type) && al.Districts.Count > 0
                            && Math.Abs(al.X - location.X) <= 12 && Math.Abs(al.Z - location.Z) <= 12)
                            .OrderBy(al => Math.Abs(al.X - location.X) + Math.Abs(al.Z - location.Z)).Take(3));

                        Group GG = location.Government as Group;
                        int wanted = 4 - location.TruePopulation() + 1;
                        foreach (Architect a in sources.Distinct().SelectMany(s => s.Districts[0].DistrictArchitects).ToList())
                        {
                            if (wanted <= 0)
                            {
                                break;
                            }
                            if (a != null && a.IsAlive && !a.Bound && !a.IsCalamity && (GG == null || a != GG.Leader) && a.Group == null && a.HookedObjective == null)
                            {
                                if (GG == null)
                                {
                                    GG = new Group(new EntityList<Architect>(), "mercenary", a, location);
                                    location.Government = GG;
                                    if (!location.GroupsAtThisLocation.Contains(GG))
                                    {
                                        location.GroupsAtThisLocation.Add(GG);
                                    }
                                    HistoricalEvents.Add(new Event(Loc.En("world.a_new_mercenary_band_moved_into", ("date", Date), ("gG", GG.Name), ("location", location.Name)), location.Region, new EntityList<Entity>() { GG, location }));
                                }
                                wanted--;
                                GG.Architects.Add(a);
                                if (GG.Leader == null || !GG.Leader.IsAlive)
                                {
                                    GG.Leader = a;
                                }
                                GG.Leader.Contacts.Add(a);
                                a.Contacts.Add(GG.Leader);
                                a.Group = GG;
                                a.GroupLoyalty = 3;
                                a.Profession = "mercenary";
                                a.OppositionTags.Add("intruders");
                                // trained and kitted like the outpost's founders
                                a.Level = Math.Max(a.Level, 4);
                                a.UpdateProficienciesToCurrentLevel();
                                a.Strength = Math.Max(4, a.Strength);
                                a.KitOutArchitect("generic4");
                                a.NextMigrationLocation = GG.Base;
                                a.HomeLocation = GG.Base;
                                HistoricalEvents.Add(new Event(Loc.En("world.was_recruited_by_and_migrated_to", ("date", Date), ("a", a.Name), ("gG", GG.Name), ("base", GG.Base.Name)), location.Region, new EntityList<Entity>() { a, GG, GG.Base }));
                            }
                        }
                    }


                    //captiols build special procgen sites


                    if (rnd.Next(1, 1000 * MonthToDayConstant) == 1 && location.IsCapitol && SettlementTypes.Contains(location.Type))
                    {
                        // Decide what type of structure you're going to make


                        string SType = new List<string>() { "observatory", "library", "conservatory", "prison", "tomb", "gallery", "armory" }[rnd.Next(7)];

                        if (!HasTombBeenBuilt)
                        {
                            SType = "tomb";
                        }

                        HasTombBeenBuilt = true;


                        // List to store all valid locations
                        List<(int, int)> validLocations = new List<(int, int)>();

                        // Search for valid locations
                        for (int SearchingX = -10; SearchingX <= 10; SearchingX++)
                        {
                            for (int SearchingZ = -10; SearchingZ <= 10; SearchingZ++)
                            {
                                int X = location.X + SearchingX;
                                int Z = location.Z + SearchingZ;
                                if (X >= 0 && X < Width && Z >= 0 && Z < Length && WorldMap[X + Z * Width].Location == null && WorldMap[X + Z * Width].Biome != "void")
                                {
                                    validLocations.Add((X, Z));
                                }
                            }
                        }

                        // If there are valid locations, pick a random one
                        if (validLocations.Count() > 0)
                        {
                            var selectedLocation = validLocations[rnd.Next(validLocations.Count())];
                            int selectedX = selectedLocation.Item1;
                            int selectedZ = selectedLocation.Item2;

                            // Decide people to send there
                            EntityList<Architect> PossibleArchitects = new EntityList<Architect>();

                            foreach (District d in location.Districts)
                            {
                                foreach (Architect a in d.DistrictArchitects)
                                {
                                    if (!a.IsCalamity && !a.IsColossal /*lol a serpent was tryna build an observatory :( */ && !(location.Government is Architect && (Architect)location.Government == a) && a.Group == null)
                                    {
                                        PossibleArchitects.Add(a);
                                    }
                                }
                            }

                            EntityList<Architect> DecidedArchitects = new EntityList<Architect>();
                            int Amount = rnd.Next(1, 6);

                            if (PossibleArchitects.Count() >= Amount)
                            {
                                for (int i = 0; i < Amount; i++)
                                {
                                    int index = rnd.Next(PossibleArchitects.Count());
                                    DecidedArchitects.Add(PossibleArchitects[index]);
                                    PossibleArchitects.RemoveAt(index);
                                }
                            }
                            else
                            {
                                DecidedArchitects = new EntityList<Architect>(PossibleArchitects);
                            }

                            if (DecidedArchitects.Count() > 0)
                            {
                                LocationBuilderPacket l = new LocationBuilderPacket(DecidedArchitects[0], selectedX, selectedZ, SType, GetRace(""), 0, rnd.Next(3), DecidedArchitects[0].HomeLocation?.HomeCivilization ?? location.HomeCivilization, new EntityList<Object>(), location, "none");
                                LocationBuilderPackets.Add(l);
                            }


                        }
                    }


                    GenProfile.Sub("loc: type changes/outposts/capitol");
                    //update outcast civ data

                    Dictionary<string, string> OutcastCivToStructure = new Dictionary<string, string>
                            {
                                { "druid", "preserve" },
                                { "pirate", "cove" },
                                { "cultist", "monastery" },
                                { "anarchist", "commune" },
                                { "scavenger", "hoard" }
                            };

                    string OutcastCivType = "";

                    foreach (var kvp in OutcastCivToStructure)
                    {
                        if (kvp.Value == location.Type)
                        {
                            OutcastCivType = kvp.Key;
                            break;
                        }
                    }

                    if (OutcastCivType != "") //this also means that theyre an outcast civ in general
                    {
                        //recruitment

                        // Define the outcast civilization types and their professions
                        Dictionary<string, List<string>> outcastProfessions = new Dictionary<string, List<string>>()
                        {
                            { "druid", new List<string> { "gardener", "druidcrafter", "archdruid" } },
                            { "scavenger", new List<string> { "salvager", "constructor", "scraplord" } },
                            { "cultist", new List<string> { "cultist", "priest", "intermediary" } },
                            { "pirate", new List<string> { "swashbuckler", "deadeye", "captain" } },
                            { "anarchist", new List<string> { "disruptor", "bomber", "inspiration" } }
                        };

                        if (rnd.Next(1, 100 * MonthToDayConstant) == 1)
                        {
                            if (rnd.Next(2) == 0)
                            {
                                HistoricalEvents.Add(new Event(Loc.En("world.a_group_of_s_migrated_to", ("date", Date), ("outcastCivType", OutcastCivType), ("location", location.Name)), location.Region, new EntityList<Entity>() { location }));
                                location.Districts[0].UnplacedPopulation += rnd.Next(15, 30);
                            }
                            else
                            {
                                EntityList<Architect> PossibleArch = new EntityList<Architect>();
                                foreach (Architect a in AllHistoricalArchitects)
                                {
                                    if (a.Group == null && !a.IsColossal && !Calamity.Contains(a) && !a.Incapacitated && a.Location != null && a.Location.HomeCivilization != null && a.Profession != "sorcerer" && a.Profession != "warlock" && !new string[] { "shadeheart", "icosidodecahedron", "hypernexus" }.Contains(a.Race.Name))
                                    {
                                        PossibleArch.Add(a);
                                    }
                                }

                                if (PossibleArch.Count() > 0)
                                {
                                    Architect Migrator = PossibleArch[rnd.Next(PossibleArch.Count())];
                                    Migrator.NextMigrationLocation = location;
                                    Migrator.MigrationReason = (Loc.En("world.i_feel_called_by_the") + " ") + OutcastCivType + (Loc.En("world.s_of") + " ") + location.Name + ".";

                                    HistoricalEvents.Add(new Event(Loc.En("world.felt_called_by_the_s_of", ("date", Date), ("migrator", Migrator.Name), ("outcastCivType", OutcastCivType), ("location", location.Name)), location.Region, new EntityList<Entity>() { Migrator, location }));

                                    // Assign profession based on OutcastCivType
                                    if (outcastProfessions.ContainsKey(OutcastCivType))
                                    {
                                        List<string> professions = outcastProfessions[OutcastCivType];
                                        int professionRoll = rnd.Next(100);

                                        if (professionRoll < 80)
                                        {
                                            Migrator.Profession = professions[0];
                                        }
                                        else if (professionRoll < 95)
                                        {
                                            Migrator.Profession = professions[1];
                                        }
                                        else
                                        {
                                            Migrator.Profession = professions[2];
                                        }
                                    }

                                    if (OutcastCivType == "druid")
                                    {
                                        Migrator.Clothing.Clear();   // underwear is drawn on now, not an item

                                        Migrator.AddCulturalClothing(Migrator.Location.HomeCivilization.CulturalHeadwear, Fibers[rnd.Next(Fibers.Count())]);
                                        Migrator.AddCulturalClothing(Migrator.Location.HomeCivilization.CulturalNeckwear, Fibers[rnd.Next(Fibers.Count())]);
                                        Migrator.AddCulturalClothing(Migrator.Location.HomeCivilization.CulturalBodywear, Fibers[rnd.Next(Fibers.Count())]);
                                        Migrator.AddCulturalClothing(Migrator.Location.HomeCivilization.CulturalLegwear, Fibers[rnd.Next(Fibers.Count())]);
                                        Migrator.AddCulturalClothing(Migrator.Location.HomeCivilization.CulturalHandwear, Fibers[rnd.Next(Fibers.Count())]);
                                        Migrator.AddCulturalClothing(Migrator.Location.HomeCivilization.CulturalFootwear, Fibers[rnd.Next(Fibers.Count())]);

                                        foreach (Object o in Migrator.Clothing)
                                        {
                                            o.DyedColor = "green";
                                        }

                                        Migrator.SpellsKnown.Add(AllSpells.First(e => e.Metadata == "emergent growth"));
                                    }
                                }
                            }
                        }


                        //spread

                        if (location.TruePopulation() > 80 && location.ColonizationDesire > 0)
                        {
                            // List to store all valid locations
                            List<(int X, int Z, string Dockside)> validLocations = new List<(int X, int Z, string Dockside)>();

                            int centerX = location.X;
                            int centerZ = location.Z;

                            // Iterate over a 9x9 area centered at location.X and location.Z
                            for (int TryX = centerX - 4; TryX <= centerX + 4; TryX++)
                            {
                                for (int TryZ = centerZ - 4; TryZ <= centerX + 4; TryZ++)
                                {
                                    // Check a square of size 5 centered around (TryX, TryZ)
                                    bool validLocation = true;
                                    for (int i = TryX - 3; i <= TryX + 3 && validLocation; i++)
                                    {
                                        for (int j = TryZ - 3; j <= TryZ + 3 && validLocation; j++)
                                        {
                                            // Check if any region inside the area's Region.Location is not equal to null
                                            if (i < 0 || i >= Width || j < 0 || j >= Length ||
                                                WorldMap[i + j * Width].Biome == "void" ||
                                                WorldMap[i + j * Width].Location != null)
                                            {
                                                validLocation = false;
                                            }
                                        }
                                    }

                                    if (validLocation)
                                    {
                                        bool SpecificConditionsMet = false;
                                        string dockside = null;

                                        if (OutcastCivType == "druid")
                                        {
                                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "forest");
                                        }
                                        else if (OutcastCivType == "pirate")
                                        {
                                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "ocean" &&
                                                ((WorldMap[(TryX) + (TryZ + 1) * Width].Biome != "ocean") ||
                                                 (WorldMap[(TryX) + (TryZ - 1) * Width].Biome != "ocean") ||
                                                 (WorldMap[(TryX - 1) + (TryZ) * Width].Biome != "ocean") ||
                                                 (WorldMap[(TryX + 1) + (TryZ) * Width].Biome != "ocean")));

                                            if (SpecificConditionsMet)
                                            {
                                                List<string> docksideOptions = new List<string>();
                                                if (WorldMap[(TryX) + (TryZ + 1) * Width].Biome != "ocean")
                                                {
                                                    docksideOptions.Add("south");
                                                }
                                                if (WorldMap[(TryX) + (TryZ - 1) * Width].Biome != "ocean")
                                                {
                                                    docksideOptions.Add("north");
                                                }
                                                if (WorldMap[(TryX - 1) + (TryZ) * Width].Biome != "ocean")
                                                {
                                                    docksideOptions.Add("west");
                                                }
                                                if (WorldMap[(TryX + 1) + (TryZ) * Width].Biome != "ocean")
                                                {
                                                    docksideOptions.Add("east");
                                                }

                                                if (docksideOptions.Count() > 0)
                                                {
                                                    dockside = docksideOptions[rnd.Next(docksideOptions.Count())];
                                                }
                                            }
                                        }
                                        else if (OutcastCivType == "cultist")
                                        {
                                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "snowpeak");
                                        }
                                        else if (OutcastCivType == "anarchist")
                                        {
                                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome == "desert");
                                        }
                                        else if (OutcastCivType == "scavenger")
                                        {
                                            SpecificConditionsMet = (WorldMap[TryX + TryZ * Width].Biome != "ocean");
                                        }

                                        if (SpecificConditionsMet)
                                        {
                                            validLocations.Add((TryX, TryZ, dockside));
                                        }
                                    }
                                }
                            }

                            if (validLocations.Count() > 0)
                            {
                                var (FoundX, FoundZ, FoundDockside) = validLocations[rnd.Next(validLocations.Count())];
                                LocationBuilderPacket l = new LocationBuilderPacket(null, FoundX, FoundZ, location.Type, GetRace(""), rnd.Next(4, 10), location.MaxColonizationDesire - 1, location.HomeCivilization, new EntityList<Object>(), location, FoundDockside);
                                LocationBuilderPackets.Add(l);

                            }
                            else
                            {
                                // We won't do anything this time, it's cool
                            }
                        }



                    }

                    GenProfile.Sub("loc: outcast civs");
                    //districts you waited to place

                    foreach (District d in location.DistrictsToAdd)
                    {
                        location.Districts.Add(d);
                    }



                    location.DistrictsToAdd = new EntityList<District>();
                }



                //Place the locations you waited to place

                // Pre-process to ensure unique (X, Z) coordinates for LocationBuilderPackets
                GenProfile.Mark("location packets");
                HashSet<(int, int)> usedCoordinates = new HashSet<(int, int)>();



                foreach (LocationBuilderPacket l in LocationBuilderPackets)
                {
                    // Ensure the initial coordinates are unique and valid
                    while (usedCoordinates.Contains((l.X, l.Z)) || l.X <= 0 || l.X >= Width || l.Z <= 0 || l.Z >= Length || WorldMap[l.X + l.Z * Width].Biome == "void" || WorldMap[l.X + l.Z * Width].Location != null)
                    {
                        // Adjust X and Z by small amounts
                        l.X = Math.Max(1, Math.Min(Width - 1, l.X + rnd.Next(-1, 2)));
                        l.Z = Math.Max(1, Math.Min(Length - 1, l.Z + rnd.Next(-1, 2)));
                    }
                    usedCoordinates.Add((l.X, l.Z));
                }


                foreach (LocationBuilderPacket l in LocationBuilderPackets)
                {
                    //build locations
                    Location NewLocation = new Location(l.Type, l.PrimaryRace, l.MiscPopulation, rnd.Next(1000, 4000), l.ColonizationDesire, l.X, l.Z, l.HomeCivilization, WorldMap[l.X + l.Z * Width], l.Dockside);

                    if (l.Type == "camp")
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.after_preparing_for_years_left_with", ("date", Date), ("government", l.Government.Name), ("baseLocation", l.BaseLocation.Name), ("miscPopulation", l.MiscPopulation), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, l.BaseLocation, NewLocation }));
                    }
                    else if (l.Type == "spire")
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.left_and_constructed_a_glorious_spire", ("date", Date), ("government", l.Government.Name), ("baseLocation", l.BaseLocation.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, l.BaseLocation, NewLocation }));
                        ((Architect)l.Government).OppositionTags.Add("intruders");
                        ((Architect)l.Government).HomeLocation = NewLocation;
                    }
                    else if (l.Type == "sanctum")
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.constructed_the_sanctum_to_house", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name), ("artifacts", l.Artifacts[0].Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation, l.Artifacts[0] }));
                    }
                    else if (l.Type == "outpost" || l.Type == "bastion" || l.Type == "fort")
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.constructed_the_outpost_to_house_their", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));

                        foreach (Architect a in ((Group)l.Government).Architects)
                        {
                            a.OppositionTags.Add("intruders");
                            a.HomeLocation = NewLocation;
                        }
                        ((Group)l.Government).Base = NewLocation;
                    }
                    else if (CalamityStructures.Contains(l.Type))
                    {
                        HistoricalEvents.Add(new Event(Loc.En("world.constructed_to_base_operations", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name), ("possessivePronoun", ((Architect)l.Government).PossessivePronoun)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));
                        ((Architect)(l.Government)).InteractionLocation = NewLocation;
                        ((Architect)(l.Government)).HomeLocation = NewLocation;
                        ((Architect)(l.Government)).NextMigrationLocation = NewLocation;
                        ((Architect)(l.Government)).MigrationReason = Loc.En("lair_succession.i_have_nothing_to_say_to");



                        ((Architect)(l.Government)).KitOutArchitect(((Architect)(l.Government)).Profession);

                        // the great bases keep guards
                        int guards = l.Type == "monument" ? 4 : l.Type == "fortress" ? 3 : 0;
                        var master = (Architect)l.Government;
                        for (int gi = 0; gi < guards && ConstructRaces.Count > 0; gi++)
                        {
                            var gr = ConstructRaces[rnd.Next(ConstructRaces.Count)];
                            var guard = new Architect("", Game1.Sexes[rnd.Next(Game1.Sexes.Count)], gr, rnd.Next(10, 80), "construct", new EntityList<Object>(), null, null, null, "", Math.Max(1, master.Level - 2), true);
                            guard.Name = GenerateUniqueArchitectName(guard);
                            guard.Level = Math.Max(1, master.Level - 2);
                            guard.UpdateProficienciesToCurrentLevel();
                            guard.Master = master;
                            guard.MasterRelation = Loc.En("world.guardian");
                            guard.OppositionTags.Add("intruders");
                            guard.HomeLocation = NewLocation;
                            if (guard.District != null)
                            {
                                guard.District.DistrictArchitects.Remove(guard);
                            }
                            guard.Location = NewLocation;
                            guard.District = NewLocation.Districts[0];
                            guard.District.DistrictArchitects.Add(guard);
                            AddHistorical(guard);
                        }
                        if (guards > 0)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.constructs_were_set_to_guard", ("date", Date), ("guards", guards), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { master, NewLocation }));
                        }
                    }
                    else if (l.Type == "preserve")
                    {
                        if (l.BaseLocation != null && l.BaseLocation.Type == l.Type)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.expanded_their_influence_to_a_new", ("date", Date), ("baseLocation", l.BaseLocation.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.BaseLocation, NewLocation }));
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.distraught_about_the_destructive_nature_of", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));
                            NewLocation.IsCapitol = true;
                            NewLocation.HomeCivilization.Capitol = NewLocation;
                        }
                    }
                    else if (l.Type == "cove")
                    {
                        if (l.BaseLocation != null && l.BaseLocation.Type == l.Type)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.expanded_their_influence_to_a_new_2", ("date", Date), ("baseLocation", l.BaseLocation.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.BaseLocation, NewLocation }));
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.desiring_the_great_wealth_of_the", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));
                            NewLocation.IsCapitol = true;
                            NewLocation.HomeCivilization.Capitol = NewLocation;
                        }
                    }
                    else if (l.Type == "monastery")
                    {
                        if (l.BaseLocation != null && l.BaseLocation.Type == l.Type)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.expanded_their_influence_to_a_new_3", ("date", Date), ("baseLocation", l.BaseLocation.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.BaseLocation, NewLocation }));
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.in_awe_of_a_beautiful_creature", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));
                            NewLocation.IsCapitol = true;
                            NewLocation.HomeCivilization.Capitol = NewLocation;
                        }
                    }
                    else if (l.Type == "commune")
                    {
                        if (l.BaseLocation != null && l.BaseLocation.Type == l.Type)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.expanded_their_influence_to_a_new_4", ("date", Date), ("baseLocation", l.BaseLocation.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.BaseLocation, NewLocation }));
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.in_hatred_of_the_regulations_of", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));
                            NewLocation.IsCapitol = true;
                            NewLocation.HomeCivilization.Capitol = NewLocation;
                        }
                    }
                    else if (l.Type == "hoard")
                    {
                        if (l.BaseLocation != null && l.BaseLocation.Type == l.Type)
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.expanded_their_influence_to_a_new_5", ("date", Date), ("baseLocation", l.BaseLocation.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.BaseLocation, NewLocation }));
                        }
                        else
                        {
                            HistoricalEvents.Add(new Event(Loc.En("world.began_to_tear_apart_the_land", ("date", Date), ("government", l.Government.Name), ("newLocation", NewLocation.Name)), NewLocation.Region, new EntityList<Entity>() { l.Government, NewLocation }));
                            NewLocation.IsCapitol = true;
                            NewLocation.HomeCivilization.Capitol = NewLocation;
                        }
                    }

                    // The rest of the code remains unchanged

                    AllLocations.Add(NewLocation);

                    NewLocation.Government = l.Government;

                    foreach (Faction f in AllFactions)
                    {
                        if (f.SatelliteGroups.Contains(l.Government))
                        {
                            ((Group)l.Government).Base = NewLocation;
                        }
                    }

                    if (NewLocation.Type == "camp")
                    {
                        ClaimSwathOfTerritory(NewLocation.HomeCivilization, l.X, l.Z, 2);
                    }

                    WorldMap[l.X + l.Z * Width].Location = NewLocation;
                    WorldMap[l.X + l.Z * Width].Units = new EntityList<Unit>();

                    if (l.Government is Group)
                    {
                        NewLocation.GroupsAtThisLocation.Add((Group)l.Government);

                        foreach (Architect a in ((Group)l.Government).Architects)
                        {
                            if (a.Profession != "warlock" && a.Profession != "sorcerer")
                            {
                                a.NextMigrationLocation = NewLocation;
                                a.MigrationReason = (Loc.En("world.i_am_now_part_of_the") + " ") + NewLocation.Name + Loc.En("world.and_i_am_traveling_there");
                            }
                        }

                        ((Group)l.Government).Base = NewLocation;
                    }
                    else if (l.Government is Architect && ((Architect)l.Government).Profession != "sovereign" && ((Architect)l.Government).Profession != "heart")
                    {
                        if (l.Government is Architect a && a.IsColossal)
                        {
                            if (a.District != null)
                            {
                                a.District.DistrictArchitects.Remove(a);
                            }

                            a.Location = NewLocation;
                            a.District = NewLocation.Districts[0];

                            a.District.DistrictArchitects.Add(a);
                        }
                        else
                        {
                            ((Architect)l.Government).NextMigrationLocation = NewLocation;
                            ((Architect)l.Government).MigrationReason = (Loc.En("world.i_am_now_in_charge_of") + " ") + NewLocation.Name + Loc.En("world.and_i_am_traveling_there");
                        }
                    }

                    //special structures need special stuff
                    if (l.Type == "camp")
                    {
                        //well
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);
                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Objects.Add(new Object(null, "well", new EntityList<Material> { NewLocation.HomeCivilization.CulturalStone }, true, true, null, null, 10000000, false, null, null, null, false));

                        //prism
                        Block chosenBlock = NewLocation.Districts[0].DistrictMap[rnd.Next(0, 49)];
                        Structure Prism = new Structure("prism", l.Artifacts, new EntityList<Room>(), chosenBlock, new EntityList<Material> { NewLocation.HomeCivilization.CulturalStone }, new List<string>(), new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                        NewLocation.Prism = Prism;

                        chosenBlock.Structures.Add(Prism);

                        // the settlers' first homes
                        var wood = NewLocation.HomeCivilization.CulturalWood;
                        if (wood != null)
                        {
                            for (int hi = rnd.Next(3, 7); hi > 0; hi--)
                            {
                                Block hb = NewLocation.Districts[0].DistrictMap[rnd.Next(0, 49)];
                                hb.Structures.Add(new Structure("house", new EntityList<Object>(), new EntityList<Room>(), hb, new EntityList<Material> { wood }, new List<string> { wood.Name }, new List<string> { Game1.LightingStyles[rnd.Next(Game1.LightingStyles.Count())] }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000)));
                            }
                        }
                    }
                    if (l.Type == "spire")
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        //material

                        Material m;

                        if (l.Government is Architect)
                        {
                            if (((Architect)l.Government).Race == GetRace("nightfell"))
                            {
                                m = Darkstone;
                            }
                            else
                            {
                                m = Illuminite;
                            }
                        }
                        else
                        {
                            if (((Group)l.Government).Leader.Race == GetRace("nightfell"))
                            {
                                m = Darkstone;
                            }
                            else
                            {
                                m = Illuminite;
                            }
                        }

                        Structure s = new Structure("spire", l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { m }, new List<string>(), new List<string> { "crystals" }, 3, 0, (int)Math.Round(Cycle / 290304000));

                        Object o = new Object(null, "chromaweaver", new EntityList<Material>() { m }, null);

                        NewLocation.Districts[0].DistrictMap[rnd.Next(49)].Objects.Add(o);

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                    }
                    else if (l.Type == "outpost")
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Material m = Stones[rnd.Next(Stones.Count())];

                        Structure s = new Structure("outpost", l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { m }, new List<string>(), new List<string> { "torches" }, 3, 5, (int)Math.Round(Cycle / 290304000));

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                    }
                    else if (ProcgenStructures.Contains(l.Type))
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Material m = Stones[rnd.Next(Stones.Count())];

                        Structure s = new Structure(l.Type, l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { m }, new List<string>(), new List<string> { "torches" }, 3, 5, (int)Math.Round(Cycle / 290304000));

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);

                        HistoricalEvents.Add(new Event(Loc.En("world.authorized_construction_of_a", ("date", Date), ("homeCivilization", NewLocation.HomeCivilization.Name), ("newLocation", NewLocation.Name), ("type", NewLocation.Type)), NewLocation.Region, new EntityList<Entity>() { NewLocation.HomeCivilization, NewLocation }));

                    }
                    else if (l.Type == "bastion" || l.Type == "fort")
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Material m = Stones[rnd.Next(Stones.Count())];

                        Structure s = new Structure(l.Type, l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { m }, new List<string>(), new List<string> { "torches" }, 3, 5, (int)Math.Round(Cycle / 290304000));

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);

                        ((Group)(l.Government)).HomeFaction.Outposts.Add(NewLocation);

                        if (l.Type == "bastion")
                        {
                            ((Group)(l.Government)).HomeFaction.Base = NewLocation;
                        }
                    }
                    else if (l.Type == "sanctum")
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Structure s = new Structure("sanctum", l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { Archaeon }, new List<string>(), new List<string> { "crystals" }, 3, 999, (int)Math.Round(Cycle / 290304000));

                        ((Architect)l.Government).HomeLocation = NewLocation;

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                    }
                    else if (CalamityStructures.Contains(l.Type))
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Structure s = new Structure(l.Type, l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { Stones[rnd.Next(Stones.Count())] }, new List<string>(), new List<string> { "torches" }, 3, 0, (int)Math.Round(Cycle / 290304000));

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                    }
                    else if (l.Type == "monastery")
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Structure s = new Structure(l.Type, l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { Stones[rnd.Next(Stones.Count())] }, new List<string>(), new List<string> { "candles" }, 3, 0, (int)Math.Round(Cycle / 290304000));

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                    }
                    else if (l.Type == "commune")
                    {
                        int SX = rnd.Next(2, 5);
                        int SZ = rnd.Next(2, 5);

                        Structure s = new Structure(l.Type, l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { Stones[rnd.Next(Stones.Count())] }, new List<string>(), new List<string> { "torches" }, 3, 0, (int)Math.Round(Cycle / 290304000));

                        NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                        ExtraPlaces.BuildShafts(NewLocation.Districts[0], SX, SZ, s.Materials[0]);   // the tethered mess of towers
                    }
                    else if (l.Type == "hoard")
                    {
                        int Count = rnd.Next(4, 8);
                        for (int i = 0; i < Count; i++)
                        {
                            int SX = rnd.Next(2, 5);
                            int SZ = rnd.Next(2, 5);

                            Structure s = new Structure(l.Type, l.Artifacts, new EntityList<Room>(), NewLocation.Districts[0].DistrictMap[SX + SZ * 7], new EntityList<Material>() { Stones[rnd.Next(Stones.Count())] }, new List<string>(), new List<string> { "none" }, 3, 0, (int)Math.Round(Cycle / 290304000));

                            NewLocation.Districts[0].DistrictMap[SX + SZ * 7].Structures.Add(s);
                        }
                    }
                    else if (l.Type == "cove")
                    {
                        // the pirates' cave on the shore at the centre
                        Block caveBlock = NewLocation.Districts[0].DistrictMap[24];
                        caveBlock.Biome = "desert";
                        caveBlock.Structures.Add(new Structure("cave", new EntityList<Object>(), new EntityList<Room>(), caveBlock, new EntityList<Material>() { Stones[rnd.Next(Stones.Count())] }, new List<string>(), new List<string> { "torches" }, 2, 0, (int)Math.Round(Cycle / 290304000)));

                        int structureCount = rnd.Next(8, 13); // Generate a random number of structures between 8 and 12

                        for (int i = 0; i < structureCount; i++)
                        {
                            int SX = rnd.Next(7); // Random X coordinate within the 7x7 grid
                            int SZ = rnd.Next(7); // Random Z coordinate within the 7x7 grid

                            Block selectedBlock = NewLocation.Districts[0].DistrictMap[SX + SZ * 7];
                            string structureType = (selectedBlock.Biome == "ocean") ? "ship" : "dock";

                            Structure s = new Structure(
                                structureType,
                                new EntityList<Object>(),
                                new EntityList<Room>(),
                                selectedBlock,
                                new EntityList<Material>() { Woods[rnd.Next(Woods.Count())] },
                                new List<string>(),
                                new List<string> { "none" },
                                3,
                                0, (int)Math.Round(Cycle / 290304000)
                            );

                            if (l.Artifacts.Count() > 0)
                            {
                                s.HistoricalObjects.AddRange(l.Artifacts);
                                l.Artifacts.Clear();
                            }

                            selectedBlock.Structures.Add(s);
                        }
                    }
                    if (l.Type == "garrison")
                    {
                        if (l.PrimaryRace.Name == "shade")
                        {
                            for (int i = 0; i < rnd.Next(10, 20); i++)
                            {
                                Block chosenBlock = NewLocation.Districts[0].DistrictMap[rnd.Next(0, 49)];
                                Structure scum = new Structure("scum", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { ShadeSludge }, new List<string> { l.HomeCivilization.CulturalGemstone.Name }, new List<string> { "veins" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                chosenBlock.Structures.Add(scum);
                            }
                        }
                        else if (l.PrimaryRace.Name == "isofractal" || l.PrimaryRace.Name == "photonexus")
                        {
                            int scaffoldCount = rnd.Next(3, 5); // Reduce the total number of scaffolds
                            HashSet<int> builtBlocks = new HashSet<int>(); // To avoid duplicate structures

                            for (int i = 0; i < scaffoldCount; i++)
                            {
                                int x = rnd.Next(0, 7);
                                int z = rnd.Next(0, 7);

                                if (x == 3 && z == 3)
                                {
                                    continue; // Skip the center block
                                }

                                // Create and place the initial scaffold structure
                                int index = x + z * 7;
                                if (!builtBlocks.Contains(index))
                                {
                                    Block chosenBlock = NewLocation.Districts[0].DistrictMap[index];
                                    Structure scaffold = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), chosenBlock, new EntityList<Material> { l.HomeCivilization.CulturalGemstone }, new List<string> { l.HomeCivilization.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                    chosenBlock.Structures.Add(scaffold);
                                    builtBlocks.Add(index);
                                }

                                // Reflect across the X-axis
                                int reflectedX = 6 - x;
                                index = reflectedX + z * 7;
                                if (x != 3 && !builtBlocks.Contains(index))
                                {
                                    Block reflectedBlockX = NewLocation.Districts[0].DistrictMap[index];
                                    Structure reflectedStructureX = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), reflectedBlockX, new EntityList<Material> { l.HomeCivilization.CulturalGemstone }, new List<string> { l.HomeCivilization.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                    reflectedBlockX.Structures.Add(reflectedStructureX);
                                    builtBlocks.Add(index);
                                }

                                // Reflect across the Z-axis
                                int reflectedZ = 6 - z;
                                index = x + reflectedZ * 7;
                                if (z != 3 && !builtBlocks.Contains(index))
                                {
                                    Block reflectedBlockZ = NewLocation.Districts[0].DistrictMap[index];
                                    Structure reflectedStructureZ = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), reflectedBlockZ, new EntityList<Material> { l.HomeCivilization.CulturalGemstone }, new List<string> { l.HomeCivilization.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                    reflectedBlockZ.Structures.Add(reflectedStructureZ);
                                    builtBlocks.Add(index);
                                }

                                // Reflect across both axes
                                if (x != 3 && z != 3)
                                {
                                    index = reflectedX + reflectedZ * 7;
                                    if (!builtBlocks.Contains(index))
                                    {
                                        Block reflectedBlockBoth = NewLocation.Districts[0].DistrictMap[index];
                                        Structure reflectedStructureBoth = new Structure("scaffold", new EntityList<Object>(), new EntityList<Room>(), reflectedBlockBoth, new EntityList<Material> { l.HomeCivilization.CulturalGemstone }, new List<string> { l.HomeCivilization.CulturalGemstone.Name }, new List<string> { "crystals" }, rnd.Next(0, 5), rnd.Next(0, 4), (int)Math.Round(Cycle / 290304000));
                                        reflectedBlockBoth.Structures.Add(reflectedStructureBoth);
                                        builtBlocks.Add(index);
                                    }
                                }
                            }
                        }
                    }

                    if (NewLocation.AllStructures.Count > 0)
                    {
                        NewLocation.AllStructures[0].HistoricalObjects.AddRange(l.Artifacts);
                    }

                    NewLocation.ReferredToNames = new List<string>() { NewLocation.Name };
                }

                // the packets were only instructions for building these locations
                GenProfile.Mark("packets cleanup");
                foreach (LocationBuilderPacket l in LocationBuilderPackets)
                    l.Delete();
                LocationBuilderPackets.Clear();


                // Process migrations for architects
                GenProfile.Mark("architects migrate");
                var migratingParty = GamePlayerAssociation?.ActiveParty?.Architects;
                foreach (Architect a in AllHistoricalArchitects)
                {
                    // Skip architects with specific professions
                    if (a.Profession == "sovereign" || a.Profession == "heart")
                    {
                        continue;
                    }
                    // the party goes where the players take it
                    if (migratingParty != null && migratingParty.Contains(a))
                    {
                        a.NextMigrationLocation = null;
                        continue;
                    }

                    // a bound prisoner can't walk off with a migrating calamity
                    if (a.Bound && a.NextMigrationLocation != null && a.NextMigrationLocation != a.Location)
                    {
                        a.NextMigrationLocation = null;
                        continue;
                    }

                    // Check if the architect has a migration location and a unit
                    if (a.NextMigrationLocation != null && (a.Unit == null /*either you dont have a unit*/|| a.Unit.AllowsReplacement/* or the unit is replaceable */ ))
                    {
                        // Immediate relocation if Days > 20
                        if (Days > 20)
                        {
                            // Remove architect from the current district if applicable
                            if (a.District != null)
                            {
                                a.District.ArchitectsToRemove.Add(a);
                            }

                            // Directly relocate the architect to their next migration location
                            a.District = a.NextMigrationLocation.Districts[0];
                            a.District.ArchitectsToAdd.Add(a);

                            //HistoricalEvents.Add(new Event(Date + " " + a.Name + " went to " + a.NextMigrationLocation.Name, null, new EntityList<Entity>()));
                            a.Location = a.NextMigrationLocation;


                            // Handle special migration logic
                            if (new List<string> { "commune", "hoard", "monastery", "outpost" }.Contains(a.NextMigrationLocation.Type) || CalamityStructures.Contains(a.NextMigrationLocation.Type))
                            {
                                if (CalamityStructures.Contains(a.NextMigrationLocation.Type) && a.Bound == false && !a.MigrationKitted)
                                {
                                    a.KitOutArchitect("generic" + a.Level);
                                    a.MigrationKitted = true;
                                }

                                if (!a.OppositionTags.Contains("intruders") && !a.Bound)
                                {
                                    a.OppositionTags.Add("intruders");
                                }
                            }

                            // Clear migration location after relocation
                            a.NextMigrationLocation = null;
                            a.MigrationReason = "";
                            continue; // Skip unit creation and continue with the next architect
                        }
                        // For Days <= 20, create a unit for the architect
                        else
                        {
                            if (a.District != null)
                            {
                                a.District.ArchitectsToRemove.Add(a);
                            }


                            //the problem is what if they had a unit

                            if (a.Unit != null)
                            {
                                //REPLACEABLE unit yk

                                Unit u = new Unit(a.Unit.Region, true, "traveler", new EntityList<Architect> { a }, a.NextMigrationLocation);
                                a.NextMigrationLocation = null; //bc once you make a unit it gets the next migration location
                                a.Location = null;

                                //do this before you replace the unit
                                a.Unit.Region.Units.Add(u);

                                a.Unit.Region.Units.Remove(a.Unit);
                                AllUnits.Remove(a.Unit);

                                a.District = null;
                                a.Unit = u;
                                AllUnits.Add(u);

                            }
                            else
                            {
                                Location l = (a.Location == null) ? AllLocations[rnd.Next(AllLocations.Count)] : a.Location;

                                Unit u = new Unit(l.Region, true, "traveler", new EntityList<Architect> { a }, a.NextMigrationLocation);
                                a.NextMigrationLocation = null; //bc once you make a unit it gets the next migration location
                                a.Location = null;

                                a.District = null;
                                a.Unit = u;
                                AllUnits.Add(u);
                                l.Region.Units.Add(u);
                            }
                        }
                    }
                }

                // List to track units that have reached their destination
                GenProfile.Mark("units");
                List<Unit> UnitsToRemove = new List<Unit>();
                // Process units only if Days <= 20

                if (Days <= 20)
                {
                    foreach (Unit u in AllUnits)
                    {
                        Region TargetRegion = u.HasDestination ? u.TargetLocation?.Region : u.WanderRegion;

                        if (TargetRegion == null)
                        {
                            // Set initial wander region if none exists
                            u.WanderRegion = u.Region;
                            List<(int, int)> PossibleLocations = new List<(int, int)>();

                            // Search for possible wander locations
                            for (int SearchingX = -10; SearchingX <= 10; SearchingX++)
                            {
                                for (int SearchingZ = -10; SearchingZ <= 10; SearchingZ++)
                                {
                                    int newX = u.Region.X + SearchingX;
                                    int newZ = u.Region.Z + SearchingZ;

                                    // Ensure location is within bounds
                                    if (newX >= 0 && newX < Width && newZ >= 0 && newZ < Length)
                                    {
                                        var currentRegion = WorldMap[newX + newZ * Width];
                                        if (currentRegion.Biome != "void")
                                        {
                                            PossibleLocations.Add((newX, newZ));
                                        }
                                    }
                                }
                            }

                            if (PossibleLocations.Count > 0)
                            {
                                var randomLocation = PossibleLocations[rnd.Next(PossibleLocations.Count)];
                                u.WanderRegion = WorldMap[randomLocation.Item1 + randomLocation.Item2 * Width];
                                TargetRegion = u.WanderRegion;
                            }
                        }

                        if (TargetRegion != null)
                        {
                            int TravelPoints = (int)Math.Round(Days * 700000);

                            if (u.UnitArchitects.All(a => a.IsCalamity))
                            {
                                TravelPoints *= 4;
                            }

                            u.TravelPoints += TravelPoints;

                            // Continue moving unit until target is reached or travel points exhausted
                            (int DeltaX, int DeltaZ)[] EvenRowDirections = new (int, int)[]
{
    (-1, -1), // Northwest
    (0, -1),  // Northeast
    (-1, 0),  // West
    (1, 0),   // East
    (-1, 1),  // Southwest
    (0, 1)    // Southeast
};

                            (int DeltaX, int DeltaZ)[] OddRowDirections = new (int, int)[]
                            {
    (0, -1),  // Northwest
    (1, -1),  // Northeast
    (-1, 0),  // West
    (1, 0),   // East
    (0, 1),   // Southwest
    (1, 1)    // Southeast
                            };

                            // Continue moving unit until target is reached or travel points exhausted
                            while (u.TravelPoints >= 48000)
                            {
                                u.Region.Units.Remove(u); // Remove from current region

                                // Select the appropriate set of directions based on the current row
                                var HexDirections = (u.Region.Z % 2 == 0) ? EvenRowDirections : OddRowDirections;

                                // Calculate the best direction to move
                                (int BestDeltaX, int BestDeltaZ) bestMove = (0, 0);
                                int minDistance = int.MaxValue;

                                foreach (var (DeltaX, DeltaZ) in HexDirections)
                                {
                                    // Calculate the next potential position
                                    int nextX = u.Region.X + DeltaX;
                                    int nextZ = u.Region.Z + DeltaZ;

                                    // Ensure the move is within bounds
                                    if (nextX >= 0 && nextX < Width && nextZ >= 0 && nextZ < Length)
                                    {
                                        // Calculate distance to the target
                                        int distance = Math.Abs(TargetRegion.X - nextX) + Math.Abs(TargetRegion.Z - nextZ);

                                        // Update the best move if this direction is closer
                                        if (distance < minDistance)
                                        {
                                            minDistance = distance;
                                            bestMove = (DeltaX, DeltaZ);
                                        }
                                    }
                                }

                                // Apply the best move
                                int newX = u.Region.X + bestMove.BestDeltaX;
                                int newZ = u.Region.Z + bestMove.BestDeltaZ;

                                // Update the unit's region and deduct travel points
                                u.Region = WorldMap[newX + newZ * Width];
                                u.Region.Units.Add(u);
                                u.TravelPoints -= 36000;

                                // Check if the unit has reached the target
                                if (u.Region.X == TargetRegion.X && u.Region.Z == TargetRegion.Z && u.HasDestination)
                                {
                                    // Handle arrival logic
                                    foreach (Architect a in u.UnitArchitects)
                                    {
                                        a.District = u.TargetLocation.Districts[0];
                                        a.District.ArchitectsToAdd.Add(a);
                                        a.Location = u.TargetLocation;

                                        if (new List<string> { "commune", "hoard", "monastery", "outpost" }.Contains(u.TargetLocation.Type) || CalamityStructures.Contains(u.TargetLocation.Type))
                                        {
                                            if ((rnd.Next(3) == 1 || CalamityStructures.Contains(u.TargetLocation.Type)) && !a.MigrationKitted)
                                            {
                                                a.KitOutArchitect("generic" + a.Level);
                                                a.MigrationKitted = true;
                                            }

                                            if (!a.OppositionTags.Contains("intruders") && !a.Bound)
                                            {
                                                a.OppositionTags.Add("intruders");
                                            }
                                        }

                                        a.NextMigrationLocation = null;
                                        a.MigrationReason = "";
                                        a.Unit = null;
                                    }

                                    if (u.TargetLocation != null)
                                    {
                                        u.Region.Units.Remove(u); // Remove unit upon arrival
                                        UnitsToRemove.Add(u); // Mark for removal
                                    }
                                    u.TargetLocation = null;
                                    u.WanderRegion = null;
                                    u.TravelPoints = 0;
                                    break;
                                }
                                else if (!u.HasDestination && u.Region.X == u.WanderRegion.X && u.Region.Z == u.WanderRegion.Z)
                                {
                                    // Reassign WanderRegion for continued roaming
                                    List<(int, int)> PossibleLocations = new List<(int, int)>();

                                    for (int dx = -10; dx <= 10; dx++)
                                    {
                                        for (int dz = -10; dz <= 10; dz++)
                                        {
                                            int nX = u.Region.X + dx;
                                            int nZ = u.Region.Z + dz;

                                            if (nX >= 0 && nX < Width && nZ >= 0 && nZ < Length)
                                            {
                                                var region = WorldMap[nX + nZ * Width];
                                                if (region.Biome != "void")
                                                {
                                                    PossibleLocations.Add((nX, nZ));
                                                }
                                            }
                                        }
                                    }

                                    if (PossibleLocations.Count > 0)
                                    {
                                        var (targetX, targetZ) = PossibleLocations[rnd.Next(PossibleLocations.Count)];
                                        u.WanderRegion = WorldMap[targetX + targetZ * Width];
                                    }


                                    u.TravelPoints = 0; // reset to avoid instant move again this tick
                                    break; // exit loop so it moves on next update
                                }

                            }
                        }
                    }
                }


                // Step 1: Determine all incapacitated enemies
                GenProfile.Mark("incapacitated enemies");
                HashSet<int> incapacitatedEnemyIds = new HashSet<int>();
                foreach (Architect a in AllHistoricalArchitects)
                {
                    if (a.Incapacitated)
                    {
                        incapacitatedEnemyIds.Add(a.ID);
                    }
                }
                foreach (Group g in Groups)
                {
                    if (g.Incapacitated)
                    {
                        incapacitatedEnemyIds.Add(g.ID);
                    }
                }

                // Step 2: Combine all entities
                List<Entity> combinedEntities = AllHistoricalArchitects
                    .Cast<Entity>()
                    .Union(AllFactions)
                    .Union(AllLocations)
                    .Union(Groups)
                    .Union(Civilizations)
                    .ToList();

                // Step 3: Clean up enemies from each entity
                if (incapacitatedEnemyIds.Count > 0)
                {
                    foreach (Entity e in combinedEntities)
                    {
                        if (e.Enemies.Count > 0)
                        {
                            e.Enemies._entityIds.RemoveAll(id => incapacitatedEnemyIds.Contains(id));
                        }
                    }

                    // Step 4: Clean up hyper threats
                    Cataclysms._entityIds.RemoveWhere(id => incapacitatedEnemyIds.Contains(id));
                }




                // Hold a council if conditions are met
                GenProfile.Mark("late events");
                if (rnd.Next(100) == 1 && Year > 50)
                {
                    // Gather eligible architects for the council
                    var attendees = new EntityList<Architect>(AllHistoricalArchitects.Where(architect =>
                        !Calamity.Contains(architect) && !architect.Incapacitated && architect.Reputation > -20 && architect.Profession switch
                        {
                            "elder" => rnd.Next(100) < 10,
                            "commander" => rnd.Next(100) < 5,
                            "leader" => rnd.Next(100) < 10,
                            "political figure" => rnd.Next(100) < 20,
                            "archbard" or "archluminary" or "archartificer" or "archdruid" => rnd.Next(100) < 20,
                            "captain" or "diplomat" => rnd.Next(100) < 60,
                            "alpha" => rnd.Next(100) < 100,
                            _ when architect.Profession.StartsWith("arch") => rnd.Next(100) < 30,
                            _ => false
                        }));

                    if (attendees.Count > 0)
                    {
                        // Pick a random civilization and hold the council
                        Civilization selectedCivilization = Civilizations[rnd.Next(Civilizations.Count)];
                        Location councilLocation = selectedCivilization.Capitol;

                        var sortedAttendees = attendees.OrderByDescending(a => a.Reputation).Take(rnd.Next(2, 5)).ToList();
                        string organizers = FormatList(sortedAttendees.Select(a => a.Name).ToList());

                        HistoricalEvents.Add(new Event(
                            Loc.En("world.a_council_was_held_by_the", ("date", Date), ("selectedCivilization", selectedCivilization.Name), ("councilLocation", councilLocation.Name), ("organizers", organizers)),
                            councilLocation.Region,
                            new EntityList<Entity> { selectedCivilization, councilLocation }.Union(attendees),
                            "significant"
                        ));

                        // Find most common enemies across all entities
                        var enemyCounts = combinedEntities
                            .SelectMany(e => e.Enemies)
                            .GroupBy(enemy => enemy)
                            .ToDictionary(g => g.Key, g => g.Count());

                        var mostCommonEnemies = new EntityList<Entity>(enemyCounts.OrderByDescending(kvp => kvp.Value)
                            .Take(rnd.Next(2, 6))
                            .Select(kvp => kvp.Key));

                        string threats = FormatList(mostCommonEnemies.Select(e => e.Name).ToList());

                        HistoricalEvents.Add(new Event(
                            Loc.En("world.the_topic_of_the_council_was", ("date", Date), ("threats", threats)),
                            councilLocation.Region,
                            mostCommonEnemies,
                            "significant"
                        ));

                        Cataclysms.AddRange(mostCommonEnemies);
                        Cataclysms = Cataclysms.Distinct();
                    }
                }





                GenProfile.Mark("regions");
                foreach (Region r in Game1.GameWorld.WorldMap)
                {
                    for (int i = r.Units.Count - 1; i >= 0; i--)
                    {
                        Unit unit = r.Units[i];

                        unit.UnitArchitects._entityIds.RemoveAll(a => !EntityLedger.ContainsKey(a));

                        unit.UnitArchitects.RemoveAll(a => !a.IsAlive);

                        if (unit.UnitArchitects.Count == 0)
                        {
                            r.Units.RemoveAt(i);
                        }
                    }
                }



                // Remove units that have arrived at their target
                foreach (Unit u in UnitsToRemove)
                {
                    AllUnits.Remove(u);
                }
            }


            GenProfile.Mark("locations end");
            foreach (Location l in AllLocations)
            {
                foreach (District d in l.Districts)
                {
                    // Remove, then add
                    d.DistrictArchitects.RemoveAll(a => d.ArchitectsToRemove.Contains(a));
                    d.DistrictArchitects.AddRange(d.ArchitectsToAdd.Where(a => !d.DistrictArchitects.Contains(a)));
                    d.ArchitectsToAdd.Clear();
                    d.ArchitectsToRemove.Clear();
                }
            }

            GenProfile.Mark("relink residents");
            RelinkLostResidents();

            if (ClearingsLive)
            {
                Clearings.Place(this); // towns that grew get their clearings (Clearings.cs)
            }


            if (IncreaseCycle)
            {
                Cycle += (double)Days * 864000;
            }

            GenProfile.Mark("counting");
            int living = 0, total = 0;
            foreach (var architect in AllHistoricalArchitects)
            {
                if (architect.IsAlive)
                {
                    living++;
                }
                total++;
            }
            LivingArchitects = living;
            DeadArchitects = total - living;
        }


        public Object SuperLoot(int Level)
        {
            List<string> usefulstuff = new List<string>
{
    "shortsword",
    "knife",
    "longsword",
    "battle axe",
    "greataxe",
    "rapier",
    "spear",
    "pike",
    "mace",
    "war hammer",
    "shield",
    "whip",
    "scourge",
    "flail",
    "chain",
    "large hat",
    "small hat",
    "hood",
    "cape",
    "amulet",
    "flair",
    "left glove",
    "right glove",
    "shortsleeve shirt",
    "longsleeve shirt",
    "uppershirt",
    "straps",
    "pants",
    "shorts",
    "kilt",
    "wraps",
    "left boot",
    "right boot",
    "left shoe",
    "right shoe",
    "helmet",
    "chestplate",
    "left gauntlet",
    "right gauntlet"
};

            string ChosenItem = usefulstuff[rnd.Next(usefulstuff.Count())];

            EntityList<Material> Materials = new EntityList<Material>
            {
                LevelGatedMaterial(Metals, Level),
                Cloths[rnd.Next(Cloths.Count())]
            };

            while (true)
            {
                if (rnd.Next(0, 2) == 0 || Materials.Count == 3)
                {
                    break;
                }

                int Chooser = rnd.Next(1, 4);

                if (Chooser == 1)
                {
                    Materials.Add(LevelGatedMaterial(Gemstones, Level));
                }
                else if (Chooser == 2)
                {
                    Materials.Add(Stones[rnd.Next(Stones.Count())]);
                }
                else
                {
                    Materials.Add(Woods[rnd.Next(Woods.Count())]);
                }
            }

            Object o = new Object(null, ChosenItem, Materials, null);
            o.Rarity = GenerateItemRarity(Level);
            o.ApplyImbuements(1);
            o.IsMagical = true;
            o.Name = Naming.Unique(this, Naming.Kind.Item, o, Game1.GameWorld.rnd);
            return (o);
        }

        public Object MagicalSuperLoot(int Level)
        {
            List<string> potentialMagicalItems = new List<string>
            {
                "amulet",
                "bottle",
                "jar",
                "small mug",
                "small bowl",
                "small cup",
                "knife",
                "chain",
                "candle",
                "scroll",
                "small chalice",
                "left gauntlet",
                "right gauntlet",
                "orb",
            };

            Dictionary<string, List<string>> itemCommonNouns = new Dictionary<string, List<string>>
            {
                { "amulet", new List<string> { "charm", "talisman", "pendant" } },
                { "bottle", new List<string> { "flask", "vial", "decanter" } },
                { "jar", new List<string> { "canister", "urn", "container" } },
                { "small mug", new List<string> { "tankard", "cup", "stein" } },
                { "small bowl", new List<string> { "basin", "dish", "plate" } },
                { "small cup", new List<string> { "goblet", "chalice", "beaker" } },
                { "knife", new List<string> { "blade", "dagger", "stiletto" } },
                { "chain", new List<string> { "links", "shackle", "cord" } },
                { "candle", new List<string> { "beacon", "light", "flame" } },
                { "scroll", new List<string> { "parchment", "manuscript", "folio" } },
                { "small chalice", new List<string> { "cup", "goblet", "vessel" } },
                { "left gauntlet", new List<string> { "glove", "hand", "fist" } },
                { "right gauntlet", new List<string> { "glove", "hand", "fist" } },
                { "orb", new List<string> { "sphere", "globe", "crystal" } },
            };

            string ChosenItem = potentialMagicalItems[rnd.Next(potentialMagicalItems.Count())];
            List<string> commonNouns = itemCommonNouns[ChosenItem];
            string ChosenCommonNoun = Game1.Capitalize(commonNouns[rnd.Next(commonNouns.Count())]);
            string Subject = Game1.Capitalize(Game1.Words[rnd.Next(Game1.Words.Count())]);

            List<string> namingFormats = new List<string>
            {
                "The {0} of {1}",
                "{1} {0}",
                "{0} of {1}",
                "The {1}'s {0}",
                "{1}'s {0}",
            };

            string format = namingFormats[rnd.Next(namingFormats.Count())];
            string name = string.Format(format, ChosenCommonNoun, Subject);

            EntityList<Material> Materials = new EntityList<Material>
            {
                LevelGatedMaterial(Metals, Level)
            };

            while (true)
            {
                if (rnd.Next(0, 2) == 0 || Materials.Count == 3)
                {
                    break;
                }

                int Chooser = rnd.Next(1, 4);

                if (Chooser == 1)
                {
                    Materials.Add(LevelGatedMaterial(Gemstones, Level));
                }
                else if (Chooser == 2)
                {
                    Materials.Add(Stones[rnd.Next(Stones.Count())]);
                }
                else
                {
                    Materials.Add(Woods[rnd.Next(Woods.Count())]);
                }
            }

            Object o = new Object(null, ChosenItem, Materials, null);
            o.Name = name;

            o.Rarity = GenerateItemRarity(Level);
            o.IsMagical = true;
            o.ApplyImbuements(1);
            return (o);
        }

        public EntityList<Object> MisplacedLoot(int Quality, int Level, bool Abstract, Architect AbstractionArchitect)
        {
            EntityList<Object> list = new EntityList<Object>();

            // Initial fragments addition
            if(Abstract)
            {
                AbstractionArchitect.AbstractFragments += rnd.Next(1, 20);
            }
            else 
            {
                for (int i = rnd.Next(1, 20); i != 0; i--)
                {
                    list.Add(new Object(null, "fragment", new EntityList<Material>() { Vitalium }, null));
                }
            }

            // Loot generation based on Quality
            for (int q = 0; q < Quality; q++)
            {
                // Generate a weapon with random material
                if (rnd.Next(1, 100) <= 10) // 10% chance
                {
                    var weapons = new List<string> { "shortsword", "knife", "longsword", "battle axe", "greataxe", "rapier", "spear", "pike", "mace", "war hammer", "shield", "whip", "scourge", "flail", "chain" };
                    list.Add(new Object(null, weapons[rnd.Next(weapons.Count())], new EntityList<Material>() { GetRandomMaterialByStrength(Metals, ConvertLevelToToughness(Level)) }, null));
                }

                if (rnd.Next(1, 100) <= 4) //4 percent chance
                {
                    EntityList<Material> m = new EntityList<Material>() { GetRandomMaterialByStrength(Metals, ConvertLevelToToughness(Level)) };

                    for (int i = rnd.Next(3, 9); i != 0; i--)
                    {
                        list.Add(new Object(null, "dagger", m, null));
                    }
                }

                // Generate a piece of armor with random material
                if (rnd.Next(1, 100) <= 5) // 5% chance for armor
                {
                    var armors = new List<string> { "helmet", "chestplate", "left gauntlet", "right gauntlet", "pants", "cape", "left glove", "right glove", "left boot", "right boot" };
                    list.Add(new Object(null, armors[rnd.Next(armors.Count())], new EntityList<Material>() { GetRandomMaterialByStrength(Metals, ConvertLevelToToughness(Level)) }, null));
                }

                // Generate a piece of clothing with random material
                if (rnd.Next(1, 100) <= 5) // 5% chance for clothing
                {
                    var clothings = new List<string> { "large hat", "small hat", "hood", "shortsleeve shirt", "longsleeve shirt", "uppershirt", "straps", "shorts", "kilt", "wraps", "left shoe", "right shoe" };
                    list.Add(new Object(null, clothings[rnd.Next(clothings.Count())], new EntityList<Material>() { Cloths[rnd.Next(Cloths.Count())] }, null));
                }


                // Generate a piece of jewelry with random material
                if (rnd.Next(1, 100) <= 15) // 15% chance
                {
                    var jewelry = new List<string> { "amulet", "flair", "cut gem", "gem" };
                    list.Add(new Object(null, jewelry[rnd.Next(jewelry.Count())], new EntityList<Material>() { LevelGatedMaterial(Gemstones, Level), LevelGatedMaterial(Metals, Level) }, null));
                }

                // Generate a household item with random material
                if (rnd.Next(1, 100) <= 30) // 30% chance
                {
                    var householdItems = new List<string> { "small pot", "big mug", "small cup", "big bowl" };
                    list.Add(new Object(null, householdItems[rnd.Next(householdItems.Count())], new EntityList<Material>() { Stones[rnd.Next(Stones.Count())] }, null));
                }

                // Generate a piece of clothing with random material
                if (rnd.Next(1, 100) <= 20) // 20% chance
                {
                    var clothes = new List<string> { "cape", "hood", "longsleeve shirt", "pants", "shortsleeve shirt", "uppershirt", "straps", "shorts", "kilt", "wraps", "left glove", "right glove", "large hat", "small hat", "right boot", "left boot", "right shoe", "left shoe" };
                    list.Add(new Object(null, clothes[rnd.Next(clothes.Count())], new EntityList<Material>() { Cloths[rnd.Next(Cloths.Count())] }, null));
                }

                // Generate a scroll bearing wisdom of a past age

                if (rnd.Next(20) == 1)
                {
                    Object o = new Object(null, "skill scroll", new EntityList<Material>() { Cloths[rnd.Next(Cloths.Count())] }, null);
                    o.SpecialKnowledge = Game1.GameWorld.AllSkills[rnd.Next(Game1.GameWorld.AllSkills.Count())];
                    list.Add(o);
                }

                if (rnd.Next(1, 100) <= 20) // 10% chance for healing item
                {
                    var healingItems = new List<string> { "salve", "bandage", "vial" };
                    string selectedHealingItem = healingItems[rnd.Next(healingItems.Count())];

                    switch (selectedHealingItem)
                    {
                        case "salve":
                            list.Add(new Object(null, "salve", new EntityList<Material>() { Fibers[rnd.Next(Fibers.Count())] }, null));
                            break;
                        case "bandage":
                            list.Add(new Object(null, "bandage", new EntityList<Material>() { Cloths[rnd.Next(Cloths.Count())] }, null));
                            break;
                        case "vial":
                            list.Add(new Object(null, "vial", new EntityList<Material>() { Glass, Vitalium }, null));
                            break;
                            // Add more healing items if needed
                    }
                }

                // a potion now and then (Potion.cs)
                if (rnd.Next(1, 100) <= 7)
                {
                    list.Add(Potion.Make(this));
                }
            }

            return list;
        }

        public void AssignRealms()
        {
            // Step 1: Initialize Temporary Realms for Each Civilization
            List<(Civilization civilization, float X, float Z)> temporaryRealms = new List<(Civilization, float, float)>();

            foreach (var civ in Civilizations)
            {
                // Create a temporary realm for each civilization
                temporaryRealms.Add((civ, civ.Capitol.X, civ.Capitol.Z));
            }

            // Step 2: Combine Temporary Realms Until RealmsCount is Reached
            while (temporaryRealms.Count > RealmsCount)
            {
                float minDistance = float.MaxValue;
                int indexToMerge1 = -1, indexToMerge2 = -1;

                // Find the two closest temporary realms
                for (int i = 0; i < temporaryRealms.Count; i++)
                {
                    for (int j = i + 1; j < temporaryRealms.Count; j++)
                    {
                        float distance = CalculateDistance(
                            (int)temporaryRealms[i].X, (int)temporaryRealms[i].Z,  // Cast to int
                            (int)temporaryRealms[j].X, (int)temporaryRealms[j].Z); // Cast to int

                        if (distance < minDistance)
                        {
                            minDistance = distance;
                            indexToMerge1 = i;
                            indexToMerge2 = j;
                        }
                    }
                }

                // Merge the two closest realms
                if (indexToMerge1 >= 0 && indexToMerge2 >= 0)
                {
                    var mergedRealm = (
                        temporaryRealms[indexToMerge1].civilization,
                        (temporaryRealms[indexToMerge1].X + temporaryRealms[indexToMerge2].X) / 2,
                        (temporaryRealms[indexToMerge1].Z + temporaryRealms[indexToMerge2].Z) / 2
                    );

                    // Remove the original realms and add the merged one
                    temporaryRealms.RemoveAt(indexToMerge2);
                    temporaryRealms.RemoveAt(indexToMerge1);
                    temporaryRealms.Add(mergedRealm);
                }
            }

            // Step 3: Convert Temporary Realms to Final Realms
            for (int i = 0; i < temporaryRealms.Count; i++)
            {
                var tempRealm = temporaryRealms[i];
                Hyperregion newRealm = new Hyperregion
                {
                    Color = Game1.Colors[(i * 2) % Game1.Colors.Count], // Assign colors cyclically
                    X = (int)tempRealm.X, // Cast to int
                    Z = (int)tempRealm.Z  // Cast to int
                };

                newRealm.Name = Naming.Unique(this, Naming.Kind.Realm, newRealm, Game1.GameWorld.rnd);

                HyperRegions.Add(newRealm);
                tempRealm.civilization.Capitol.Region.Hyperregion = newRealm; // Set the controlling realm for the capital
                newRealm.ContainedRegions.Add(tempRealm.civilization.Capitol.Region); // Add the capital region to the realm
            }

            // Step 4: Assign Regions to Realms (Treating all regions the same)
            foreach (var region in WorldMap)
            {
                Hyperregion closestRealm = null;
                float closestDistance = float.MaxValue;

                foreach (var realm in HyperRegions)
                {
                    float distance = CalculateDistance(
                        (int)region.X, (int)region.Z, // Cast to int
                        (int)realm.X, (int)realm.Z); // Cast to int

                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        closestRealm = realm;
                    }
                }

                if (closestRealm != null)
                {
                    closestRealm.ContainedRegions.Add(region);
                    region.Hyperregion = closestRealm; // Assign the controlling realm directly
                }
            }
        }


        private List<Region> GetCivilizationClusters()
        {
            // Identify regions with significant settlement concentrations and group them into clusters
            Dictionary<Region, int> settlementDensityMap = new Dictionary<Region, int>();

            for (int i = 0; i < WorldMap.Count(); i++)
            {
                Region currentRegion = WorldMap[i];
                if (currentRegion.Location != null && SettlementTypes.Contains(currentRegion.Location.Type))
                {
                    int density = CalculateSettlementDensity(currentRegion);
                    settlementDensityMap[currentRegion] = density;
                }
            }

            // Group regions into clusters based on proximity and density
            var clusters = new List<Region>();

            foreach (var region in settlementDensityMap.Keys)
            {
                // Logic to group regions into clusters based on proximity and density
                bool addedToCluster = false;
                foreach (var cluster in clusters)
                {
                    if (CalculateDistance(region.X, region.Z, cluster.X, cluster.Z) < 10) // Example threshold
                    {
                        // Merge region into existing cluster
                        addedToCluster = true;
                        break;
                    }
                }

                if (!addedToCluster)
                {
                    clusters.Add(region);
                }
            }

            // Sort clusters by density and return the centers
            return clusters.OrderByDescending(c => settlementDensityMap[c]).ToList();
        }
        private int CalculateSettlementDensity(Region region)
        {
            int density = 0;
            int radius = 5; // Example radius for nearby settlements

            for (int x = Math.Max(0, region.X - radius); x <= Math.Min(Width - 1, region.X + radius); x++)
            {
                for (int z = Math.Max(0, region.Z - radius); z <= Math.Min(Length - 1, region.Z + radius); z++)
                {
                    Region nearbyRegion = WorldMap[x + z * Width];
                    if (nearbyRegion.Location != null && SettlementTypes.Contains(nearbyRegion.Location.Type))
                    {
                        density++;
                    }
                }
            }

            return density;
        }



        public string CountEntities(Dictionary<string, Entity> subjectCatalogue)
        {
            // Dictionary to store the count of each entity type
            Dictionary<string, int> entityTypeCount = new Dictionary<string, int>();

            // Iterate through the SubjectCatalogue
            foreach (var keyValue in subjectCatalogue)
            {
                var entity = keyValue.Value;

                // Check for null values
                if (entity != null)
                {
                    string entityType = entity.GetType().Name;

                    // Increment the count for the entity type
                    if (entityTypeCount.ContainsKey(entityType))
                    {
                        entityTypeCount[entityType]++;
                    }
                    else
                    {
                        entityTypeCount[entityType] = 1;
                    }
                }
            }

            // Create the result string
            string result = string.Join(", ",
                entityTypeCount.Select(kv => $"{kv.Value} {kv.Key}s"));

            return result;
        }

        public string GenerateName(int wordsToCombine, bool caps, SerializableRandom rand)
        {
            string word = string.Empty;
            for (int i = 0; i < wordsToCombine; i++)
            {
                word += Game1.Words[rand.Next(Game1.Words.Count)];
            }

            if (caps && word.Length > 0)
            {
                word = char.ToUpper(word[0]) + word.Substring(1);
            }

            return word;
        }

        public string GenerateSyllableName(int syllablesCount, bool caps, SerializableRandom rand)
        {
            string word = string.Empty;
            for (int i = 0; i < syllablesCount; i++)
            {
                word += Game1.Syllables[rand.Next(Game1.Syllables.Count)];
            }

            if (caps && word.Length > 0)
            {
                word = char.ToUpper(word[0]) + word.Substring(1);
            }

            return word;
        }

        public const int MaxNameSyllables = 4;

        public string GenerateUniqueName(string pattern, Entity e, SerializableRandom rand)
        {
            string generatedName;
            int repeatCount = 0;
            int attempts = 0;

            do
            {
                generatedName = "";
                repeatCount = 0;
                // each word is kept to a sayable length
                int maxSyllables = MaxNameSyllables + attempts / 200;
                int wordSyllables = 0;
                attempts++;

                foreach (char c in pattern)
                {
                    if (char.IsDigit(c))
                    {
                        repeatCount = repeatCount * 10 + (c - '0');
                    }
                    else
                    {
                        if (repeatCount == 0)
                        {
                            repeatCount = 1;
                        }

                        if (c == 'S' || c == 's')
                        {
                            int room = Math.Max(c == 'S' ? 1 : 0, maxSyllables - wordSyllables);
                            if (repeatCount > room)
                            {
                                repeatCount = room;
                            }
                            wordSyllables += repeatCount;
                            if (repeatCount == 0)
                            {
                                continue;
                            }
                        }
                        else if (c == ' ')
                        {
                            wordSyllables = 0;
                        }

                        switch (c)
                        {
                            case 'S':
                                generatedName += GenerateSyllableName(repeatCount, true, rand);
                                break;
                            case 'W':
                                generatedName += GenerateName(repeatCount, true, rand);
                                break;
                            case 's':
                                generatedName += GenerateSyllableName(repeatCount, false, rand);
                                break;
                            case 'w':
                                generatedName += GenerateName(repeatCount, false, rand);
                                break;
                            case ' ':
                                generatedName += ' ';
                                break;
                        }

                        repeatCount = 0;
                    }
                }
            }
            while (
                UniqueNameCatalogue.ContainsKey(generatedName) ||
                Game1.PlsDontNameYourKidThis.Any(bad => generatedName.Contains(bad, StringComparison.OrdinalIgnoreCase))
            );

            if (!(e is World))
            {
                UniqueNameCatalogue.Add(generatedName, e);
            }

            if (e is Object o)
            {
                o.UpdateNames(true, null, false);
            }

            return generatedName;
        }

        public string GenerateUniqueArchitectName(Entity e)
        {
            string generatedName;

            do
            {
                string firstName = Game1.FirstNames[rnd.Next(Game1.FirstNames.Count)] +
                                   Game1.NameSuffixes[rnd.Next(Game1.NameSuffixes.Count)];

                string lastNameRaw = Game1.LastNames[rnd.Next(Game1.LastNames.Count)];
                char originalFirstLetter = char.ToUpper(lastNameRaw[0]);

                // Generate a random letter different from the original first letter
                char newFirstLetter;
                do
                {
                    newFirstLetter = (char)('A' + rnd.Next(26)); // Generate a random letter ('A' to 'Z')
                } while (newFirstLetter == originalFirstLetter);

                string lastName = newFirstLetter + lastNameRaw.Substring(1).ToLower();

                generatedName = $"{firstName} {lastName}";
            }
            while (
                UniqueNameCatalogue.ContainsKey(generatedName) ||
                Game1.PlsDontNameYourKidThis.Any(bad => generatedName.Contains(bad, StringComparison.OrdinalIgnoreCase))
            );

            UniqueNameCatalogue.Add(generatedName, e);
            return generatedName;
        }



        public string GenerateItemRarity(int level)
        {
            if (!RarityDistribution.ContainsKey(level))
            {
                return Loc.En("world.invalid_level");
            }

            var rarities = RarityDistribution[level];
            var rarityWeights = new List<int>();

            foreach (var rarity in rarities)
            {
                switch (rarity)
                {
                    case "common":
                        rarityWeights.Add(level < 8 ? 100 - (level - 1) * 10 : 0); // Decreases as level increases, until 8
                        break;
                    case "uncommon":
                        rarityWeights.Add(level < 8 ? 10 + (level - 1) * 10 : 60 + (level - 8) * 10); // Increases as level increases
                        break;
                    case "rare":
                        rarityWeights.Add(level <= 7 ? 20 + (level - 6) * 15 : 80 + (level - 8) * 10); // More likely at higher levels
                        break;
                    case "epic":
                        rarityWeights.Add(100); // Always most rare
                        break;
                }
            }

            // Select a rarity based on the weighted chances
            int totalWeight = rarityWeights.Sum();
            int randomNumber = rnd.Next(0, totalWeight);
            int weightSum = 0;

            for (int i = 0; i < rarities.Count(); i++)
            {
                weightSum += rarityWeights[i];
                if (randomNumber < weightSum)
                {
                    return rarities[i];
                }
            }

            return Loc.En("world.error_rarity_selection_failed");
        }
    }
}