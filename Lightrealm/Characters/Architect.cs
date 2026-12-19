using Humanizer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Media;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.Contracts;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using static System.Collections.Specialized.BitVector32;
using Color = Microsoft.Xna.Framework.Color;

namespace Lightrealm
{
    [Serializable]

    public class Architect : Entity
    {
        static List<string> LegendTypes = new List<string>() { "hunter", "adventurer", "assassin", "rogue", "artisan", "diplomat", "enchanter" };
        public static readonly List<string> ScaryTypes = new List<string>
    {
        "bastion",
        "commune",
        "core",
        "fort",
        "fortress",
        "heart",
        "keep",
        "monastery",
        "monument",
        "hoard",
        "outpost",
        "sanctum",
        "scaffold",
        "scum",
        "spire",
        "stronghold",
        "archway",
        "hallway",
        "toroid",
        "towers",
        "pyramid"
    };
        public string Sex { get; set; }
        public string Pronoun { get; set; }
        public string PossessivePronoun { get; set; }
        public string ObjectivePronoun { get; set; }
        public string FalsifiedName { get; set; } = "";
        public int PulseCharge { get; set; } = 0;


        [NonSerialized] List<(string, int, int)> _animationFrames;
        public List<(string, int, int)> AnimationFrames => _animationFrames ??= new List<(string, int, int)>();

        public List<string> ActiveGifts = new List<string>();

        public void Animate(string ID)
        {
            // only seen if one of THIS player's characters is there
            if (!Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => a.Room == this.Room && a.Block == this.Block && MultiplayerGame.IsMine(a)))
            {
                return;
            }
            Fx.DiamondFx.OnAnimate(this, ID);   // diamond particles for whatever this was
            // abilities' old "hit" overlays are gone
            if ((ID.EndsWith("hit") || ID.StartsWith("tamecreaturehit")) && ID != "piercehit" && ID != "notpiercehit")
            {
                return; // (not "realityshitcast")
            }
            int sync = Rig.RigPlayer.CurrentSync;
            // a weapon's hit on a rigged character
            if ((ID == "piercehit" || ID == "notpiercehit") && Rig.RigPlayer.IsRigged(this))
            {
                if (!Rig.RigPlayer.HasSync(this, sync))
                {
                    Rig.RigPlayer.Enqueue(this, "hit", sync);
                }
                return;
            }
            if (Rig.RigPlayer.Takes(this, ID))
            {
                Rig.RigPlayer.Enqueue(this, ID, sync);
                return;
            }
            Rig.RigPlayer.JoinOverlay(sync);
            this.AnimationFrames.Add((ID, 0, sync));
        }

        public void CancelSearch()
        {
            if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => a.SearchRoom != null) || Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count > 0)
            {
                AnnounceToParty(Loc.S("architect.the_search_has_been_canceled_as", ("name", Name)), Color.OrangeRed, new EntityList<Entity>() { this });
                foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                {
                    a.SearchRoom = null;
                }
                Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Clear();
            }
        }

        public void RunFragmentCheck()
        {
            // === Convert Fragments to Prisms ===

            var vitaliumFragments = Inventory
                .Where(item => item.Type == "fragment" && item.Name == null && item.Materials[0] == Game1.GameWorld.Vitalium)
                .ToList();

            int totalFragments = vitaliumFragments.Count;

            // Leave at least 50 fragments
            int usableFragments = totalFragments - 50;
            int prismConversions = Math.Max(0, usableFragments / 50);

            for (int set = 0; set < prismConversions; set++)
            {
                for (int i = 0; i < 50; i++)
                {
                    var fragment = vitaliumFragments[set * 50 + i];
                    Inventory.Remove(fragment);

                    Game1.ObjectsToDeleteOnUnload.Add(fragment);
                }

                Inventory.Add(new Object(null, "prism", new EntityList<Material> { Game1.GameWorld.Vitalium }, null));

                if (StepsTaken > 2)
                {
                } // (tip removed)
            }

            // === Deconvert Prisms to Fragments ===

            // Refresh counts after conversion
            int fragmentCount = Inventory.Count(item =>
                item.Type == "fragment" && item.Name == null && item.Materials[0] == Game1.GameWorld.Vitalium);

            int prismCount = Inventory.Count(item =>
                item.Type == "prism" && item.Name == null && item.Materials[0] == Game1.GameWorld.Vitalium);

            // We want at least 50 fragments. Deconvert prisms if needed.
            int missingFragments = 50 - fragmentCount;

            while (missingFragments > 0 && prismCount >= 1)
            {
                // Remove one prism
                var prismToRemove = Inventory.FirstOrDefault(item =>
                    item.Type == "prism" && item.Name == null && item.Materials[0] == Game1.GameWorld.Vitalium);

                if (prismToRemove == null)
                {
                    break;
                }

                Inventory.Remove(prismToRemove);
                Game1.ObjectsToDeleteOnUnload.Add(prismToRemove);
                prismCount--;

                // Add 50 fragments
                for (int i = 0; i < 50; i++)
                {
                    Inventory.Add(new Object(null, "fragment", new EntityList<Material> { Game1.GameWorld.Vitalium }, null));
                }

                fragmentCount += 50;
                missingFragments = 50 - fragmentCount;
            }
        }

        public double Adrenaline = 1.0;


        public string MostRecentHPLossReason = "";

        public static List<(string MainHand, string OffHand)> weaponPairs = new List<(string, string)>
        {
            ("shortsword", "shortsword"),
            ("shortsword", "shield"),
            ("shortsword", "dagger"),
            ("shortsword", ""),
            ("longsword", ""),
            ("longsword", ""),
            ("battle axe", "battle axe"),
            ("battle axe", "shield"),
            ("battle axe", ""),
            ("greataxe", ""),
            ("greataxe", ""),
            ("rapier", ""),
            ("rapier", "shield"),
            ("rapier", "dagger"),
            ("spear", ""),
            ("spear", "spear"),
            ("spear", "shield"),
            ("pike", ""),
            ("pike", ""),
            ("mace", "shield"),
            ("mace", ""),
            ("mace", "mace"),
            ("war hammer", ""),
            ("war hammer", "war hammer"),
            ("war hammer", "shield"),
            ("whip", ""),
            ("whip", "whip"),
            ("scourge", ""),
            ("scourge", "shield"),
            ("whip", "shield")
        };

        public List<string> KitsAcquired = new List<string>();

        public double LastDivinationCycle = 0;
        public int ShrineUsesLeft = 3;

        public (Location, District, Block, Room) NearestTavernThisLoad = (null, null, null, null);

        public bool InvisibleCheck
        {
            get => Game1.r.Next(0, 100) < (ExtraStealth > EnemyAI.Tuning.ShadowStealthCap && Invisible && Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(this) != true ? EnemyAI.Tuning.ShadowStealthCap : ExtraStealth);   // (an enemy in the shadows is hard to hit, not impossible)
        }

        public List<string> StealthSources()
        {
            var r = new List<string>();
            if (IsProjecting)
            {
                r.Add(Loc.T("stealth.projected"));
            }
            if (Invisible)
            {
                r.Add(Loc.T("stealth.invisible"));
            }
            if (PathOfShadowLevel >= 2)
            {
                r.Add(Loc.T("stealth.path_of_shadow"));
            }
            if (MovementMode == "sneaking")
            {
                r.Add(Loc.T("stealth.sneaking"));
            }
            if (HideValue > 0)
            {
                r.Add(Loc.T("stealth.hiding"));
            }
            if (PotionEffects != null && PotionEffects.Contains("potion of shadows"))
            {
                r.Add(Loc.T("stealth.potion"));
            }
            if (TimeSinceAttacked < 40 && Invocations.Contains("shadows"))
            {
                r.Add(Loc.T("stealth.invocation"));
            }
            if (CloakCycles > 0)
            {
                r.Add(Loc.T("stealth.cloak"));
            }
            if (r.Count == 0)
            {
                r.Add(Loc.T("stealth.imbuement")); // (what's left: a +stealth imbuement)
            }
            return r;
        }

        public bool BlindCheck
        {
            get => Game1.r.Next(0, 100) > BlindCycles;
        }

        public List<string> Powers = new List<string>();

        public bool SelfPopulated = false;

        public Architect Mother;
        public Architect Father;
        public Architect PaternalGrandMother;
        public Architect PaternalGrandFather;
        public Architect MaternalGrandMother;
        public Architect MaternalGrandFather;
        public EntityList<Architect> Siblings = new EntityList<Architect>();

        public List<int> IDsICanThank = new List<int>();
        public List<int> IDsICanApologizeTo = new List<int>();
        public List<int> IDsICanGoodbye = new List<int>();

        public bool ImportantThisLoad = true;

        public bool PartyActive = true;
        [System.Runtime.Serialization.OptionalField] public bool PartyFollowing;

        public bool EscapingStructure = false;


        public EntityList<Object> Eyes = new EntityList<Object>();

        public int HealStrikes = 0;
        [System.Runtime.Serialization.OptionalField] public List<string> PotionEffects = new List<string>();
        [System.Runtime.Serialization.OptionalField] public int PotionDistrictId = -1;
        [System.Runtime.Serialization.OptionalField] public bool QuickYield;
        [System.Runtime.Serialization.OptionalField] public List<int> DemandedSurrenderOf = new List<int>();

        public Architect ArchitectILookLike;

        public int ClothingValueLastTick = 0;

        public bool InFlight = false;
        public int FlightTicks = 200;

        public int TimeSinceAttacked = 100;


        public bool Significant = false;

        public string Brand;
        public string BrandColor;

        public static List<string> AllPersonalities = new List<string>
    {
        //"tactician",
        "arrogant",
        "sovereign",
        "soldier",
        "caretaker",
        "delusional",
        "laid-back",
        "optimist",
        "cynic",
        "cunning",
        "hothead",
        "survivalist",
        "analytic",
        "idealist",
        "hedonist",
        "competitor",
        "melancholic"
    };
        public List<string> Personalities { get; private set; } = new List<string>();
        public static readonly List<(string, string)> IncompatiblePersonalities = new List<(string, string)>
{
    ("optimist", "melancholic"),
    ("hothead", "laid-back"),
    ("soldier", "delusional"),
    ("survivalist", "dreamer"),
    ("cunning", "sovereign"),
    ("survivalist", "hedonist"),
    ("arrogant", "caretaker"),
    ("hedonist", "caretaker")
};


        public bool ReadyToTriggerMessageForCalamityInfoAfterReturn = false;

        public int LocationsVisited = 1;
        public int StepsTaken = 0;


        public bool HookSupposedToBeAlive = false;



        public int VoiceType;

        public bool TriedAscend = false;

        public string ColossalColoring = "";

        public bool IsNaturalWriter = false;

        public EntityList<Architect> Contacts = new EntityList<Architect>();

        public Unit Unit;

        public bool DeathProcessedStripped = false;

        public string LastCommand = "";
        public List<Entity> LastEntities = new List<Entity>();

        public void StepSound(int Count)
        {
            int AlreadySteps = Game1.SFX.Where(s => Game1.StepSounds.Contains(s)).Count();

            if(AlreadySteps < 2)
            {
                for (int i = 0; i < Count; i++)
                {
                    // sound only
                    Game1.SFX.Add(Game1.StepSounds[Game1.FxRandom.Next(4)]);
                }
            }
        }

        public Entity CarryingEntity;

        public string MovementMode { get; set; } = "walking";

        public static void ShuffleGenList<T>(IList<T> list)
        {
            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = Game1.GameWorld.rnd.Next(n + 1);
                T value = list[k];
                list[k] = list[n];
                list[n] = value;
            }
        }

        private int _hairID = Game1.GameWorld.rnd.Next(0, 10) switch
        {
            < 4 => 0,   // 40% chance for HairID to be 0
            < 7 => 1,   // 30% chance for HairID to be 1
            < 9 => 3,   // 20% chance for HairID to be 2
            _ => 2      // 10% chance for HairID to be 3
        };

        public int HairID
        {
            get => _hairID;
            set => _hairID = value;
        }


        public bool AbjuredThisDistrict = false;

        public List<double> RevitalizedDates { get; set; } = new List<double>();
        public List<string> SplitDates { get; set; } = new List<string>();
        public (string, Entity) NextMoveOrder { get; set; } = ("", null);
        public string TryDropItemType { get; set; } = "";
        public string TryPickUpItemType { get; set; } = "";
        public EntityList<Material> TryDropMaterials { get; set; } = new EntityList<Material>();
        public EntityList<Material> TryPickUpMaterials { get; set; } = new EntityList<Material>();

        public Dictionary<string, (string, EntityList<Entity>)> ResponseDatabase { get; set; } = new Dictionary<string, (string, EntityList<Entity>)>();

        public string TryTakeItemType { get; set; } = ""; // Item type for taking from a container
        public string TryPlaceItemType { get; set; } = ""; // Item type for placing into a container
        public EntityList<Material> TryTakeMaterials { get; set; } = new EntityList<Material>(); // Materials of the item being taken
        public EntityList<Material> TryPlaceMaterials { get; set; } = new EntityList<Material>(); // Materials of the item being placed
        public Object SelectedContainer { get; set; } = null; // The container the architect is interacting with for taking
        public Object SelectedContainerForPlacing { get; set; } = null; // The container the architect is interacting with for placing

        public bool HasAnyAbility()
        {
            return (PathOfStarsLevel >= 6) ||
                   (PathOfHeatLevel >= 2) ||
                   (PathOfStarsLevel >= 8) ||
                   (PathOfLightLevel >= 1) ||
                   (PathOfDeathLevel >= 4);
        }



        public int CountUniqueAbilities()
        {
            HashSet<string> abilityTypes = new HashSet<string>();

            // Check melee weapons
            if (MainHeldObject != null)
            {
                abilityTypes.Add("melee");
            }
            if (OffHeldObject != null)
            {
                abilityTypes.Add("melee");
            }
            if (MainInteractionAppendage != null)
            {
                abilityTypes.Add("unarmed");
            }
            if (OffInteractionAppendage != null)
            {
                abilityTypes.Add("unarmed");
            }

            // Check unique abilities
            if (PathOfStarsLevel >= 6)
            {
                abilityTypes.Add("starstrike");
            }
            if (PathOfHeatLevel >= 2)
            {
                abilityTypes.Add("flamestrike");
            }
            if (PathOfStarsLevel >= 8)
            {
                abilityTypes.Add("starsmite");
            }
            if (PathOfLightLevel >= 4)
            {
                abilityTypes.Add("evoke strike");
            }
            if (PathOfDeathLevel >= 4)
            {
                abilityTypes.Add("fire spectral bolt");
            }

            // Check spells
            var allowedSpells = new HashSet<string> { "water bolt", "chaos flare", "ice shock", "flash flame" };
            if (SpellsKnown != null)
            {
                foreach (var spell in SpellsKnown)
                {
                    if (allowedSpells.Contains(spell.Name.ToLower()))
                    {
                        abilityTypes.Add(spell.Name.ToLower());
                    }
                }
            }

            return abilityTypes.Count;
        }




        public static Dictionary<string,string> CompMessages = new Dictionary<string, string>
        {
            { "dangerousapproach", Loc.EnLabel("architect.clr_this_place_seems_dangerous_i") },
            { "askaround", Loc.EnLabel("architect.clr_you_could_ask_if_anyone") },
            { "calamityinfoafterreturn", Loc.EnLabel("architect.clr_the_intrigue_section_of_the") },
            { "haul", Loc.EnLabel("architect.clr_this_item_is_too_heavy") },
            { "freebound", Loc.EnLabel("architect.clr_this_person_was_tied_up") },
            { "enchromalite", Loc.EnLabel("architect.clr_that_item_is_made_out") },
            { "imbuements", Loc.EnLabel("architect.clr_imbued_items_in_your_inventory") },
            { "switchingimbuements", Loc.EnLabel("architect.clr_you_no_longer_have_space") },
            { "reading", Loc.EnLabel("architect.clr_you_can_read_any_material") },
            { "paths", Loc.EnLabel("architect.clr_soul_absorption_allows_you_to") },
            { "fallendown", Loc.EnLabel("architect.clr_you_have_fallen_prone_this") },
            { "wear", Loc.EnLabel("architect.clr_you_have_acquired_a_new") },
            { "consume", Loc.EnLabel("architect.clr_you_can_press_hold_tab") },
            { "shopping", Loc.EnLabel("architect.clr_each_market_in_the_world") },
            { "blind", Loc.EnLabel("architect.clr_you_are_currently_blind_you") },
            { "unconscious", Loc.EnLabel("architect.clr_you_have_gone_unconscious_this") },
            { "advisemarketleave", Loc.EnLabel("architect.clr_with_some_basic_equipment_head") },
            { "leavedistrict", Loc.EnLabel("architect.clr_traveling_outside_the_district_map") },
            { "hookrequiresexamine", Loc.EnLabel("architect.clr_that_entity_looks_rather_mysterious") },
            { "orbheal", Loc.EnLabel("architect.clr_you_are_rather_injured_before") },
            { "hookrequiresread", Loc.EnLabel("architect.clr_that_writing_looks_interesting_it") },
            { "hookrequiresofferassistance", Loc.EnLabel("architect.clr_that_individual_looks_troubled_it") },
            { "superiorarmor", Loc.EnLabel("architect.clr_some_of_the_most_powerful") },
            { "explaintravel", Loc.EnLabel("architect.clr_click_nearby_tiles_to_travel") },
            { "rafttravel", Loc.EnLabel("architect.clr_you_need_to_either_assemble") },
            { "debtshibadeath", Loc.EnLabel("architect.clr_looks_like_you_underpaid") },
            { "wearcritter", Loc.EnLabel("architect.clr_creatures_like_that_one_carry") },
            { "lowenergy", Loc.EnLabel("architect.clr_your_character_is_significantly_low") },
            { "pain", Loc.EnLabel("architect.clr_your_character_has_high_pain") },
            { "bleeding", Loc.EnLabel("architect.clr_your_character_is_severely_bleeding") },
            { "alldeath", Loc.EnLabel("architect.clr_your_character_has_deceased_can") },
            { "explainquickexit", Loc.EnLabel("architect.clr_you_can_click_path_to") },
            { "explainloot", Loc.EnLabel("architect.clr_you_can_quickly_carry_all") },
            { "reactions", Loc.EnLabel("architect.clr_when_you_get_attacked_you") },
            { "grenade", Loc.EnLabel("architect.clr_you_could_throw_that_at") },
            { "paindropweapon", Loc.EnLabel("architect.clr_one_of_your_hands_or") },
            { "strikediagram", Loc.EnLabel("architect.clr_in_a_fight_the_quick") },
            { "bodyslamready", Loc.EnLabel("architect.clr_your_body_slam_is_ready") },
            { "surrender", Loc.EnLabel("architect.clr_that_one_is_faltering_demanding") },
            { "captive", Loc.EnLabel("architect.clr_someone_has_yielded_to_you") },
            { "fire", Loc.EnLabel("architect.clr_this_room_is_burning_the") },
            { "device", Loc.EnLabel("architect.clr_that_tablet_is_a_device") },
            { "pylondefense", Loc.EnLabel("architect.clr_i_spy_three_pylons_off") }

        };

        public List<string> SentCompanionMessages = new List<string>();
        [System.Runtime.Serialization.OptionalField] public PlayNotes PlayNotes;

        public static readonly HashSet<string> KeptTips = new HashSet<string>
        {
            "fallendown", "blind", "unconscious", "bleeding", "pain", "paindropweapon", "fire", "debtshibadeath", "bodyslamready",
            "switchingimbuements", "haul", "rafttravel", "grenade", "freebound", "device", "wearcritter", "enchromalite",
        };

        public void CompanionMessage(string ID, string Subject)
        {
            // the rework
            if (ID == "alldeath")
            {
                CompanionDirector.OnDeath(this);
                return;
            }
            if (!KeptTips.Contains(ID))
            {
                return;
            }
            if(CompanionColor != "nocomp" && !SentCompanionMessages.Contains(ID))
            {
                if (CompMessages.TryGetValue(ID, out string message))
                {
                    message = Loc.Label(message);   // companion tips are this player's screen only
                    message = message.Replace("[ITEM]", Subject);
                    // paced: one popup at a time
                    Companion.Queue(this, ID, message.Replace("[CLR]", Game1.FlamingSphereNames[CompanionColor]));
                }
                SentCompanionMessages.Add(ID);
            }
        }

        public bool Historical = true;

        public string CurrentStudyTopic = null;
        public string CurrentContemplationTopic = null;

        public void AssignStudyTopic()
        {
            // Calculate the total study points
            int totalPoints = this.CultureStudyPoints + this.ScienceStudyPoints + this.MagicStudyPoints;

            // Calculate the probability for each category
            double cultureProbability = (double)this.CultureStudyPoints / totalPoints;
            double scienceProbability = (double)this.ScienceStudyPoints / totalPoints;
            double magicProbability = (double)this.MagicStudyPoints / totalPoints;

            // Generate a random number between 0 and 1
            double randomValue = Game1.GameWorld.rnd.NextDouble();

            // Determine which category is selected based on the random value
            if (randomValue < cultureProbability)
            {
                // Select Culture field
                CurrentStudyTopic = FavoriteCultureField;
            }
            else if (randomValue < cultureProbability + scienceProbability)
            {
                CurrentStudyTopic = FavoriteScienceField;
            }
            else
            {
                CurrentStudyTopic = FavoriteMagicField;
            }
        }


        public Boardgame CurrentlyParticipatingGame = null;
        public Entity RealityBlipFocus;

        public int RealityFocusTries { get; set; }
        public List<Message> MessagesNotRespondedTo { get; set; } = new List<Message>();
        public bool RuptureMode { get; set; } = false;
        public bool PickUpMode { get; set; } = false;

        private string _deathCause = "";
        public string DeathCause
        {
            get => _deathCause;
            set
            {
                if (string.IsNullOrEmpty(_deathCause))
                {
                    _deathCause = value;
                }
            }
        }

        public bool BroadcastedDeathMessage { get; set; } = false;
        public bool Crafting { get; set; } = false;
        public bool TryingToTravel { get; set; } = false;
        public int SpellcastingPower { get; set; } = 1;
        public bool DoubleStrikeReady { get; set; } = false;
        public bool QuickStrikeReady { get; set; } = false;
        public bool SeveringStrikeReady { get; set; } = false;
        public bool FinaleReady { get; set; } = false;
        public bool BodySlamReady { get; set; } = false;
        public bool LegSweepReady { get; set; } = false;
        public bool DropKickReady { get; set; } = false;
        public int CyclesSinceJump { get; set; } = 0;
        public int ReactionBoostCycles { get; set; } = 0;
        public int ExtraFocusTicks { get; set; } = 0;
        public int HalfFocusTicks { get; set; } = 0;

        public int AbstractFragments = 0;


        public string TruthfulMannerism = "";
        public string LyingMannerism = "";
        public string UnsureMannerism = "";
        public string DerailingMannerism = "";
        public string FlirtatiousMannerism = "";

        public List<string> GetAllAbilityDescriptions()
        {
            List<string> result = new List<string>();

            // 1. Weapon attacks
            void AddWeaponAttack(Object weapon)
            {
                if (weapon != null && weapon.IsWeapon && !string.IsNullOrEmpty(weapon.DamageType))
                {
                    string verb = weapon.DamageType switch
                    {
                        "slashing" => Loc.En("architect.slash"),
                        "piercing" => "Pierce",
                        "bashing" => Loc.En("architect.bash"),
                        "thrashing" => "Thrash",
                        _ => null
                    };

                    if (verb != null && weapon.ReferredToNames.Any())
                    {
                        result.Add(Loc.En("architect.attack_with", ("verb", verb), ("weapon", weapon.ReferredToNames[0])));
                    }
                }
            }

            AddWeaponAttack(this.MainHeldObject);
            AddWeaponAttack(this.OffHeldObject);

            // 2. Skills known (simplified)
            foreach (Entity e in SkillsKnown)
            {
                if (Game1.SimplifiedSkillSpellDescriptions.TryGetValue(e.Name, out string desc))
                {
                    result.Add(desc);
                }
            }

            // 3. Spells known (simplified)
            foreach (Entity e in SpellsKnown)
            {
                if (Game1.SimplifiedSkillSpellDescriptions.TryGetValue(e.Name, out string desc))
                {
                    result.Add(desc);
                }
            }

            // 4. Invocation powers (simplified)
            foreach (string s in Invocations)
            {
                if (Game1.SimplifiedGiftDescriptions.TryGetValue(s, out string desc))
                {
                    result.Add(desc);
                }
            }

            // 5. Path abilities
            result.AddRange(Game1.GetUnlockedPathAbilities(this));

            // only what can be done on command (Activated Abilities): stat boosts and passives are left out
            result = result.Where(IsActivatedAbility).ToList();

            if (result.Count == 0)
            {
                result.Add(Loc.En("architect.you_have_no_abilities_you_might"));
            }

            return result;
        }

        static readonly System.Text.RegularExpressions.Regex ActivatedRx = new(@"^(use|cast|attack|slash|pierce|bash|thrash)\b|\b(with|using)\s+(?!you\b|your\b|the\b|a\b|an\b|them\b|it\b|every\b|all\b)[a-z]", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        // an ability you trigger yourself: worded as a command, or naming one ("Inflame to ignite...", "Liquify objects with Liquify")
        public static bool IsActivatedAbility(string desc)
        {
            if (string.IsNullOrWhiteSpace(desc))
            {
                return false;
            }
            if (ActivatedRx.IsMatch(desc))
            {
                return true;
            }
            var words = desc.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return words.Length > 1 && (Game1.RecognizedCommands.ContainsKey(words[0]) && words[0].Length >= 5 && words[0] != "summon" || Game1.RecognizedCommands.ContainsKey(words[0] + "_" + words[1]));
        }



        private (int, int, int, int, int) _savePoint = (0, 0, 0, 0, 0);

        
        public (Location, District, Block, Structure, Room) SavePoint
        {
            get => (_savePoint.Item1 != 0 ? EntityGet<Location>(_savePoint.Item1) : null,
                    _savePoint.Item2 != 0 ? EntityGet<District>(_savePoint.Item2) : null,
                    _savePoint.Item3 != 0 ? EntityGet<Block>(_savePoint.Item3) : null,
                    _savePoint.Item4 != 0 ? EntityGet<Structure>(_savePoint.Item4) : null,
                    _savePoint.Item5 != 0 ? EntityGet<Room>(_savePoint.Item5) : null);
            set => _savePoint = (value.Item1?.ID ?? 0, value.Item2?.ID ?? 0, value.Item3?.ID ?? 0, value.Item4?.ID ?? 0, value.Item5?.ID ?? 0);
        }

        public int SavePointTicks { get; set; } = 0;
        public EntityHashSet<Entity> AlignedDomains { get; set; } = new EntityHashSet<Entity>();
        public EntityList<Composition> CultureBank { get; set; } = new EntityList<Composition>();
        public EntityHashSet<Location> ExploredLocations { get; set; } = new EntityHashSet<Location>();
        public EntityHashSet<Architect> ArchitectsWhoSurrenderedToMe { get; set; } = new EntityHashSet<Architect>();
        public EntityHashSet<Architect> ArchitectsWhoISurrenderedTo { get; set; } = new EntityHashSet<Architect>();
        public EntityHashSet<Architect> ArchitectsWhoIAttemptedToSurrenderTo { get; set; } = new EntityHashSet<Architect>();
        public EntityHashSet<Architect> ArchitectsIWillTellTruthTo { get; set; } = new EntityHashSet<Architect>();
        public bool Bound { get; set; }
        [System.Runtime.Serialization.OptionalField] int _draggedBy;
        public Architect DraggedBy { get => _draggedBy == 0 ? null : EntityGetOrNull<Architect>(_draggedBy); set => _draggedBy = value?.ID ?? 0; }
        public double AdventureCooldown { get; set; } = 0;
        public double DiplomacyCooldown { get; set; } = 0;

        public Dictionary<string, int> BackupProfessionToLevel { get; set; } = new Dictionary<string, int>
    {
        {"baker", 1},
        {"blacksmith", 1},
        {"brewer", 1},
        {"butcher", 1},
        {"carpenter", 1},
        {"child", 1},
        {"craftsman", 1},
        {"elder", 1},
        {"leader", 1},
        {"mason", 1},
        {"merchant", 1},
        {"miller", 1},
        {"miner", 1},
        {"musician", 1},
        {"indolent", 1},
        {"peasant", 1},
        {"political figure", 1},
        {"potter", 1},
        {"prestiged", 1},
        {"prophet", 1},
        {"scribe", 1},
        {"tailor", 1},
        {"tanner", 1},
        {"trader", 1},
        {"weaver", 1},
        {"animal", 2},
        {"beast", 2},
        {"embezzler", 2},
        {"hunter", 2},
        {"knight", 2},
        {"magician", 2},
        {"mercenary", 2},
        {"scout", 2},
        {"soldier", 2},
        {"thief", 2},
        {"artificer", 4},
        {"bard", 4},
        {"duelist", 4},
        {"luminary", 4},
        {"mage", 4},
        {"alpha", 6},
        {"anarchist", 6},
        {"archmage", 6},
        {"beastmaster", 6},
        {"commander", 6},
        {"diplomancer", 6},
        {Loc.En("architect.large_beast"), 6},
        {"outlaw", 6},
        {"spy", 6},
        {"archartificer", 8},
        {"archbard", 8},
        {"archduelist", 8},
        {"archluminary", 8},
        {"conjumancer", 8},
        {"elemental", 8},
        {"fractalmancer", 8},
        {"hypernexus", 8},
        {"icosidodecahedron", 8},
        {"necromancer", 8},
        {"perceptomancer", 8},
        {"shadeheart", 8},
        {"sorcerer", 8},
        {"spatiomancer", 8},
        {"warlock", 8}
    };

        public Location InteractionLocation;

        public string CompanionColor = "nocomp";

        public string Prompt { get; set; } = "";
        public List<string> PreviousPrompts { get; set; } = new List<string>() { "" };
        public int PromptIndex { get; set; } = 0;
        public void RememberPrompt(string typed)
        {
            if (string.IsNullOrWhiteSpace(typed))
            {
                return;
            }
            if (PreviousPrompts.Count == 0)
            {
                PreviousPrompts.Add("");
            }
            if (PreviousPrompts[PreviousPrompts.Count - 1] != typed)
            {
                PreviousPrompts.Add(typed);
            }
            while (PreviousPrompts.Count > 101) PreviousPrompts.RemoveAt(1);
            PromptIndex = 0;
            SavedPrompt = "";
        }
        public string SavedPrompt { get; set; } = "";
        public bool RecievedBodyPhysicalStatIncrease { get; set; } = false;
        public Dictionary<string, int> LevelStatRaises { get; set; } = new Dictionary<string, int>();
        public void NoteLevelStat(string stat, int n = 1)
        {
            LevelStatRaises ??= new Dictionary<string, int>();
            LevelStatRaises[stat] = (LevelStatRaises.TryGetValue(stat, out int had) ? had : 0) + n;
        }
        public bool RecievedDexBonus { get; set; } = false;
        public bool RecievedCurse { get; set; } = false;

        public bool RecievedBodyPhysicalStatIncreaseTwo { get; set; } = false;

        public EntityList<Architect> _architects = new EntityList<Architect>();
        public List<int> _distances = new List<int>();
        public List<float> _rotations = new List<float>(); // Rotations in radians
        // Architects locked at distance 0 from this one
        public EntityHashSet<Architect> PinnedDistance { get; set; } = new EntityHashSet<Architect>();

        public void PinDistance(Architect other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }
            PinnedDistance.Add(other);
            other.PinnedDistance.Add(this);
        }

        public void UnpinDistance(Architect other)
        {
            if (other == null)
            {
                return;
            }
            PinnedDistance.Remove(other);
            other.PinnedDistance.Remove(this);
        }

        // writes distance 0 into BOTH architects' lists directly
        private void EnsurePinnedEntry(Architect other, int value = 0)
        {
            int i = _architects.IndexOf(other);
            float rot;
            if (i >= 0)
            {
                _distances[i] = value;
                rot = _rotations[i];
            }
            else
            {
                int j = other._architects.IndexOf(this);
                rot = j >= 0
                    ? (other._rotations[j] + (float)Math.PI) % (2 * (float)Math.PI)
                    : FirstContact(other).Rotation;
                _architects.Add(other);
                _distances.Add(value);
                _rotations.Add(rot);
            }

            float otherRot = (rot + (float)Math.PI) % (2 * (float)Math.PI);
            int k = other._architects.IndexOf(this);
            if (k >= 0)
            {
                other._distances[k] = value;
                other._rotations[k] = otherRot;
            }
            else
            {
                other._architects.Add(this);
                other._distances.Add(value);
                other._rotations.Add(otherRot);
            }
        }


        public int GetDistance(Entity entity)
        {
            if(entity == this)
            {
                return 0;
            }

            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            if (!(entity is Architect targetArchitect))
            {
                return 0;
            }

            if (entity is Architect a)
            {
                if ((this.Room?.Architects.Contains(a) != true && this.Room != null) ||
                    (this.Block?.Architects.Contains(a) != true && this.Room == null))
                {
                    return 10;
                }
            }
            else if (entity is Object o)
            {
                if ((this.Room?.Objects.Contains(o) != true && this.Room != null) ||
                    (this.Block?.Objects.Contains(o) != true && this.Room == null))
                {
                    return 10;
                }
            }

            // boats force it: 0 on the same boat, 4 to another boat or the water (Pirates.cs)
            if (Pirates.ForcedDistance(this, targetArchitect) is int forced)
            {
                EnsurePinnedEntry(targetArchitect, forced);
                return forced;
            }

            // Same room/block from here on
            if (PinnedDistance.Contains(targetArchitect))
            {
                EnsurePinnedEntry(targetArchitect);
                return 0;
            }

            int index = _architects.IndexOf(targetArchitect);
            if (index >= 0)
            {
                return _distances[index];
            }

            // No distance yet: ModifyDistance assigns a random 3-6 on first contact
            ModifyDistance(targetArchitect, 0);
            index = _architects.IndexOf(targetArchitect);
            return index >= 0 ? _distances[index] : 0;
        }

        public Dictionary<Architect, int> GetDistances()
        {
            return _architects.ToDictionary(arch => arch, arch => _distances[_architects.IndexOf(arch)]);
        }

        public (int Distance, float Rotation) FirstContact(Architect other)
        {
            int lo = Math.Min(ID, other.ID), hi = Math.Max(ID, other.ID);
            long day = (long)(Game1.GameWorld.Cycle / 864000.0);
            ulong h = 1469598103934665603UL;
            foreach (long v in new long[] { lo, hi, day }) { h ^= (ulong)v; h *= 1099511628211UL; h ^= h >> 29; }
            int dist = 3 + (int)(h % 4);   // 3-6 (was 3-5: throwers need room to throw from)
            float rot = (float)((h >> 8) % 3600 / 3600.0 * 2 * Math.PI);
            if (ID == hi)
            {
                rot = (rot + (float)Math.PI) % (2 * (float)Math.PI);
            }
            return (dist, rot);
        }

        // the distance to
        public int PeekDistance(Architect other)
        {
            if (other == null || other == this)
            {
                return 0;
            }
            if (PinnedDistance.Contains(other))
            {
                return 0;
            }
            if (Pirates.ForcedDistance(this, other) is int forced)
            {
                return forced;
            }
            int i = _architects.IndexOf(other);
            return i >= 0 ? _distances[i] : FirstContact(other).Distance;
        }

        public void ModifyDistance(Architect architect, int distanceChange)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }
            // aboard a boat: forced (Pirates.cs); approach/retreat/knockback can't move it
            if (Pirates.ForcedDistance(this, architect) is int forced)
            {
                EnsurePinnedEntry(architect, forced);
                return;
            }
            // Pinned: approach/retreat/knockback can't move it, but make sure the entry exists
            if (PinnedDistance.Contains(architect))
            {
                EnsurePinnedEntry(architect);
                return;
            }

            int index = _architects.IndexOf(architect);
            int newDistance;
            float newRotation;

            if (index >= 0)
            {
                newDistance = _distances[index] + distanceChange;
                if (newDistance < 0)
                {
                    newDistance = 0;
                }
                _distances[index] = newDistance;
                newRotation = _rotations[index]; // Keep the existing rotation
            }
            else
            {
                (newDistance, newRotation) = FirstContact(architect);
                _architects.Add(architect);
                _distances.Add(newDistance);
                _rotations.Add(newRotation);
            }

            // Sync with the other architect
            architect.SyncDistance(this, newDistance, (newRotation + (float)Math.PI) % (2 * (float)Math.PI));
        }

        public void SyncDistance(Architect architect, int newDistance, float newRotation)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }
            if (PinnedDistance.Contains(architect))
            {
                return;
            }
            if (newDistance >= 0 && Pirates.ForcedDistance(this, architect) is int forced)
            {
                newDistance = forced;
            }

            int index = _architects.IndexOf(architect);

            if (index >= 0)
            {
                if (newDistance < 0)
                {
                    _architects.RemoveAt(index);
                    _distances.RemoveAt(index);
                    _rotations.RemoveAt(index);
                }
                else
                {
                    _distances[index] = newDistance;
                    _rotations[index] = newRotation;
                }
            }
            else if (newDistance >= 0)
            {
                _architects.Add(architect);
                _distances.Add(newDistance);
                _rotations.Add(newRotation);
            }
        }
        public static List<string> HireableArchs = new List<string>() { "mercenary", "hunter", "soldier", "warrior" };

        public void RemoveDistance(Architect architect)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }

            int index = _architects.IndexOf(architect);
            if (index >= 0)
            {
                _architects.RemoveAt(index);
                _distances.RemoveAt(index);
                _rotations.RemoveAt(index);
            }

            // Remove the distance and rotation from the other architect as well
            architect.SyncRemoveDistance(this);
        }

        public void SyncRemoveDistance(Architect architect)
        {
            int index = _architects.IndexOf(architect);
            if (index >= 0)
            {
                _architects.RemoveAt(index);
                _distances.RemoveAt(index);
                _rotations.RemoveAt(index);
            }
        }

        public Dictionary<Architect, (int Distance, float Rotation)> GetDistancesWithRotations()
        {
            return _architects.ToDictionary(
                arch => arch,
                arch => (_distances[_architects.IndexOf(arch)], _rotations[_architects.IndexOf(arch)])
            );
        }

        private int _legendaryTarget;

        
        // A target that has since been deleted
        public Entity LegendaryTarget
        {
            get
            {
                var t = EntityGetOrNull<Entity>(_legendaryTarget);
                if (t == null)
                {
                    _legendaryTarget = 0;
                }
                return t;
            }
            set => _legendaryTarget = value?.ID ?? 0;
        }

        private int _legendaryTargetStructure;
        public Structure LegendaryTargetStructure
        {
            get
            {
                var s = EntityGetOrNull<Structure>(_legendaryTargetStructure);
                if (s == null)
                {
                    _legendaryTargetStructure = 0;
                }
                return s;
            }
            set => _legendaryTargetStructure = value?.ID ?? 0;
        }

        public int HuntingProgress { get; set; } = 0;
        public EntityHashSet<Architect> ShieldTokens { get; set; } = new EntityHashSet<Architect>();
        public int DivineProtection { get; set; } = 0;
        public int DivineMight { get; set; } = 0;
        public bool MigrationKitted { get; set; } = false;
        public List<(int, string)> Grievances { get; set; } = new List<(int, string)>();
        public int CooldownCycles { get; set; } = 0;
        public bool IsCalamity { get; set; } = false;
        public bool BuiltSpire { get; set; } = false;
        public int NaturalArmor { get; set; } = 0;
        public int Level { get; set; } = 0;
        [System.Runtime.Serialization.OptionalField] public Realms.ControlMode Control = Realms.ControlMode.Free;
        [System.Runtime.Serialization.OptionalField] public bool Invincible;
        [NonSerialized] public static Action<Architect> TestEveryCycle;
        [System.Runtime.Serialization.OptionalField] public Realms.RgbaTexture CustomTexture;
        public int SpendableLevels { get; set; }
        public EntityList<Object> Sparks { get; set; } = new EntityList<Object>();
        public Architect UndeadCreator;
        public Structure OnTopOfStructure;


        public bool Invisible { get; set; } = false;
        public int CombatCycles { get; set; } = 0;

        // smarter non-party characters (EnemyAI.cs)
        // their kit (healing items, skills, path, invocation) has been rolled
        [System.Runtime.Serialization.OptionalField] public bool KitRolled;
        [System.Runtime.Serialization.OptionalField] public bool IsThrower;
        [System.Runtime.Serialization.OptionalField] public int SummonerId;
        [System.Runtime.Serialization.OptionalField] public string FollowUpWeapon;
        // Turns spent in the shadows (shadow pathers slip back out quickly)
        [System.Runtime.Serialization.OptionalField] public int ShadowTurns;
        [System.Runtime.Serialization.OptionalField] public CombatBrainState Brain;

        public int PathOfShadowLevel { get; set; } = 0;
        public int PathOfLifeLevel { get; set; } = 0;
        public int PathOfRealityLevel { get; set; } = 0;
        public int PathOfLightLevel { get; set; } = 0;
        public int PathOfDeathLevel { get; set; } = 0;
        public int PathOfStarsLevel { get; set; } = 0;
        public int PathOfHeatLevel { get; set; } = 0;
        public int PathOfBodyLevel { get; set; } = 0;
        public int PathOfTimeLevel { get; set; } = 0;
        public int PathOfIllusionsLevel { get; set; } = 0;
        public int PathOfEtherealityLevel { get; set; } = 0;
        public int PathOfVoidLevel { get; set; } = 0;
        public int PathOfStormsLevel { get; set; } = 0;
        public int PathOfForgeLevel { get; set; } = 0;
        [System.Runtime.Serialization.OptionalField] public int ForgeLastWeaponId, ForgeLastAttackerId;
        [System.Runtime.Serialization.OptionalField] public double ForgeLastHitCycle;
        [System.Runtime.Serialization.OptionalField] public int LastBlowById;
        [System.Runtime.Serialization.OptionalField] public double LastBlowCycle;
        // Energy the killer absorbs (was +20 to everyone present)
        public const int EssenceHeal = 45;
        public void NoteBlowBy(Architect by)
        {
            if (by == null || by == this || Game1.GameWorld == null)
            {
                return;
            }
            LastBlowById = by.ID;
            LastBlowCycle = Game1.GameWorld.Cycle;
        }
        public int PathOfLoreLevel { get; set; } = 0;
        public int PathOfSoulLevel { get; set; } = 0;

        // Path-state scaffolding (path rework; used by later phases)
        public decimal StormCharge { get; set; } = 0;
        public int HarvestedSouls { get; set; } = 0;
        // Cycle a Time mark was made at; -1 = none
        public double TimeMarkCycle { get; set; } = -1;
        public Dictionary<string, double> PathDailyUses { get; set; } = new Dictionary<string, double>();
        public List<int> LoreConstellations { get; set; } = new List<int>();
        public List<int> PendingLoreDraw { get; set; } = new List<int>();
        public bool HasLore(int id) => LoreConstellations?.Contains(id) == true;
        [System.Runtime.Serialization.OptionalField] public int LorePicksLeft, LoreDrawsOwed;
        [System.Runtime.Serialization.OptionalField] public HashSet<int> LoreCalmedToward;
        public void InflictBlind(int cycles, string cause, bool atLeast = false)
        {
            cycles = PathLore.BlindLength(this, cycles);
            if (cycles <= 0)
            {
                return;
            }
            BlindCycles = atLeast ? Math.Max(BlindCycles, cycles) : BlindCycles + cycles;
            if (cause != null)
            {
                BlindCause = cause;
            }
        }
        public int ImbuementCapNow => Creativity + 3 + (HasLore(PathLore.Isofractal) ? 1 : 0);

        // Path rework P3 state (PathCommon.cs). Optional so older saves load them as 0/null.
        [System.Runtime.Serialization.OptionalField] public (Location, District, Block, Structure, Room) TimeMark;
        [System.Runtime.Serialization.OptionalField] public List<int> TimeMarkPartyIds;
        [System.Runtime.Serialization.OptionalField] public double LastStormDischargeCycle;
        // Path of Storms LVL 8: cycles of stormform left
        [System.Runtime.Serialization.OptionalField] public int StormformCycles;
        [System.Runtime.Serialization.OptionalField] public int SoulburnCycles;
        // Path of Soul LVL 2: Inner light stat increase given
        [System.Runtime.Serialization.OptionalField] public bool ReceivedSoulStatIncrease;
        // Path of Soul LVL 8: ID of the object your soul is bound to (0 = none)
        [System.Runtime.Serialization.OptionalField] public int PhylacteryId;
        [System.Runtime.Serialization.OptionalField] public Object PhylacteryObject;
        // A phylactery was ever made (only one, for eternity: PathSoul.Bind)
        [System.Runtime.Serialization.OptionalField] public bool PhylacteryMade;
        [System.Runtime.Serialization.OptionalField] public bool PhylacterySustaining;

        // Path rework P2 state (Fractal.cs, PathEthereality.cs)
        // ethereality "phase": rematerializing from it opens the Phase choice
        public bool PhaseReturnPending;
        public bool PhaseChoicePending;
        public int VeiledById;
        [System.Runtime.Serialization.OptionalField] public int VeilRequestFrom;
        // Path of Void (P5): the void owner holding this architect (0 = none)
        public int HeldByVoidOwnerId;
        // Path of Void
        public EntityList<Object> Voids { get; set; } = new EntityList<Object>();
        // Items that fell (or were put) into the store
        public EntityList<Object> VoidItems { get; set; } = new EntityList<Object>();
        public List<string> VoidCharges { get; set; } = new List<string>();
        // devoured architects (IDs), held in the fractal realm until disgorged
        public List<int> VoidHeldIds { get; set; } = new List<int>();
        public List<string> VoidOrder { get; set; } = new List<string>();
        [NonSerialized] public bool VoidEjecting;

        // Path rework P4
        public bool IsIllusion;
        // Who made the illusion (Architect ID)
        public int IllusionOwnerId;
        // World cycle the illusion fades at
        public double IllusionExpiresCycle;
        // A phantasm keeps its own AI; a mirror double / body stand-in has none
        public bool IllusionHasAI;
        public HashSet<int> SeenThroughBy = new HashSet<int>();
        public bool IsSoulBody;
        public bool IllusionGone;
        public int DisplaceUses;
        public double DisplaceReadyCycle;
        public bool IsProjecting;
        public int ProjectBodyId;
        public double ProjectEndCycle;

        public string MasterRelation { get; set; } = "";
        public Architect Spouse;
        [System.Runtime.Serialization.OptionalField] public int MentorId;
        [System.Runtime.Serialization.OptionalField] List<int> _rivalIds;
        [System.Runtime.Serialization.OptionalField] List<(int Creditor, int Amount, int Since, string Why)> _debts;
        public List<int> RivalIds => _rivalIds ??= new List<int>();
        public List<(int Creditor, int Amount, int Since, string Why)> Debts => _debts ??= new List<(int, int, int, string)>();
        public Architect Master;


        public bool HasBeenAugmented { get; set; } = false;
        public EntityList<Object> ShadowStorage { get; set; } = new EntityList<Object>();
        public int Wealth { get; set; } = 0;
        public double CalamityAge { get; set; } = 0;
        // years after joining the calamity before recruiting
        public int CalamitySpawnTime { get; set; } = Game1.GameWorld.rnd.Next(10, 18);
        public double CalamityRecruitScale { get; set; } = 1.0;
        public Location RetireTo { get; set; }
        public bool TriggeredLock { get; set; } = false;
        public int CyclesSinceMoved { get; set; } = 0;

        public Block BlockLastCycle;
        public Room RoomLastCycle;
        public Race Race;

        public (Location, District, Block, Structure, Room) RematerializeLocation;

        public int BarrierStacks { get; set; } = 0;


        private string _profession;
        public string Profession
        {
            get => _profession;
            set
            {
                if (!LegendTypes.Contains(_profession))
                {
                    _profession = value;
                }
            }
        }

        public double BirthdayCycle { get; set; } = 0;

        public int Age
        {
            get
            {
                double ageInCycles = (double)((Game1.GameWorld != null ? Game1.GameWorld.Cycle : 0) - BirthdayCycle);
                return (int)Math.Round(ageInCycles / 290304000);
            }
        }

        public bool AlreadyMadeAGame = false;

        public EntityList<Architect> MeldedShibas  = new EntityList<Architect>();
        bool _isAlive = true;
        public bool IsAlive { get => _isAlive; set { if (_isAlive && !value) DeathCycle = Game1.GameWorld?.Cycle ?? 0; _isAlive = value; } }
        public double DeathCycle;
        public int RescueAttempts;
        public double LastRescueCycle;
        public bool RescueAbandoned;
        public int BirthsHad;
        // old enough to marry or have children in history
        public const int AdultAge = 16;
        public int MoralCompass  = 0;
        public int StabilityCompass  = 0;
        public int PropertyValue  = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int FamilyValue  = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int PowerValue  = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int MoneyValue  = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int KnowledgeValue  = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int SpiritualityValue  = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int ProwessValue = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int PatriotismValue = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int WarValue = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 4));
        public int CourageValue = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));
        public int CreativityValue = Math.Max(0, Game1.GameWorld.rnd.Next(-4, 6));

        public Location NextMigrationLocation;
        public double NextMindreavingCycle = 0;
        public string MigrationReason = "";
        public List<Imbuement> AllImbuements = new List<Imbuement>();

        [System.Runtime.Serialization.OptionalField] public int ImbueEdits;
        [System.Runtime.Serialization.OptionalField] public Object ImbuementStore;
        [NonSerialized] HashSet<int> _imbuedItems;

        public void ApplyImbuementCap()
        {
            // Activate or deactivate imbuements if necessary

            int ImbuementCap = ImbuementCapNow;   // Creativity + 3 (+1 with The Isofractal, Path of Lore)
            int CurrentI = 0;

            // Count active imbuements first
            foreach (Imbuement i in AllImbuements)
            {
                if (i.IsActive)
                {
                    CurrentI++;
                }
            }

            // Disable excess active imbuements
            foreach (Imbuement i in AllImbuements)
            {
                if (CurrentI > ImbuementCap && i.IsActive)
                {
                    i.IsActive = false;
                    CurrentI--;
                }
            }

            if (Game1.AutoTurnOn && CurrentI < ImbuementCap)
            {
                foreach (Imbuement i in AllImbuements)
                {
                    if (!i.IsActive && CurrentI < ImbuementCap) 
                    {
                        i.IsActive = true;
                        CurrentI++;

                        // Stop early if we've reached the cap
                        if (CurrentI >= ImbuementCap)
                        {
                            break;
                        }
                    }
                }
            }
        }

        internal void RememberImbuedItems()
        {
            // everything imbued they carry
            var now = new HashSet<int>(Clothing.Concat(Inventory).Concat(new[] { MainHeldObject, OffHeldObject })
                .Where(o => o != null && o.Imbuements.Count > 0).Select(o => o.ID));
            if (_imbuedItems != null)
            {
                foreach (int gone in _imbuedItems.Where(id => !now.Contains(id)).ToList())
                    if (Game1.GameWorld.EntityLedger.TryGetValue(gone, out var e) && e is Object o)
                    {
                        o.ImbueLeftFrom = ID;
                        o.ImbueLeftAtEdits = ImbueEdits;
                    }
                foreach (var i in AllImbuements)
                {
                    var o = i?.Source;
                    if (o == null || _imbuedItems.Contains(o.ID))
                    {
                        continue;
                    }
                    // newly in hand: restored only if it's ours coming back with nothing changed since it left
                    bool restore = o.ImbueLeftFrom == ID && o.ImbueLeftAtEdits == ImbueEdits;
                    if (!restore)
                    {
                        i.IsActive = false;
                    }
                }
            }
            _imbuedItems = now;
        }
        public bool RecievedImmortalityBuff;
        public int DistrictPoints = 0;
        public Structure StudyBuilding;
        public bool HasMadeALegendaryArtifact = false;
        public bool HadChildren = false;
        public string FavoriteColor;
        public bool IsUndead = false;
        public Material FavoriteGemstone;
        public Material FavoriteStone;
        public Material FavoriteWood;
        public Material FavoriteMetal;
        public Material FavoriteCloth;
        public Object FavoriteBook;
        public Group Group;

        public int GroupLoyalty  = -1;
        public int TerminalAge  = 0;
        public bool DoIDieOfOldAge  = true;
        public bool IsLoadedTrader  = false;
        public int PurifiedBurnedCities { get; set; } = 0;

        private int _blightManipulated;

        
        public Blight BlightManipulated
        {
            get
            {
                var b = EntityGetOrNull<Blight>(_blightManipulated);
                if (b == null)
                {
                    _blightManipulated = 0;
                }
                return b;
            }
            set => _blightManipulated = value?.ID ?? 0;
        }

        public int KilledPeopleWithBlight { get; set; } = 0;
        public EntityList<Location> TakenLocations { get; set; } = new EntityList<Location>();
        public int KilledWomen { get; set; } = 0;
        public int KilledMen { get; set; } = 0;
        public int KilledChildren { get; set; } = 0;
        public int KidnappedMen { get; set; } = 0;
        public int KidnappedWomen { get; set; } = 0;
        public int KidnappedChildren { get; set; } = 0;
        public bool MaxEnergyInspiration { get; set; } = false;
        public EntityList<Architect> KilledPeopleWhoActuallyMatter { get; set; } = new EntityList<Architect>();
        public EntityList<Architect> KidnappedPeopleWhoActuallyMatter { get; set; } = new EntityList<Architect>();
        public int CorruptedCities { get; set; } = 0;
        public int Deceived { get; set; } = 0;
        public string PowerType { get; set; } = "";

        public string CombatTag { get; set; } = "";


        public int Strength { get; set; }
        public int Dexterity { get; set; }
        public int Agility { get; set; }
        public int Endurance { get; set; }
        public int Creativity { get; set; }
        public int Charisma { get; set; }
        private int _focus;
        public int Focus
        {
            get
            {
                int baseFocus;

                if (HalfFocusTicks > 0)
                {
                    baseFocus = (int)Math.Round(((double)(_focus / 2)), 0, MidpointRounding.ToNegativeInfinity);
                }
                else
                {
                    baseFocus = _focus;
                }

                if (ExtraFocusTicks > 0)
                {
                    baseFocus += 1;
                }

                if(ActiveGifts.Contains("sight"))
                {
                    baseFocus += 1;
                }

                if (_castingSpell && ExtraPlaces.WearsVines(this))
                {
                    baseFocus *= 2; // the druids' vine outfit
                }

                return baseFocus;
            }
            set => _focus = value;
        }

        public Division Division;

        private int _room;
        private int _block;
        private int _district;
        private int _location;


        public bool LootingStructureRightNow;

        public Location Location;
        public District District;

        public bool DistrictMarked = false;
        
        public Location HomeLocation;

        public Room Room;
        public Structure Structure => Room?.Structure;



        public Block Block
        {
            get
            {
                if (_block != 0)
                {
                    // a block that no longer exists
                    var b = EntityGetOrNull<Block>(_block);
                    if (b == null)
                    {
                        Crumbs.Mark($"missing block {_block} for {Name}");
                    }
                    return b;
                }
                if (_room != 0)
                {
                    return EntityGet<Room>(_room).Structure.Block;
                }
                return null;
            }
            set => _block = value?.ID ?? 0;
        }

        public bool AddToNumberOnReload = false;

        public District HomeDistrict;

        public Structure HomeStructure;


        public string Destiny { get; set; } = "none";
        public int DestinyArrivalYear { get; set; } = 999;
        public string CurrentlyMovingPlace { get; set; } = "none";
        public int MessageCooldown { get; set; } = 50;

        public bool Transient = false;
        public decimal TransientDrain = 0.4m;
        public bool LeavesBody;   // a transient that dies like a person (quest guards): no fading, the body stays until unload

        public EntityList<Architect> ArchitectsForOpinions = new EntityList<Architect>();
        public List<int> Opinions = new List<int>();

        public string LastAnimatedEmotion = "";

        public void SetOpinion(Architect architect, int opinion, string Emotion)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }

            int index = ArchitectsForOpinions.IndexOf(architect);
            if (index >= 0)
            {
                Opinions[index] = opinion;
            }
            else
            {
                ArchitectsForOpinions.Add(architect);
                Opinions.Add(opinion);
            }

            if(Emotion != "none" && Emotion != LastAnimatedEmotion)
            {
                this.Animate(Emotion);
                LastAnimatedEmotion = Emotion;
            }

            if (architect.ArchitectILookLike == this && opinion < 0)
            {
                architect.ArchitectILookLike = architect;
                architect.AnnounceToParty(Loc.S("architect.the_illusion_has_dissipated"), Color.Red, new EntityList<Entity>());
            }
        }

        public void ChangeOpinion(Architect architect, int opinionChange, string Emotion)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }

            int index = ArchitectsForOpinions.IndexOf(architect);
            if (index >= 0)
            {
                Opinions[index] += opinionChange;
            }
            else
            {
                ArchitectsForOpinions.Add(architect);
                Opinions.Add(opinionChange);
            }

            if(LastAnimatedEmotion != Emotion)
            {
                Animate(Emotion);
                LastAnimatedEmotion = Emotion;
            }

            if(architect.ArchitectILookLike == this && opinionChange < 0 && architect.ArchitectILookLike != architect)
            {
                architect.ArchitectILookLike = architect;
                architect.AnnounceToParty(Loc.S("architect.the_illusion_has_dissipated"), Color.Red, new EntityList<Entity>());
            }
        }

        public int GetOpinion(Architect architect)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }

            int index = ArchitectsForOpinions.IndexOf(architect);
            return index >= 0 ? Opinions[index] : 0; // Default opinion if not found
        }

        public void RemoveOpinion(Architect architect)
        {
            if (architect == null)
            {
                throw new ArgumentNullException(nameof(architect));
            }

            int index = ArchitectsForOpinions.IndexOf(architect);
            if (index >= 0)
            {
                ArchitectsForOpinions.RemoveAt(index);
                Opinions.RemoveAt(index);
            }
        }

        public EntityList<Architect> KnownArchitects { get; set; } = new EntityList<Architect>();
        public bool IsStudying { get; set; }
        public bool Loaded { get; set; }
        public EntityList<Object> Clothing { get; set; } = new EntityList<Object>();
        public string ScholarType { get; set; } = "";
        public string FavoriteScienceField { get; set; } = "";
        public string FavoriteCultureField { get; set; } = "";
        public string FavoriteMagicField { get; set; } = "";
        public int MagicStudyPoints { get; set; } = 0;
        public int CultureStudyPoints { get; set; } = 0;
        public int ScienceStudyPoints { get; set; } = 0;
        public EntityList<Entity> SpellsKnown { get; set; } = new EntityList<Entity>();
        public EntityList<Entity> SkillsKnown { get; set; } = new EntityList<Entity>();
        public EntityList<Entity> UsedSkills { get; set; } = new EntityList<Entity>();
        public bool StudiedSkillThisLocation { get; set; } = false;

        public List<string> Invocations { get; set; } = new List<string>();

        public bool AlacrityStatIncrease { get; set; } = false;

        public bool DiscoveredASpell { get; set; } = false;
        public int FireSeconds { get; set; } = 0;
        public const int FireCap = 80;
        public static double WaveHitPower(int heat) => 5 + heat;
        public static int WaveFire(int heat, bool inflamed, Func<int, int, int> next)
            => heat >= 8 && inflamed ? next(15, 35) : heat >= 6 ? next(12, 25) : next(8, 20);
        public void AddFire(int amount)
        {
            if (amount <= 0)
            {
                return;
            }
            int add = (int)Math.Round(amount * 40.0 / (40 + Math.Max(0, FireSeconds)));
            FireSeconds = Math.Min(FireCap, FireSeconds + Math.Max(1, add));
        }

        public bool TerminalTalk = false;
        public bool DieOnResponse = false;


        public int WetCycles { get; set; } = 0;
        public int BlindCycles { get; set; } = 0;
        public string BlindCause { get; set; } = "";
        public string BlindMessage() => string.IsNullOrEmpty(BlindCause) ? Loc.En("architect.you_are_blind") : Loc.En("architect.you_were_blinded_by", ("blindCause", BlindCause));
        public int DestabilizedCycles { get; set; } = 0;
        public int ImmuneToRopeTrapCycles { get; set; } = 0;
        public int UnconsciousCycles { get; set; } = 0;
        public int UnconsciousFor;   // cycles knocked out so far (standing ones slump to the ground past 30)
        public int RadiantCycles { get; set; } = 0;
        public int PlantCycles { get; set; } = 0;
        public int CloakCycles { get; set; } = 0;
        public int BoostedCycles { get; set; } = 0;
        public int FractalCycles { get; set; } = 0;
        public int HoldCycles { get; set; } = 0;
        public int DismissalCycles { get; set; } = 0;
        [System.Runtime.Serialization.OptionalField] public int ImbuementStatusCooldown;   // trigger ignite/destabilize
        public int ImbuementBoltCooldown { get; set; } = 0;   // on-hit/on-cast "fire a bolt" imbuement
        public bool OnGround { get; set; } = false;
        public bool IsImmortal { get; set; } = false;
        public double YLevelInFeet { get; set; } = 0;
        public double YVelocity { get; set; } = 0;
        public int DaysSinceFood { get; set; } = 0;
        public int DaysSinceLiquid { get; set; } = 0;
        public int NightsSinceSleep { get; set; } = 0;
        public int DaysSinceCoffeeOrTea { get; set; } = 0;
        public int DaysSinceSocialized { get; set; } = 0;
        public int DaysSincePerforming { get; set; } = 0;
        public int DaysSincePlayingGame { get; set; } = 0;

        public int HealTryCycles = 0;
        // Test hook: a line about decisions worth checking (auto heal)
        public static Action<string> TestTrace;
        [System.Runtime.Serialization.OptionalField] public bool AutoHeal;
        [System.Runtime.Serialization.OptionalField] public bool AutoPickup;   // pick the fight's weapons back up after it (HudToggles)
        [System.Runtime.Serialization.OptionalField] public bool PendingAutoPickup;
        [System.Runtime.Serialization.OptionalField] public int FightMainWeaponId, FightOffWeaponId;
        [System.Runtime.Serialization.OptionalField] public bool WasInCombat;

        public bool HasBeenKitted = false;

        private int _targetArchitect;
        public Architect TargetArchitect
        {
            // Someone deleted since (unloaded townsfolk) reads as no target.
            get
            {
                var t = EntityGetOrNull<Architect>(_targetArchitect);
                if (t == null)
                {
                    _targetArchitect = 0;
                }
                return t;
            }
            set
            {
                if (value != null && Game1.GameWorld.rnd.Next(100) < value.ExtraStealth)
                {
                    // Fail to set the architect as the target if the random check fails
                    return;
                }
                _targetArchitect = value?.ID ?? 0;
            }
        }

        public bool TutorialSickness = false;
        public bool PlayingTutorial = false;
        public Object TargetObject;
        public (Location, District, Block, Room) Target;


        public string Task { get; set; } = "";
        public int CyclesLeftInTask { get; set; } = 0;
        public decimal Energy { get; set; }
        public decimal EnergyWhenStarted { get; set; }
        public bool Protected { get; set; }
        public int MaxEnergyMod { get; set; } = 0;
        public decimal Bleeding { get; set; } = 0;
        public double Pain { get; set; } = 0;
        public EntityList<Object> BodyParts { get; set; } = new EntityList<Object>();

        public Object MainInteractionAppendage;
        public Object OffInteractionAppendage;

        public EntityList<Object> Inventory { get; set; } = new EntityList<Object>();

        public Object OffHeldObject;
        public Object MainHeldObject;

        public bool PrefersCoffeeIfTrue { get; set; } = false;
        public bool IsColossal { get; set; } = false;
        public int ColossalMinefieldX { get; set; }
        public int ColossalMinefieldZ { get; set; }
        public double ExtraAttackPowerPercentage { get; set; } = 1.0;

        public double ExtraDodgeChancePercentage { get; set; } = 1.0;
        public double ExtraWeaponReactionChancePercentage { get; set; } = 1.0;
        public double ExtraBashingResistancePercentage { get; set; } = 1.0;
        public double ExtraShieldEffectivenessPercentage { get; set; } = 1.0;
        public double ExtraSlashingResistancePercentage { get; set; } = 1.0;
        public double ExtraPiercingResistancePercentage { get; set; } = 1.0;
        public double ExtraThrashingResistancePercentage { get; set; } = 1.0;

        public int ExtraStealth { get; set; } = 0;
        public int HideValue { get; set; } = 0;
        public int ExtraEnergyRegen { get; set; } = 0;
        [NonSerialized] public int PassiveRegen;
        public bool IsofractalThief { get; set; } = false;
        public double NextSentinelEruptCycle { get; set; } = 0;
        public List<string> OppositionTags { get; set; } = new List<string>();
        public EntityList<Architect> SuperTrustedArchitects { get; set; } = new EntityList<Architect>();

        public List<(string, int)> Proficiencies { get; set; } = new List<(string, int)>
    {
        ("slashing", 0),
        ("piercing", 0),
        ("bashing", 0),
        ("thrashing", 0),
        ("dodging", 0),
        ("blocking", 0),
        ("disarming", 0),
        ("redirection", 0),
        ("throwing", 0),
        ("parrying", 0)
    };

        [NonSerialized] public string LastStrikeXpType; [NonSerialized] public int LastStrikeXp;
        public void StrikeXP(string proficiencyName, int xpChange)
        {
            LastStrikeXpType = proficiencyName; LastStrikeXp = xpChange;
            ChangeXP(proficiencyName, xpChange);
        }

        // player characters learn faster, but each level past the second counts a little less
        public const double PlayerXpGain = 2.5, PlayerLevelWorth = 0.9;
        public double ProficiencyEffect(double level) => level <= 2 || !Traps.IsPlayer(this) ? level : 2 + (level - 2) * PlayerLevelWorth;

        public void ChangeXP(string proficiencyName, int xpChange)
        {
            var proficiencyIndex = Proficiencies.FindIndex(p => p.Item1.Equals(proficiencyName, StringComparison.OrdinalIgnoreCase));
            if (proficiencyIndex != -1)
            {
                var (name, currentXP) = Proficiencies[proficiencyIndex];
                int oldLevel = CalculateLevel(currentXP);

                // Update XP
                xpChange = PathLore.XpGain(this, xpChange);   // Path of Lore: The Lair, 1.5x proficiency XP
                if (xpChange > 0 && Traps.IsPlayer(this))
                {
                    xpChange = (int)Math.Round(xpChange * PlayerXpGain, MidpointRounding.AwayFromZero);
                }
                int newXP = currentXP + xpChange;

                Proficiencies[proficiencyIndex] = (name, newXP);

                int newLevel = CalculateLevel(newXP);

                // Check if the level has increased
                if (newLevel > oldLevel)
                {
                    { }   // (tip removed)
                }
            }
        }
        public void SetXP(string proficiencyName, int newXP)
        {
            var proficiencyIndex = Proficiencies.FindIndex(p => p.Item1.Equals(proficiencyName, StringComparison.OrdinalIgnoreCase));
            if (proficiencyIndex != -1)
            {
                var (name, currentXP) = Proficiencies[proficiencyIndex];
                int oldLevel = CalculateLevel(currentXP);
                int newLevel = CalculateLevel(newXP);

                Proficiencies[proficiencyIndex] = (name, newXP);

                if (newLevel > oldLevel)
                {
                    { }   // (tip removed)
                }
            }
        }

        public int GetXP(string proficiencyName)
        {
            // Find the proficiency in the list
            var proficiency = Proficiencies.FirstOrDefault(p => p.Item1.Equals(proficiencyName, StringComparison.OrdinalIgnoreCase));
            if (proficiency.Equals(default((string, int))))
            {
                return -1; // Return -1 if not found
            }
            else
            {
                // Return the level based on the XP
                return proficiency.Item2;
            }
        }
        // Given XP, return level
        private int CalculateLevel(int xp)
        {
            int level = 1;
            double requiredXP = 25;

            while (xp >= requiredXP)
            {
                level++;
                double multiplier = (level - 1) % 3 == 0 ? 2.5 : 2.0;
                requiredXP *= multiplier;
            }

            return level - 1;
        }

        public void UpdateProficienciesToCurrentLevel()
        {
            int currentLevel = 1;
            double requiredXP = 25;

            // Calculate the total XP of the character
            int totalXP = Proficiencies.Sum(p => p.Item2);

            // Calculate the current level based on total XP
            while (totalXP >= requiredXP)
            {
                currentLevel++;
                double multiplier = (currentLevel - 1) % 3 == 0 ? 2.5 : 2.0;
                requiredXP *= multiplier;
            }

            // Update each proficiency to match the current level if needed
            foreach (var proficiency in Proficiencies.ToList())
            {
                string proficiencyName = proficiency.Item1;
                int proficiencyXP = proficiency.Item2;

                int proficiencyLevel = 1;
                requiredXP = 25;

                // Calculate the current level of the proficiency based on its XP
                while (proficiencyXP >= requiredXP)
                {
                    proficiencyLevel++;
                    double multiplier = (proficiencyLevel - 1) % 3 == 0 ? 2.5 : 2.0;
                    requiredXP *= multiplier;
                }

                // Only update if the proficiency's level is less than the current level
                if (proficiencyLevel < currentLevel)
                {
                    // Calculate the target XP for the current level
                    int targetXP = 0;
                    requiredXP = 25;
                    for (int i = 1; i <= currentLevel; i++)
                    {
                        targetXP += (int)requiredXP;
                        double multiplier = (i - 1) % 3 == 0 ? 2.5 : 2.0;
                        requiredXP *= multiplier;
                    }

                    SetXP(proficiencyName, targetXP);
                }
            }
        }




        // Gets the proficiency level based on XP
        public int GetProficiency(string proficiencyName)
        {
            var proficiency = Proficiencies.FirstOrDefault(p => p.Item1.Equals(proficiencyName, StringComparison.OrdinalIgnoreCase));
            if (proficiency.Equals(default((string, int))))
            {
                return -1;
            }

            // Path of Lore, The Archancient
            return CalculateLevel(proficiency.Item2) + (HasLore(PathLore.Archancient) ? 1 : 0);
        }

        // Function to add cultural clothing items
        public void AddCulturalClothing(string culturalItems, Material material)
        {
            if (Sex == null)
            {
                Sex = "male";
                return;
            }

            // Check if the clothing item is "straps" and the sex is female
            Civilization civ = this.HomeLocation?.HomeCivilization
                               ?? Game1.GameWorld.Civilizations[Game1.GameWorld.rnd.Next(Game1.GameWorld.Civilizations.Count)];

            bool addUpperShirt =
                (culturalItems.Trim().ToLower() == "straps" || culturalItems.Trim().ToLower() == "straps/cape") &&
                this.Sex.ToLower() == "female" &&
                civ.Type != "druid";

            if (culturalItems != "none")
            {
                // Split the cultural items string into individual items
                string[] items = culturalItems.Split('/');

                // Add each item to the Clothing list
                foreach (string item in items)
                {
                    Object newClothing = new Object(null, item.Trim(), new EntityList<Material>() { material }, null);
                    Clothing.Add(newClothing);

                    // Apply dye to the newly added clothing item
                    ApplyDye(newClothing);

                    // Check for pairs and color them the same
                    if (item.Trim().ToLower().StartsWith("left ") || item.Trim().ToLower().StartsWith("right "))
                    {
                        string pairItem = item.Trim().ToLower().StartsWith("left ") ? "right " + item.Trim().Substring(5) : "left " + item.Trim().Substring(6);
                        Object pairClothing = Clothing.LastOrDefault(c => c != newClothing && c.Type.ToLower() == pairItem.ToLower());   // (the newest: an older one may be worn too)

                        if (pairClothing != null)
                        {
                            pairClothing.DyedColor = newClothing.DyedColor;
                        }
                    }

                    newClothing.Imbuements.Clear();
                }

                MatchPairDyes();
                // druids wear the vines and nothing else
                if (HomeLocation?.HomeCivilization?.Type == "druid" && Game1.GameWorld.HumanoidRaces.Contains(Race))
                {
                    ExtraPlaces.DressInVines(this);
                }

                // If addUpperShirt is true, add "uppershirt" to the Clothing list
                if (addUpperShirt)
                {
                    Object upperShirt = new Object(null, "uppershirt", new EntityList<Material>() { material }, null);
                    Clothing.Add(upperShirt);

                    // Apply dye to the upper shirt
                    ApplyDye(upperShirt);

                    upperShirt.Imbuements.Clear();
                }
            }
        }

        public bool DrawsUnderwear => Race != null && Game1.GameWorld != null && Game1.GameWorld.HumanoidRaces.Contains(Race) && !ExtraPlaces.WearsVines(this);
        [System.Runtime.Serialization.OptionalField] public bool VineAgilityGiven;
        // Inside CastSpell: the vine outfit doubles Focus here
        [NonSerialized] bool _castingSpell;
        public bool DrawsBrassiere => DrawsUnderwear && Sex == "female";

        public string UnderwearColor
        {
            get
            {
                var civ = HomeLocation?.HomeCivilization;
                if (civ == null)
                {
                    return null;
                }
                return civ.Type == "druid" ? "green" : civ.EntityColor;
            }
        }

        public void StripLegacyUndergarments()
        {
            var old = Clothing.Where(o => o.Type == "undergarment" || o.Type == "brassiere").ToList();
            foreach (var o in old)
            {
                Clothing.Remove(o);
                o.Delete();
            }
        }

        public void MatchPairDyes()
        {
            foreach (var left in Clothing.Where(c => c?.Type != null && c.Type.StartsWith("left ")).ToList())
            {
                var right = Clothing.LastOrDefault(c => c?.Type == "right " + left.Type.Substring(5));
                if (right == null)
                {
                    continue;
                }
                bool sameMaterial = left.Materials.Count > 0 && right.Materials.Count > 0 && left.Materials[0] == right.Materials[0];
                if (sameMaterial)
                {
                    left.DyedColor = right.DyedColor;
                }
            }
        }

        // the other half of a worn pair item (left boot / right boot), or null
        public Object WornPairOf(Object item)
        {
            if (item?.Type == null)
            {
                return null;
            }
            string other = item.Type.StartsWith("left ") ? "right " + item.Type.Substring(5) : item.Type.StartsWith("right ") ? "left " + item.Type.Substring(6) : null;
            return other == null ? null : Clothing.LastOrDefault(c => c != item && c?.Type == other);
        }

        public void ApplyDye(Object clothingItem)
        {
            // Assuming HomeLocation is not null and there are Colors to choose from

            if (HomeLocation != null && HomeLocation.HomeCivilization != null)
            {
                int decider = Game1.GameWorld.rnd.Next(100);
                string colorToApply = null;

                if (HomeLocation.HomeCivilization.Type == "druid")
                {
                    colorToApply = "green";
                }
                else if (decider < 60 || clothingItem.Type == "undergarment" || clothingItem.Type == "brassiere")
                {
                    // 60% chance to dye with the HomeCivilization color
                    colorToApply = HomeLocation.HomeCivilization.EntityColor;
                }
                else if (decider < 80)
                {
                    // 20% chance to dye with a related color
                    List<string> relatedColors = Game1.GetFamilyColors(HomeLocation.HomeCivilization.EntityColor);
                    colorToApply = relatedColors[Game1.GameWorld.rnd.Next(relatedColors.Count())];
                }
                else
                {
                    // 20% chance to not dye at all
                    return;
                }

                // Apply the color to the clothing item
                clothingItem.DyedColor = colorToApply;
            }
        }

        public void EvenFootingOnArrival(Room fromRoom, Block fromBlock)
        {
            if (!IsAlive || (Room == fromRoom && Block == fromBlock))
            {
                return;
            }
            IEnumerable<Architect> here = Room != null ? Room.Architects : Block?.Architects;
            if (here == null)
            {
                return;
            }
            Surprise.Arrived(this, fromRoom, fromBlock, here);   // through a door on someone who'll turn on them: caught off guard
            foreach (var o in here)
            {
                if (o == null || o == this || !o.IsAlive)
                {
                    continue;
                }
                var seen = ArchitectILookLike ?? this;
                bool hostile = o.TargetArchitect == this || o.GetOpinion(seen) < -50;
                if (hostile && o.CooldownCycles < CooldownCycles)
                {
                    o.CooldownCycles = CooldownCycles;
                }
                else if (!hostile && !o.ArchitectsForOpinions.Contains(seen) && o.CooldownCycles > CooldownCycles && CooldownCycles > 0
                         && Traps.IsPlayer(this) && !Traps.IsPlayer(o))
                {
                    o.CooldownCycles = CooldownCycles;
                }
            }
        }

        public void Enter(Entity subject, bool OrderedTo)
        {
            Room fromRoom = Room; Block fromBlock = Block;
            EnterInner(subject, OrderedTo);
            EvenFootingOnArrival(fromRoom, fromBlock);
        }

        void EnterInner(Entity subject, bool OrderedTo)
        {
            if (TurnActions.InterceptEnter(this, subject, OrderedTo))
            {
                return; // multiplayer: sent as an action
            }
            Quests.Locks.TryUnlock(this, subject);               // a quest's locked building opens for its key
            if (!IsProjecting && Quests.Gatekeeper.Blocks(this, subject))
            {
                return; // a keeper at the door wants their price first
            }
            HideValue = 0;
            CooldownCycles += (int)(Math.Round(20 / Speed));

            CurrentlyMovingPlace = "none";


            if(Game1.MostRecentPartyTurnArchitect == this)
            {

                if (subject is Structure SS && SS.Type == "market")
                {
                    CompanionMessage("shopping", "");
                }

                if ((Game1.GameWorld.Calamity.Count > 0 && Game1.GameWorld.Calamity[0].IsAlive) == false && !Game1.LoadedArchitects.Any(a => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a)) && LocationsVisited > 5)
                {
                    CompanionMessage("claimstructure", "");
                }

                if (subject is Structure)
                {
                    { }   // (tip removed)
                }

                if (Room != null && Room.Objects.Any(o => o.Type == "fragment") && Structure.Type != "market")
                {
                    { }   // (tip removed)
                }

                if(subject is Object o && o.Type == "exit door")
                {
                    CompanionMessage("advisemarketleave", "");
                }

                //store extra moves

                if(Game1.MassTravelOrderMode && !OrderedTo)
                {
                    foreach(Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                    {
                        if(a != Game1.MostRecentPartyTurnArchitect)
                        {
                            a.NextMoveOrder = ("enter", subject);
                        }
                    }
                }
            }


            bool PlaySound = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => a.Block == this.Block && a.Room == this.Room);

            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this) && (Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count > 0 || SearchRoom != null))
            {
                PlaySound = false;
            }

            if (OnTopOfStructure != null)
            {
                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    AnnounceToParty(Loc.S("architect.you_need_to_get_down_from", ("on_top_of_structure", OnTopOfStructure)), Color.Yellow, new EntityList<Entity>());
                }
                return;
            }

            if (subject is Structure s)
            {
                if (s.Reinforced && !IsProjecting)   // (Soul "project": locks and barred doors don't stop a soul)
                {
                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                    {
                        AnnounceToParty(Loc.S("architect.the_door_won_t_budge_you"), Color.Yellow, new EntityList<Entity>());
                    }
                    return;
                }
                if (s.Block != Block)
                {
                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                    {
                        AnnounceToParty(Loc.S("architect.that_structure_is_not_nearby"), Color.Yellow, new EntityList<Entity>());
                    }
                    return;
                }
                if (Structure == null)
                {
                    if (BreakAway())
                    {
                        Room = s.Rooms[0];
                        Block.Architects.Remove(this);
                        Room.Architects.Add(this);
                        CooldownCycles += (int)(Math.Round(25 / Speed));
                        Realms.RealmRuntime.OnEnterStructure(this, s);
                        CombatCycles = 0;
                        HealStrikes = 0;

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                            StepSound(1);
                        }

                        foreach (Object o in BodyParts)
                        {
                            o.UpdateExposure(-9999);
                        }


                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count == 0 && SearchRoom == null)
                        {
                            Game1.SwitchState("exposition", false);
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.enters_a", ("name", Name), ("name2", s.Name), ("type", s.Type)), Color.LightBlue, new EntityList<Entity>()));
                            Game1.StructureExposition = true;
                        }

                        if (s.PrimarySmells.Count > 0)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_fresh_scent_of_fills_the", ("primary_smells", s.PrimarySmells[0])), Color.Yellow, new EntityList<Entity>()));
                        }
                        if (s.Type == "shrine" && s.Rooms.Any(r => r.Objects.Any(o => o.Type == "altar")))
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.an_altar_lies_in_the_grand"), Color.Yellow, new EntityList<Entity>()));
                        }

                        List<string> validEnterLocations = new List<string> { "entershrine", "enterlibrary", "entertavern", "enterforge", "entermarket", "enteroutpost", "enterfort", "enterbastion", "enterfortress", "entertower", "enterkeep", "entermonument", "enterstronghold", "entersanctum" };
                        string enterString = "enter" + s.Type.ToLower();

                        if (validEnterLocations.Contains(enterString) && Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count == 0)
                        {
                            Architect announcer = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[Game1.GameWorld.rnd.Next(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Count)];
                            announcer.TryComment(enterString, 75);
                        }

                        if (s.LightLevelOf5 == 0)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_room_is_completely_dark"), Color.Gray, new EntityList<Entity>()));
                        }
                        else if (s.LightLevelOf5 == 1)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_room_has_very_dim_lighting"), Color.Gray, new EntityList<Entity>()));
                        }
                        else if (s.LightLevelOf5 == 2)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.its_not_too_bright_but_manageable"), Color.DarkGray, new EntityList<Entity>()));
                        }
                        else if (s.LightLevelOf5 == 3)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_room_seems_moderately_lit"), Color.White, new EntityList<Entity>()));
                        }
                        else if (s.LightLevelOf5 == 4)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_room_is_bright_and_clear"), Color.LightYellow, new EntityList<Entity>()));
                        }
                        else if (s.LightLevelOf5 == 5)
                        {
                            Game1.Exposition.Add(new TextStorage(Loc.S("architect.the_room_is_very_well_lit"), Color.Yellow, new EntityList<Entity>()));
                        }

                        if (s.Type == "shrine")
                        {
                            CompanionMessage("shrine", s.PrayingDeity.Name);
                        }
                        if (s.Type == "forge")
                        {
                            CompanionMessage("craft", "");
                        }
                    }
                    else
                    {
                        CutOff();
                    }
                }
            }
            else if (subject is Door door && (Room?.Objects ?? Block.Objects).Contains(door))
            {
                if (door.DestinationRoom.Structure == Structure || door.Tether)   // (a commune's tether walks into the next tower)
                {
                    if (door.Reinforced && !IsProjecting)
                    {
                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                        {
                            AnnounceToParty(Loc.S("architect.the_door_won_t_budge_you"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else if (BreakAway())
                    {
                        Room.Architects.Remove(this);
                        Room = door.DestinationRoom;
                        Room.Architects.Add(this);
                        if (door.Tether && Room.Structure?.Block != null)
                        {
                            Block = Room.Structure.Block; // across the rope to another block
                        }
                        CombatCycles = 0;
                        CooldownCycles += (int)(Math.Round(25 / Speed));
                        HealStrikes = 0;

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                            StepSound(1);
                        }

                        if (Room.Objects.Any(o => o.Type == "pylon" && o.AnnouncedSelfThisLoad == false))
                        {
                            Object o = Room.Objects.First(o => o.Type == "pylon" && o.AnnouncedSelfThisLoad == false);
                            AnnounceToParty(Loc.S("architect.this_pylon_radiates_with_a_repulsive"), Color.Gray, new EntityList<Entity>());
                            o.AnnouncedSelfThisLoad = true;
                        }

                        foreach (Object o in BodyParts)
                        {
                            o.UpdateExposure(-9999);
                        }

                        return;
                    }
                    else
                    {
                        CutOff();
                    }
                }
                else
                {
                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                    {
                        AnnounceToParty(Loc.S("architect.this_has_been_dislocated", ("type", door.Type)), Color.Yellow, new EntityList<Entity>());
                    }
                }
            }
            else if (subject is Object obj && obj.Type == "exit door" && Room != null)
            {
                if (obj.Reinforced && !IsProjecting)
                {
                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                    {
                        AnnounceToParty(Loc.S("architect.the_door_won_t_budge_you"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else if (BreakAway())
                {
                    CooldownCycles += (int)(Math.Round(25 / Speed));
                    HealStrikes = 0;
                    CombatCycles = 0;

                    Exit();

                    
                    if(PlaySound)
                    {
                        Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                        StepSound(1);
                    }

                    foreach (Object o in BodyParts)
                    {
                        o.UpdateExposure(-9999);
                    }

                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count == 0 && SearchRoom == null)
                    {
                        Game1.Exposition.Add(new TextStorage(Loc.S("architect.exits_through_the", ("name", Name), ("type", obj.Type)), Color.Blue, new EntityList<Entity>()));
                    }

                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count == 0 && SearchRoom == null)
                    {
                        Game1.SwitchState("exposition", false);
                    }
                    return;
                }
            }

            else
            {

                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    AnnounceToParty(Loc.S("architect.the_specified_subject_does_not_lead"), Color.Yellow, new EntityList<Entity>());
                }
            }



            if(this.Room != null)
            {
                if(Room.Structure.Rooms.IndexOf(Room) > 2)
                {
                    CompanionMessage("explainquickexit", "");
                }

                if(ScaryTypes.Contains(this.Block.District.Location.Type) && Game1.LoadedArchitects.All(a => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a) || a.IsAlive == false))
                {
                    CompanionMessage("explainloot", "");
                }

                if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    if (this.Room.Objects.Any(o => o.Materials[0].Name == "enchromalite"))
                    {
                        CompanionMessage("enchromalite", this.Room.Objects.First(o => o.Materials[0].Name == "enchromalite").Name);
                    }
                }
            }


            

        }

        public void Exit()
        {
            // Determine if sounds should be played
            bool PlaySound = false;
            if (
                (this.Room == null && this.Block.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))) ||
                (this.Room != null && this.Room.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))))
            {
                PlaySound = true;
            }

            Room.Architects.Remove(this);
            Room = null;
            Block.Architects.Add(this);

            if (PlaySound)
            {
                Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                StepSound(2);
            }

            // Announcement
            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Count == 0)
            {
                AnnounceToParty(Loc.S("architect.exits_through_the_exit_door", ("name", Name)), Color.Blue, new EntityList<Entity>());
            }
        }

        public void AddRandomPersonalities()
        {
            List<string> shuffled = AllPersonalities.OrderBy(x => Game1.GameWorld.rnd.Next()).ToList();

            // Add 1 or 2 personalities, ensuring no duplicates and no incompatible pairs
            int countToAdd = Game1.GameWorld.rnd.Next(1, 3); // 1 or 2
            foreach (var personality in shuffled)
            {
                if (!Personalities.Contains(personality) && countToAdd > 0)
                {
                    // Check for incompatibility with already added personalities
                    bool isCompatible = Personalities.All(existing =>
                        !IncompatiblePersonalities.Contains((existing, personality)) &&
                        !IncompatiblePersonalities.Contains((personality, existing))
                    );

                    if (isCompatible)
                    {
                        Personalities.Add(personality);
                        countToAdd--;
                    }
                }
            }
        }

        public void RuinInvisibility()
        {
            if(Invisible)
            {
                Invisible = false;
                AnnounceToParty(Loc.S("architect.loses_their_invisibility", ("name", ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this });
                ExtraStealth = 0;
            }
        }

        public static List<(Architect who, string type, string said)> CommentTrace;
        public static bool CommentAlways;

        public void TryComment(string messageType, int PercentOfTime)
        {
            CommentTrace?.Add((this, messageType, null));

            // path comments are left out of beta builds
            List<string> Paths = new List<string>() { "shadow", "life", "death", "stars", "heat", "body", "reality", "light", "time", "illusions", "ethereality", "void", "storms", "forge", "lore", "soul" };
            if (Game1.beta && messageType.StartsWith("use") && Paths.Any(p => messageType.Contains(p)))
            {
                return;
            }

            // only people talk
            if ((Game1.GameWorld.rnd.Next(100) < PercentOfTime | CommentAlways) && Race != null && Game1.GameWorld.HumanoidRaces.Contains(Race) && !(Personalities == null || Personalities.Count == 0) && ((this.IsAlive && this.UnconsciousCycles == 0) || messageType == "death") && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                string personality = Personalities[Game1.GameWorld.rnd.Next(Personalities.Count)];

                if (Game1.GameWorld.rnd.Next(6) == 1)
                {
                    personality = "generic";
                }

                LocString response = "";

                Game1.SFX.Add(Game1.TalkSounds[VoiceType]);

                switch (messageType.ToLower())
                {
                    case "startup":
                        string DName = Game1.GameWorld.Calamity.Count > 0 ? Game1.GameWorld.Calamity[0].Name.Split(' ')[0] : new[] { "evil", "iniquity", "depravity", "darkneess", "malevolence", "malice", "corruption" }[Game1.GameWorld.rnd.Next(7)];

                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.time_to_set_forth_will_fall", ("dname", DName)), Loc.S("architect.a_long_road_ahead_but_won", ("dname", DName)), Loc.S("architect.this_is_where_it_begins_the", ("dname", DName)), Loc.S("architect.no_more_waiting_your_time_is", ("dname", DName)), Loc.S("architect.can_t_go_on_much_longer", ("dname", DName)), Loc.S("architect.adventure_awaits_where_is", ("dname", DName)), Loc.S("architect.will_my_efforts_be_enough_to", ("dname", DName)), Loc.S("architect.it_certainly_has_been_a_while", ("dname", DName)), Loc.S("architect.no_turning_back_prepare_yourself", ("dname", DName)) }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_plan_is_only_as_good", ("dname", DName)), Loc.S("architect.patience_and_preparation_will_fall_in", ("dname", DName)), Loc.S("architect.this_isn_t_a_battle_it", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.it_hardly_feels_fair_doesn_t", ("dname", DName)), Loc.S("architect.i_d_wish_luck_but_that", ("dname", DName)), Loc.S("architect.will_not_last_much_longer", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.i_walk_a_path_of_destiny", ("dname", DName)), Loc.S("architect.the_world_will_be_better_once", ("dname", DName)), Loc.S("architect.i_am_defined_by_my_triumph", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.orders_or_not_is_a_threat", ("dname", DName)), Loc.S("architect.discipline_training_and_a_steady_hand", ("dname", DName)), Loc.S("architect.another_mission_another_enemy_won_t", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.too_many_have_suffered_at_s", ("dname", DName)), Loc.S("architect.if_i_don_t_stop_who", ("dname", DName)), Loc.S("architect.some_things_need_to_be_done") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_celestial_void_has_whispered_is", ("dname", DName)), Loc.S("architect.only_i_can_decrypt_the_truth", ("dname", DName)), Loc.S("architect.the_quantum_mirage_flickers_dissolves_into", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.guess_it_s_time_to_get", ("dname", DName)), Loc.S("architect.can_t_say_i_m_in", ("dname", DName)), Loc.S("architect.alright_let_s_see_what_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.every_journey_starts_with_a_single", ("dname", DName)), Loc.S("architect.the_world_will_be_brighter_once", ("dname", DName)), Loc.S("architect.this_is_an_opportunity_and_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.probably_going_to_regret_this_but", ("dname", DName)), Loc.S("architect.no_one_else_is_stepping_up", ("dname", DName)), Loc.S("architect.this_world_is_a_mess_made", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_direct_approach_won_t_even", ("dname", DName)), Loc.S("architect.victory_isn_t_just_strength_is", ("dname", DName)), Loc.S("architect.if_i_m_swift_enough_will", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.no_more_talk_is_done", ("dname", DName)), Loc.S("architect.the_sooner_i_find_the_sooner", ("dname", DName)), Loc.S("architect.no_more_delays_is_mine", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.only_the_strong_survive_is_about", ("dname", DName)), Loc.S("architect.every_journey_is_a_challenge_is", ("dname", DName)), Loc.S("architect.the_wilds_have_taught_me_well", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.how_long_can_last", ("dname", DName)), Loc.S("architect.is_an_anomaly_conclusion_i_ll", ("dname", DName)), Loc.S("architect.will_be_a_fascinating_subject", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.a_better_world_begins_with_removing", ("dname", DName)), Loc.S("architect.this_isn_t_just_about_me", ("dname", DName)), Loc.S("architect.i_believe_in_a_better_future", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.if_i_take_down_what_follows", ("dname", DName)), Loc.S("architect.i_guess_hunting_could_be_fun", ("dname", DName)), Loc.S("architect.might_as_well_enjoy_the_journey", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.is_just_another_challenge_to_overcome", ("dname", DName)), Loc.S("architect.victory_is_all_that_matters_must", ("dname", DName)), Loc.S("architect.one_more_challenge_won_t_last", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.not_sure_if_it_ll_change", ("dname", DName)), Loc.S("architect.another_journey_another_fight_won_t", ("dname", DName)), Loc.S("architect.no_choice_but_to_keep_moving", ("dname", DName)) }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.the_journey_begins_awaits", ("dname", DName)); break;
                        }
                        break;


                    case "onkill":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.a_job_well_done"), Loc.S("architect.another_falls"), Loc.S("architect.taken_care_of"), Loc.S("architect.took_care_of_it"), Loc.S("architect.that_was_swift"), Loc.S("architect.ended"), Loc.S("architect.handled_as_expected"), Loc.S("architect.another_task_complete"), Loc.S("architect.down_they_go") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.target_neutralized"), Loc.S("architect.efficient_execution"), Loc.S("architect.task_complete") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.of_course_i_succeeded"), Loc.S("architect.was_there_any_doubt"), Loc.S("architect.once_again") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.they_dared_challenge_me"), Loc.S("architect.order_has_been_restored"), Loc.S("architect.opposition_removed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.enemy_down"), Loc.S("architect.mission_complete"), Loc.S("architect.target_eliminated") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.they_left_me_no_choice"), Loc.S("architect.i_must_protect_my_world"), Loc.S("architect.a_necessary_evil") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_echoes_of_the_unseen_demanded"), Loc.S("architect.another_thread_severed_from_the_grand"), Loc.S("architect.the_void_hums_with_satisfaction_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.well_that_s_done"), Loc.S("architect.guess_it_was_their_time"), Loc.S("architect.another_day_another_fight") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.done_here"), Loc.S("architect.good_always_prevails"), Loc.S("architect.perhaps_good_will_come_from_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.what_a_waste"), Loc.S("architect.will_this_change_anything"), Loc.S("architect.another_meaningless_end") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.just_as_planned"), Loc.S("architect.thats_a_bit_much"), Loc.S("architect.outsmarted_and_outplayed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.that_was_good"), Loc.S("architect.better_luck_next_time"), Loc.S("architect.one_more_for_the_books") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.had_to_do_it"), Loc.S("architect.another_fight_another_victory"), Loc.S("architect.i_ll_keep_going") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.fascinating_results"), Loc.S("architect.a_practical_experiment"), Loc.S("architect.predictable") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.one_step_closer"), Loc.S("architect.this_was_necessary_for_progress"), Loc.S("architect.a_better_world_awaits") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.that_was_thrilling"), Loc.S("architect.nothing_like_a_good_fight"), Loc.S("architect.their_energy_flows_through_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.one_more_victory"), Loc.S("architect.i_win_again"), Loc.S("architect.it_s_done") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.a_tragic_end"), Loc.S("architect.it_didn_t_have_to_be"), Loc.S("architect.this_always_saddens_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "ontreasure":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_looks_valuable"), Loc.S("architect.what_a_find"), Loc.S("architect.i_wonder_who_left_this_here"), Loc.S("architect.this_might_come_in_handy"), Loc.S("architect.a_rare_discovery_indeed"), Loc.S("architect.whats_this"), Loc.S("architect.this_feels_important_somehow"), Loc.S("architect.a_little_piece_of_history"), Loc.S("architect.this_is_quite_the_treasure") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.an_advantage_is_always_welcome"), Loc.S("architect.this_changes_things"), Loc.S("architect.a_perfect_addition_to_the_arsenal") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.of_course_i_found_it_i"), Loc.S("architect.another_treasure"), Loc.S("architect.this_suits_someone_of_my_standing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_worthy_treasure"), Loc.S("architect.i_deserve_nothing_less"), Loc.S("architect.order_rewards_the_worthy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_could_serve_the_cause_well"), Loc.S("architect.useful_for_the_mission"), Loc.S("architect.could_put_this_to_good_use") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_will_help_keep_the_world"), Loc.S("architect.i_hope_this_benefits_the_world"), Loc.S("architect.something_to_protect_what_i_hold") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_vaults_have_sighed_this"), Loc.S("architect.a_relic_from_the_fractured_dream"), Loc.S("architect.the_cosmic_hoard_shifts_and_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.hey_neat_find"), Loc.S("architect.i_guess_this_is_mine_now"), Loc.S("architect.this_is_a_thing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.another_win"), Loc.S("architect.good_things_just_keep_happening"), Loc.S("architect.the_world_always_provides") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.looks_nice_enough"), Loc.S("architect.what_s_the_catch_this_time"), Loc.S("architect.huh_cool") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.i_ll_find_a_clever_use"), Loc.S("architect.this_will_work_perfectly_in_my"), Loc.S("architect.one_treasure_at_a_time") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_is_more_like_it"), Loc.S("architect.just_try_taking_this_from_me"), Loc.S("architect.power_so_lovely") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.another_tool_for_the_road"), Loc.S("architect.this_will_help_me_keep_going"), Loc.S("architect.i_ve_seen_worse_but_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_requires_study"), Loc.S("architect.theres_something_intriguing_about_this_item"), Loc.S("architect.this_discovery_interests_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.a_step_toward_a_better_world"), Loc.S("architect.this_could_lead_to_something_amazing"), Loc.S("architect.imagine_the_possibilities_with_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.now_this_is_something"), Loc.S("architect.worth_living_for"), Loc.S("architect.isn_t_that_lovely") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.another_victory"), Loc.S("architect.this_will_show_everyone_who_s"), Loc.S("architect.what_could_i_do_with_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.a_tragic_beauty"), Loc.S("architect.even_treasures_feel_heavy_today"), Loc.S("architect.this_reminds_me_of_what_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "exchange":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.let_s_see_what_this_fetches"), Loc.S("architect.off_to_the_market_it_goes"), Loc.S("architect.someone_else_will_make_good_use"), Loc.S("architect.this_should_bring_in_some_coin"), Loc.S("architect.another_item_for_trade"), Loc.S("architect.this_could_be_a_good_opportunity"), Loc.S("architect.it_s_time_to_part_ways"), Loc.S("architect.a_good_deal_awaits"), Loc.S("architect.hopefully_this_finds_a_good_place") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_calculated_trade"), Loc.S("architect.this_will_strengthen_the_position"), Loc.S("architect.a_strategic_exchange") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.only_the_best_deserve_this"), Loc.S("architect.this_will_surely_fetch_a_high"), Loc.S("architect.i_ll_do_them_a_favor") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_will_greatly_benefit_the_cause"), Loc.S("architect.the_realm_will_benefit_from_this"), Loc.S("architect.only_the_finest_for_trade") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.a_practical_exchange"), Loc.S("architect.this_will_help_fund_the_mission"), Loc.S("architect.a_profitable_trade") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_will_help_others"), Loc.S("architect.a_trade_for_the_greater_good"), Loc.S("architect.i_hope_this_brings_someone_joy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_currents_shift_this_trade"), Loc.S("architect.i_release_this_fragment_back_into"), Loc.S("architect.the_market_hums_with_forgotten_echoes") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.eh_someone_will_want_this"), Loc.S("architect.off_to_the_shop_it_goes"), Loc.S("architect.i_m_not_attached_to_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.someone_must_benefit_from_this"), Loc.S("architect.looks_pretty_good"), Loc.S("architect.this_will_surely_help_someone") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.let_s_see_if_it_even"), Loc.S("architect.i_bet_this_goes_unnoticed"), Loc.S("architect.this_probably_isn_t_worth_much") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_clever_trade_if_i_do"), Loc.S("architect.this_will_net_me_something_better"), Loc.S("architect.if_only_those_debtshibas_would_roam") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_better_sell_fast"), Loc.S("architect.let_s_get_this_over_with"), Loc.S("architect.someone_will_probably_be_able_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.every_trade_counts"), Loc.S("architect.this_will_keep_me_going"), Loc.S("architect.barter_is_the_key_to_survival") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_trade_will_be_interesting_to"), Loc.S("architect.i_wonder_who_will_buy_this"), Loc.S("architect.every_transaction_is_part_of_something") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_will_certainly_do"), Loc.S("architect.every_exchange_builds_something_greater"), Loc.S("architect.this_item_will_serve_its_purpose") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.what_comes_of_this"), Loc.S("architect.should_be_worth_something_nice"), Loc.S("architect.might_as_well_make_the_most") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.a_solid_deal"), Loc.S("architect.making_progress_one_trade_at_a"), Loc.S("architect.this_puts_me_in_a_good") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.parting_with_this_feels_heavy"), Loc.S("architect.did_i_have_to_lose_this"), Loc.S("architect.i_hope_this_finds_a_better") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "magiccast":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.it_s_done"), Loc.S("architect.the_magic_flows_through_me"), Loc.S("architect.power_unleashed"), Loc.S("architect.that_should_do_the_trick"), Loc.S("architect.a_force_to_be_reckoned_with"), Loc.S("architect.intriguing"), Loc.S("architect.this_might_help"), Loc.S("architect.here_we_go"), Loc.S("architect.the_spell_is_cast") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.precision_is_key"), Loc.S("architect.magic_is_just_another_tool"), Loc.S("architect.strategically_executed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.as_expected"), Loc.S("architect.here_catch"), Loc.S("architect.i_make_it_look_easy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.it_is_done"), Loc.S("architect.the_magic_bends_to_my_will"), Loc.S("architect.my_power_shines_forth") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.a_tactical_use_of_power"), Loc.S("architect.magic_supports_the_mission"), Loc.S("architect.this_serves_the_cause_well") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_will_protect_those_i_care"), Loc.S("architect.i_wield_this_for_the_good"), Loc.S("architect.stand_clear") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_lattice_hums_i_have"), Loc.S("architect.a_ripple_in_the_grand_illusion"), Loc.S("architect.the_spell_is_not_cast_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.that_was_fun"), Loc.S("architect.heres_a_fun_trick"), Loc.S("architect.well_that_s_taken_care_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.huh_that_works"), Loc.S("architect.i_ll_try_this"), Loc.S("architect.this_one_s_fun") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.let_s_see_if_this_even"), Loc.S("architect.i_ll_do_my_best"), Loc.S("architect.great_more_problems_later") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_subtle_move_with_lasting_impact"), Loc.S("architect.they_won_t_know_what_hit"), Loc.S("architect.just_as_planned") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.take_that"), Loc.S("architect.once_again"), Loc.S("architect.perfect") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.you_use_what_works"), Loc.S("architect.magic_has_its_place"), Loc.S("architect.another_tool_in_the_kit") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.interesting"), Loc.S("architect.another_step_in_understanding_the_arcane"), Loc.S("architect.this_power_intrigues_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_one_is_special"), Loc.S("architect.magic_is_the_key_to_a"), Loc.S("architect.this_power_it_truly_is_something") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.now_that_felt_good"), Loc.S("architect.i_could_get_used_to_this"), Loc.S("architect.magic_has_its_perks") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.this_sets_me_above_the_rest"), Loc.S("architect.try_to_match_that"), Loc.S("architect.another_win") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.magic_can_t_fix_everything"), Loc.S("architect.this_power_feels_hollow"), Loc.S("architect.null_and_void") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "abilitysee":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.incoming"), Loc.S("architect.watch_out"), Loc.S("architect.heads_up"), Loc.S("architect.whats_that"), Loc.S("architect.stay_sharp"), Loc.S("architect.look_out"), Loc.S("architect.be_on_guard"), Loc.S("architect.here_it_comes"), Loc.S("architect.get_ready") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.anticipate_and_react"), Loc.S("architect.avoid_that"), Loc.S("architect.i_need_to_counter_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.as_if_that_will_faze_me"), Loc.S("architect.of_no_consequence"), Loc.S("architect.amateur") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.unimportant"), Loc.S("architect.how_dare_they"), Loc.S("architect.distasteful") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.stay_in_formation"), Loc.S("architect.eyes_on_the_threat"), Loc.S("architect.hold_the_line") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.stay_safe"), Loc.S("architect.avoid_that_2"), Loc.S("architect.get_back") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_veil_trembles_something_stirs_beyond"), Loc.S("architect.the_unseen_clock_ticks_forward_and"), Loc.S("architect.a_ripple_in_the_grand_illusion_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.something_s_happening"), Loc.S("architect.well_that_s_inconvenient"), Loc.S("architect.might_stay_away_from_that") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.i_ve_got_this"), Loc.S("architect.no_need_to_worry"), Loc.S("architect.can_t_be_that_bad") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.here_we_go_again"), Loc.S("architect.great_just_what_i_needed"), Loc.S("architect.thats_a_little_much") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.turn_this_into_advantage"), Loc.S("architect.they_ll_regret_this_move"), Loc.S("architect.i_can_outmaneuver_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.bring_it_on"), Loc.S("architect.they_re_asking_for_trouble"), Loc.S("architect.oh_joy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.stay_focused"), Loc.S("architect.i_ve_handled_worse"), Loc.S("architect.keep_moving_stay_alive") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.intriguing_battle_decisions"), Loc.S("architect.adapt_to_their_strategies"), Loc.S("architect.i_must_analyze_their_methods") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.haven_t_seen_that_before"), Loc.S("architect.every_trial_is_an_opportunity_to"), Loc.S("architect.hold_fast_and_endure") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.well_this_should_be_exciting"), Loc.S("architect.a_little_drama_never_hurt_anyone"), Loc.S("architect.let_s_make_this_moment_memorable") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.let_s_show_them_who_s"), Loc.S("architect.that_brings_something_new_to_the"), Loc.S("architect.another_chance_to_prove_myself") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.always_something_obtrusive"), Loc.S("architect.even_now_conflict_is_rampant"), Loc.S("architect.i_wish_it_didn_t_have") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "notdodge":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.agh"), Loc.S("architect.that_hurt"), Loc.S("architect.didn_t_see_that_coming") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.i_miscalculated"), Loc.S("architect.that_wasn_t_supposed_to_happen"), Loc.S("architect.this_was_not_my_intent") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.impossible"), Loc.S("architect.back_off"), Loc.S("architect.this_won_t_happen_again") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.i_won_t_forget_this_insolence"), Loc.S("architect.how_dare"), Loc.S("architect.such_defiance_will_not_go_unpunished") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.i_ve_taken_worse"), Loc.S("architect.it_s_nothing"), Loc.S("architect.this_won_t_slow_me_down") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_ll_be_fine_don_t"), Loc.S("architect.it_s_just_a_scratch"), Loc.S("architect.can_t_let_this_slow_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_lattice_frayed_reality_hiccuped"), Loc.S("architect.the_grand_design_flickered_i_was"), Loc.S("architect.a_ripple_in_the_infinite_spiral") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.well_that_s_annoying"), Loc.S("architect.ugh"), Loc.S("architect.can_t_dodge_them_all") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.i_ll_recover_in_no_time"), Loc.S("architect.could_ve_been_worse"), Loc.S("architect.this_is_just_a_minor_setback") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.of_course_i_get_hit"), Loc.S("architect.this_is_exactly_my_luck"), Loc.S("architect.why_even_bother_dodging") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.that_was_unexpected"), Loc.S("architect.i_ll_turn_this_around"), Loc.S("architect.they_won_t_get_that_lucky") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.you_ll_pay_for_that"), Loc.S("architect.now_i_m_really_mad"), Loc.S("architect.how_dare_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.i_ve_been_through_worse"), Loc.S("architect.this_isn_t_the_end"), Loc.S("architect.just_another_scar_to_carry") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.noted"), Loc.S("architect.i_must_analyze_what_went_wrong"), Loc.S("architect.the_experiment_continues") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_setback_won_t_stop_progress"), Loc.S("architect.every_failure_is_a_step_forward"), Loc.S("architect.i_ll_learn_from_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.that_was_unpleasant"), Loc.S("architect.i_d_rather_avoid_that_next"), Loc.S("architect.not_my_kind_of_thrill") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.they_got_lucky_this_time"), Loc.S("architect.i_ll_come_back_stronger"), Loc.S("architect.this_isn_t_over_yet") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.i_should_ve_seen_that_coming"), Loc.S("architect.another_moment_of_pain"), Loc.S("architect.it_was_inevitable") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "dodge":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.too_slow"), Loc.S("architect.avoided"), Loc.S("architect.missed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.as_calculated"), Loc.S("architect.evasion_executed_perfectly"), Loc.S("architect.exactly_as_planned") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.did_you_think_that_would_work"), Loc.S("architect.i_m_untouchable"), Loc.S("architect.nice_try") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.you_dare_try_to_strike_me"), Loc.S("architect.i_remain_untouched"), Loc.S("architect.know_your_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.still_in_the_fight"), Loc.S("architect.evasive_action_successful"), Loc.S("architect.you_ll_have_to_do_better") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_won_t_let_that_hit"), Loc.S("architect.i_won_t_die_here"), Loc.S("architect.that_was_close") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_threads_wove_my_escape"), Loc.S("architect.i_stepped_beyond_the_moment_was"), Loc.S("architect.reality_blinked_and_i_walked_between") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.that_was_easy"), Loc.S("architect.ugh"), Loc.S("architect.too_predictable") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.i_knew_i_d_avoid_it"), Loc.S("architect.that_was_lucky"), Loc.S("architect.things_always_work_out") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.this_again"), Loc.S("architect.they_ll_never_hit_me_anyway"), Loc.S("architect.what_a_waste_of_effort") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.outmaneuvered_again"), Loc.S("architect.can_t_touch_me"), Loc.S("architect.too_clever_for_that") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.try_harder"), Loc.S("architect.you_ll_never_land_a_hit"), Loc.S("architect.bring_it_on") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.still_standing"), Loc.S("architect.i_ve_dodged_worse"), Loc.S("architect.you_won_t_take_me_down") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.didn_t_expect_that"), Loc.S("architect.quick_thinking_pays_off"), Loc.S("architect.agh_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.every_move_has_its_purpose"), Loc.S("architect.perfection_in_motion"), Loc.S("architect.a_step_closer_to_mastery") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.as_predicted"), Loc.S("architect.what_a_rush"), Loc.S("architect.could_be_fun") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.what_else_is_new"), Loc.S("architect.you_can_t_win_this"), Loc.S("architect.i_m_just_that_good") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.why_do_they_even_try"), Loc.S("architect.just_another_pointless_attempt"), Loc.S("architect.tragic") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "frienddeath":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.no_this_can_t_be"), Loc.S("architect.we_ve_lost_one_of_our"), Loc.S("architect.a_terrible_loss"), Loc.S("architect.they_re_gone"), Loc.S("architect.how_could_this_happen"), Loc.S("architect.this_shouldn_t_have_ended_this"), Loc.S("architect.we_ll_remember_them"), Loc.S("architect.what_a_tragedy"), Loc.S("architect.i_can_t_believe_they_re") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_complicates_things"), Loc.S("architect.a_grievous_setback"), Loc.S("architect.i_must_adapt_quickly_to_their") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.they_should_have_been_stronger"), Loc.S("architect.this_is_unacceptable"), Loc.S("architect.even_the_best_can_falter_rarely") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_loss_will_not_be_in"), Loc.S("architect.their_sacrifice_strengthens_our_resolve"), Loc.S("architect.we_must_honor_them_with_victory") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.we_ve_lost_a_comrade"), Loc.S("architect.stay_focused_don_t_let_their"), Loc.S("architect.they_were_one_of_us_we") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.no_i_couldn_t_protect_them"), Loc.S("architect.i_should_have_done_more"), Loc.S("architect.this_hurts_deeply") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_currents_have_shifted_one"), Loc.S("architect.they_have_stepped_beyond_the_veil"), Loc.S("architect.their_form_dissolves_but_the_echo") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.i_didn_t_think_this_would"), Loc.S("architect.that_s_rough"), Loc.S("architect.this_is_harder_than_i_thought") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.we_ll_make_it_through_this"), Loc.S("architect.stay_strong_for_them"), Loc.S("architect.this_isn_t_the_end_for") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.figures_this_would_happen"), Loc.S("architect.this_is_why_i_hate_getting"), Loc.S("architect.the_world_doesn_t_care_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.we_ve_lost_a_piece_of"), Loc.S("architect.this_changes_the_game_but_we"), Loc.S("architect.i_ll_make_sure_this_doesn") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.what_what_was_that"), Loc.S("architect.they_you"), Loc.S("architect.no") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.another_life_lost_must_keep_going"), Loc.S("architect.this_is_the_cost_of_survival"), Loc.S("architect.mourn_later_focus_now") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.such_an_irreplaceable_loss"), Loc.S("architect.the_consequences"), Loc.S("architect.i_ll_make_sure_their_story") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_is_not_the_world_i"), Loc.S("architect.fight_harder_for_a_better_future"), Loc.S("architect.their_death_will_inspire_change") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_is_far_from_enjoyable"), Loc.S("architect.their_loss_casts_a_shadow_on"), Loc.S("architect.no_joy_can_come_from_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.this_isn_t"), Loc.S("architect.not_one_of_us"), Loc.S("architect.prove_their_efforts_weren_t_wasted") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_is_why_life_feels_so"), Loc.S("architect.i_can_t_stop_thinking_about"), Loc.S("architect.it_s_always_the_good_ones") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "death":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.don_t_worry_about_me"), Loc.S("architect.go_on_without_me"), Loc.S("architect.it_seems_this_is_it"), Loc.S("architect.you_ll_do_fine_without_me"), Loc.S("architect.take_care_of_yourself"), Loc.S("architect.my_time_has_come"), Loc.S("architect.stay_strong"), Loc.S("architect.carry_on_the_fight"), Loc.S("architect.it_was_an_honor") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.adapt_overcome"), Loc.S("architect.this_was_not_part_of_the"), Loc.S("architect.apologies") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.how_could_this_happen_to_me"), Loc.S("architect.i_didn_t_think_this_could"), Loc.S("architect.well_guess_these_things_happen") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.even_i_must_fall_inevitably"), Loc.S("architect.rule_well_in_my_stead"), Loc.S("architect.the_world_must_live_on") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.i_served_to_the_end"), Loc.S("architect.it_was_an_honor"), Loc.S("architect.my_duty_is_complete") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_hope_it_was_not_in"), Loc.S("architect.i_couldn_t_protect_everyone"), Loc.S("architect.stay_safe_for_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_current_pulls_i_unravel"), Loc.S("architect.i_step_beyond_the_frame_into"), Loc.S("architect.the_cycle_hiccups_was_this_my") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.well_that_s_unfortunate"), Loc.S("architect.guess_it_s_my_time"), Loc.S("architect.don_t_sweat_it_too_much") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.it_s_not_the_end_for"), Loc.S("architect.i_know_you_ll_succeed"), Loc.S("architect.keep_pushing_forward") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.figures_this_would_happen"), Loc.S("architect.of_course_it_ends_like_this"), Loc.S("architect.don_t_bother_mourning_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.this_isn_t_over_for_you"), Loc.S("architect.play_the_long_game"), Loc.S("architect.outsmart_them_for_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.they_ll_pay_for_this"), Loc.S("architect.don_t_let_them_get_away"), Loc.S("architect.avenge_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.i_ve_faced_worse_but_not"), Loc.S("architect.you_need_to_survive"), Loc.S("architect.stay_alive_don_t_waste_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_was_not_the_intent"), Loc.S("architect.so_this_is_what_it_feels"), Loc.S("architect.learn_from_my_mistakes") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.my_dream_lives_on_in_you"), Loc.S("architect.this_is_not_the_end_of"), Loc.S("architect.build_something_better_in_my_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.what_a_way_to_go"), Loc.S("architect.i_hope_it_was_worth_it"), Loc.S("architect.enjoy_life_for_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.this_isn_t_a_loss_just"), Loc.S("architect.prove_you_re_better_than_this"), Loc.S("architect.its_fine_it_is") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_was_inevitable"), Loc.S("architect.don_t_waste_tears_on_me"), Loc.S("architect.even_the_sun_sets_in_time") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "onjoin":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.let_s_do_this"), Loc.S("architect.happy_to_be_part_of_the"), Loc.S("architect.i_ll_do_my_best"), Loc.S("architect.here_to_help"), Loc.S("architect.glad_to_be_onboard"), Loc.S("architect.let_s_make_this_work"), Loc.S("architect.you_can_count_on_me"), Loc.S("architect.looking_forward_to_this"), Loc.S("architect.let_s_see_where_this_goes") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_smart_choice_bringing_me_in"), Loc.S("architect.let_s_approach_this_strategically"), Loc.S("architect.i_ll_make_sure_we_stay") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.finally_someone_notices"), Loc.S("architect.wise_choice"), Loc.S("architect.i_ll_show_you_how_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.an_honor_to_lead_you"), Loc.S("architect.you_have_gained_a_valuable_ally"), Loc.S("architect.together_we_ll_bring_order") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.ready_to_serve"), Loc.S("architect.reporting_for_duty"), Loc.S("architect.i_ll_give_it_my_all") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_ll_keep_everyone_safe"), Loc.S("architect.looking_forward_to_helping_out"), Loc.S("architect.i_m_here_to_protect_and") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_threads_converge_this_was_always"), Loc.S("architect.i_step_into_the_unfolding_riddle"), Loc.S("architect.the_unseen_chorus_hums_was_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.sure_why_not"), Loc.S("architect.this_should_be_fun"), Loc.S("architect.i_ll_tag_along_for_now") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_is_the_start_of_something"), Loc.S("architect.we_ll_accomplish_great_things"), Loc.S("architect.i_just_know_this_is_going") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.let_s_see_how_long_this"), Loc.S("architect.i_ll_stick_around_for_now"), Loc.S("architect.don_t_make_me_regret_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_wise_move_on_your_part"), Loc.S("architect.this_should_prove_interesting"), Loc.S("architect.i_ll_make_sure_we_come") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_get_started_already"), Loc.S("architect.i_won_t_let_you_down"), Loc.S("architect.don_t_slow_me_down") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.strength_in_numbers"), Loc.S("architect.this_should_make_things_easier"), Loc.S("architect.i_ll_do_what_i_must") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.let_s_see_where_this_leads"), Loc.S("architect.plenty_to_figure_out_along_the"), Loc.S("architect.i_m_ready_to_learn_something") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.together_we_ll_make_a_difference"), Loc.S("architect.this_is_a_step_toward_a"), Loc.S("architect.i_m_eager_to_help_build") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_is_going_to_be_fun"), Loc.S("architect.what_am_i_getting_myself_into"), Loc.S("architect.let_s_enjoy_this_adventure") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.we_ll_be_fine_as_long"), Loc.S("architect.you_d_better_pull_your_weight"), Loc.S("architect.together_we_ll_overcome") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.i_ll_do_my_part_for"), Loc.S("architect.let_s_hope_this_doesn_t"), Loc.S("architect.i_ve_seen_this_before_but") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "skilluse":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.watch_this"), Loc.S("architect.here_goes_nothing"), Loc.S("architect.let_s_make_it_count"), Loc.S("architect.this_will_be_good"), Loc.S("architect.i_ve_got_a_plan"), Loc.S("architect.let_s_do_this_right"), Loc.S("architect.time_for_something_new"), Loc.S("architect.i_ll_show_them"), Loc.S("architect.this_should_work") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.precision_is_key"), Loc.S("architect.executing_the_maneuver"), Loc.S("architect.this_move_will_set_me_up") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.they_re_not_ready_for_this"), Loc.S("architect.prepare_to_be_amazed"), Loc.S("architect.fwoosh") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.superiority"), Loc.S("architect.watch_and_learn"), Loc.S("architect.this_is_how") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.maneuver_in_progress"), Loc.S("architect.this_will_strengthen_the_position"), Loc.S("architect.a_tactical_move") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_should_grant_an_edge"), Loc.S("architect.i_won_t_falter"), Loc.S("architect.i_m_making_the_first_move") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_gears_shift_this_move"), Loc.S("architect.a_ripple_hums_through_the_fabric"), Loc.S("architect.i_step_beyond_the_moment_where") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.let_s_see_how_this_works"), Loc.S("architect.that_will_do"), Loc.S("architect.just_another_trick_up_my_sleeve") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_will_work_perfectly"), Loc.S("architect.this_shouldn_t_go_wrong"), Loc.S("architect.one_step_closer_to_success") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.let_s_hope_this_doesn_t_2"), Loc.S("architect.this_better_work"), Loc.S("architect.it_s_worth_a_shot_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.this_will_catch_them_off_guard"), Loc.S("architect.a_calculated_move"), Loc.S("architect.there_s_a_thing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.here_it_goes"), Loc.S("architect.this_will_make_a_difference"), Loc.S("architect.let_s_see_them_handle_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_might_keep_me_alive"), Loc.S("architect.every_move_counts"), Loc.S("architect.let_s_keep_moving") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.let_s_see_the_results"), Loc.S("architect.a_new_technique_to_try"), Loc.S("architect.i_m_curious_how_this_will") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_brings_me_closer_to_perfection"), Loc.S("architect.every_action_builds_a_better_world"), Loc.S("architect.let_s_make_this_move_count") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_is_going_to_feel_great"), Loc.S("architect.time_for_some_fun"), Loc.S("architect.let_s_enjoy_this_moment") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.try_this_one"), Loc.S("architect.time_to_try_a_new_tactic"), Loc.S("architect.something_to_show_them") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.for_what_it_s_worth"), Loc.S("architect.every_action_feels_so_fleeting"), Loc.S("architect.let_s_see_what_this_does") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "consume":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_should_help"), Loc.S("architect.time_to_patch_up"), Loc.S("architect.feeling_better_already"), Loc.S("architect.let_s_fix_this"), Loc.S("architect.i_needed_that"), Loc.S("architect.this_will_do_for_now"), Loc.S("architect.that_should_hold_for_a_while"), Loc.S("architect.back_in_shape"), Loc.S("architect.a_quick_fix_and_i_m") }[Game1.GameWorld.rnd.Next(9)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_necessary_recovery"), Loc.S("architect.can_t_afford_to_be_at"), Loc.S("architect.this_keeps_me_in_the_fight") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_sometimes_need_a_touch_up"), Loc.S("architect.back_to_how_i_m_meant"), Loc.S("architect.kick_in_faster") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_leader_must_remain_unbroken"), Loc.S("architect.my_order_is_restored"), Loc.S("architect.power_returns") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.field_medicine_applied"), Loc.S("architect.quick_fix_back_to_duty"), Loc.S("architect.a_soldier_doesn_t_stop") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.can_t_help_others_if_i"), Loc.S("architect.i_need_to_stay_strong_for"), Loc.S("architect.i_won_t_drop_that_easily") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_tides_swirl_i_drink"), Loc.S("architect.this_essence_hums_with_forgotten_whispers"), Loc.S("architect.a_ripple_in_the_grand_weave") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.that_ll_do"), Loc.S("architect.feeling_better_already"), Loc.S("architect.good_to_go") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.all_patched_up_and_ready_to"), Loc.S("architect.nothing_can_keep_me_down_for"), Loc.S("architect.good_as_new") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.this_better_work"), Loc.S("architect.another_patch_job_great"), Loc.S("architect.it_ll_do_for_now") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.back_in_the_game"), Loc.S("architect.you_have_to_stay_sharp"), Loc.S("architect.ready_for_what_s_next") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.i_m_not_done_yet"), Loc.S("architect.just_a_scratch"), Loc.S("architect.let_s_get_back_to_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_will_keep_me_going"), Loc.S("architect.always_be_prepared"), Loc.S("architect.one_more_step_to_survival") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.interesting_effects"), Loc.S("architect.this_is_worth_noting"), Loc.S("architect.how_exactly_does_this_work") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.a_small_step_toward_a_better"), Loc.S("architect.healing_is_progress"), Loc.S("architect.onward_stronger_than_before") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.ah_that_feels_nice"), Loc.S("architect.a_little_self_care_goes_a"), Loc.S("architect.i_could_get_used_to_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.can_t_win_if_you_re"), Loc.S("architect.back_and_better_than_ever"), Loc.S("architect.this_just_makes_me_stronger") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.healing_doesn_t_fix_everything"), Loc.S("architect.at_least_i_m_not_worse"), Loc.S("architect.i_don_t_feel_much_better") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "arriveluminarchtown":
                    case "arriveluminarchcity":
                    case "arrivenightfelltown":
                    case "arrivenightfellcity":
                    case "arrivearchaixtown":
                    case "arrivearchaixcity":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.a_bustling_hub_of_activity"), Loc.S("architect.life_thrives_here_despite_the_odds"), Loc.S("architect.this_place_holds_many_stories") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_strategic_center_of_influence"), Loc.S("architect.this_town_could_serve_as_a"), Loc.S("architect.the_layout_suggests_opportunities_for_maneuvering") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.finally_here"), Loc.S("architect.i_wonder_if_they_ve_heard"), Loc.S("architect.let_s_see_what_they_think") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.another_for_my_domain"), Loc.S("architect.order_shall_be_maintained_here"), Loc.S("architect.this_place_is_rather_grand") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.a_good_place_to_regroup"), Loc.S("architect.this_town_is_secure_for_now"), Loc.S("architect.i_must_ensure_its_safety") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_wonder_who_s_in_charge"), Loc.S("architect.this_town_has_a_warmth_to"), Loc.S("architect.i_hope_everyone_here_is_safe") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_unseen_currents_pulse_this_place"), Loc.S("architect.a_city_woven_from_echoes_i"), Loc.S("architect.the_streets_hum_with_memories_unfolding") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.not_bad_for_a_little_rest"), Loc.S("architect.this_town_has_its_charm"), Loc.S("architect.looks_like_a_nice_place_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_feels_full_of_potential"), Loc.S("architect.good_things_are_bound_to_happen"), Loc.S("architect.this_town_is_alive_with_possibility") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.another_town_same_problems"), Loc.S("architect.i_doubt_there_s_anything_new"), Loc.S("architect.looks_like_just_another_place_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.this_town_has_many_opportunities"), Loc.S("architect.let_s_see_how_this_place"), Loc.S("architect.plenty_of_ways_to_gain_an") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_place_better_not_slow_me"), Loc.S("architect.let_s_see_what_kind_of"), Loc.S("architect.hope_there_s_a_good_fight") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.looks_like_a_good_place_to"), Loc.S("architect.this_town_could_be_useful_for"), Loc.S("architect.i_ll_make_the_most_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.fascinating_architecture"), Loc.S("architect.i_wonder_what_knowledge_this_place"), Loc.S("architect.strange_how_these_work") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_could_be_the_start_of"), Loc.S("architect.this_town_has_the_potential_to"), Loc.S("architect.this_could_be_made_a_better") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.time_to_find_some_fun_here"), Loc.S("architect.this_place_looks_entertaining"), Loc.S("architect.i_ll_make_the_most_of_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.this_town_needs_a_breath_of"), Loc.S("architect.time_to_make_a_mark"), Loc.S("architect.whats_new_with_this_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_town_feels_like_it_s"), Loc.S("architect.a_shadow_of_gloom"), Loc.S("architect.this_place_reminds_me_of_what") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arriveluminarchvillage":
                    case "arriveluminarchcamp":
                    case "arrivenightfellvillage":
                    case "arrivenightfellcamp":
                    case "arrivearchaixvillage":
                    case "arrivearchaixcamp":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.a_quiet_little_settlement"), Loc.S("architect.this_place_feels_humble_and_inviting"), Loc.S("architect.it_s_a_simple_village_but") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_small_village_with_tactical_potential"), Loc.S("architect.this_place_looks_like_it_doesn"), Loc.S("architect.this_place_is_rather_underfortified") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_don_t_belong_here"), Loc.S("architect.this_is_a_place"), Loc.S("architect.this_place_is_small") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.under_my_watchful_eye"), Loc.S("architect.even_the_smallest_hold_their_place"), Loc.S("architect.order_begins_in_the_quietest_corners") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_village_could_use_protection"), Loc.S("architect.a_good_spot_to_rest_and"), Loc.S("architect.make_sure_this_place_is_safe") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_hope_the_people_here_are"), Loc.S("architect.these_places_don_t_see_much"), Loc.S("architect.i_ll_do_what_i_can") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_veil_breathes_and_i_step"), Loc.S("architect.the_unseen_chorus_hums_in_waiting"), Loc.S("architect.footsteps_echo_in_hollow_time_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.a_lovely_little_place"), Loc.S("architect.seems_peaceful_enough"), Loc.S("architect.i_could_rest_here_for_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_has_so_much_potential"), Loc.S("architect.even_a_small_village_can_grow"), Loc.S("architect.good_things_can_happen_even_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.another_small_place_with_big_problems"), Loc.S("architect.what_to_do_with_this_one"), Loc.S("architect.i_doubt_there_s_anything_useful") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.could_be_useful"), Loc.S("architect.let_s_see_how_i_can"), Loc.S("architect.even_small_places_have_opportunities") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_place_better_not_bore_me"), Loc.S("architect.let_s_see_what_s_going"), Loc.S("architect.i_hope_there_s_something_exciting") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.a_good_place_to_gather_supplies"), Loc.S("architect.this_village_feels_safe_for_now"), Loc.S("architect.i_ll_make_do_with_what") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_settlement_could_hold_interesting_data"), Loc.S("architect.i_wonder_about_the_history_of"), Loc.S("architect.time_to_study_the_workings_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.even_a_small_place_can_inspire"), Loc.S("architect.this_village_has_potential_to_grow"), Loc.S("architect.this_place_needs_hope") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_place_could_be_fun"), Loc.S("architect.let_s_enjoy_what_this_village"), Loc.S("architect.time_to_see_what_pleasures_are") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.we_won_t_be_here_long"), Loc.S("architect.this_place_seems_small"), Loc.S("architect.lets_see_if_anything_is_even") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_village_feels_like_it_s"), Loc.S("architect.even_small_places_carry_a_heavy"), Loc.S("architect.this_settlement_reminds_me_of_home") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivespire":
                    case "arrivetower":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_has_an_eerie_feel"), Loc.S("architect.what_secrets_lie_within_this_structure"), Loc.S("architect.the_tower_looms_with_mystery") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_vantage_point_to_exploit"), Loc.S("architect.this_tower_could_be_strategically_useful"), Loc.S("architect.that_s_a_lot_of_stairs") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.pretty_tall"), Loc.S("architect.it_can_t_be_that_bad"), Loc.S("architect.i_wonder_what_s_at_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_grand_structure_fit_for_my"), Loc.S("architect.this_spire_could_serve_as_a"), Loc.S("architect.a_beacon_of_defiance_it_must") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.a_good_lookout_point"), Loc.S("architect.this_structure_has_defensive_potential"), Loc.S("architect.secure_this_area_who_knows_whats") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_wonder_if_anyone_needs_help"), Loc.S("architect.this_tower_feels_abandoned_but_it"), Loc.S("architect.i_wonder_if_this_place_could") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_spire_folds_into_itself_was"), Loc.S("architect.the_air_hums_with_something_unsaid"), Loc.S("architect.i_step_forward_but_the_tower") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.not_bad_pretty_tall_huh"), Loc.S("architect.this_spire_s_not_going_anywhere"), Loc.S("architect.looks_like_a_quiet_spot") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_tower_could_hold_something_amazing"), Loc.S("architect.i_just_know_there_s_something"), Loc.S("architect.this_place_looks_pretty_cool") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.it_s_probably_empty_or_dangerous"), Loc.S("architect.places_like_this_never_hold_anything"), Loc.S("architect.another_ominous_structure_typical") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.i_wonder_what_opportunities_this_place"), Loc.S("architect.a_tower_like_this_must_hold"), Loc.S("architect.let_s_see_how_i_can_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_see_what_this_tower"), Loc.S("architect.i_m_ready_to_take_on"), Loc.S("architect.if_there_s_trouble_here_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_could_be_a_good_shelter"), Loc.S("architect.i_ll_make_use_of_anything"), Loc.S("architect.let_s_see_if_this_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_tower_must_have_a_fascinating"), Loc.S("architect.i_wonder_what_knowledge_is_hidden"), Loc.S("architect.impressive_architecture") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.a_place_like_this_could_inspire"), Loc.S("architect.this_tower_might_hold_the_key"), Loc.S("architect.i_feel_like_this_structure_could") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.i_bet_this_place_has_some"), Loc.S("architect.let_s_see_what_fun_can"), Loc.S("architect.this_spire_looks_like_it_could") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.race_to_the_top"), Loc.S("architect.i_ll_conquer_whatever_this_tower"), Loc.S("architect.who_could_be_hiding_up_there") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_place_feels_heavy_with_memories"), Loc.S("architect.even_this_tower_can_t_escape"), Loc.S("architect.this_spire_feels_like_it_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivehallway":
                    case "arrivearchway":
                    case "arrivetoroid":
                    case "arrivetowers":
                    case "arrivepyramid":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_feels_abandoned"), Loc.S("architect.what_was_this_place"), Loc.S("architect.hard_to_say_what_this_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_structure_may_offer_strategic_opportunities"), Loc.S("architect.i_should_study_its_layout_for"), Loc.S("architect.even_abandoned_places_can_hold_tactical") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.a_relic_of_a_far_gone"), Loc.S("architect.this_place_is_a_bit_bland"), Loc.S("architect.its_a_little_too_quiet") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_forgotten_monument"), Loc.S("architect.i_wonder_who_built_this_place"), Loc.S("architect.this_structure_should_be_brought_under") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.looks_like_it_could_be_defensible"), Loc.S("architect.this_place_might_serve_as_temporary"), Loc.S("architect.it_could_be_dangerous_keep_watch") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_wonder_if_anyone_once_lived"), Loc.S("architect.this_place_could_be_restored_to"), Loc.S("architect.it_feels_sad_seeing_this_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_stone_remembers_i_ve_walked"), Loc.S("architect.this_place_echoes_with_false_time"), Loc.S("architect.the_doors_open_but_i_never") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.guess_it_s_seen_its_share"), Loc.S("architect.i_guess_this_place_has_seen"), Loc.S("architect.not_much_going_on_here_anymore") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_might_still_hold_some"), Loc.S("architect.even_abandoned_places_can_be_useful"), Loc.S("architect.there_s_always_potential_even_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.another_forgotten_place_just_like_the"), Loc.S("architect.it_s_probably_useless_like_most"), Loc.S("architect.what_s_the_point_of_even") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.i_wonder_what_opportunities_this_place_2"), Loc.S("architect.even_abandoned_places_have_their_uses"), Loc.S("architect.let_s_see_if_this_structure") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_see_if_this_place_2"), Loc.S("architect.i_hope_there_s_something_worth"), Loc.S("architect.be_ready_if_anything_comes_up") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_could_make_a_decent_shelter"), Loc.S("architect.there_might_be_something_useful_here"), Loc.S("architect.this_place_seems_dead") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_structure_could_reveal_much_about"), Loc.S("architect.i_need_to_study_the_architecture"), Loc.S("architect.i_wonder_what_knowledge_is_buried") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.even_ruins_can_be_rebuilt_into"), Loc.S("architect.this_place_might_inspire_something_new"), Loc.S("architect.there_s_always_a_way_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.a_little_adventure_never_hurt_anyone"), Loc.S("architect.let_s_see_what_odd_treasures"), Loc.S("architect.there_s_always_something_to_enjoy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.i_ll_conquer_whatever_this_place"), Loc.S("architect.even_an_abandoned_structure_can_t"), Loc.S("architect.this_place_will_remember_my_name") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_place_feels_like_it_s"), Loc.S("architect.even_structures_carry_the_weight_of"), Loc.S("architect.this_abandoned_place_feels_heavy_with") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivekeep":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_structure_feels_ominous"), Loc.S("architect.what_purpose_could_this_place_have"), Loc.S("architect.this_place_is_unsettling_to_say") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_stronghold_like_this_could_be"), Loc.S("architect.this_place_seems_generally_unsafe"), Loc.S("architect.this_place_feels_defensively_designed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.what_could_go_wrong"), Loc.S("architect.they_could_ve_built_something_more"), Loc.S("architect.hopefully_there_s_someone_here_worth") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_monument_to_misplaced_power"), Loc.S("architect.this_keep_must_be_brought_under"), Loc.S("architect.order_will_be_restored_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_keep_feels_like_trouble"), Loc.S("architect.prepare_for_what_might_be_inside"), Loc.S("architect.this_place_is_ripe_for_conflict") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_place_feels_wrong_i_hope"), Loc.S("architect.i_can_sense_the_weight_of"), Loc.S("architect.this_structure_carries_the_echoes_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_keep_folds_inward_was_it"), Loc.S("architect.this_place_was_never_abandoned_it"), Loc.S("architect.the_walls_hum_with_a_sound") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.well_this_place_has_a_feel"), Loc.S("architect.looks_creepy_but_it_s_just"), Loc.S("architect.i_guess_i_ll_figure_out") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_might_still_hold_something"), Loc.S("architect.even_keeps_like_this_can_be"), Loc.S("architect.maybe_there_s_hope_for_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.just_another_dark_ominous_building"), Loc.S("architect.i_bet_nothing_good_ever_happened"), Loc.S("architect.i_m_not_sure_why_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.i_wonder_what_secrets_this_keep"), Loc.S("architect.even_ominous_places_can_have_their"), Loc.S("architect.this_structure_might_be_hiding_something") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_place_is_begging_to_be"), Loc.S("architect.let_s_see_what_kind_of_2"), Loc.S("architect.i_m_ready_to_take_on") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_keep_might_hold_supplies"), Loc.S("architect.tread_carefully_here"), Loc.S("architect.this_place_is_unnaturally_foreboding") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_keep_s_design_is_fascinating"), Loc.S("architect.i_wonder_if_any_letters_were"), Loc.S("architect.the_architecture_alone_tells_a_story") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_place_can_be_redeemed"), Loc.S("architect.even_ominous_structures_like_this_can"), Loc.S("architect.this_place_almost_a_shame_really") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.not_my_usual_scene_but_who"), Loc.S("architect.if_there_s_comfort_or_curiosity"), Loc.S("architect.let_s_see_if_this_place_3") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.i_ll_conquer_this_keep_easily"), Loc.S("architect.this_place_will_fall_to_my"), Loc.S("architect.this_keep_is_no_match") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_keep_feels_like_it_s"), Loc.S("architect.the_weight_of_history_is_heavy"), Loc.S("architect.this_place_is_a_reminder_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "arrivefortress":
                    case "arrivemonument":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.what_happened_here"), Loc.S("architect.this_place_is_hard_to_look"), Loc.S("architect.something_about_this_structure_doesn_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.whatever_this_is_it_s_built"), Loc.S("architect.i_should_study_its_layout_before"), Loc.S("architect.this_kind_of_structure_changes_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_this_won_t_slow_me"), Loc.S("architect.let_s_see_what_passes_for"), Loc.S("architect.it_may_look_impressive_but_looks") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.an_example_of_abused_power"), Loc.S("architect.power_left_unchecked_always_decays"), Loc.S("architect.this_place_is_beyond_saving") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.feels_like_a_place_where_battles"), Loc.S("architect.ought_to_move_carefully_in_a"), Loc.S("architect.this_could_become_a_strong_position") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.whatever_happened_here_left_scars"), Loc.S("architect.this_place_feels_cold_in_all"), Loc.S("architect.i_hope_no_one_still_suffers") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.it_breathed_once_and_may_again"), Loc.S("architect.the_shape_remembers_things_i_never"), Loc.S("architect.stone_doesn_t_rot_but_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.yikes_this_place_s_got_a"), Loc.S("architect.well_it_sure_isn_t_inviting"), Loc.S("architect.hope_it_looks_worse_than_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.maybe_this_place_can_change"), Loc.S("architect.even_this_might_hold_a_purpose"), Loc.S("architect.let_s_see_if_there_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.big_dark_and_probably_pointless"), Loc.S("architect.whatever_this_once_was_it_failed"), Loc.S("architect.looks_like_the_kind_of_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.every_place_has_its_cracks"), Loc.S("architect.let_s_see_what_s_hiding"), Loc.S("architect.there_s_always_a_way_to_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_place_won_t_intimidate_me"), Loc.S("architect.if_there_s_something_inside_i"), Loc.S("architect.let_s_see_what_makes_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.it_might_be_dangerous_but_it"), Loc.S("architect.check_for_anything_useful_before_moving"), Loc.S("architect.let_s_not_stick_around_too") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.strange_architecture_i_d_like_a"), Loc.S("architect.i_wonder_what_purpose_this_served"), Loc.S("architect.this_place_might_hold_more_than") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.a_shadow_now_but_maybe_not"), Loc.S("architect.even_this_place_could_be_changed"), Loc.S("architect.let_s_remember_it_doesn_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.odd_place_but_maybe_there_s"), Loc.S("architect.places_like_this_sometimes_hold_surprises"), Loc.S("architect.not_what_i_expected_but_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.let_s_see_if_this_place_4"), Loc.S("architect.one_more_thing_to_overcome"), Loc.S("architect.this_won_t_stop_me_either") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.feels_like_this_place_was_built"), Loc.S("architect.so_much_effort_for_something_that"), Loc.S("architect.it_s_like_the_walls_are") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivestronghold":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_is_it_the_nexus_of"), Loc.S("architect.tracing_this_place_this_is_where"), Loc.S("architect.the_core_of_darkness_lies_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_stronghold_is_the_enemy_s"), Loc.S("architect.i_need_to_plan_carefully_for"), Loc.S("architect.the_final_battle_may_be_decided") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.this_stronghold_will_crumble_before_me"), Loc.S("architect.the_heart_of_evil_is_no"), Loc.S("architect.how_bad_can_it_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.the_nexus_of_chaos_must_fall"), Loc.S("architect.this_stronghold_will_be_brought_under"), Loc.S("architect.the_heart_of_evil_will_know") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_is_the_final_battle"), Loc.S("architect.stay_strong_and_this_place_will"), Loc.S("architect.this_stronghold_won_t_stand_for") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_place_radiates_suffering"), Loc.S("architect.so_much_pain_has_come_from"), Loc.S("architect.time_to_end_the_hurt_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_final_knot_in_the_tapestry"), Loc.S("architect.this_stronghold_breathes_in_silence_waiting"), Loc.S("architect.a_door_once_sealed_by_unseen") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.well_here_it_is_the_big"), Loc.S("architect.guess_i_d_better_not_mess"), Loc.S("architect.let_s_get_this_over_with") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.i_can_do_this_good_will"), Loc.S("architect.this_is_where_action_makes_a"), Loc.S("architect.the_heart_of_evil_will_fall") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.this_stronghold_is_probably_as_bad"), Loc.S("architect.i_don_t_expect_much_to"), Loc.S("architect.i_can_only_hope_these_efforts") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.the_heart_of_evil_must_hold"), Loc.S("architect.this_stronghold_might_be_the_greatest"), Loc.S("architect.i_ll_find_a_way_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_take_this_place_down"), Loc.S("architect.i_m_ready_to_destroy_the"), Loc.S("architect.this_stronghold_is_going_down_hard") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_stronghold_might_be_the_toughest"), Loc.S("architect.this_one_might_be_beyond_my"), Loc.S("architect.lets_try_not_to_die") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_stronghold_could_be_studied_for"), Loc.S("architect.i_wonder_what_knowledge_is_buried"), Loc.S("architect.the_secrets_of_the_heart_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.time_to_make_things_right"), Loc.S("architect.the_heart_of_evil_must_be"), Loc.S("architect.the_last_stain_on_my_perfect") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_stronghold_better_hold_something_interesting"), Loc.S("architect.let_s_make_this_count"), Loc.S("architect.this_is_going_to_be_exciting") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.i_ll_conquer_the_heart_of"), Loc.S("architect.this_stronghold_will_fall_to_my"), Loc.S("architect.no_one_can_outdo_me_not") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_stronghold_feels_heavy_with_despair"), Loc.S("architect.the_heart_of_evil_is_full"), Loc.S("architect.even_through_victory_will_scars_remain") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivepreserve":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_garden_feels_so_peaceful"), Loc.S("architect.it_s_like_stepping_into_a"), Loc.S("architect.nature_truly_thrives_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_place_like_this_could_hide"), Loc.S("architect.the_natural_layout_could_be_used"), Loc.S("architect.this_preserve_could_be_key_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_suppose_even_nature_knows_refinement"), Loc.S("architect.this_place_meets_my_standards_barely"), Loc.S("architect.at_least_it_s_impressive") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_serene_realm_worthy_of_just"), Loc.S("architect.a_place_like_this_deserves_proper"), Loc.S("architect.order_and_balance_are_evident_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_place_is_quiet_but_stay"), Loc.S("architect.even_a_preserve_like_this_could"), Loc.S("architect.a_peaceful_area_but_i_won") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_preserve_is_a_testament_to"), Loc.S("architect.a_place_like_this_renews_the"), Loc.S("architect.i_hope_i_can_keep_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_leaves_hum_forgotten_songs"), Loc.S("architect.this_garden_remembers_dreams_long_lost"), Loc.S("architect.a_rootless_path_bends_where_no") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_is_a_nice_place_to"), Loc.S("architect.a_garden_like_this_feels_so"), Loc.S("architect.i_could_just_sit_here_all") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_preserve_shows_how_beautiful_the"), Loc.S("architect.a_perfect_example_of_harmony_and"), Loc.S("architect.places_like_this_give_me_hope") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.a_bunch_of_leaves_so_what"), Loc.S("architect.this_place_is_nice_but_it"), Loc.S("architect.nature_s_beauty_doesn_t_erase") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.lots_of_fun_places_to_hide"), Loc.S("architect.even_a_peaceful_garden_has_its"), Loc.S("architect.let_s_see_what_opportunities_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.nice_garden_i_suppose"), Loc.S("architect.it_s_actually_kind_of_beautiful"), Loc.S("architect.let_s_not_waste_time_admiring") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.these_people_of_nature_are_to"), Loc.S("architect.a_place_like_this_is_perfect"), Loc.S("architect.nature_always_knows_how_to_provide") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_biodiversity_here_is_fascinating"), Loc.S("architect.i_could_spend_hours_studying_this"), Loc.S("architect.there_s_so_much_to_learn") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_preserve_embodies_the_balance_we"), Loc.S("architect.a_garden_like_this_shows_the"), Loc.S("architect.this_place_could_inspire_a_better") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_is_the_perfect_spot_to"), Loc.S("architect.i_could_spend_all_day_soaking"), Loc.S("architect.this_place_has_so_much_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.even_a_quiet_place_like_this"), Loc.S("architect.let_s_make_sure_this_spot"), Loc.S("architect.i_ll_help_keep_this_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.even_this_garden_feels_like_it"), Loc.S("architect.nature_s_beauty_always_fades_in"), Loc.S("architect.this_preserve_is_a_reminder_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "arrivemonastery":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.there_s_something_off_about_this"), Loc.S("architect.i_can_t_tell_if_this"), Loc.S("architect.the_silence_here_feels_too_deliberate") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_place_was_built_with_purpose"), Loc.S("architect.the_layout_s_strange_like_it"), Loc.S("architect.even_the_walls_feel_like_they") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.they_built_all_this_for_devotion"), Loc.S("architect.a_whole_place_for_worship_but"), Loc.S("architect.this_is_what_blind_faith_leads") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_place_ruled_by_faith_but"), Loc.S("architect.this_order_needs_a_steadier_hand"), Loc.S("architect.their_structure_is_rigid_but_their") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_place_looks_peaceful_but_don"), Loc.S("architect.fanatics_make_strong_fighters_and_worse"), Loc.S("architect.need_to_be_ready_for_anything") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.there_s_devotion_here_but_to"), Loc.S("architect.i_hope_no_one_s_being"), Loc.S("architect.this_place_feels_like_it_once") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.their_chants_echo_through_walls_not"), Loc.S("architect.the_symbols_shift_when_i_don"), Loc.S("architect.i_ve_dreamt_of_this_hall") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.weird_vibe_but_kinda_interesting"), Loc.S("architect.i_ve_been_in_worse_places"), Loc.S("architect.not_what_i_expected_definitely_not") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.maybe_there_s_something_good_at"), Loc.S("architect.strange_but_there_s_hope_under"), Loc.S("architect.if_they_re_lost_they_can") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.looks_like_another_place_that_forgot"), Loc.S("architect.devotion_like_this_always_turns_rotten"), Loc.S("architect.i_doubt_i_ll_like_what") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.places_like_this_usually_have_something"), Loc.S("architect.they_keep_their_faith_close_and"), Loc.S("architect.let_s_see_how_deep_their") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.whatever_they_re_into_here_better"), Loc.S("architect.this_place_gives_me_the_creeps"), Loc.S("architect.i_m_ready_if_this_turns") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.i_hope_this_place_is_safe"), Loc.S("architect.the_air_s_still_like_a"), Loc.S("architect.could_be_supplies_here_or_just") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_belief_system_shaped"), Loc.S("architect.something_s_preserved_here_not_just"), Loc.S("architect.their_rituals_must_reveal_what_really") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.faith_like_this_should_guide_not"), Loc.S("architect.if_they_ve_lost_their_way"), Loc.S("architect.there_s_meaning_here_but_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.too_quiet_but_there_s_probably"), Loc.S("architect.let_s_hope_they_re_not"), Loc.S("architect.not_my_kind_of_retreat_but") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.their_devotion_s_strong_let_s"), Loc.S("architect.i_ve_seen_obsession_before_it"), Loc.S("architect.discipline_like_they_d_know") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_place_feels_like_it_lost"), Loc.S("architect.the_silence_here_speaks_louder_than"), Loc.S("architect.they_look_forward_but_something_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivecove":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_cove_looks_like_a_pirate"), Loc.S("architect.i_wouldn_t_trust_anyone_hiding"), Loc.S("architect.this_place_smells_of_sea_salt") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.coves_like_this_make_excellent_ambush"), Loc.S("architect.this_location_could_be_a_strategic"), Loc.S("architect.keep_an_eye_out_for_traps") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_think_i_d_make_a"), Loc.S("architect.these_are_my_people"), Loc.S("architect.something_about_the_sea_its_inability") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_cove_would_benefit_from_proper"), Loc.S("architect.pirates_need_to_be_brought_under"), Loc.S("architect.order_must_be_imposed_even_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_cove_feels_like_trouble_waiting"), Loc.S("architect.should_tread_carefully_pirates_aren_t"), Loc.S("architect.a_good_defensive_position_but_also") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_hope_no_innocents_are_suffering"), Loc.S("architect.this_cove_feels_dangerous_i_ll"), Loc.S("architect.pirates_so_reckless") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_tide_carries_whispers_of_lost"), Loc.S("architect.this_cove_was_etched_into_the"), Loc.S("architect.salt_stained_echoes_call_me_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_cove_is_surprisingly_peaceful"), Loc.S("architect.i_could_get_used_to_the"), Loc.S("architect.let_s_take_it_easy_while") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.even_a_pirate_s_cove_can"), Loc.S("architect.maybe_i_can_turn_this_place"), Loc.S("architect.there_s_potential_for_redemption_even") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.just_another_pit_for_criminals_and"), Loc.S("architect.this_cove_is_probably_as_rotten"), Loc.S("architect.pirates_never_bring_anything_good") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.this_cove_might_hold_some_valuable"), Loc.S("architect.a_pirate_s_hideout_perfect_for"), Loc.S("architect.let_s_see_what_can_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_clear_this_place_out"), Loc.S("architect.pirates_what_else_is_new"), Loc.S("architect.i_m_ready_to_take_on_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_cove_could_be_a_good"), Loc.S("architect.even_pirates_need_resources_let_s"), Loc.S("architect.this_place_might_be_useful_for") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_contraptions_pirates_might"), Loc.S("architect.this_cove_could_hold_fascinating_artifacts"), Loc.S("architect.there_s_much_to_study_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_cove_could_be_reclaimed_for"), Loc.S("architect.i_wish_their_purpose_was_a"), Loc.S("architect.this_place_seems_chaotic") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_cove_looks_like_a_great"), Loc.S("architect.these_people_seem_cool"), Loc.S("architect.this_place_could_be_exciting_let") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.these_people_drive_me_up_the"), Loc.S("architect.this_cove_will_be_another_notch"), Loc.S("architect.i_ll_outdo_anyone_who_tries") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_cove_feels_as_empty_as"), Loc.S("architect.even_the_waves_can_t_wash"), Loc.S("architect.a_pirate_s_life_it_always") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "arrivehoard":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_hoard_looks_like_a_mess"), Loc.S("architect.who_just_leaves_all_this_stuff"), Loc.S("architect.i_bet_there_s_something_valuable") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_hoard_like_this_could_supply"), Loc.S("architect.let_s_look_for_items_that"), Loc.S("architect.this_chaotic_pile_might_hide_tactical") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_garbage_deserves_better_than_this"), Loc.S("architect.they_call_this_a_hoard_i"), Loc.S("architect.a_mess_and_clearly_not_mine") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_hoard_could_be_made_to"), Loc.S("architect.chaotic_hoarding_like_this_has_no"), Loc.S("architect.this_place_has_absolutely_no_structure") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.sift_through_for_supplies"), Loc.S("architect.this_hoard_might_hold_useful_equipment"), Loc.S("architect.every_resource_counts_even_from_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_hope_this_hoard_doesn_t"), Loc.S("architect.it_looks_like_someone_couldn_t"), Loc.S("architect.there_s_a_sadness_in_hoarding") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_hoard_spirals_its_purpose_long"), Loc.S("architect.each_object_whispers_of_a_life"), Loc.S("architect.a_gathering_of_echoes_waiting_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.what_a_mess_let_s_just"), Loc.S("architect.this_hoard_feels_like_too_much"), Loc.S("architect.i_hope_there_s_something_easy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.there_s_potential_buried_in_this"), Loc.S("architect.you_never_know_some_of_this"), Loc.S("architect.a_little_hope_in_a_heap") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.this_is_probably_just_a_pile"), Loc.S("architect.i_doubt_there_s_anything_useful"), Loc.S("architect.hoarding_is_such_a_waste") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_hoard_like_this_always_hides"), Loc.S("architect.let_s_see_what_secrets_hide"), Loc.S("architect.this_chaotic_pile_might_give_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_just_get_what_s"), Loc.S("architect.hope_this_junk_doesn_t_slow"), Loc.S("architect.this_place_better_not_be_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_hoard_could_have_supplies_for"), Loc.S("architect.even_a_mess_like_this_can"), Loc.S("architect.i_ll_find_something_useful_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_hoard_is_a_fascinating_display"), Loc.S("architect.i_wonder_what_insights_this_pile"), Loc.S("architect.let_s_analyze_what_s_been") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_hoard_could_be_reorganized_into"), Loc.S("architect.even_chaos_like_this_can_be"), Loc.S("architect.make_the_most_of_what_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.there_s_something_oddly_fun_about"), Loc.S("architect.sometimes_the_strangest_things_hide_in"), Loc.S("architect.let_s_see_if_there_s_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.if_there_s_anything_worth_claiming"), Loc.S("architect.let_s_see_who_finds_the"), Loc.S("architect.i_m_not_leaving_empty_handed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_hoard_feels_like_someone_s"), Loc.S("architect.it_s_sad_to_see_so"), Loc.S("architect.even_treasures_feel_hollow_in_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "arrivecommune":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_commune_feels_alive_with_energy"), Loc.S("architect.an_anarchist_haven_interesting"), Loc.S("architect.this_place_seems_chaotic_but_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_commune_has_no_clear_hierarchy"), Loc.S("architect.a_chaotic_place_like_this_has"), Loc.S("architect.how_do_i_work_with_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.these_anarchists_wouldn_t_last_a"), Loc.S("architect.what_where_whatever"), Loc.S("architect.they_haven_t_seen_anarchy_yet") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_place_like_this_needs_proper"), Loc.S("architect.anarchy_breeds_chaos_i_ll_bring"), Loc.S("architect.this_place_does_not_spark_joy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_commune_seems_like_a_breeding"), Loc.S("architect.anarchists_can_be_unpredictable_stay_sharp"), Loc.S("architect.this_place_might_harbor_dangerous_individuals") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_hope_this_commune_fosters_kindness"), Loc.S("architect.people_here_seem_to_care_for"), Loc.S("architect.even_in_chaos_there_can_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_air_trembles_with_unseen_voices"), Loc.S("architect.this_commune_was_woven_into_fate"), Loc.S("architect.a_chorus_of_forgotten_anarchy_sings") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_commune_looks_like_a_chill"), Loc.S("architect.people_here_seem_to_do_their"), Loc.S("architect.no_rules_sounds_like_my_kind") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_commune_shows_how_people_can"), Loc.S("architect.even_without_structure_there_s_hope"), Loc.S("architect.this_place_proves_that_good_can") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.anarchy_never_lasts_it_ll_fall"), Loc.S("architect.this_place_looks_like_its_going"), Loc.S("architect.i_doubt_anything_meaningful_comes_from") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_chaotic_commune_like_this_is"), Loc.S("architect.how_does_one_even_hide_here"), Loc.S("architect.there_s_always_a_way_to_3") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.anarchists"), Loc.S("architect.this_commune_is_just_asking_for"), Loc.S("architect.its_a_bit_much") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_commune_might_have_supplies"), Loc.S("architect.even_a_chaotic_place_like_this"), Loc.S("architect.i_ll_bet_they_ve_figured") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_commune_is_a_fascinating_social"), Loc.S("architect.i_wonder_how_they_manage_to"), Loc.S("architect.there_s_much_to_study_about") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_commune_shows_that_people_can"), Loc.S("architect.there_s_beauty_in_how_they"), Loc.S("architect.anarchists_prove_that_the_world_can") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_commune_must_know_how_to"), Loc.S("architect.i_bet_they_throw_some_wild"), Loc.S("architect.a_place_with_no_rules_count") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.let_s_see_if_anyone_here"), Loc.S("architect.they_thrive_on_chaos_i_thrive"), Loc.S("architect.if_they_ve_built_something_real") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_commune_feels_like_it_s"), Loc.S("architect.even_freedom_has_its_burdens"), Loc.S("architect.the_chaos_here_feels_heavy_not") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arrivephotonexuscore":
                    case "arrivephotonexusgarrison":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_feels_too_precise_to"), Loc.S("architect.everything_here_is_perfectly_in_place"), Loc.S("architect.even_the_walls_feel_like_they_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.nothing_s_flawless_even_this_place"), Loc.S("architect.their_design_is_impressive_maybe_too"), Loc.S("architect.a_society_like_this_doesn_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.perfect_huh_i_ve_seen_better"), Loc.S("architect.all_this_shine_and_still_missing"), Loc.S("architect.i_don_t_need_to_compete") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.their_order_is_effective_but_soulless"), Loc.S("architect.a_system_this_rigid_can_t"), Loc.S("architect.they_could_use_guidance_with_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_place_feels_like_a_fortress"), Loc.S("architect.whatever_s_behind_that_symmetry_don"), Loc.S("architect.eyes_open_everything_here_s_too") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.it_s_beautiful_but_i_don"), Loc.S("architect.if_they_care_it_s_buried"), Loc.S("architect.i_wonder_if_anyone_here_feels") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.i_hear_the_walls_hum_too"), Loc.S("architect.light_bends_too_evenly_something_s"), Loc.S("architect.even_the_air_feels_rehearsed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.clean_lines_no_clutter_no_fun"), Loc.S("architect.yeah_not_really_my_scene"), Loc.S("architect.is_there_somewhere_less_polished") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.they_ve_built_something_incredible_here"), Loc.S("architect.even_if_it_s_intimidating_there"), Loc.S("architect.at_least_the_place_looks_ordered") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.they_built_perfection_probably_buried_the"), Loc.S("architect.give_it_time_this_kind_of"), Loc.S("architect.i_don_t_buy_the_flawless") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.if_they_re_guarding_something_it"), Loc.S("architect.a_society_this_polished_has_blind"), Loc.S("architect.let_s_not_waste_the_chance") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.perfect_or_not_i_m_not"), Loc.S("architect.if_they_try_to_push_me"), Loc.S("architect.this_place_feels_like_it_expects") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.not_much_comfort_here_but_i"), Loc.S("architect.no_room_for_mistakes_in_a"), Loc.S("architect.stay_sharp_this_isn_t_known") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.their_systems_must_be_flawless_by"), Loc.S("architect.i_d_love_to_study_what"), Loc.S("architect.they_ve_engineered_something_few_could") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.they_ve_done_what_others_only"), Loc.S("architect.true_perfection_should_include_humanity"), Loc.S("architect.this_place_inspires_me_but_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.too_clean_too_quiet"), Loc.S("architect.perfection_s_dull_when_it_forgets"), Loc.S("architect.they_ve_got_beauty_but_no") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.if_they_think_they_ve_won"), Loc.S("architect.perfection_s_not_that_impressive"), Loc.S("architect.let_s_see_how_they_handle") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.it_s_all_flawless_and_strangely"), Loc.S("architect.perfection_only_reminds_me_how_far"), Loc.S("architect.this_place_feels_like_it_s_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    case "arriveshadecore":
                    case "arriveshadegarrison":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_isn_t_right_nothing"), Loc.S("architect.the_darkness_here_seeps_into_everything"), Loc.S("architect.i_don_t_think_i_was") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_environment_is_chaotic_finding_a"), Loc.S("architect.every_inch_of_this_place_feels"), Loc.S("architect.how_do_i_even_get_through") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_this_monstrosity_can_t_match"), Loc.S("architect.its_honestly_disgusting"), Loc.S("architect.this_place_might_intimidate_others_but") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.some_things_lie_beyond_rulership_this"), Loc.S("architect.this_place_doesn_t_need_a"), Loc.S("architect.even_i_would_not_claim_dominion") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_is_enemy_territory_stay_focused"), Loc.S("architect.this_place_bleeds_hostility_be_ready"), Loc.S("architect.it_s_like_walking_into_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.there_s_no_kindness_in_this"), Loc.S("architect.i_can_t_tell_if_anything"), Loc.S("architect.this_isn_t_a_wound_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_abyss_sings_in_silent_dissonance"), Loc.S("architect.shadows_coil_and_bloom_this_is"), Loc.S("architect.i_have_seen_this_place_before") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_place_hums_wrong_i_don"), Loc.S("architect.i_ve_seen_weird_but_this"), Loc.S("architect.don_t_love_it_don_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.there_must_be_a_way_through"), Loc.S("architect.even_in_the_worst_dark_people"), Loc.S("architect.there_s_still_something_worth_saving") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.this_place_reeks_of_death_and"), Loc.S("architect.should_one_even_be_here"), Loc.S("architect.why_bother_with_a_place_like") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.even_in_chaos_there_are_opportunities"), Loc.S("architect.it_can_t_all_be_bad"), Loc.S("architect.darkness_like_this_hides_secrets_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_place_burns_just_to_look"), Loc.S("architect.whatever_lives_here_wants_a_fight"), Loc.S("architect.i_ll_burn_this_nightmare_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_place_feels_like_death_but"), Loc.S("architect.the_key_here_is_to_keep"), Loc.S("architect.even_in_darkness_survival_is_possible") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_living_environment_is_fascinating_though"), Loc.S("architect.i_wonder_what_drives_this_biological"), Loc.S("architect.i_must_study_how_this_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.even_this_darkness_could_one_day"), Loc.S("architect.i_can_t_believe_the_world"), Loc.S("architect.this_must_be_destroyed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.no_joy_no_pleasure_just_misery"), Loc.S("architect.why_did_i_come_here_again"), Loc.S("architect.let_s_leave_this_nightmare_as") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.if_this_place_is_testing_me"), Loc.S("architect.i_ll_stand_taller_than_whatever"), Loc.S("architect.i_won_t_be_outmatched_not") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_place_feels_like_it_knows"), Loc.S("architect.the_sorrow_here_is_suffocating"), Loc.S("architect.why_does_this_place_exist_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;



                    case "arriveisofractalcore":
                    case "arriveisofractalgarrison":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_is_overwhelming_but_beautiful"), Loc.S("architect.the_colors_and_lights_here_are"), Loc.S("architect.it_s_like_stepping_into_a_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.amid_all_this_beauty_there_must"), Loc.S("architect.the_creativity_here_could_mask_vulnerabilities"), Loc.S("architect.a_bit_flashy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_guess_its_something"), Loc.S("architect.this_place_is_loud_with_color"), Loc.S("architect.its_pretty_impressive_for_a_bunch") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.such_unbridled_expression_needs_purpose_not"), Loc.S("architect.a_realm_like_this_deserves_guidance"), Loc.S("architect.they_flourish_but_without_someone_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_place_feels_disorganized_despite_its"), Loc.S("architect.all_this_creativity_could_hide_strategic"), Loc.S("architect.stay_alert_don_t_get_lost") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.the_freedom_here_feels_welcoming_and"), Loc.S("architect.it_s_wonderful_to_see_a"), Loc.S("architect.this_society_values_expression_above_all") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.fractals_fold_upon_themselves_reality_untangles"), Loc.S("architect.the_prism_knows_my_name_it"), Loc.S("architect.this_is_the_nexus_where_thought") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_is_certainly_somewhere_i_could"), Loc.S("architect.huh_this_place_s_cool"), Loc.S("architect.no_rush_let_s_just_soak") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_proves_that_creativity_can"), Loc.S("architect.a_society_built_on_freedom_it"), Loc.S("architect.there_s_so_much_hope_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.all_these_colors_feel_a_bit"), Loc.S("architect.it_s_all_flash_what_are"), Loc.S("architect.i_wonder_how_long_this_freedom") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.such_openness_could_be_exploited"), Loc.S("architect.freedom_like_this_has_its_advantages"), Loc.S("architect.let_s_see_if_their_creativity") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.all_these_lights_and_colors_it"), Loc.S("architect.feels_like_they_forgot_about_function"), Loc.S("architect.this_place_is_a_distraction_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_place_is_so_different_but"), Loc.S("architect.creativity_like_this_could_inspire_survival"), Loc.S("architect.even_here_survival_is_the_ultimate") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_light_refractions_here_are_fascinating"), Loc.S("architect.such_creative_structures_warrant_deeper_study"), Loc.S("architect.i_must_learn_the_science_behind") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_is_what_the_world_could"), Loc.S("architect.a_society_where_everyone_can_express"), Loc.S("architect.this_place_feels_like_a_glimpse") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.now_this_is_my_kind_of"), Loc.S("architect.all_this_beauty_here_to_be"), Loc.S("architect.this_place_is_all_about_living") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.flashing_lights_whatever"), Loc.S("architect.this_place_is_impressive_but_i"), Loc.S("architect.they_think_this_is_the_pinnacle") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.all_this_beauty_feels_bittersweet_somehow"), Loc.S("architect.a_place_this_alive_only_reminds"), Loc.S("architect.even_in_all_this_light_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;
                    case "entershrine":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_feels_sacred"), Loc.S("architect.there_s_something_special_about_this"), Loc.S("architect.it_s_quiet_almost_reverent") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.i_wonder_what_purpose_this_shrine"), Loc.S("architect.even_places_like_this_may_hold"), Loc.S("architect.a_shrine_might_have_been_pivotal") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.a_place_of_worship_i_suppose"), Loc.S("architect.whatever_they_honored_here_i_ve"), Loc.S("architect.shrines_are_rarely_built_for_those") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_symbol_of_values_perhaps_once"), Loc.S("architect.this_shrine_speaks_to_the_will"), Loc.S("architect.even_without_leadership_some_still_find") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_shrine_must_ve_meant_something"), Loc.S("architect.places_like_this_last_longer_than"), Loc.S("architect.silent_but_not_forgotten_that_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_hope_this_shrine_has_brought"), Loc.S("architect.places_like_this_are_meant_for"), Loc.S("architect.i_feel_a_sense_of_calm") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_shrine_breathes_it_hums_in"), Loc.S("architect.time_folds_here_each_stone_a"), Loc.S("architect.this_place_is_not_still_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.nice_and_peaceful_here"), Loc.S("architect.a_shrine_huh_looks_like_a"), Loc.S("architect.i_guess_some_folks_find_meaning") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.it_s_good_to_see_a"), Loc.S("architect.faith_like_this_helps_people_hold"), Loc.S("architect.i_think_this_shrine_gave_someone") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.if_shrines_fixed_anything_we_d"), Loc.S("architect.hope_doesn_t_change_reality"), Loc.S("architect.another_place_built_for_comfort_not") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.i_wonder_what_secrets_this_shrine"), Loc.S("architect.shrines_often_have_hidden_meanings_or"), Loc.S("architect.this_place_feels_significant") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.alright_it_s_a_shrine_let"), Loc.S("architect.this_isn_t_really_my_scene"), Loc.S("architect.i_don_t_see_how_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.i_hear_these_shrines_grant_blessings"), Loc.S("architect.a_place_like_this_must_have"), Loc.S("architect.even_in_hardship_faith_built_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_rituals_were_performed"), Loc.S("architect.the_architecture_of_this_shrine_is"), Loc.S("architect.studying_this_shrine_might_reveal_its") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_shrine_represents_people_striving_for"), Loc.S("architect.faith_like_this_can_bring_people"), Loc.S("architect.yearning_for_progress_at_least_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.quiet_places_like_this_make_me"), Loc.S("architect.it_s_peaceful_i_ll_give"), Loc.S("architect.not_exciting_but_i_can_appreciate") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.not_bad_craftsmanship_really"), Loc.S("architect.it_s_a_fine_shrine_not"), Loc.S("architect.i_ve_seen_bigger_but_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_place_feels_like_it_remembers"), Loc.S("architect.there_s_comfort_here_and_maybe"), Loc.S("architect.it_s_peaceful_but_not_without") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "enterlibrary":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_is_filled_with_knowledge"), Loc.S("architect.so_many_books_where_do_i"), Loc.S("architect.i_bet_there_s_a_lot") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.libraries_like_this_hold_invaluable_strategies"), Loc.S("architect.so_much_information_this_is_my"), Loc.S("architect.information_is_power_let_s_take") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_ll_be_impressed_if_i"), Loc.S("architect.i_hope_something_in_this_library"), Loc.S("architect.let_s_see_if_any_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_collection_of_wisdom_is_a"), Loc.S("architect.libraries_are_the_pillars_of_a"), Loc.S("architect.this_place_must_have_been_important") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.a_library_not_really_my_scene"), Loc.S("architect.books_don_t_win_battles_but"), Loc.S("architect.let_s_see_if_there_s_3") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.books_like_these_must_have_brought"), Loc.S("architect.a_library_is_a_sanctuary_of"), Loc.S("architect.this_place_feels_calm_let_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_books_are_awake_they_breathe"), Loc.S("architect.this_library_does_not_hold_words"), Loc.S("architect.the_ink_is_alive_the_pages") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.a_library_huh_might_as_well"), Loc.S("architect.books_aren_t_really_my_thing"), Loc.S("architect.let_s_hang_out_for_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_holds_so_many_ideas"), Loc.S("architect.there_s_potential_here_i_just"), Loc.S("architect.something_in_here_might_be_just") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.books_full_of_useless_knowledge_i"), Loc.S("architect.i_doubt_there_s_anything_here"), Loc.S("architect.another_monument_to_people_chasing_unattainable") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.books_like_these_could_hold_hidden"), Loc.S("architect.information_is_the_greatest_tool_let"), Loc.S("architect.this_library_might_have_secrets_waiting") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.not_really_my_style_but_maybe"), Loc.S("architect.if_there_s_anything_exciting_in"), Loc.S("architect.fine_let_s_check_it_out") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.i_don_t_see_these_too"), Loc.S("architect.where_do_i_begin"), Loc.S("architect.knowledge_is_power_though_i_wonder") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.a_treasure_trove_of_knowledge_i"), Loc.S("architect.books_like_these_are_invaluable_to"), Loc.S("architect.i_could_spend_a_lifetime_studying") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_library_is_proof_of_humanity"), Loc.S("architect.so_many_ideas_waiting_to_be"), Loc.S("architect.places_like_this_show_what_we") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.not_really_my_idea_of_fun"), Loc.S("architect.books_aren_t_my_thing_but"), Loc.S("architect.this_place_could_use_some_music") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.if_there_s_something_rare_here"), Loc.S("architect.let_s_see_what_stands_out"), Loc.S("architect.even_here_there_s_a_way") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.so_many_books_filled_with_forgotten"), Loc.S("architect.a_library_like_this_feels_lonely"), Loc.S("architect.all_this_knowledge_and_yet_so") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "entertavern":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_seems_lively"), Loc.S("architect.a_good_spot_to_rest_and_2"), Loc.S("architect.the_atmosphere_here_is_welcoming") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.taverns_are_good_places_to_gather"), Loc.S("architect.keep_your_ears_open_people_talk"), Loc.S("architect.a_tavern_like_this_can_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.let_s_see_if_anyone_here_2"), Loc.S("architect.these_places_usually_have_fun_people"), Loc.S("architect.i_wonder_if_anyone_will_recognize") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_tavern_is_the_heart_of"), Loc.S("architect.the_people_s_spirits_rise_in"), Loc.S("architect.this_place_reflects_the_strength_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.a_good_place_to_rest_before"), Loc.S("architect.taverns_like_this_are_great_for"), Loc.S("architect.a_drink_or_two_won_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.everyone_seems_happy_here_it_s"), Loc.S("architect.taverns_are_where_people_connect_and"), Loc.S("architect.a_lively_place_like_this_lifts") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_ale_is_woven_from_echoes"), Loc.S("architect.this_is_not_a_tavern_this"), Loc.S("architect.the_laughter_here_bends_the_fabric") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_is_my_kind_of_place"), Loc.S("architect.a_coffee_and_some_good_company"), Loc.S("architect.let_s_just_relax_and_enjoy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.a_tavern_is_always_full_of"), Loc.S("architect.this_place_is_so_lively_it"), Loc.S("architect.good_times_are_sure_to_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.just_another_tavern_full_of_false"), Loc.S("architect.i_wonder_how_long_the_laughter"), Loc.S("architect.places_like_this_are_all_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.taverns_are_great_for_overhearing_useful"), Loc.S("architect.let_s_see_if_anyone_here_3"), Loc.S("architect.i_wonder_what_secrets_this_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_place_better_not_start_any"), Loc.S("architect.taverns_like_this_always_have_someone"), Loc.S("architect.let_s_grab_a_drink_and") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.taverns_are_good_for_gathering_supplies"), Loc.S("architect.the_atmosphere_here_is_rather_lovely"), Loc.S("architect.even_survivalists_need_a_warm_place") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_local_customs_are"), Loc.S("architect.taverns_like_this_reflect_the_culture"), Loc.S("architect.i_could_learn_much_about_people") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.taverns_show_how_people_come_together"), Loc.S("architect.this_place_is_alive_with_possibility"), Loc.S("architect.a_tavern_like_this_reflects_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.now_this_is_my_kind_of_2"), Loc.S("architect.taverns_like_this_are_made_for"), Loc.S("architect.i_m_going_to_have_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.some_of_these_have_games"), Loc.S("architect.nothing_like_a_good_bar_fight"), Loc.S("architect.let_s_leave_a_mark_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.taverns_are_always_so_full_of"), Loc.S("architect.i_wonder_how_many_people_here"), Loc.S("architect.even_in_places_like_this_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "enterforge":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_heat_in_here_is_intense"), Loc.S("architect.you_can_almost_feel_the_work"), Loc.S("architect.this_place_hums_with_craft_and") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_forge_supports_every_effort_not"), Loc.S("architect.the_right_tools_here_could_change"), Loc.S("architect.craftsmanship_is_just_another_form_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.i_ll_be_surprised_if_anything"), Loc.S("architect.let_s_hope_their_work_is"), Loc.S("architect.at_least_they_tried_to_build") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_forge_is_part_of_what"), Loc.S("architect.without_places_like_this_no_society"), Loc.S("architect.labor_here_serves_more_than_war") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.forged_gear_is_only_as_good"), Loc.S("architect.let_s_see_if_they_make"), Loc.S("architect.i_ve_seen_plenty_of_forges") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.you_can_tell_a_lot_about"), Loc.S("architect.this_forge_feels_honest_built_for"), Loc.S("architect.i_hope_what_s_made_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_forge_remembers_the_flame_whispers"), Loc.S("architect.each_ember_here_carries_a_purpose"), Loc.S("architect.the_tools_dream_of_their_future") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.looks_like_a_lot_of_effort"), Loc.S("architect.as_long_as_someone_else_handles"), Loc.S("architect.i_ll_just_watch_the_sparks") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_place_is_full_of_creative"), Loc.S("architect.what_s_built_here_could_change"), Loc.S("architect.every_tool_made_here_starts_with") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.all_this_work_and_half_of"), Loc.S("architect.people_shape_tools_then_use_them"), Loc.S("architect.smells_like_desperation_and_rusted_ambition") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.with_the_right_leverage_a_forge"), Loc.S("architect.what_s_made_here_could_be"), Loc.S("architect.let_s_see_who_s_making") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.all_this_heat_feels_like_home"), Loc.S("architect.as_long_as_something_gets_made"), Loc.S("architect.let_s_see_what_s_cooking") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.a_forge_means_tools_and_tools"), Loc.S("architect.this_is_the_kind_of_place"), Loc.S("architect.lets_see_what_they_can_make") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_is_where_materials_meet_method"), Loc.S("architect.i_d_love_to_observe_their"), Loc.S("architect.every_hammer_strike_here_shapes_more") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.there_s_beauty_in_turning_raw"), Loc.S("architect.this_forge_is_proof_of_what"), Loc.S("architect.craft_like_this_is_what_builds") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.hot_loud_and_smells_like_work"), Loc.S("architect.i_ll_take_the_finished_product"), Loc.S("architect.i_respect_the_effort_just_don") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.impressive_work_honestly"), Loc.S("architect.its_hot_in_here"), Loc.S("architect.what_to_create_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.a_forge_is_where_dreams_take"), Loc.S("architect.you_can_feel_the_weight_of"), Loc.S("architect.it_s_a_place_for_making") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;



                    case "entermarket":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_market_s_full_of_activity"), Loc.S("architect.so_much_to_see_and_buy"), Loc.S("architect.a_bustling_place_for_trade_and") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.markets_like_this_are_hubs_for"), Loc.S("architect.let_s_see_if_theres_aaything"), Loc.S("architect.commerce_fuels_strategy_let_s_make") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.hopefully_this_market_offers_something_that"), Loc.S("architect.maybe_some_of_it_could_be"), Loc.S("architect.let_s_see_if_anything_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_thriving_market_is_the_sign"), Loc.S("architect.this_place_reflects_the_strength_of_2"), Loc.S("architect.commerce_like_this_keeps_a_civilization") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.markets_like_this_are_good_for"), Loc.S("architect.could_find_something_useful_for_the"), Loc.S("architect.let_s_stock_up_and_move") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.markets_bring_people_together_it_s"), Loc.S("architect.so_many_things_here_could_help"), Loc.S("architect.let_s_see_if_there_s_4") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_stars_guided_me_to_this"), Loc.S("architect.i_wonder_if_the_merchants_here"), Loc.S("architect.the_market_hums_with_the_energy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.markets_are_always_fun_to_stroll"), Loc.S("architect.take_it_easy_and_see_what"), Loc.S("architect.no_rush_this_place_has_plenty") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.markets_like_this_are_full_of"), Loc.S("architect.there_s_so_much_to_discover"), Loc.S("architect.let_s_see_what_treasures_lie") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.another_market_full_of_overpriced_junk"), Loc.S("architect.is_anything_here_worth_the_time"), Loc.S("architect.commerce_always_feels_so_hollow_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.markets_are_perfect_for_making_deals"), Loc.S("architect.might_have_a_bargain_or_two"), Loc.S("architect.this_place_is_full_of_opportunities") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.markets_are_always_so_noisy"), Loc.S("architect.i_don_t_have_the_patience"), Loc.S("architect.let_s_grab_what_i_need") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.markets_are_great_for_restocking_essentials"), Loc.S("architect.need_to_find_supplies_to_keep"), Loc.S("architect.this_place_might_have_just_what") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_unique_goods_or"), Loc.S("architect.markets_like_this_reflect_the_culture"), Loc.S("architect.so_much_to_observe_and_study") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.markets_show_the_power_of_collaboration"), Loc.S("architect.this_place_is_a_testament_to"), Loc.S("architect.a_thriving_market_is_a_symbol") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.theres_a_lot_to_choose_from"), Loc.S("architect.theres_some_nifty_stuff_here"), Loc.S("architect.might_be_something_nice_here") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.let_s_see_if_this_market"), Loc.S("architect.economics_is_quite_the_intricate_game"), Loc.S("architect.this_place_is_bustling") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.markets_always_so_fleeting_and_transient"), Loc.S("architect.all_these_goods_yet_they_don"), Loc.S("architect.this_place_feels_more_like_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "enteroutpost":
                    case "enterfort":
                    case "enterbastion":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_feels_dangerous"), Loc.S("architect.it_s_clear_someone_doesn_t"), Loc.S("architect.a_fortress_like_this_spells_trouble") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.structures_like_this_are_perfect_for"), Loc.S("architect.scout_the_area_and_plan_accordingly"), Loc.S("architect.this_fort_is_likely_crawling_with") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.whoever_controls_this_place_will_regret"), Loc.S("architect.a_fortress_like_this_couldn_t"), Loc.S("architect.they_should_have_stayed_in_exile") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_place_reeks_of_rebellion_and"), Loc.S("architect.an_outlaw_fortress_such_defiance_must"), Loc.S("architect.no_ruler_should_tolerate_the_presence") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_is_enemy_territory_tread_carefully"), Loc.S("architect.structures_like_this_are_often_heavily"), Loc.S("architect.let_s_be_ready_for_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_place_feels_like_it_s_3"), Loc.S("architect.i_hope_no_one_s_been"), Loc.S("architect.be_careful_this_fortress_doesn_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_stone_is_old_but_the"), Loc.S("architect.it_breathes_between_the_cracks_quietly"), Loc.S("architect.i_walked_in_and_the_corridors") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_place_looks_like_more_trouble"), Loc.S("architect.i_don_t_think_i_m"), Loc.S("architect.let_s_keep_it_quick_and") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.even_a_place_like_this_could"), Loc.S("architect.let_s_hope_this_fortress_isn"), Loc.S("architect.maybe_i_ll_find_something_useful") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.a_place_like_this_only_exists"), Loc.S("architect.i_doubt_anything_good_ever_comes"), Loc.S("architect.places_like_this_don_t_get") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_fortress_like_this_has_to"), Loc.S("architect.let_s_see_how_this_place_2"), Loc.S("architect.outlaws_or_not_they_won_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.if_someone_s_itching_for_a"), Loc.S("architect.looks_like_a_good_place_for"), Loc.S("architect.outlaws_ugh") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.i_ll_need_to_be_resourceful"), Loc.S("architect.fortresses_like_this_are_dangerous_but"), Loc.S("architect.find_what_is_needed_and_get") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_kind_of_technology"), Loc.S("architect.fortresses_like_this_often_reveal_fascinating"), Loc.S("architect.this_place_could_be_a_treasure") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.a_fortress_like_this_shows_how"), Loc.S("architect.we_should_strive_to_build_a"), Loc.S("architect.this_place_is_a_stark_reminder") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.not_my_usual_kind_of_scene"), Loc.S("architect.if_i_find_something_shiny_or"), Loc.S("architect.this_place_could_surprise_me_or") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.let_s_show_who_s_really"), Loc.S("architect.this_fortress_won_t_stand_a"), Loc.S("architect.let_s_see_if_these_outlaws") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.places_like_this_are_filled_with"), Loc.S("architect.this_fortress_feels_like_a_monument"), Loc.S("architect.i_can_t_help_but_wonder") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "enterfortress":
                    case "entertower":
                    case "enterkeep":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_gives_me_the_chills"), Loc.S("architect.stay_focused"), Loc.S("architect.something_about_this_keep_doesn_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_building_like_this_could_hide"), Loc.S("architect.be_prepared_for_whatever_lies_ahead"), Loc.S("architect.scout_the_area_carefully_before_moving") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.how_bad_can_it_be"), Loc.S("architect.alright_whos_hiding_here"), Loc.S("architect.let_s_make_this_quick") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_keep_feels_like_a_den"), Loc.S("architect.order_must_be_restored_here"), Loc.S("architect.a_structure_like_this_belongs_under") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.stay_vigilant_keeps_like_this_are"), Loc.S("architect.walking_into_potential_danger_keep_sharp"), Loc.S("architect.this_could_be_a_fortified_stronghold") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_don_t_like_the_feeling"), Loc.S("architect.let_s_be_careful_this_place"), Loc.S("architect.a_place_like_this_could_hide_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_limitless_sky_sees_this_place"), Loc.S("architect.i_feel_lost_in_this_limitless"), Loc.S("architect.i_sense_dark_whispers_coming_from") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_place_looks_foreboding"), Loc.S("architect.let_s_just_get_in_and"), Loc.S("architect.i_m_not_worried_it_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.it_l_be_fine"), Loc.S("architect.every_challenge_makes_me_stronger"), Loc.S("architect.a_way_through_this_structure_will") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.keeps_like_this_are_always_bad"), Loc.S("architect.i_d_bet_anything_this_place"), Loc.S("architect.this_keep_is_out_to_get") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.let_s_see_what_secrets_this"), Loc.S("architect.there_s_always_a_way_through"), Loc.S("architect.keeps_like_this_often_have_vulnerabilities") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.whatever_s_inside_can_t_be"), Loc.S("architect.this_structure_doesn_t_intimidate_me"), Loc.S("architect.i_m_ready_for_whatever_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.places_like_this_test_your_will"), Loc.S("architect.let_s_stay_cautious_and_get"), Loc.S("architect.a_structure_like_this_is_dangerous") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.i_wonder_what_stories_this_place"), Loc.S("architect.the_design_here_could_reveal_something"), Loc.S("architect.odd_choice_of_design") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_building_reminds_me_why_i"), Loc.S("architect.i_dream_this_place_will_one"), Loc.S("architect.structures_like_this_can_symbolize_either") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_place_is_too_dark_for"), Loc.S("architect.i_d_rather_be_anywhere_else"), Loc.S("architect.let_s_hurry_up_i_m") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.what_is_happening_here"), Loc.S("architect.i_m_ready_to_prove_myself"), Loc.S("architect.this_keep_is_just_another_challenge") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_building_feels_heavy_with_sorrow"), Loc.S("architect.i_can_t_help_but_think"), Loc.S("architect.places_like_this_are_reminders_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "entermonument":
                    case "enterstronghold":
                    case "entersanctum":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.this_place_is_drenched_in_danger"), Loc.S("architect.be_ready_for_anything"), Loc.S("architect.the_air_here_feels_heavy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.proceed_with_extreme_caution"), Loc.S("architect.places_like_this_demand_careful_strategy"), Loc.S("architect.even_i_don_t_know_what") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.let_s_see_if_this_place_5"), Loc.S("architect.i_m_not_afraid_of_whatever"), Loc.S("architect.this_monument_of_terror_won_t") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_place_is_a_stronghold_of"), Loc.S("architect.such_oppressive_structures_are_an_affront"), Loc.S("architect.this_sanctum_reeks_of_defiance_against") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.stay_focused_we_don_t_know"), Loc.S("architect.this_is_hostile_territory_be_ready"), Loc.S("architect.its_dark") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_can_t_shake_the_feeling"), Loc.S("architect.don_t_get_lost_this_place"), Loc.S("architect.this_place_is_suffocating_be_careful") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_archaic_balance_is_not_as"), Loc.S("architect.this_structure_defies_the_balance_of"), Loc.S("architect.the_limitless_sky_is_limited_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.yeah_this_place_doesn_t_feel"), Loc.S("architect.i_d_rather_not_stick_around"), Loc.S("architect.let_s_just_get_through_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.stay_focused_there_must_be_a"), Loc.S("architect.even_in_a_place_like_this"), Loc.S("architect.keep_your_spirit_up") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.this_place_is_designed_to_kill"), Loc.S("architect.i_m_sure_nothing_good_will"), Loc.S("architect.places_like_this_always_end_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.what_fun_will_this_place_hold"), Loc.S("architect.this_place_is_dangerous_but_that"), Loc.S("architect.can_t_be_too_much_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.whatever_s_in_here_better_be"), Loc.S("architect.what_will_this_one_be"), Loc.S("architect.i_ll_deal_with_it_personally") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.seems_like_a_death_trap_keep"), Loc.S("architect.nothing_can_t_be_overcome"), Loc.S("architect.danger_or_not_i_ll_make") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.this_place_feels_like_it_holds"), Loc.S("architect.i_wonder_what_history_or_purpose"), Loc.S("architect.even_in_danger_there_s_knowledge") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.no_place_for_this_in_my"), Loc.S("architect.this_monument_is_a_symbol_of"), Loc.S("architect.even_in_the_darkest_places_there") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_place_is_way_too_grim"), Loc.S("architect.let_s_get_out_of_here"), Loc.S("architect.i_d_rather_be_anywhere_but") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.this_place_thinks_it_can_intimidate"), Loc.S("architect.no_challenge_here_cannot_be_overcame"), Loc.S("architect.no_structure_is_invincible") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_place_feels_like_a_graveyard"), Loc.S("architect.it_s_hard_not_to_feel"), Loc.S("architect.places_like_this_are_why_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "useshadow":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_shadows_bend_to_my_will"), Loc.S("architect.darkness_moves_in_ways_unseen"), Loc.S("architect.i_become_one_with_the_shadows") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.the_shadows_create_the_perfect_cover"), Loc.S("architect.hidden_paths_emerge_through_the_dark"), Loc.S("architect.darkness_provides_the_advantage") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_shadows_obey_me"), Loc.S("architect.my_mastery_extends_to_the_unseen"), Loc.S("architect.none_wield_the_dark_with_as") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.even_the_shadows_understand_authority"), Loc.S("architect.the_shadows_serve_my_reign"), Loc.S("architect.even_the_night_bends_to_authority") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.shadows_hide_us_and_strike_with"), Loc.S("architect.the_dark_is_a_battlefield_of"), Loc.S("architect.moving_unseen_through_the_cover_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.shadows_protect_from_prying_eyes"), Loc.S("architect.the_dark_offers_safety_in_troubled"), Loc.S("architect.i_shield_myself_within_the_quiet") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_whispers_of_the_shadows_guide"), Loc.S("architect.i_am_cloaked_in_the_will"), Loc.S("architect.the_dark_embraces_me_as_its") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.shadows_are_useful_for_staying_out"), Loc.S("architect.i_ll_just_blend_in_and"), Loc.S("architect.the_dark_has_its_perks") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.the_shadows_are_allies_if_you"), Loc.S("architect.even_the_dark_has_its_purpose"), Loc.S("architect.this_feels_like_a_step_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.nothing_good_comes_from_the_shadows"), Loc.S("architect.this_feels_like_trouble_waiting_to"), Loc.S("architect.the_dark_hides_too_many_secrets") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.shadows_are_the_perfect_tools_for"), Loc.S("architect.i_ll_use_the_dark_to"), Loc.S("architect.the_unseen_holds_endless_potential") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_the_shadows_come_i_m"), Loc.S("architect.darkness_doesn_t_scare_me"), Loc.S("architect.behold_the_power_of_the_unseen") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.the_shadows_keep_me_safe_if"), Loc.S("architect.darkness_can_be_an_ally_in"), Loc.S("architect.move_carefully_the_dark_can_hide") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.fascinating_how_shadows_shift_with_intention"), Loc.S("architect.the_manipulation_of_darkness_warrants_further"), Loc.S("architect.there_s_much_to_learn_from") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.even_the_shadows_can_serve_a"), Loc.S("architect.darkness_complements_the_light_in_perfect"), Loc.S("architect.this_is_a_step_toward_understanding") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.the_dark_has_its_own_beauty"), Loc.S("architect.this_feels_like_indulging_in_a"), Loc.S("architect.shadows_make_everything_more_mysterious") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.the_shadows_can_be_mastered"), Loc.S("architect.no_one_can_rival_my_control"), Loc.S("architect.the_dark_is_my_edge_over") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.the_shadows_remind_me_of_things"), Loc.S("architect.there_s_something_sorrowful_about_the"), Loc.S("architect.the_dark_feels_heavy_with_forgotten") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "uselife":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_energy_flows_into_the_living"), Loc.S("architect.life_bends_to_my_will"), Loc.S("architect.power_surges_through_creation") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.this_energy_enhances_my_strength"), Loc.S("architect.life_itself_can_be_a_strategic"), Loc.S("architect.the_manipulation_of_creatures_is_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_life_yields_to_my_command"), Loc.S("architect.i_control_the_very_essence_of"), Loc.S("architect.you_stand_in_the_presence_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.life_flourishes_under_proper_rule"), Loc.S("architect.order_brings_vitality_to_all_things"), Loc.S("architect.the_energy_of_life_serves_its") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.life_energy_strengthens_us"), Loc.S("architect.harnessing_life_ensures_survival"), Loc.S("architect.vitality_is_the_key_to_enduring") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.life_energy_heals_and_protects"), Loc.S("architect.this_power_is_meant_to_nurture"), Loc.S("architect.the_essence_of_life_must_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_whispers_of_life_guide_my"), Loc.S("architect.the_enhancement_the_living_bends_fragments"), Loc.S("architect.life_energy_hums_with_cosmic_intent") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.life_energy_is_soothing_it_feels"), Loc.S("architect.this_is_simple_natural_power"), Loc.S("architect.let_s_not_overthink_it_just") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.life_energy_brings_hope_to_everything"), Loc.S("architect.this_is_a_gift_of_vitality"), Loc.S("architect.the_power_of_life_always_brings") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.life_energy_won_t_fix_everything"), Loc.S("architect.this_feels_like_a_temporary_solution"), Loc.S("architect.nothing_lasts_forever_not_even_life") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.life_energy_can_be_a_powerful"), Loc.S("architect.this_power_is_really_something"), Loc.S("architect.the_manipulation_of_life_is_as") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.this_energy_feels_unstoppable_it_s"), Loc.S("architect.life_energy_is_raw_power_i"), Loc.S("architect.let_s_see_what_this_energy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.life_energy_keeps_me_going_when"), Loc.S("architect.this_is_the_essence_of_survival"), Loc.S("architect.harnessing_life_is_the_key_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_properties_of_life_energy_are"), Loc.S("architect.this_is_a_perfect_example_of"), Loc.S("architect.i_must_document_the_effects_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.life_energy_represents_growth_and_progress"), Loc.S("architect.this_is_a_step_toward_a_2"), Loc.S("architect.the_essence_of_life_must_be_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_energy_feels_amazing_it_s"), Loc.S("architect.life_energy_is_pure_indulgence"), Loc.S("architect.this_is_the_kind_of_power") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.with_life_energy_i_can_t"), Loc.S("architect.this_power_gives_me_the_edge"), Loc.S("architect.life_energy_fuels_my_drive_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.life_energy_feels_fleeting_like_all"), Loc.S("architect.even_the_power_of_life_can"), Loc.S("architect.there_s_a_sadness_in_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usedeath":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.death_answers_my_call"), Loc.S("architect.the_energy_of_the_end_bends"), Loc.S("architect.i_wield_the_power_that_ends") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.even_death_can_be_a_tool"), Loc.S("architect.this_power_disrupts_and_dismantles_with"), Loc.S("architect.death_itself_becomes_a_calculated_advantage") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_death_bows_to_my_superiority"), Loc.S("architect.i_hold_the_reins_to_life"), Loc.S("architect.even_death_obeys_with_my_whisper") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.death_enforces_the_law_of_all"), Loc.S("architect.even_in_death_there_is_order"), Loc.S("architect.i_command_the_final_justice_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.death_is_a_weapon_like_any"), Loc.S("architect.this_power_turns_the_tide_in"), Loc.S("architect.even_the_reaper_fights_for_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_power_is_a_grim_necessity"), Loc.S("architect.i_take_no_pleasure_in_wielding"), Loc.S("architect.may_this_energy_protect_those_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_shadows_of_death_whisper_their"), Loc.S("architect.the_cosmos_can_grant_what_i"), Loc.S("architect.i_walk_the_line_between_life") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.death_is_just_another_part_of"), Loc.S("architect.i_ll_use_this_power_and"), Loc.S("architect.no_need_to_overthink_it_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.even_in_death_there_is_purpose"), Loc.S("architect.this_power_can_bring_about_renewal"), Loc.S("architect.death_is_but_a_step_toward") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.death_is_the_only_certainty"), Loc.S("architect.this_power_only_serves_to_remind"), Loc.S("architect.everything_ends_not_anymore") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.death_is_a_tool_for_the"), Loc.S("architect.with_this_power_the_end_becomes"), Loc.S("architect.let_s_see_how_this_energy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_s_see_them_face_the"), Loc.S("architect.this_energy_is_raw_destruction"), Loc.S("architect.behold_the_true_meaning_of_fear") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.death_is_a_part_of_survival"), Loc.S("architect.death_ensures_life"), Loc.S("architect.even_death_can_be_turned_into") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_properties_of_death_energy_are"), Loc.S("architect.i_must_study_the_effects_of"), Loc.S("architect.this_manipulation_has_implications_far_beyond") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.even_death_can_pave_the_way"), Loc.S("architect.this_power_displays_balance"), Loc.S("architect.i_wield_this_energy_to_create") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_power_feels_intoxicating"), Loc.S("architect.even_death_has_its_allure"), Loc.S("architect.there_s_a_dark_thrill_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.i_ll_use_even_death_to"), Loc.S("architect.this_power_gives_me_an_undeniable"), Loc.S("architect.nothing_can_stand_in_my_way") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.this_energy_feels_like_the_weight"), Loc.S("architect.even_in_power_this_reminds_me"), Loc.S("architect.the_end_is_always_present_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usestars":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_stars_align_to_grant_me"), Loc.S("architect.starlight_bends_to_my_will"), Loc.S("architect.the_energy_of_the_cosmos_flows") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.the_stars_provide_strategic_clarity"), Loc.S("architect.this_cosmic_energy_enhances_my_plans"), Loc.S("architect.i_ll_use_the_stars_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.the_stars_knew_i_d_arrive"), Loc.S("architect.not_everyone_can_handle_power_like"), Loc.S("architect.looks_like_the_cosmos_made_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.the_stars_themselves_recognize_true_authority"), Loc.S("architect.this_is_the_power_of_the"), Loc.S("architect.the_cosmos_serves_its_rightful_sovereign") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.starlight_illuminates_the_battlefield"), Loc.S("architect.this_energy_strengthens_my_resolve"), Loc.S("architect.the_stars_lead_towards_victory") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.the_stars_breathe_through_me"), Loc.S("architect.this_energy_feels_nurturing_and_warm"), Loc.S("architect.i_ll_use_this_power_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_stars_whisper_their_secrets_to"), Loc.S("architect.this_energy_was_foretold_by_the"), Loc.S("architect.i_am_one_with_the_heavens") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.the_stars_just_do_their_thing"), Loc.S("architect.this_cosmic_energy_feels_familiar_enough"), Loc.S("architect.it_s_nice_to_have_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.the_stars_shine_hope_into_everything"), Loc.S("architect.this_energy_reminds_me_that_i"), Loc.S("architect.the_cosmos_always_provides_a_light") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.the_stars_might_be_shining_but"), Loc.S("architect.cosmic_energy_feels_distant_and_indifferent"), Loc.S("architect.even_the_heavens_don_t_change") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.the_stars_are_a_powerful_tool"), Loc.S("architect.cosmic_energy_has_potential_for_clever"), Loc.S("architect.let_s_see_how_the_heavens") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.let_the_stars_bring_the_heat"), Loc.S("architect.this_energy_feels_unstoppable"), Loc.S("architect.the_cosmos_is_a_force_and") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.the_stars_guide_through_the_night"), Loc.S("architect.cosmic_energy_ensures_the_way_is"), Loc.S("architect.even_in_the_wilderness_the_stars") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_mechanics_of_starlight_are_fascinating"), Loc.S("architect.i_wonder_what_properties_this_energy"), Loc.S("architect.cosmic_manipulation_is_a_marvel_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.the_stars_remind_of_endless_possibilities"), Loc.S("architect.this_energy_feels_like_a_step"), Loc.S("architect.starlight_symbolizes_progress_and_hope") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.the_stars_make_everything_feel_so"), Loc.S("architect.this_energy_is_like_indulging_in"), Loc.S("architect.i_could_get_used_to_wielding") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.to_wield_cosmic_power"), Loc.S("architect.the_stars_are_just_another_tool"), Loc.S("architect.this_merely_adds_to_my_radiance") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.the_stars_feel_distant_like_a"), Loc.S("architect.even_the_heavens_can_t_dispel"), Loc.S("architect.starlight_is_beautiful_but_it_feels") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "useheat":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_heat_obeys_my_command"), Loc.S("architect.energy_burns_brighter_within_me"), Loc.S("architect.feel_the_raw_power_of_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.heat_is_a_weapon_and_a"), Loc.S("architect.controlled_fire_can_turn_the_tide"), Loc.S("architect.let_s_see_how_they_handle_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.only_i_can_wield_heat_with"), Loc.S("architect.i_am_the_master_of_flame"), Loc.S("architect.i_think_i_m_a_bit") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.the_heat_radiates_the_power_of"), Loc.S("architect.even_the_flames_recognize_authority"), Loc.S("architect.let_this_fire_cleanse_and_assert") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_heat_will_drive_back_the"), Loc.S("architect.the_flames_forge_strength_in_battle"), Loc.S("architect.controlled_fire_supports_the_mission") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.the_warmth_of_this_energy_protects"), Loc.S("architect.fire_can_be_destructive_but_also"), Loc.S("architect.this_heat_will_shield_those_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_flames_speak_their_secrets_to"), Loc.S("architect.the_limitless_suns_ignite_my_path"), Loc.S("architect.the_core_of_the_universe_refracts") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_heat_feels_nice_and_useful"), Loc.S("architect.fire_s_handy_for_getting_things"), Loc.S("architect.let_s_not_burn_out_though") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.the_warmth_of_fire_brings_hope"), Loc.S("architect.this_energy_fuels_progress"), Loc.S("architect.even_the_smallest_spark_can_ignite") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.fire_consumes_everything_in_its_path"), Loc.S("architect.let_s_hope_this_doesn_t_3"), Loc.S("architect.heat_is_just_another_force_that") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.the_flames_are_tools_for_clever"), Loc.S("architect.fire_can_illuminate_opportunities"), Loc.S("architect.let_s_see_how_they_handle_3") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.feel_the_burn"), Loc.S("architect.this_fire_is_unstoppable_just_like"), Loc.S("architect.i_ll_turn_up_the_heat") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.fire_sustains_the_soul"), Loc.S("architect.this_heat_will_keep_me_going"), Loc.S("architect.controlled_energy_like_this_is_essential") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_properties_of_heat_are_fascinating"), Loc.S("architect.thermodynamics_at_work_marvelous"), Loc.S("architect.i_must_analyze_the_behavior_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.fire_symbolizes_transformation_and_progress"), Loc.S("architect.this_energy_will_light_the_way"), Loc.S("architect.heat_brings_renewal_through_destruction") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_heat_feels_incredible_pure_energy"), Loc.S("architect.fire_like_this_is_a_thrill"), Loc.S("architect.nothing_beats_the_rush_of_controlling") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.let_s_see_who_can_handle"), Loc.S("architect.this_fire_gives_me_the_edge"), Loc.S("architect.no_one_can_outmatch_my_control") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.the_heat_feels_consuming_almost_overwhelming"), Loc.S("architect.fire_always_reminds_me_of_what"), Loc.S("architect.even_flames_carry_a_sense_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usebody":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.my_body_becomes_a_weapon_of"), Loc.S("architect.i_channel_energy_into_my_strikes"), Loc.S("architect.this_power_flows_through_me_enhancing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.energy_precision_strengthens_every_strike"), Loc.S("architect.channeling_this_power_makes_every_move"), Loc.S("architect.even_bodily_energy_can_be_strategically") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_my_body_radiates_unmatched_power"), Loc.S("architect.witness_the_strength_of_my_energy"), Loc.S("architect.this_energy_can_be_a_bit") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_energy_exemplifies_the_strength_of"), Loc.S("architect.even_my_strikes_uphold_the_law"), Loc.S("architect.my_body_channels_the_authority_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.energy_enhances_every_attack_with_precision"), Loc.S("architect.my_body_becomes_a_weapon_for"), Loc.S("architect.this_power_ensures_i_remain_battle") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_power_helps_me_protect_those"), Loc.S("architect.make_every_move_with_someone_in"), Loc.S("architect.energy_flows_into_every_move_ensuring") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_energy_within_guides_my_every"), Loc.S("architect.force_of_will_channels_its_strength"), Loc.S("architect.flow_as_all_things_flow") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_energy_makes_everything_feel_easier"), Loc.S("architect.let_s_keep_it_simple_just"), Loc.S("architect.no_need_to_overthink_it_just") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_power_feels_like_a_gift"), Loc.S("architect.energy_like_this_brings_out_the"), Loc.S("architect.with_this_strength_anything_feels_possible") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.energy_doesn_t_change_the_fact"), Loc.S("architect.this_power_will_fade_eventually_like"), Loc.S("architect.it_s_useful_for_now_but") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.energy_like_this_opens_up_new"), Loc.S("architect.let_s_use_this_power_to"), Loc.S("architect.every_move_becomes_a_calculated_advantage") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.feel_the_power_in_every_strike"), Loc.S("architect.i_m_unstoppable_with_this_energy"), Loc.S("architect.let_s_see_them_handle_this_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_energy_keeps_me_fighting"), Loc.S("architect.every_strike_ensures_survival"), Loc.S("architect.this_power_is_essential_for_staying") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_dynamics_of_bodily_energy_are"), Loc.S("architect.this_is_an_extraordinary_application_of"), Loc.S("architect.this_amplification_warrants_further_analysis") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_energy_shows_how_we_can"), Loc.S("architect.strength_like_this_can_build_a"), Loc.S("architect.every_strike_feels_like_progress_in") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_energy_feels_incredible_i_love"), Loc.S("architect.every_strike_is_a_thrill"), Loc.S("architect.the_power_can_be_purely_felt") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.with_this_energy_i_ll_crush"), Loc.S("architect.no_one_can_match_my_strength"), Loc.S("architect.every_strike_puts_me_closer_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.even_with_this_power_it_feels"), Loc.S("architect.this_energy_only_reminds_me_of"), Loc.S("architect.every_strike_feels_heavy_with_sorrow") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usereality":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.reality_bends_at_my_will"), Loc.S("architect.i_reshape_the_world_as_i"), Loc.S("architect.this_power_warps_everything_around_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.changing_reality_grants_a_significant_edge"), Loc.S("architect.i_ll_use_this_to_disrupt"), Loc.S("architect.the_battlefield_is_mine_to_reshape") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.reality_itself_yields_to_my_superiority"), Loc.S("architect.i_bend_existence_to_my_desires"), Loc.S("architect.only_i_can_command_such_power") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.order_is_restored_as_i_rewrite"), Loc.S("architect.the_world_must_bow_to_the"), Loc.S("architect.this_power_enforces_the_balance_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.reality_shifts_to_my_will"), Loc.S("architect.this_power_turns_the_tide_of"), Loc.S("architect.even_the_world_itself_fights_for") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_ll_reshape_reality_to_protect"), Loc.S("architect.this_power_helps_keep_everyone_safe"), Loc.S("architect.the_world_bends_but_my_care") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.self_guides_my_hand_as_i"), Loc.S("architect.reality_whispers_secrets_only_i_can"), Loc.S("architect.i_align_the_cosmos_to_bend") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.reality_changes_but_i_ll_stay"), Loc.S("architect.this_is_pretty_handy_honestly"), Loc.S("architect.let_s_not_overdo_it_just") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_power_shows_what_s_possible"), Loc.S("architect.i_ll_reshape_reality_into_something"), Loc.S("architect.this_energy_feels_like_hope_made") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.changing_reality_doesn_t_change_its"), Loc.S("architect.the_world_bends_but_it_s"), Loc.S("architect.this_is_just_another_tool_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.reality_is_a_tool_for_those"), Loc.S("architect.i_ll_reshape_the_world_to"), Loc.S("architect.let_s_see_how_they_handle_4") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.i_ll_tear_reality_apart_if"), Loc.S("architect.this_power_feels_unstoppable"), Loc.S("architect.let_s_see_them_handle_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.the_world_bends_to_ensure_i"), Loc.S("architect.reality_shifts_but_survival_remains_constant"), Loc.S("architect.this_power_is_just_another_tool") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.reality_s_laws_are_fascinating_to"), Loc.S("architect.this_power_defies_conventional_understanding"), Loc.S("architect.i_must_study_the_effects_of_2") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_power_lets_me_reshape_the"), Loc.S("architect.reality_bends_but_my_vision_for"), Loc.S("architect.i_ll_use_this_to_create") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.changing_reality_feels_exhilarating"), Loc.S("architect.this_power_is_pure_indulgence"), Loc.S("architect.reality_bends_to_make_life_more") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.even_reality_can_t_hold_me"), Loc.S("architect.i_ll_reshape_the_world_to_2"), Loc.S("architect.this_power_puts_me_leagues_ahead") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.even_with_this_power_the_world"), Loc.S("architect.changing_reality_doesn_t_fix_the"), Loc.S("architect.this_energy_is_amazing_but_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "uselight":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.light_bends_to_my_will"), Loc.S("architect.i_channel_brilliance_into_power"), Loc.S("architect.the_energy_of_light_illuminates_my") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.light_creates_opportunities_in_the_darkness"), Loc.S("architect.this_energy_reveals_new_paths"), Loc.S("architect.the_brilliance_of_light_becomes_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.only_i_can_wield_light_with"), Loc.S("architect.even_light_itself_recognizes_my_superiority"), Loc.S("architect.witness_the_brilliance_of_my_unparalleled") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.this_light_symbolizes_the_clarity_of"), Loc.S("architect.the_brilliance_of_order_shines_through"), Loc.S("architect.even_the_radiance_of_light_serves") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.this_light_guides_through_battle"), Loc.S("architect.the_brilliance_of_light_strengthens_resolve"), Loc.S("architect.even_the_darkest_paths_are_illuminated") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.this_light_will_guide_me"), Loc.S("architect.the_energy_of_light_feels_warm"), Loc.S("architect.i_ll_use_this_brilliance_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_light_hums_with_ancient_whispers"), Loc.S("architect.this_brilliance_feels_like_the_will"), Loc.S("architect.energy_itself_fuels_this_radiant_energy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.this_light_is_pretty_handy"), Loc.S("architect.i_ll_just_let_it_flow"), Loc.S("architect.it_s_nice_to_have_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.this_light_reminds_me_there_s"), Loc.S("architect.the_brilliance_of_this_energy_feels"), Loc.S("architect.even_the_darkest_places_can_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.light_s_just_another_energy_don"), Loc.S("architect.this_brilliance_fades_like_everything_else"), Loc.S("architect.even_light_doesn_t_fix_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.light_can_be_a_weapon_for"), Loc.S("architect.this_brilliance_creates_opportunities_to_exploit"), Loc.S("architect.let_s_see_how_this_radiance") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.feel_the_burn_of_this_light"), Loc.S("architect.this_brilliance_is_unstoppable"), Loc.S("architect.i_ll_shine_brighter_than_anyone") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.this_light_guides_to_safety"), Loc.S("architect.brilliance_like_this_ensures_survival"), Loc.S("architect.even_the_darkest_nights_can_be") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_properties_of_light_are_endlessly"), Loc.S("architect.i_must_study_how_this_brilliance"), Loc.S("architect.this_energy_could_revolutionize_understanding_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.this_brilliance_feels_like_the_start"), Loc.S("architect.light_represents_progress_and_hope"), Loc.S("architect.illuminating_a_path_forward") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_brilliance_feels_incredible_to_wield"), Loc.S("architect.light_like_this_is_pure_indulgence"), Loc.S("architect.the_radiance_of_this_energy_is") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.this_light_outshines_all"), Loc.S("architect.this_brilliance_gives_me_the_upper"), Loc.S("architect.the_intensity_of_this_light_is") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.even_this_brilliance_feels_dim_in"), Loc.S("architect.the_light_is_beautiful_but_it"), Loc.S("architect.this_radiance_feels_fleeting_like_everything") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usetime":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.time_bends_to_my_will"), Loc.S("architect.the_moments_obey_me_now"), Loc.S("architect.i_hold_the_hours_in_my") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.timing_is_everything_and_now_i"), Loc.S("architect.a_second_more_to_plan_is"), Loc.S("architect.every_move_can_be_undone_so") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_time_waits_for_me"), Loc.S("architect.the_clock_answers_to_me_not"), Loc.S("architect.others_are_bound_by_time_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.time_itself_kneels_to_my_rule"), Loc.S("architect.the_hours_march_at_my_command"), Loc.S("architect.even_the_flow_of_time_must") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.time_is_ground_and_i_m"), Loc.S("architect.buying_us_seconds_make_them_count"), Loc.S("architect.hold_the_line_even_the_line") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.if_i_can_turn_back_the"), Loc.S("architect.a_little_more_time_to_keep"), Loc.S("architect.i_d_give_every_second_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_clockwork_of_the_cosmos_ticks"), Loc.S("architect.yesterday_and_tomorrow_whisper_the_same"), Loc.S("architect.i_have_lived_this_moment_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.no_rush_i_ve_got_all"), Loc.S("architect.let_s_just_slow_things_down"), Loc.S("architect.time_s_a_lot_easier_when") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.every_moment_is_a_second_chance"), Loc.S("architect.with_a_little_more_time_anything"), Loc.S("architect.no_mistake_is_permanent_now") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.more_time_just_means_more_time"), Loc.S("architect.turning_back_the_clock_won_t"), Loc.S("architect.same_mess_a_few_seconds_later") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.who_needs_luck_when_you_can"), Loc.S("architect.they_ll_never_see_it_coming"), Loc.S("architect.a_moment_stolen_is_a_moment") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.stop_wasting_my_time_oh_wait"), Loc.S("architect.freeze_and_take_the_hit"), Loc.S("architect.i_m_done_waiting_time_can") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.every_second_can_mean_survival"), Loc.S("architect.a_moment_more_is_a_breath"), Loc.S("architect.out_here_time_is_the_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.temporal_manipulation_remarkable"), Loc.S("architect.causality_appears_more_flexible_than_i"), Loc.S("architect.i_must_record_how_time_behaves") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.with_time_on_my_side_i"), Loc.S("architect.every_mistake_can_be_undone_for"), Loc.S("architect.i_ll_use_these_moments_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.why_not_savor_this_moment_a"), Loc.S("architect.time_stretches_like_a_lazy_afternoon"), Loc.S("architect.i_could_live_in_this_second") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.i_m_always_one_step_ahead"), Loc.S("architect.no_one_beats_the_clock_like"), Loc.S("architect.second_place_not_when_i_control") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.time_slips_away_even_when_i"), Loc.S("architect.i_can_turn_back_the_hour"), Loc.S("architect.every_moment_fades_no_matter_how") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "useillusions":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.nothing_is_as_it_seems"), Loc.S("architect.let_them_chase_phantoms"), Loc.S("architect.seeing_is_not_believing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.misdirection_wins_battles_before_they_begin"), Loc.S("architect.a_false_target_draws_their_strike"), Loc.S("architect.deception_is_the_cheapest_defense") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.they_can_t_even_tell_which"), Loc.S("architect.one_of_me_was_already_too"), Loc.S("architect.fooled_so_easily_how_pathetic") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.even_my_reflection_commands_respect"), Loc.S("architect.let_them_bow_to_every_image"), Loc.S("architect.the_court_of_illusion_serves_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.decoy_deployed"), Loc.S("architect.draw_their_fire_i_ll_handle"), Loc.S("architect.a_false_front_keeps_the_real") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.better_they_strike_an_illusion_than"), Loc.S("architect.let_the_phantoms_take_the_blows"), Loc.S("architect.if_i_can_fool_them_no") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.which_of_us_is_the_real"), Loc.S("architect.my_reflections_have_opinions_of_their"), Loc.S("architect.reality_is_just_the_illusion_everyone") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.let_my_double_handle_it"), Loc.S("architect.why_fight_when_a_fake_can"), Loc.S("architect.a_little_smoke_and_mirrors_never") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.a_little_trickery_can_save_the"), Loc.S("architect.even_an_illusion_can_bring_a"), Loc.S("architect.look_at_that_they_bought_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.everyone_s_fooled_by_something"), Loc.S("architect.the_world_s_full_of_lies"), Loc.S("architect.smoke_and_mirrors_like_everything_else") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.now_you_see_me_now_you"), Loc.S("architect.they_re_fighting_a_shadow_of"), Loc.S("architect.the_best_trick_is_the_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.hit_the_fake_and_i_ll"), Loc.S("architect.come_on_swing_at_the_wrong"), Loc.S("architect.two_of_me_double_the_trouble") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.camouflage_takes_many_forms"), Loc.S("architect.the_prey_that_fools_the_hunter"), Loc.S("architect.a_decoy_keeps_the_real_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_perception_of_the_observer_is"), Loc.S("architect.fascinating_they_react_to_the_image"), Loc.S("architect.i_must_study_how_the_mind") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.sometimes_a_gentle_lie_spares_a"), Loc.S("architect.illusions_can_show_what_the_world"), Loc.S("architect.i_deceive_only_to_protect") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.isn_t_it_fun_to_play"), Loc.S("architect.i_love_the_look_on_their"), Loc.S("architect.more_of_me_is_always_better") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.they_can_t_beat_what_they"), Loc.S("architect.two_against_one_i_like_those"), Loc.S("architect.keep_guessing_i_m_still_winning") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.just_another_mask_among_many"), Loc.S("architect.illusions_fade_like_everything_else"), Loc.S("architect.sometimes_i_wish_i_were_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "useethereality":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.i_slip_beyond_the_physical"), Loc.S("architect.the_world_grows_thin_around_me"), Loc.S("architect.walls_mean_nothing_to_me_now") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.the_barrier_is_not_between_us"), Loc.S("architect.intangible_means_untouchable"), Loc.S("architect.a_route_no_one_else_can") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.mortal_walls_can_t_hold_me"), Loc.S("architect.i_pass_through_their_defenses_like"), Loc.S("architect.matter_is_beneath_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.no_gate_is_closed_to_its"), Loc.S("architect.my_domain_extends_beyond_the_material"), Loc.S("architect.even_the_veil_parts_for_authority") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.going_through_the_wall_cover_me"), Loc.S("architect.infiltration_route_open"), Loc.S("architect.no_obstacle_stops_this_advance") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_ll_slip_through_and_bring"), Loc.S("architect.nothing_will_keep_me_from_those"), Loc.S("architect.let_the_veil_hide_those_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_spirits_invite_me_into_their"), Loc.S("architect.i_am_half_a_ghost_already"), Loc.S("architect.between_the_worlds_i_hear_my") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.why_open_a_door_when_you"), Loc.S("architect.feels_like_floating_nice"), Loc.S("architect.no_need_to_take_the_long") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.no_wall_can_keep_me_out"), Loc.S("architect.every_barrier_is_just_a_doorway"), Loc.S("architect.the_world_is_wide_open") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.even_as_a_ghost_nothing_really"), Loc.S("architect.half_here_half_gone_story_of"), Loc.S("architect.fading_out_sounds_about_right") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.locks_are_only_for_the_solid"), Loc.S("architect.they_ll_never_think_to_guard"), Loc.S("architect.in_and_out_and_no_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.get_out_of_my_way_or"), Loc.S("architect.nothing_s_gonna_stop_me_now"), Loc.S("architect.walls_ha_watch_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.when_cornered_become_the_air"), Loc.S("architect.the_best_escape_is_one_no"), Loc.S("architect.fading_out_keeps_me_alive") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.molecular_cohesion_suspended_fascinating"), Loc.S("architect.the_boundary_between_matter_and_spirit"), Loc.S("architect.i_must_record_how_the_body") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.no_boundary_can_contain_a_free"), Loc.S("architect.beyond_the_flesh_we_are_all"), Loc.S("architect.let_nothing_divide_me_from_what") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.like_drifting_in_warm_water"), Loc.S("architect.weightless_what_a_feeling"), Loc.S("architect.i_could_get_used_to_this_lightness") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.shortcut_nobody_beats_this_route"), Loc.S("architect.can_t_catch_what_you_can"), Loc.S("architect.every_barrier_just_gives_me_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.i_fade_a_little_more_each"), Loc.S("architect.a_ghost_of_who_i_was"), Loc.S("architect.even_the_world_can_t_hold") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usevoid":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_void_opens_to_me"), Loc.S("architect.emptiness_answers_my_call"), Loc.S("architect.nothing_swallows_all") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.storage_and_transport_in_one_efficient"), Loc.S("architect.the_void_is_the_safest_place"), Loc.S("architect.remove_the_threat_from_the_field") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.even_nothingness_obeys_me"), Loc.S("architect.into_the_void_with_you_where"), Loc.S("architect.the_abyss_is_mine_to_command") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.the_emptiness_serves_its_master"), Loc.S("architect.all_things_return_to_the_void"), Loc.S("architect.i_rule_even_where_nothing_exists") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.supplies_stowed_in_the_void"), Loc.S("architect.target_removed_from_the_field"), Loc.S("architect.opening_a_breach_move") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.the_void_will_keep_it_safe"), Loc.S("architect.better_swallowed_than_harming_anyone"), Loc.S("architect.i_ll_keep_the_darkness_from") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_void_stares_back_and_it"), Loc.S("architect.i_hear_the_silence_singing"), Loc.S("architect.nothing_is_the_most_honest_thing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.toss_it_in_the_hole_easy"), Loc.S("architect.the_void_s_a_pretty_good"), Loc.S("architect.out_of_sight_out_of_mind") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.even_nothing_can_be_useful"), Loc.S("architect.there_s_room_for_everything_in"), Loc.S("architect.an_empty_space_is_full_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.everything_ends_up_in_nothing_eventually"), Loc.S("architect.the_void_fitting_for_this_world"), Loc.S("architect.staring_into_nothing_feels_familiar") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.what_they_can_t_see_they"), Loc.S("architect.a_hidden_pocket_no_thief_can"), Loc.S("architect.now_you_see_it_now_it") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.get_swallowed"), Loc.S("architect.into_the_dark_with_you"), Loc.S("architect.the_void_s_hungry_and_so") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.every_hunter_needs_a_cache"), Loc.S("architect.the_void_keeps_my_supplies_safe"), Loc.S("architect.an_escape_route_through_nothing") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.a_pocket_of_absolute_absence_extraordinary"), Loc.S("architect.where_does_matter_go_when_it"), Loc.S("architect.i_must_measure_the_void_s") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.let_the_void_take_what_doesn"), Loc.S("architect.even_emptiness_can_serve_a_greater"), Loc.S("architect.the_dark_can_be_a_shelter") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.the_void_s_cool_embrace_delicious"), Loc.S("architect.there_s_something_thrilling_about_the"), Loc.S("architect.so_many_treasures_so_little_space") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.they_can_t_fight_what_they"), Loc.S("architect.swallowed_whole_that_s_a_win"), Loc.S("architect.my_pockets_are_bottomless_now") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.the_emptiness_feels_like_home"), Loc.S("architect.i_ve_carried_a_void_inside"), Loc.S("architect.nothing_lasts_and_the_void_remembers") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usestorms":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_storm_answers_my_call"), Loc.S("architect.thunder_rolls_at_my_command"), Loc.S("architect.lightning_surges_through_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.strike_fast_strike_first"), Loc.S("architect.store_the_charge_release_it_at"), Loc.S("architect.a_precise_bolt_is_worth_a") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.the_heavens_roar_for_me"), Loc.S("architect.feel_the_fury_of_a_true"), Loc.S("architect.lightning_strikes_where_i_decide") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.the_storm_heralds_my_judgment"), Loc.S("architect.thunder_is_the_voice_of_authority"), Loc.S("architect.let_the_skies_announce_my_reign") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.charge_built_releasing"), Loc.S("architect.lightning_support_inbound"), Loc.S("architect.thunder_on_the_front_line") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.let_the_storm_shield_those_behind"), Loc.S("architect.i_ll_weather_this_storm_for"), Loc.S("architect.i_strike_only_to_keep_them") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_clouds_whisper_electric_secrets"), Loc.S("architect.i_am_the_eye_of_the"), Loc.S("architect.every_crackle_is_a_word_from") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.bit_of_a_buzz_huh"), Loc.S("architect.just_let_the_lightning_do_the"), Loc.S("architect.storm_s_rolling_in_might_as") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.every_storm_clears_the_way_for"), Loc.S("architect.what_a_bright_flash"), Loc.S("architect.the_rain_always_passes") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.another_storm_figures"), Loc.S("architect.lightning_never_strikes_the_right_people"), Loc.S("architect.it_always_rains_on_me_anyway") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.strike_like_lightning_before_they_react"), Loc.S("architect.the_thunder_hides_my_approach"), Loc.S("architect.build_the_charge_quietly_then_strike") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.feel_the_thunder"), Loc.S("architect.fry_you_fool"), Loc.S("architect.i_m_a_storm_and_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.respect_the_storm_and_use_it"), Loc.S("architect.out_here_you_learn_to_ride"), Loc.S("architect.the_wild_gives_power_to_those") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_electrical_discharge_is_remarkable"), Loc.S("architect.charge_accumulation_under_stress_fascinating"), Loc.S("architect.i_must_document_the_path_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.the_storm_sweeps_away_the_old"), Loc.S("architect.let_thunder_awaken_the_world"), Loc.S("architect.from_the_storm_comes_renewal") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.that_jolt_feels_incredible"), Loc.S("architect.i_love_the_crackle_in_the"), Loc.S("architect.nothing_compares_to_riding_the_storm") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.faster_than_lightning_that_s_me"), Loc.S("architect.strike_first_win_first"), Loc.S("architect.try_to_outrun_a_storm") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.the_storm_inside_finally_gets_out"), Loc.S("architect.thunder_sounds_like_the_world_crying"), Loc.S("architect.rain_always_follows") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "useforge":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.steel_answers_the_forge"), Loc.S("architect.shaped_by_fire_and_will"), Loc.S("architect.a_finer_edge_by_my_hand") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_tempered_weapon_is_a_reliable"), Loc.S("architect.the_right_tool_for_every_task"), Loc.S("architect.preparation_begins_at_the_anvil") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.only_i_could_forge_something_this"), Loc.S("architect.my_craft_is_beyond_compare"), Loc.S("architect.lesser_smiths_can_only_dream_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.a_ruler_s_arms_must_be"), Loc.S("architect.the_forge_serves_the_crown"), Loc.S("architect.order_hammered_into_steel") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.weapon_maintained_ready_for_combat"), Loc.S("architect.keep_your_blade_sharp_and_your"), Loc.S("architect.gear_check_complete") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.a_strong_blade_keeps_everyone_safer"), Loc.S("architect.i_ll_make_sure_our_gear"), Loc.S("architect.crafted_with_care_for_those_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_metal_sings_to_me_as"), Loc.S("architect.the_flames_show_me_the_shape"), Loc.S("architect.every_spark_is_a_little_soul") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.a_little_hammering_never_hurt_anyone"), Loc.S("architect.there_good_enough"), Loc.S("architect.keeps_the_edge_on_things") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.every_strike_makes_it_better"), Loc.S("architect.look_how_bright_it_shines_now"), Loc.S("architect.anything_can_be_remade") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.it_ll_just_break_again"), Loc.S("architect.polishing_a_blade_won_t_polish"), Loc.S("architect.sharper_not_that_it_matters") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.a_few_tweaks_and_it_s"), Loc.S("architect.the_edge_they_won_t_expect"), Loc.S("architect.moving_power_where_it_s_needed") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.now_it_ll_really_hurt"), Loc.S("architect.hotter_harder"), Loc.S("architect.let_s_see_them_block_this") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.keep_your_tools_sharp_or_the"), Loc.S("architect.a_good_blade_is_a_lifeline"), Loc.S("architect.make_the_most_of_what_you") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_metallurgy_here_is_fascinating"), Loc.S("architect.imbuements_can_be_transferred_remarkable"), Loc.S("architect.i_must_document_each_fold_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.forging_a_better_tool_for_a"), Loc.S("architect.even_broken_things_can_be_remade"), Loc.S("architect.crafted_with_purpose") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.the_heat_the_ringing_steel_lovely"), Loc.S("architect.there_s_beauty_in_a_fresh"), Loc.S("architect.shiny_things_make_me_happy") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.no_one_has_gear_like_mine"), Loc.S("architect.best_blade_in_the_realm"), Loc.S("architect.my_weapon_outclasses_theirs") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.hammering_out_my_troubles"), Loc.S("architect.even_steel_bends_eventually"), Loc.S("architect.remade_but_never_quite_the_same") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "uselore":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.the_constellations_share_their_wisdom"), Loc.S("architect.ancient_stories_guide_my_path"), Loc.S("architect.knowledge_is_its_own_kind_of") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.knowledge_is_the_foundation_of_strategy"), Loc.S("architect.another_advantage_written_in_the_stars"), Loc.S("architect.the_old_tales_hold_useful_lessons") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.of_course_the_stars_chose_me"), Loc.S("architect.i_already_knew_most_of_it"), Loc.S("architect.wisdom_recognizes_a_superior_mind") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.the_ancient_stories_crown_the_worthy"), Loc.S("architect.a_ruler_must_know_the_old"), Loc.S("architect.the_heavens_record_my_lineage") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.lessons_learned_moving_out"), Loc.S("architect.the_old_heroes_fought_for_this"), Loc.S("architect.knowledge_is_ammunition") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.i_ll_use_what_i_learn"), Loc.S("architect.the_old_stories_remind_me_why"), Loc.S("architect.wisdom_shared_is_wisdom_kept") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.the_star_beasts_speak_to_me"), Loc.S("architect.i_ve_read_these_stories_before"), Loc.S("architect.the_constellations_are_watching_me_back") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.nice_story_i_ll_keep_it"), Loc.S("architect.learning_something_new_every_day"), Loc.S("architect.the_stars_have_some_good_tales") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.every_story_has_something_to_teach"), Loc.S("architect.the_heavens_are_full_of_wonder"), Loc.S("architect.there_s_always_more_to_learn") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.old_stories_same_mistakes"), Loc.S("architect.knowing_more_just_makes_it_worse"), Loc.S("architect.the_stars_won_t_save_us") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.knowledge_is_the_sharpest_weapon"), Loc.S("architect.every_secret_is_a_tool"), Loc.S("architect.now_i_know_something_they_don") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.enough_reading_let_s_use_it"), Loc.S("architect.got_it_now_let_me_at"), Loc.S("architect.i_don_t_need_stories_i") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.the_old_tales_teach_you_how"), Loc.S("architect.know_your_stars_know_your_way"), Loc.S("architect.every_lesson_is_another_day_survived") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_constellations_encode_remarkable_patterns"), Loc.S("architect.another_data_point_for_my_research"), Loc.S("architect.the_correlation_between_myth_and_power") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.the_old_stories_hold_truths_worth"), Loc.S("architect.wisdom_lights_the_way_forward"), Loc.S("architect.the_stars_remember_what_we_forget") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.what_a_lovely_tale_to_savor"), Loc.S("architect.stargazing_is_such_a_delight"), Loc.S("architect.knowledge_tastes_sweet") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.smarter_than_ever_try_to_keep"), Loc.S("architect.one_more_edge_over_the_rest"), Loc.S("architect.knowledge_wins_the_long_game") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.the_stars_tell_of_heroes_long"), Loc.S("architect.every_story_ends_the_same_way"), Loc.S("architect.wisdom_is_just_sorrow_remembered") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;

                    case "usesoul":
                        switch (personality)
                        {
                            case "generic": response = new LocString[] { Loc.S("architect.my_soul_burns_with_power"), Loc.S("architect.the_spirit_within_answers"), Loc.S("architect.soul_energy_flows_through_me") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "tactician": response = new LocString[] { Loc.S("architect.a_soul_is_a_resource_like"), Loc.S("architect.insurance_against_the_worst_outcome"), Loc.S("architect.spirit_spent_wisely_is_spirit_well") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "arrogant": response = new LocString[] { Loc.S("architect.my_soul_is_stronger_than_theirs"), Loc.S("architect.even_death_can_t_take_what"), Loc.S("architect.my_spirit_outshines_them_all") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "sovereign": response = new LocString[] { Loc.S("architect.my_soul_is_bound_to_my"), Loc.S("architect.a_ruler_s_spirit_endures"), Loc.S("architect.even_the_soul_obeys_the_crown") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "soldier": response = new LocString[] { Loc.S("architect.burning_reserves_push_forward"), Loc.S("architect.fallback_point_secured"), Loc.S("architect.spirit_strong_mission_continues") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "caretaker": response = new LocString[] { Loc.S("architect.my_soul_for_their_safety"), Loc.S("architect.i_ll_burn_whatever_it_takes"), Loc.S("architect.a_piece_of_me_stays_to") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "delusional": response = new LocString[] { Loc.S("architect.my_soul_is_wandering_again"), Loc.S("architect.i_can_hear_the_others_in"), Loc.S("architect.the_soul_is_just_a_body") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "laid-back": response = new LocString[] { Loc.S("architect.bit_of_soul_power_no_big"), Loc.S("architect.feels_weird_but_it_works"), Loc.S("architect.soul_s_still_mostly_in_one") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "optimist": response = new LocString[] { Loc.S("architect.my_spirit_can_t_be_broken"), Loc.S("architect.the_soul_always_finds_a_way"), Loc.S("architect.there_s_light_in_every_soul") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cynic": response = new LocString[] { Loc.S("architect.selling_a_bit_of_my_soul"), Loc.S("architect.not_much_soul_left_to_spare"), Loc.S("architect.souls_are_cheap_in_this_world") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "cunning": response = new LocString[] { Loc.S("architect.death_is_just_a_setback_if"), Loc.S("architect.a_soul_tucked_away_for_later"), Loc.S("architect.they_ll_think_i_m_gone") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hothead": response = new LocString[] { Loc.S("architect.burn_soul_burn"), Loc.S("architect.i_ll_pour_everything_i_ve"), Loc.S("architect.my_spirit_s_on_fire") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "survivalist": response = new LocString[] { Loc.S("architect.a_spirit_that_refuses_to_die"), Loc.S("architect.always_have_a_way_back"), Loc.S("architect.the_soul_endures_even_when_the") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "analytic": response = new LocString[] { Loc.S("architect.the_nature_of_the_soul_is"), Loc.S("architect.the_soul_s_energy_is_quantifiable"), Loc.S("architect.i_must_study_how_the_spirit") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "idealist": response = new LocString[] { Loc.S("architect.the_soul_is_the_truest_part"), Loc.S("architect.my_spirit_fights_for_what_s"), Loc.S("architect.every_soul_has_worth") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "hedonist": response = new LocString[] { Loc.S("architect.this_rush_of_spirit_exquisite"), Loc.S("architect.i_can_feel_my_very_soul"), Loc.S("architect.burning_my_soul_feels_surprisingly_good") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "competitor": response = new LocString[] { Loc.S("architect.even_death_won_t_knock_me"), Loc.S("architect.my_spirit_s_stronger_than_anyone"), Loc.S("architect.i_ll_come_back_and_win") }[Game1.GameWorld.rnd.Next(3)]; break;
                            case "melancholic": response = new LocString[] { Loc.S("architect.pieces_of_my_soul_scattered"), Loc.S("architect.my_spirit_grows_heavier_each_time"), Loc.S("architect.even_my_soul_is_tired") }[Game1.GameWorld.rnd.Next(3)]; break;
                            default: response = Loc.S("architect.no_response_available"); break;
                        }
                        break;


                    default: response = Loc.S("architect.message_type_not_recognized"); break;
                }


                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    AnnounceToParty(Loc.Cat(this.Name.Split().First(), ": ", response), new Color(0, 255, 125), new EntityList<Entity>());
                    SpeechBubbles.Say(this, response);   // and over their head in the scene
                }
                if (CommentTrace != null && CommentTrace.Count > 0)
                {
                    CommentTrace[^1] = (this, messageType, response.Render());
                }
            }
        }




        public void Perform(string type)
        {
            if (type != "song" && type != "poem")
            {
                throw new ArgumentException(Loc.En("architect.invalid_type_must_be_either_song"));
            }

            // Search for all compositions in the game world with the specified type
            EntityList<Composition> compositionsToPerform = new EntityList<Composition>(Game1.GameWorld.EntityLedger.Values
            .OfType<Composition>()
            .Where(c => c.Type == type)
            .OrderBy(c => c.ID)   // the ledger's own order differs on a copy loaded from a save
            .ToList());


            if (compositionsToPerform.Count == 0)
            {
                AnnounceToParty(Loc.S("architect.finishes_improvising_a_it_sounds_alright", ("name", this.Name), ("type", type)), Color.Pink, new EntityList<Entity>() { this });
                return;
            }

            // Pick a random composition from the list
            Composition compositionToPerform = compositionsToPerform[Game1.GameWorld.rnd.Next(compositionsToPerform.Count)];

            // Announce the performance to the party
            LocString action = (type == "song" ? Loc.S("architect.singing") : Loc.S("architect.reciting"));
            AnnounceToParty(Loc.S("architect.finishes_their_of", ("name", this.ReferredToNames[0]), ("action", action), ("composition_to_perform", compositionToPerform.Name), ("get_complete_work_description", compositionToPerform.GetCompleteWorkDescription())), Color.Green, new EntityList<Entity>() { this });

            // Determine the list of architects based on the location of the Executor
            var architects = this.Room == null ? this.Block.Architects : this.Room.Architects;

            // Randomly select a subset of architects to react, between 1 and 6
            int numReactions = Math.Min(Game1.GameWorld.rnd.Next(1, 7), architects.Count());
            EntityList<Architect> reactingArchitects = architects.ShuffleNew().Take(numReactions);

            // React to performance in the vicinity
            foreach (var architect in reactingArchitects)
            {
                if (architect != this && !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(architect) && Game1.GameWorld.HumanoidRaces.Contains(architect.Race))
                {
                    int randomModifier = Game1.GameWorld.rnd.Next(-2, 3);  // Random number from -2 to 2
                    int score = this.Charisma + randomModifier;
                    score = Math.Clamp(score, 0, 9); // Ensure score is within 0-9

                    // Determine the reaction based on the score
                    LocString reaction;
                    switch (score)
                    {
                        case 0:
                            reaction = Loc.S("architect.go_find_a_merchant_peddler");
                            break;
                        case 1:
                            reaction = Loc.S("architect.i_ve_heard_better_from_my");
                            break;
                        case 2:
                            reaction = Loc.S("architect.keep_practicing_far_away_from_here");
                            break;
                        case 3:
                            reaction = Loc.S("architect.hmm_i_guess_everyone_starts_somewhere");
                            break;
                        case 4:
                            reaction = Loc.S("architect.not_the_worst_i_ve_endured");
                            break;
                        case 5:
                            reaction = Loc.S("architect.average_but_you_could_improve");
                            break;
                        case 6:
                            reaction = Loc.S("architect.quite_decent_i_must_say");
                            break;
                        case 7:
                            reaction = Loc.S("architect.that_was_actually_quite_engaging");
                            break;
                        case 8:
                            reaction = Loc.S("architect.impressive_performance_truly");
                            break;
                        case 9:
                            reaction = Loc.S("architect.astonishing_you_ve_truly_mastered_your");
                            break;
                        default:
                            reaction = Loc.S("architect.how_indescribable_i_m_unsure_how");
                            break;
                    }

                    // Display the reaction
                    AnnounceToParty(Loc.Cat(architect.ReferredToNames[0], ": ", reaction), Color.Pink, new EntityList<Entity>() { architect });
                }
            }

            foreach(Architect a in reactingArchitects)
            {
                if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a))
                {
                    AnnounceToParty(Loc.S("architect.has_learned_the", ("name", a.Name), ("type", compositionToPerform.Type), ("composition_to_perform", compositionToPerform.Name)), Color.LimeGreen, new EntityList<Entity>() { compositionToPerform });
                }
            }
        }

        public void SetProficiencyLevel(string proficiencyName, int level)
        {
            // Calculate XP based on level
            int xp = 0;
            int currentThreshold = 20; // Start threshold
            for (int i = 0; i < level; i++)
            {
                double multiplier = (i + 1) % 3 == 0 ? 2.5 : 2.0; // Determine multiplier
                xp += currentThreshold;
                currentThreshold = (int)(currentThreshold * multiplier);
            }

            // Check if the proficiency already exists
            int index = Proficiencies.FindIndex(p => p.Item1.Equals(proficiencyName, StringComparison.OrdinalIgnoreCase));
            if (index != -1)
            {
                // Update existing proficiency
                Proficiencies[index] = (proficiencyName, xp);
            }
            else
            {
                // Add new proficiency
                Proficiencies.Add((proficiencyName, xp));
            }
        }

        public static HashSet<string> warriorExcludedTypes = new HashSet<string>
{
    "priest", "warlock", "mage", "sorcerer", "duelist", "elemental",
    "magician", "shadeheart"
};

        public void KitOutArchitect(string Type)
        {
            //ACTING location
            Location Location = this.Location != null && Game1.GameWorld.SettlementTypes.Contains(this.Location.Type)
       ? this.Location
       : Game1.GameWorld.AllLocations
           .Where(location => Game1.GameWorld.SettlementTypes.Contains(location.Type) && location.HomeCivilization != null)
           .OrderBy(_ => Game1.GameWorld.rnd.Next())
           .FirstOrDefault();

            if (Location == null)
            {
                return;
            }

            if (KitsAcquired.Contains(Type))
            {
                return;
            }

            KitsAcquired.Add(Type);

            string baseType = Type;
            int powerLevel = -1;

            // Check if the end of the string is a number
            Match match = Regex.Match(Type, @"^(.*?)(\d+)$");
            if (match.Success)
            {
                baseType = match.Groups[1].Value.ToLower();
                powerLevel = int.Parse(match.Groups[2].Value);
            }
            else
            {
                baseType = Type.ToLower(); // Normalize case
            }

            bool excludedFromWarriorKit =
    warriorExcludedTypes.Contains(baseType) ||
    baseType.EndsWith("mancer");

            //warriorkit

            if (powerLevel > -1 && !excludedFromWarriorKit)
            {
                int baseChance = 30;
                int chancePerPowerLevel = (100 - baseChance) / 10;
                int chanceToGetArmor = baseChance + (powerLevel * chancePerPowerLevel);

                // Create a weapon
                Material weaponMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Math.Min(16, powerLevel * 2));

                // Pick a random pair
                var selectedPair = weaponPairs[Game1.GameWorld.rnd.Next(weaponPairs.Count)];

                // Main hand weapon
                if (selectedPair.MainHand != "")
                { 
                    Object mainWeapon = new Object(null, selectedPair.MainHand, new EntityList<Material>() { weaponMaterial }, null);
                    MainHeldObject = mainWeapon;
                }

                // Offhand item
                if(selectedPair.OffHand != "")
                {
                    Object offWeapon = new Object(null, selectedPair.OffHand, new EntityList<Material>() { weaponMaterial }, null);
                    OffHeldObject = offWeapon;
                }


                // Armor generation
                List<string> armorTypes = new List<string> { "helmet", "chestplate", "gauntlet", "leggings", "boot" };
                Material armorMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Math.Min(16, powerLevel * 2));

                foreach (string armorType in armorTypes)
                {
                    int pieces = (armorType == "gauntlet" || armorType == "boot") ? 2 : 1;

                    if (Game1.GameWorld.rnd.Next(100) < chanceToGetArmor)
                    {
                        for (int i = 0; i < pieces; i++)
                        {
                            string side = (i == 0) ? "left " : "right ";
                            string fullArmorType = (pieces == 2) ? side + armorType : armorType;

                            Object armor = new Object(null, fullArmorType, new EntityList<Material>() { armorMaterial }, null);
                            EquipOrReplaceArmor(fullArmorType, armor);   // (was Clothing.Add: a second kit meant two suits worn)
                        }
                    }
                }
            }

            void EquipOrReplaceArmor(string armorType, Object armor)
            {
                // the vines are worn alone (a druid's armour and robes are carried instead)
                if (ExtraPlaces.WearsVines(this))
                {
                    Inventory.Add(armor);
                    return;
                }
                // Remove any existing armor of the same type
                for (int i = Clothing.Count - 1; i >= 0; i--)
                {
                    if (Clothing[i].Type.ToLower() == armorType.ToLower())
                    {
                        Clothing.RemoveAt(i);
                    }
                }
                Clothing.Add(armor);
            }

            if (Type == "priest")
            {
                // Randomize material between Shadesteel or Prismite

                Material m = null;

                if (Race == Game1.GameWorld.GetRace("luminarch"))
                {
                    m = Game1.GameWorld.Prismite;
                }
                else if (Race == Game1.GameWorld.GetRace("nightfell"))
                {
                    m = Game1.GameWorld.Shadesteel;
                }

                Object o = null;
                while(o == null || o.IsWeapon == true)
                {
                    o = Game1.GameWorld.MagicalSuperLoot(2);
                }

                if (m != null)
                {
                    o.Materials.Clear();
                    o.Materials.Add(m);
                }

                Inventory.Add(o);
            }
            else if (Type == "adventurer")
            {
                // Weapon added to inventory
                Material weaponMaterial = FavoriteMetal;
                string weaponType = Game1.AllWeapons[Game1.GameWorld.rnd.Next(Game1.AllWeapons.Count())];
                Object weapon = new Object(null, weaponType, new EntityList<Material>() { weaponMaterial }, null);
                Inventory.Add(weapon);

                // pairs (gauntlets, boots) are rolled together
                List<string> armorTypes = new List<string> { "helmet", "chestplate", "left gauntlet/right gauntlet", "leggings", "left boot/right boot" };
                foreach (string armorType in armorTypes)
                {
                    if (Game1.GameWorld.rnd.Next(100) < 75)
                    {
                        Material armorMaterial = FavoriteMetal;
                        foreach (var piece in armorType.Split('/'))
                            EquipOrReplaceArmor(piece, new Object(null, piece, new EntityList<Material>() { armorMaterial }, null));
                    }
                }

                // Supplies...
                if (Game1.GameWorld.rnd.Next(2) == 0)
                {
                    Material cupMaterial = FavoriteStone;
                    Material drinkMaterial = Game1.GameWorld.rnd.Next(2) == 0 ? Game1.GameWorld.Coffee : Game1.GameWorld.Tea;
                    Object cup = new Object(null, "small cup", new EntityList<Material>() { cupMaterial }, null);
                    cup.ContainedObjects.Add(new Object(null, "drink", new EntityList<Material>() { drinkMaterial }, null));
                    Inventory.Add(cup);
                }

                if (Game1.GameWorld.rnd.Next(2) == 0)
                {
                    Inventory.Add(new Object(null, "cut gem", new EntityList<Material>() { FavoriteGemstone }, null));
                }
                if (Game1.GameWorld.rnd.Next(2) == 0)
                {
                    Inventory.Add(new Object(null, Game1.AllWeapons[Game1.GameWorld.rnd.Next(Game1.AllWeapons.Count())], new EntityList<Material>() { FavoriteMetal }, null));
                }
                if (Game1.GameWorld.rnd.Next(2) == 0)
                {
                    Inventory.Add(new Object(null, "wax tablet", new EntityList<Material>() { FavoriteWood }, null));
                }
                if (Game1.GameWorld.rnd.Next(2) == 0)
                {
                    Inventory.Add(new Object(null, "jar", new EntityList<Material>() { Game1.GameWorld.Glass }, null));
                }
                if (Game1.GameWorld.rnd.Next(2) == 0)
                {
                    Inventory.Add(new Object(null, "fragment", new EntityList<Material>() { Game1.GameWorld.Vitalium }, null));
                }
            }

            else if (Type == "archmage")
            {
                // Staff added to inventory
                Material staffMaterial = Location.HomeCivilization.CulturalWood;
                Object staff = new Object(null, "staff", new EntityList<Material>() { staffMaterial }, null);
                staff.Rarity = "rare";
                staff.ApplyImbuements(1);
                Inventory.Add(staff);

                Material robeMaterial = Location.HomeCivilization.CulturalCloth;
                Object robe = new Object(null, "robe", new EntityList<Material>() { robeMaterial }, null);
                EquipOrReplaceArmor("robe", robe);

                Material bookMaterial = Location.HomeCivilization.CulturalSheet;
                Object book = new Object(null, "book", new EntityList<Material>() { bookMaterial }, null);
                book.Rarity = "uncommon";
                book.ApplyImbuements(2);
                Inventory.Add(book);
            }

            else if (Type == "beastmaster")
            {
                Material whipMaterial = Location.HomeCivilization.CulturalCloth;
                Object whip = new Object(null, "whip", new EntityList<Material>() { whipMaterial }, null);
                Inventory.Add(whip);

                Material bootsMaterial = Location.HomeCivilization.CulturalCloth;
                Object leftBoot = new Object(null, "left boot", new EntityList<Material>() { bootsMaterial }, null);
                Object rightBoot = new Object(null, "right boot", new EntityList<Material>() { bootsMaterial }, null);
                EquipOrReplaceArmor("left boot", leftBoot);
                EquipOrReplaceArmor("right boot", rightBoot);
            }

            else if (Type == "warlock")
            {
                Material tomeMaterial = Location.HomeCivilization.CulturalSheet;
                Object tome = new Object(null, "book", new EntityList<Material>() { tomeMaterial }, null);
                tome.Rarity = "rare";
                tome.ApplyImbuements(3);
                Inventory.Add(tome);

                Material amuletMaterial = Location.HomeCivilization.CulturalGemstone;
                Object amulet = new Object(null, "amulet", new EntityList<Material>() { amuletMaterial }, null);
                amulet.Rarity = "rare";
                amulet.ApplyImbuements(1);
                Inventory.Add(amulet);
            }
            else if (Type.ToLower() == "duelist")
            {
                Agility = 10;
                List<string> possibleWeapons = new List<string> { "shortsword", "dagger", "rapier", "knife" };
                int numberOfWeapons = Game1.GameWorld.rnd.Next(2, 5);
                for (int i = 0; i < numberOfWeapons; i++)
                {
                    string weaponType = possibleWeapons[Game1.GameWorld.rnd.Next(possibleWeapons.Count())];
                    Material weaponMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                    Object weapon = new Object(null, weaponType, new EntityList<Material>() { weaponMaterial }, null);
                    Inventory.Add(weapon);
                }

                Material cloakMaterial = Location.HomeCivilization.CulturalCloth;
                Object cloak = new Object(null, "cape", new EntityList<Material>() { cloakMaterial }, null);
                EquipOrReplaceArmor("cape", cloak);

                Material gemMaterial = Location.HomeCivilization.CulturalGemstone;
                Object magicalAmulet = new Object(null, "amulet", new EntityList<Material>() { gemMaterial }, null);
                magicalAmulet.Rarity = "rare";
                magicalAmulet.ApplyImbuements(1);
                Inventory.Add(magicalAmulet);
            }
            else if (Type.ToLower() == "mage")
            {
                Material orbmat = Location.HomeCivilization.CulturalGemstone;
                Object orb = new Object(null, "orb", new EntityList<Material>() { orbmat }, null);
                orb.Rarity = "rare";
                orb.ApplyImbuements(2);
                Inventory.Add(orb);

                Material robeMaterial = Location.HomeCivilization.CulturalCloth;
                Object robe = new Object(null, "robe", new EntityList<Material>() { robeMaterial }, null);
                robe.Rarity = "uncommon";
                robe.ApplyImbuements(1);
                EquipOrReplaceArmor("robe", robe);

                Material bookMaterial = Location.HomeCivilization.CulturalSheet;
                Object book = new Object(null, "book", new EntityList<Material>() { bookMaterial }, null);
                book.Rarity = "rare";
                book.ApplyImbuements(3);
                Inventory.Add(book);
            }

            else if (Type.ToLower() == "sorcerer")
            {
                Material staffMaterial = Location.HomeCivilization.CulturalWood;
                Object staff = new Object(null, "staff", new EntityList<Material>() { staffMaterial }, null);
                staff.Rarity = "uncommon";
                staff.ApplyImbuements(2);
                Inventory.Add(staff);

                Material tomeMaterial = Location.HomeCivilization.CulturalSheet;
                Object tome = new Object(null, "book", new EntityList<Material>() { tomeMaterial }, null);
                tome.Rarity = "rare";
                tome.ApplyImbuements(0);
                Inventory.Add(tome);

                Material amuletMaterial = Location.HomeCivilization.CulturalGemstone;
                Object amulet = new Object(null, "amulet", new EntityList<Material>() { amuletMaterial }, null);
                amulet.Rarity = "rare";
                amulet.ApplyImbuements(0);
                Inventory.Add(amulet);
            }

            else if (Type.ToLower() == "elemental")
            {
                Material gemMaterial = Location.HomeCivilization.CulturalGemstone;
                Object elementalGem = new Object(null, "gem", new EntityList<Material>() { gemMaterial }, null);
                elementalGem.Rarity = "rare";
                elementalGem.ApplyImbuements(2);
                Inventory.Add(elementalGem);
            }

            else if (Type.ToLower() == "spy")
            {
                Material daggerMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object dagger = new Object(null, "dagger", new EntityList<Material>() { daggerMaterial }, null);
                Inventory.Add(dagger);

                Material cloakMaterial = Location.HomeCivilization.CulturalCloth;
                Object cloak = new Object(null, "cape", new EntityList<Material>() { cloakMaterial }, null);
                EquipOrReplaceArmor("cape", cloak);
            }

            else if (Type.ToLower() == "artificer")
            {
                Material toolMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object multiTool = new Object(null, "war hammer", new EntityList<Material>() { toolMaterial }, null);
                multiTool.Rarity = "rare";
                multiTool.ApplyImbuements(0);
                Inventory.Add(multiTool);

                Material schematicMaterial = Location.HomeCivilization.CulturalSheet;
                Object schematic = new Object(null, "sheet", new EntityList<Material>() { schematicMaterial }, null);
                schematic.Rarity = "uncommon";
                Inventory.Add(schematic);
            }
            else if (Type.ToLower() == "archartificer")
            {
                Material toolMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object multiTool = new Object(null, "war hammer", new EntityList<Material>() { toolMaterial }, null);
                multiTool.Rarity = "rare";
                multiTool.ApplyImbuements(0);
                Inventory.Add(multiTool);

                Material schematicMaterial = Location.HomeCivilization.CulturalSheet;
                Object schematic = new Object(null, "sheet", new EntityList<Material>() { schematicMaterial }, null);
                schematic.Rarity = "uncommon";
                Inventory.Add(schematic);
            }

            else if (Type.ToLower() == "archbard")
            {
                Material cloakMaterial = Location.HomeCivilization.CulturalCloth;
                Object cloak = new Object(null, "cape", new EntityList<Material>() { cloakMaterial }, null);
                cloak.Rarity = "uncommon";
                EquipOrReplaceArmor("cape", cloak);
            }

            else if (Type.ToLower() == "archduelist")
            {
                Agility = 12;

                Material weaponMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object weapon = new Object(null, "rapier", new EntityList<Material>() { weaponMaterial }, null);
                weapon.Rarity = "epic";
                weapon.ApplyImbuements(3);
                Inventory.Add(weapon);

                Material talismanMaterial = Location.HomeCivilization.CulturalGemstone;
                Object talisman = new Object(null, "amulet", new EntityList<Material>() { talismanMaterial }, null);
                talisman.Rarity = "uncommon";
                Inventory.Add(talisman);
            }

            else if (Type.ToLower() == "archluminary")
            {
                Material symbolMaterial = Location.HomeCivilization.CulturalGemstone;
                Object symbol = new Object(null, "amulet", new EntityList<Material>() { symbolMaterial }, null);
                symbol.Rarity = "epic";
                symbol.ApplyImbuements(2);
                Inventory.Add(symbol);

                Material robeMaterial = Location.HomeCivilization.CulturalCloth;
                Object robe = new Object(null, "robe", new EntityList<Material>() { robeMaterial }, null);
                robe.Rarity = "rare";
                EquipOrReplaceArmor("robe", robe);

                Material tomeMaterial = Location.HomeCivilization.CulturalSheet;
                Object tome = new Object(null, "book", new EntityList<Material>() { tomeMaterial }, null);
                tome.Rarity = "rare";
                tome.ApplyImbuements(3);
                Inventory.Add(tome);
            }

            else if (Type.ToLower() == "bard")
            {
                Material garmentMaterial = Location.HomeCivilization.CulturalCloth;
                Object garment = new Object(null, "cape", new EntityList<Material>() { garmentMaterial }, null);
                garment.Rarity = "uncommon";
                EquipOrReplaceArmor("cape", garment);
            }

            else if (Type.ToLower() == "conjumancer")
            {
                Material crystalMaterial = Location.HomeCivilization.CulturalGemstone;
                Object crystal = new Object(null, "orb", new EntityList<Material>() { crystalMaterial }, null);
                crystal.Rarity = "rare";
                crystal.ApplyImbuements(2);
                Inventory.Add(crystal);

                Material cloakMaterial = Location.HomeCivilization.CulturalCloth;
                Object cloak = new Object(null, "cape", new EntityList<Material>() { cloakMaterial }, null);
                cloak.Rarity = "uncommon";
                EquipOrReplaceArmor("cape", cloak);
            }

            else if (Type.ToLower() == "diplomancer")
            {
                Material medallionMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object medallion = new Object(null, "amulet", new EntityList<Material>() { medallionMaterial }, null);
                medallion.Rarity = "uncommon";
                Inventory.Add(medallion);

                Material scrollMaterial = Location.HomeCivilization.CulturalSheet;
                Object scroll = new Object(null, "scroll", new EntityList<Material>() { scrollMaterial }, null);
                scroll.Rarity = "common";
                Inventory.Add(scroll);

                Material attireMaterial = Location.HomeCivilization.CulturalCloth;
                Object attire = new Object(null, "robe", new EntityList<Material>() { attireMaterial }, null);
                attire.Rarity = "uncommon";
                EquipOrReplaceArmor("robe", attire);
            }

            else if (Type.ToLower() == "fractalmancer")
            {
                Material orbMaterial = Location.HomeCivilization.CulturalGemstone;
                Object orb = new Object(null, "orb", new EntityList<Material>() { orbMaterial }, null);
                orb.Rarity = "rare";
                orb.ApplyImbuements(3);
                Inventory.Add(orb);

                Material attireMaterial = Location.HomeCivilization.CulturalCloth;
                Object attire = new Object(null, "robe", new EntityList<Material>() { attireMaterial }, null);
                attire.Rarity = "uncommon";
                EquipOrReplaceArmor("robe", attire);
            }

            else if (Type.ToLower() == "hunter")
            {
                Material knifeMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object knife = new Object(null, "knife", new EntityList<Material>() { knifeMaterial }, null);
                knife.Rarity = "common";
                Inventory.Add(knife);

                Material bootsMaterial = Location.HomeCivilization.CulturalCloth;
                EquipOrReplaceArmor("left boot", new Object(null, "left boot", new EntityList<Material>() { bootsMaterial }, null));
                EquipOrReplaceArmor("right boot", new Object(null, "right boot", new EntityList<Material>() { bootsMaterial }, null));
            }

            else if (Type.ToLower() == "knight")
            {
                Material swordMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object sword = new Object(null, "shortsword", new EntityList<Material>() { swordMaterial }, null);
                sword.Rarity = "common";
                Inventory.Add(sword);

                Material armorMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                EquipOrReplaceArmor("helmet", new Object(null, "helmet", new EntityList<Material>() { armorMaterial }, null));
                EquipOrReplaceArmor("chestplate", new Object(null, "chestplate", new EntityList<Material>() { armorMaterial }, null));
            }

            else if (Type.ToLower() == "magician")
            {
                Material crystalMaterial = Location.HomeCivilization.CulturalGemstone;
                Object orb = new Object(null, "orb", new EntityList<Material>() { crystalMaterial }, null);
                orb.Rarity = "uncommon";
                orb.ApplyImbuements(0);
                Inventory.Add(orb);

                Material cloakMaterial = Location.HomeCivilization.CulturalCloth;
                Object cloak = new Object(null, "cape", new EntityList<Material>() { cloakMaterial }, null);
                cloak.Rarity = "uncommon";
                EquipOrReplaceArmor("cape", cloak);
            }

            else if (Type.ToLower() == "mercenary")
            {
                Material weaponMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object weapon = new Object(null, "shortsword", new EntityList<Material>() { weaponMaterial }, null);
                weapon.Rarity = "common";
                Inventory.Add(weapon);

                Material armorMaterial = Location.HomeCivilization.CulturalMetal;
                Object chestplate = new Object(null, "chestplate", new EntityList<Material>() { armorMaterial }, null);
                chestplate.Rarity = "common";
                EquipOrReplaceArmor("chestplate", chestplate);
            }

            else if (Type.ToLower() == "necromancer")
            {
                Material tomeMaterial = Location.HomeCivilization.CulturalSheet;
                Object tome = new Object(null, "book", new EntityList<Material>() { tomeMaterial }, null);
                tome.Rarity = "rare";
                tome.ApplyImbuements(3);
                Inventory.Add(tome);

                Material cloakMaterial = Location.HomeCivilization.CulturalCloth;
                Object cloak = new Object(null, "cape", new EntityList<Material>() { cloakMaterial }, null);
                cloak.Rarity = "uncommon";
                EquipOrReplaceArmor("cape", cloak);
            }

            else if (Type.ToLower() == "perceptomancer")
            {
                Material amuletMaterial = Location.HomeCivilization.CulturalGemstone;
                Object amulet = new Object(null, "amulet", new EntityList<Material>() { amuletMaterial }, null);
                amulet.Rarity = "uncommon";
                amulet.ApplyImbuements(2);
                Inventory.Add(amulet);
            }

            else if (Type.ToLower() == "scout")
            {
                Material weaponMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object weapon = new Object(null, "dagger", new EntityList<Material>() { weaponMaterial }, null);
                weapon.Rarity = "common";
                Inventory.Add(weapon);

                Material armorMaterial = Location.HomeCivilization.CulturalMetal;
                EquipOrReplaceArmor("chestplate", new Object(null, "chestplate", new EntityList<Material>() { armorMaterial }, null));

                Object cloak = new Object(null, "cape", new EntityList<Material>() { armorMaterial }, null);
                EquipOrReplaceArmor("cape", cloak);
            }

            else if (Type.ToLower() == "spatiomancer")
            {
                Material ringMaterial = Location.HomeCivilization.CulturalGemstone;
                Object ring = new Object(null, "amulet", new EntityList<Material>() { ringMaterial }, null);
                ring.Rarity = "epic";
                ring.ApplyImbuements(4);
                Inventory.Add(ring);

                Material bookMaterial = Location.HomeCivilization.CulturalSheet;
                Object book = new Object(null, "book", new EntityList<Material>() { bookMaterial }, null);
                book.Rarity = "uncommon";
                Inventory.Add(book);
            }

            else if (Type.ToLower() == "thief")
            {
                Material toolMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object tool = new Object(null, "war hammer", new EntityList<Material>() { toolMaterial }, null);
                tool.Rarity = "rare";
                tool.ApplyImbuements(0);
                Inventory.Add(tool);

                Material daggerMaterial = Game1.GameWorld.GetRandomMaterialByStrength(Game1.GameWorld.Metals, Level * 2);
                Object dagger = new Object(null, "dagger", new EntityList<Material>() { daggerMaterial }, null);
                dagger.Rarity = "common";
                Inventory.Add(dagger);

                Material clothingMaterial = Location.HomeCivilization.CulturalCloth;
                Object robe = new Object(null, "robe", new EntityList<Material>() { clothingMaterial }, null);
                robe.Rarity = "common";
                EquipOrReplaceArmor("robe", robe);
            }

            this.HasBeenKitted = true;
        }

        public void PopulateSelf(bool includeClothing)
        {
            //PHASE 1: BODY PARTS

            if (SelfPopulated)
            {
                return;
            }

            if (Race != null)
            {
                for (int i = 0; i < Race.BodyPartNames.Count(); i++)
                {
                    string partName = Race.BodyPartNames[i];
                    Material partMaterial = Game1.GameWorld.Materials[Race.BodyPartMaterials[i]];

                    Object O = new Object(null, partName, new EntityList<Material> { partMaterial }, false, false, null, this, 5, false, null, null, null, false);
                    BodyParts.Add(O);
                }
            }

            foreach (Object o in BodyParts)
            {
                o.IsBodyPart = true;
                o.Owner = this;
                o.Creator = this;
                o.UpdateNames(true, this, false);
            }


            if (Game1.GameWorld.rnd.Next(1, 10) == 1)
            {
                //reverse hands if this is true, like left handedness
                MainInteractionAppendage = FindBodyPart(Race.OffInteractionAppendage);
                OffInteractionAppendage = FindBodyPart(Race.MainInteractionAppendage);
            }
            else
            {
                //or jsut do this lololololol
                MainInteractionAppendage = FindBodyPart(Race.MainInteractionAppendage);
                OffInteractionAppendage = FindBodyPart(Race.OffInteractionAppendage);
            }




            //PHASE 2: CLOTHING

            if (includeClothing)
            {
                Material Cloth;

                if (HomeLocation != null && HomeLocation.HomeCivilization != null)
                {
                    Cloth = HomeLocation.HomeCivilization.CulturalCloth;
                }
                else
                {
                    Cloth = Game1.GameWorld.Civilizations[Game1.GameWorld.rnd.Next(Game1.GameWorld.Civilizations.Count())].CulturalCloth;
                }



                if (Location != null && Location.HomeCivilization != null)
                {
                    AddCulturalClothing(Location.HomeCivilization.CulturalHeadwear, Location.HomeCivilization.CulturalCloth);
                    AddCulturalClothing(Location.HomeCivilization.CulturalNeckwear, Location.HomeCivilization.CulturalCloth);
                    AddCulturalClothing(Location.HomeCivilization.CulturalBodywear, Location.HomeCivilization.CulturalCloth);
                    AddCulturalClothing(Location.HomeCivilization.CulturalLegwear, Location.HomeCivilization.CulturalCloth);
                    AddCulturalClothing(Location.HomeCivilization.CulturalHandwear, Location.HomeCivilization.CulturalCloth);
                    AddCulturalClothing(Location.HomeCivilization.CulturalFootwear, Location.HomeCivilization.CulturalCloth);
                }
                else
                {
                    Location L = Game1.GameWorld.AllLocations
                        .Where(location => location.HomeCivilization != null && Game1.GameWorld.SettlementTypes.Contains(location.Type))
                        .OrderBy(_ => Game1.GameWorld.rnd.Next())
                        .First();

                    if (L != null)
                    {
                        AddCulturalClothing(L.HomeCivilization.CulturalHeadwear, L.HomeCivilization.CulturalCloth);
                        AddCulturalClothing(L.HomeCivilization.CulturalNeckwear, L.HomeCivilization.CulturalCloth);
                        AddCulturalClothing(L.HomeCivilization.CulturalBodywear, L.HomeCivilization.CulturalCloth);
                        AddCulturalClothing(L.HomeCivilization.CulturalLegwear, L.HomeCivilization.CulturalCloth);
                        AddCulturalClothing(L.HomeCivilization.CulturalHandwear, L.HomeCivilization.CulturalCloth);
                        AddCulturalClothing(L.HomeCivilization.CulturalFootwear, L.HomeCivilization.CulturalCloth);
                    }
                }

                if (Location != null && Location.HomeCivilization != null && Location.HomeCivilization.Type != "druid")
                {

                    // Define a list of general clothing items that can be added
                    List<string> generalClothingItems = new List<string>
                    {
                        "small hat", "large hat", "hood", "cape", "robe", "amulet", "flair",
                        "left glove", "right glove", "left wristwrap", "right wristwrap",
                        "skirt", "shortsleeve shirt", "longsleeve shirt", "uppershirt",
                        "straps", "pants", "shorts", "kilt", "wraps",
                    };

                    // Add 0-1 or semirarely 2 random general clothing items
                    int numberOfItemsToAdd = Game1.GameWorld.rnd.NextDouble() < 0.2 ? 2 : Game1.GameWorld.rnd.Next(2);

                    for (int i = 0; i < numberOfItemsToAdd; i++)
                    {
                        string randomItem;
                        do
                        {
                            randomItem = generalClothingItems[Game1.GameWorld.rnd.Next(generalClothingItems.Count())];
                        } while (Clothing.Any(c => c.Type == randomItem && randomItem != "amulet"));

                        Clothing.Add(new Object(null, randomItem, new EntityList<Material>() { Cloth }, null));
                    }
                }
            }


            if(HomeLocation != null && HomeLocation.HomeCivilization != null && HomeLocation.HomeCivilization.Type == "druid")
            {
                Clothing.Clear();   // druids wear only their



                AddCulturalClothing(HomeLocation.HomeCivilization.CulturalHeadwear, Game1.GameWorld.Fibers[Game1.GameWorld.rnd.Next(Game1.GameWorld.Fibers.Count())]);
                AddCulturalClothing(HomeLocation.HomeCivilization.CulturalNeckwear, Game1.GameWorld.Fibers[Game1.GameWorld.rnd.Next(Game1.GameWorld.Fibers.Count())]);
                AddCulturalClothing(HomeLocation.HomeCivilization.CulturalBodywear, Game1.GameWorld.Fibers[Game1.GameWorld.rnd.Next(Game1.GameWorld.Fibers.Count())]);
                AddCulturalClothing(HomeLocation.HomeCivilization.CulturalLegwear, Game1.GameWorld.Fibers[Game1.GameWorld.rnd.Next(Game1.GameWorld.Fibers.Count())]);
                AddCulturalClothing(HomeLocation.HomeCivilization.CulturalHandwear, Game1.GameWorld.Fibers[Game1.GameWorld.rnd.Next(Game1.GameWorld.Fibers.Count())]);
                AddCulturalClothing(HomeLocation.HomeCivilization.CulturalFootwear, Game1.GameWorld.Fibers[Game1.GameWorld.rnd.Next(Game1.GameWorld.Fibers.Count())]);

                foreach(Object o in Clothing)
                {
                    o.DyedColor = "green";
                }

                SpellsKnown.Add(Game1.GameWorld.AllSpells.First(e => e.Metadata == "emergent growth"));
            }



            SelfPopulated = true;
        }

        public async void DepopulateSelf()
        {
            foreach (Object o in Clothing)
                o.Delete();

            Clothing.Clear();

            foreach (Object o in BodyParts)
                o.Delete();

            BodyParts.Clear();
        }


        public Architect(string name, string sex, Race race, int age, string role, EntityList<Object> inventory, Location location, District district, Block block, string destiny, int level, bool Historical) //leave level at 0 to autodetermine
        {
            Location = location;
            Block = block;
            District = district;

            ArchitectILookLike = this;

            

            HomeDistrict = district;
            HomeLocation = location;

            Brand = Game1.BrandIDs[Game1.GameWorld.rnd.Next(Game1.BrandIDs.Count)];
            BrandColor = Game1.Colors[Game1.GameWorld.rnd.Next(Game1.Colors.Count)];

            IsNaturalWriter = Game1.GameWorld.rnd.Next(20) == 1 ? true : false;

            VoiceType = Game1.GameWorld.rnd.Next(7);

            while (ColossalColoring != "" && ColossalColoring != "black" && ColossalColoring != "gray")
            {
                ColossalColoring = Game1.Colors[Game1.GameWorld.rnd.Next(Game1.Colors.Count)];
            }

            AddRandomPersonalities();

            FalsifiedName = Game1.GameWorld.GenerateUniqueArchitectName(this);

            if (level != 0)
            {
                Level = level;
            }
            else if (role != null)
            {
                Level = BackupProfessionToLevel[role];
            }
            else
            {
                Level = 1;
            }
            UpdateProficienciesToCurrentLevel();


            this.Historical = Historical;
            if(Historical)
            {
                Game1.GameWorld.AddHistorical(this);
            }



            MoralCompass = Game1.GameWorld.rnd.Next(-100, 101); //more is good, less is evil
            StabilityCompass = Game1.GameWorld.rnd.Next(-100, 101); //more is lawful, less is chaotic

            Name = name;
            Sex = sex;



            // Define the mannerisms list
            List<string> mannerisms = new List<string>(Game1.Mannerisms);

            // Shuffle the mannerisms list using Game1.GameWorld.rnd
            var shuffledMannerisms = mannerisms
                .OrderBy(_ => Game1.GameWorld.rnd.Next())
                .ToList();


            // Assign unique values from the shuffled list to each mannerism property
            TruthfulMannerism = shuffledMannerisms[0];
            LyingMannerism = shuffledMannerisms[1];
            UnsureMannerism = shuffledMannerisms[2];
            DerailingMannerism = shuffledMannerisms[3];
            FlirtatiousMannerism = shuffledMannerisms[4];

            if (Location != null)
            {
                if (Location.Library != null)
                {
                    
                    var validBooks = Location.Library.HistoricalObjects
                        .Where(o => o.CompositionContent != null)
                        ;

                    if (validBooks.Any())
                    {
                        FavoriteBook = validBooks[Game1.GameWorld.rnd.Next(validBooks.Count())];
                    }
                    else
                    {
                        FavoriteBook = null;
                    }
                }
            }


            if (District != null)
            {
                int number = Game1.GameWorld.rnd.Next(1, 5);

                // Convert HashSet to a shuffled list, excluding the current architect
                Contacts = new EntityList<Architect>(
                    District.DistrictArchitects
                        .Where(a => a != this) // Exclude current architect
                        .OrderBy(_ => Game1.GameWorld.rnd.Next()) // Shuffle the architects randomly
                        .Take(number) // Take up to the desired number of architects
                );

                // Now Contacts contains 1-4 unique architects excluding "this"
            }




            List<int> SkillValues = new List<int>() { 1, 2, 3, 4, 5, 6, 7 };
            // Shuffle the SkillValues list
            ShuffleGenList(SkillValues);

            // Assign values to each skill
            Strength = SkillValues[0];
            Agility = SkillValues[1];
            Dexterity = SkillValues[2];
            Endurance = SkillValues[3];
            Creativity = SkillValues[4];
            Charisma = SkillValues[5];
            Focus = SkillValues[6];

            var shuffledDomains = new EntityList<Entity>(Game1.GameWorld.Domains).ShuffleNew();

            int domainCount = Game1.GameWorld.rnd.Next(1, 8);
            AlignedDomains = new EntityHashSet<Entity>(shuffledDomains.Take(domainCount));

            if (Sex == "male")
            {
                Pronoun = "he";
                PossessivePronoun = "his";
                ObjectivePronoun = "him";
            }
            else if (Sex == "female")
            {
                Pronoun = "she";
                PossessivePronoun = "her";
                ObjectivePronoun = "her";
            }

            Race = race;

            if (Race != null)
            {
                Powers.AddRange(Race.Powers);
            }

            NaturalArmor = race.NaturalArmor;
            OppositionTags.AddRange(Race.OppositionTags);

            BirthdayCycle = Math.Round((Game1.GameWorld != null ? Game1.GameWorld.Cycle : 0) - age * 290_304_000.0);

            if (inventory == null)
            {
                Inventory = new EntityList<Object>();
            }
            else
            {
                Inventory = inventory;
            }


            if (role != null && role != "")
            {
                Profession = role;
            }
            else
            {
                Profession = "indolent";
            }


            Destiny = destiny;
            Loaded = false;


            FavoriteCultureField = Game1.CultureSchools[Game1.GameWorld.rnd.Next(Game1.CultureSchools.Count())];
            FavoriteScienceField = Game1.ScienceSchools[Game1.GameWorld.rnd.Next(Game1.ScienceSchools.Count())];
            FavoriteMagicField = Game1.MagicSchools[Game1.GameWorld.rnd.Next(Game1.MagicSchools.Count())];

            FavoriteColor = Game1.Colors[Game1.GameWorld.rnd.Next(Game1.Colors.Count())];
            FavoriteGemstone = Game1.GameWorld.Gemstones[Game1.GameWorld.rnd.Next(Game1.GameWorld.Gemstones.Count())];
            FavoriteStone = Game1.GameWorld.Stones[Game1.GameWorld.rnd.Next(Game1.GameWorld.Stones.Count())];
            FavoriteWood = Game1.GameWorld.Woods[Game1.GameWorld.rnd.Next(Game1.GameWorld.Woods.Count())];
            FavoriteMetal = Game1.GameWorld.Metals[Game1.GameWorld.rnd.Next(Game1.GameWorld.Metals.Count())];
            FavoriteCloth = Game1.GameWorld.Cloths[Game1.GameWorld.rnd.Next(Game1.GameWorld.Cloths.Count())];

            DestinyArrivalYear = Game1.GameWorld.rnd.Next(18, 45);

            double NextGaussian(SerializableRandom r, double mean = 0, double stdDev = 1)
            {
                double u1 = r.NextDouble(); // Uniform(0,1] random doubles
                double u2 = r.NextDouble();
                double randStdNormal = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Sin(2.0 * Math.PI * u2); // Random normal(0,1)
                double randNormal = mean + stdDev * randStdNormal; // Random normal(mean,stdDev)
                return randNormal;
            }

            if (Game1.GameWorld.HumanoidRaces.Contains(Race))
            {
                if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                {
                    DoIDieOfOldAge = false;
                    // Generate a normally distributed value centered around current age + 20
                    double rand = NextGaussian(Game1.GameWorld.rnd, Age + 20, 15); // Mean = Age + 20, StdDev = 15

                    TerminalAge = (int)rand;

                    // Ensure it's at least 5 years more than current age
                    if (TerminalAge < Age + 5)
                    {
                        TerminalAge = Age + 5;
                    }
                }
                else
                {
                    DoIDieOfOldAge = true;
                    // Old age comes around 95, within 80 to 115 (it used to run from the 50s to past 150)
                    double rand = NextGaussian(Game1.GameWorld.rnd, 95, 8);
                    TerminalAge = Math.Clamp((int)rand, 80, 115);
                }
            }
            else
            {
                DoIDieOfOldAge = false;
                TerminalAge = 13371337;
            }

            if (Profession == "scholar")
            {
                int ScholarDecider = Game1.GameWorld.rnd.Next(1, 16);

                if (ScholarDecider < 3)
                {
                    ScholarType = "mage";
                }
                else if (ScholarDecider < 6)
                {
                    ScholarType = "engineer";
                }
                else if (ScholarDecider < 9)
                {
                    ScholarType = "entertainer";
                }
                else if (ScholarDecider < 11)
                {
                    ScholarType = "artificer";
                }
                else if (ScholarDecider < 13)
                {
                    ScholarType = "bard";
                }
                else if (ScholarDecider < 15)
                {
                    ScholarType = "sage";
                }
                else
                {
                    ScholarType = "luminary";
                }
            }

            Energy = MaxEnergy;

            if (Reputation >= 0 && HireableArchs.Contains(this.Profession) && Historical)
            {
                Game1.GameWorld.Hireables.Add(this);
            }

            if(Race.Name.Contains("shiba") || Race.Name == "shobe")
            {
                Charisma = 1337;
            }




            if (Location != null && Name != "")
            {
                Game1.GameWorld.SubjectsToWriteAbout.Add(this);
            }



            if(Race.Name == "debtshiba")
            {
                SpellsKnown.AddRange(Game1.GameWorld.AllSpells);
                Charisma = 1337;
                Dexterity = 1337;
                Strength = 1337;
                Focus = 1337;
                Endurance = 1337;
                Agility = 1337;
                Creativity = 1337;
            }

            UpdateNames();
        }

        public Object FindBodyPart(string objectType)
        {
            foreach (var bodyPart in BodyParts)
            {
                if (bodyPart.Type == objectType)
                {
                    return bodyPart;
                }
            }

            return null;
        }

        public string GetNonZeroPathLevels()
        {
            var paths = new List<string>();

            if (PathOfShadowLevel > 0)
            {
                paths.Add(Loc.En("architect.shadow_lvl", ("pathOfShadowLevel", PathOfShadowLevel)));
            }
            if (PathOfLifeLevel > 0)
            {
                paths.Add(Loc.En("architect.life_lvl", ("pathOfLifeLevel", PathOfLifeLevel)));
            }
            if (PathOfDeathLevel > 0)
            {
                paths.Add(Loc.En("architect.death_lvl", ("pathOfDeathLevel", PathOfDeathLevel)));
            }
            if (PathOfStarsLevel > 0)
            {
                paths.Add(Loc.En("architect.stars_lvl", ("pathOfStarsLevel", PathOfStarsLevel)));
            }
            if (PathOfHeatLevel > 0)
            {
                paths.Add(Loc.En("architect.heat_lvl", ("pathOfHeatLevel", PathOfHeatLevel)));
            }
            if (PathOfBodyLevel > 0)
            {
                paths.Add(Loc.En("architect.body_lvl", ("pathOfBodyLevel", PathOfBodyLevel)));
            }
            if (PathOfRealityLevel > 0)
            {
                paths.Add(Loc.En("architect.reality_lvl", ("pathOfRealityLevel", PathOfRealityLevel)));
            }
            if (PathOfLightLevel > 0)
            {
                paths.Add(Loc.En("architect.light_lvl", ("pathOfLightLevel", PathOfLightLevel)));
            }
            if (PathOfTimeLevel > 0)
            {
                paths.Add(Loc.En("architect.time_lvl", ("pathOfTimeLevel", PathOfTimeLevel)));
            }
            if (PathOfIllusionsLevel > 0)
            {
                paths.Add(Loc.En("architect.illusions_lvl", ("pathOfIllusionsLevel", PathOfIllusionsLevel)));
            }
            if (PathOfEtherealityLevel > 0)
            {
                paths.Add(Loc.En("architect.ethereality_lvl", ("pathOfEtherealityLev", PathOfEtherealityLevel)));
            }
            if (PathOfVoidLevel > 0)
            {
                paths.Add(Loc.En("architect.void_lvl", ("pathOfVoidLevel", PathOfVoidLevel)));
            }
            if (PathOfStormsLevel > 0)
            {
                paths.Add(Loc.En("architect.storms_lvl", ("pathOfStormsLevel", PathOfStormsLevel)));
            }
            if (PathOfForgeLevel > 0)
            {
                paths.Add(Loc.En("architect.forge_lvl", ("pathOfForgeLevel", PathOfForgeLevel)));
            }
            if (PathOfLoreLevel > 0)
            {
                paths.Add(Loc.En("architect.lore_lvl", ("pathOfLoreLevel", PathOfLoreLevel)));
            }
            if (PathOfSoulLevel > 0)
            {
                paths.Add(Loc.En("architect.soul_lvl", ("pathOfSoulLevel", PathOfSoulLevel)));
            }

            return paths.Count() > 0 ? $"PATHS: {string.Join(", ", paths)}" : Loc.En("architect.no_paths_have_levels_above_0");
        }

        public int EscapeChance() => Escape.Odds(this).Chance;

        // a won step stays won while it's being taken: one block, one roll
        public double BrokeFreeCycle { get; set; } = -1;
        bool BreakAway()
        {
            if (CombatCycles > 0 && Game1.GameWorld.rnd.Next(100) >= EscapeChance())
            {
                return false;
            }
            BrokeFreeCycle = Game1.GameWorld.Cycle;
            return true;
        }
        bool StillFree() => CombatCycles == 0 || (BrokeFreeCycle >= 0 && Game1.GameWorld.Cycle - BrokeFreeCycle <= 40 + 25 / Math.Max(0.1, Speed)) || BreakAway();

        void CutOff()
        {
            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                AnnounceToParty(Loc.S("architect.you_are_cut_off_from_your"), Color.OrangeRed, new EntityList<Entity>());
            }
            CooldownCycles += (int)Math.Round(25 / Speed);
        }

        public void AssignSpells()
        {
            if (Race == Game1.GameWorld.GetRace("debtshiba"))
            {
                SpellcastingPower = 15;
                for (int i = 0; i < 4; i++)
                {
                    AddSpell();
                }
            }
            else if (Profession == "archbard" || Profession == "archluminary" ||
            Profession == "archartificer")
            {
                SpellcastingPower = 5;
                for (int i = 0; i < 4; i++)
                {
                    AddSpell();
                }
            }
            else if (Profession == "warlock" || Profession == "sorcerer")
            {
                SpellcastingPower = 2;   // spells cast per turn
                Focus = Math.Max(Focus, 8);
                Endurance = Math.Max(Endurance, 6);
                for (int i = 0; i < 4; i++)
                {
                    AddSpell();
                }
            }
            else if (
                     Profession == "necromancer" || Profession == "spatiomancer" ||
                     Profession == "perceptomancer" || Profession == "conjumancer" ||
                     Profession == "fractalmancer")
            {
                SpellcastingPower = 2;
                for (int i = 0; i < 3; i++)
                {
                    AddSpell();
                }
            }
            else if (Profession == "elemental")
            {
                SpellcastingPower = 3;
                AddSpell();
            }
            else if (Profession == "archmage")
            {
                SpellcastingPower = 2;
                for (int i = 0; i < 2; i++)
                {
                    AddSpell();
                }
            }
            else if (Profession == "mage" || Profession == "magician")
            {
                SpellcastingPower = 1;
                for (int i = 0; i < 2; i++)
                {
                    AddSpell();
                }
            }



            if (SpellcastingPower > 1 && Race.Name != "debtshiba")
            {
                // Helper to handle possessive form
                string possessive = Name.EndsWith("s") ? Name + "'" : Name + "'s";

                List<(string, string, string, string)> Gifts = new List<(string, string, string, string)>
                {
                    (
                        possessive + (" " + Loc.En("architect.amulet_of_extinguishing")),
                        "extinguishing",
                        Loc.En("architect.wearing_this_amulet_your_energy_loss"),
                        "aquamarine"
                    ),
                    (
                        possessive + (" " + Loc.En("architect.amulet_of_sight")),
                        "sight",
                        Loc.En("architect.wearing_this_amulet_spells_no_longer"),
                        "topaz"
                    ),
                    (
                        possessive + (" " + Loc.En("architect.amulet_of_stability")),
                        "stability",
                        Loc.En("architect.wearing_this_amulet_destabilization_reduces_reaction"),
                        "diamond"
                    ),
                    (
                        possessive + (" " + Loc.En("architect.amulet_of_carnage")),
                        "carnage",
                        Loc.En("architect.wearing_this_amulet_pain_never_makes"),
                        "ruby"
                    ),
                    (
                        possessive + (" " + Loc.En("architect.amulet_of_phasing")),
                        "phasing",
                        Loc.En("architect.wearing_this_amulet_you_are_20"),
                        "tanzanite"
                    )
                };


                (string fullName, string shortName, string description, string material) Gift = Gifts[Game1.GameWorld.rnd.Next(5)];

                Object O = new Object(Gift.fullName, "amulet", new EntityList<Material>() { Game1.GameWorld.Gemstones.First(m => m.Name == Gift.material)}, this);
                O.Description = Gift.description;
                O.AmuletGift = Gift.shortName;
                Clothing.Add(O);
            }
        }

        public void AddSpell()
        {
            List<string> OffensiveSpells = new List<string> { "water bolt", "chaos flare", "flash flame", "ice shock" };

            EntityList<Entity> unknownSpells = Game1.GameWorld.AllSpells
                .Where(spell => OffensiveSpells.Contains(spell.Metadata) && !SpellsKnown.Contains(spell));

            if (unknownSpells.Count() > 0)
            {
                SpellsKnown.Add(unknownSpells[Game1.GameWorld.rnd.Next(unknownSpells.Count())]);
            }
        }


        double CalculateLegSpeedModifier(int numberOfLegs)
        {
            // Adjusting for new effects of leg counts
            if (numberOfLegs == 0)
            {
                return 0.1; // 1/10 speed if no legs
            }
            else if (numberOfLegs == 1)
            {
                return 0.6; // 3/5 speed if one leg
            }
            else if (numberOfLegs == 2)
            {
                return 1.0; // Full speed if two legs
            }
            else // Diminishing returns for each leg above 2
            {
                double extraLegsModifier = 0.1 * (numberOfLegs - 2); // 0.1 boost per additional leg
                return 1.0 + Math.Min(extraLegsModifier, 0.5); // Cap at an additional 0.5
            }
        }

        public double Speed = 1.0;

        public double GetSpeed(bool Recursive, bool considerWeight = true)
        {
            if (!Recursive)
            {
                Party p = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                if (p != null && p.Architects.Contains(this) && Game1.MassTravelOrderMode)
                {
                    double minSpeed = double.MaxValue;

                    foreach (Architect a in p.Architects)
                    {
                        double partySpeed = a.GetSpeed(true, considerWeight);
                        if (partySpeed < minSpeed)
                        {
                            minSpeed = partySpeed;
                        }
                    }

                    return Math.Max(0.1, Math.Round(minSpeed, 2)); // Slowest speed among party
                }
            }

            const double BaseSpeed = 1.0; // Normalized average speed
            const double WeightEffectModifier = 0.5; // Constant to adjust the total effect of weight

            int numberOfLegs = BodyParts.Count(part => new[] { "leg", "tentacle", "wing", "fin", "sludge", "sphere", "shard" }
                                              .Any(term => part.Type.Contains(term)));
            double legSpeedModifier = CalculateLegSpeedModifier(numberOfLegs);
            int agility = Agility;
            // 0.95 + 0.03 per point
            double baseModifier = 0.95;
            double increment = 0.03;
            double agilityModifier = baseModifier + (agility * increment); // Adjusted to keep speed not too high

            double totalWeight = 0.0;
            if (considerWeight)
            {
                // worn things count for less than carried ones
                totalWeight = Inventory.Sum(item => item.IsMagical ? item.Weight * 0.2 : item.SpecialLooted ? item.Weight * 0.25 : item.Weight)
                           + Clothing.Sum(item => item.IsMagical ? item.Weight * 0.2 : item.Weight * 0.4);
            }

            int endurance = Endurance;
            double excessWeight = Math.Max(0, totalWeight - 1000); // Considering weight above 1000g
            double penalty = excessWeight / 10000; // Halved penalty for weight
            double enduranceModifier = 1 - (0.025 * (endurance - 1)); // Halved impact of endurance
            double weightPenaltyModifier = Math.Max(0.3, 1 - (penalty * enduranceModifier * WeightEffectModifier));
            double radiantPenalty = RadiantCycles > 0 ? 0.8 : 1.0;
            double bodyPathBonus = PathOfBodyLevel >= 8 ? 1.3 : 1.0;
            if (PathOfTimeLevel >= 2)
            {
                bodyPathBonus *= 1.05; // Path of Time LVL 2: Quickened
            }
            bodyPathBonus *= PathLore.SpeedMult(this);          // Path of Lore: The Quetzal +5%, The Day -1%
            double movementBonus = MovementMode == "sprinting" ? 1.3 : (MovementMode == "walking" ? 1.0 : 0.7);
            double boostedBonus = BoostedCycles > 0 ? 1.5 : 1.0;

            double racePace = Race != null && Game1.GameWorld != null && Race == Game1.GameWorld.GetRace("luminarch") ? 0.96 : 1.0;   // luminarch: 4% slower (for +10% energy)
            double rawSpeed = BaseSpeed * legSpeedModifier * agilityModifier * weightPenaltyModifier * radiantPenalty * bodyPathBonus * movementBonus * boostedBonus * Adrenaline * racePace;

            if (OnGround)
            {
                rawSpeed = rawSpeed / (2.0 - (Focus * 0.05));
            }

            return Math.Max(0.1, Math.Round(rawSpeed, 2)); // Rounding to the nearest two decimal places
        }




        public string GetDescription(int value)
        {
            switch (value)
            {
                case 0: return "non-existent";
                case 1: return "terrible";
                case 2: return "poor";
                case 3: return "average";
                case 4: return "good";
                case 5: return "excellent";
                case 6: return "superior";
                case 7: return "exceptional";
                case 8: return "unbelievable";
                case 9: return "unfathomable";
                case 10: return "mythical";
                default: return "archancient"; // In case of greater than 10 value
            }
        }
        public string CheckEnergyLevel()
        {
            double ratio = (double)(Energy / MaxEnergy);
            if (ratio == 0 || this.IsAlive == false)
            {
                return (Pronoun + (" " + Loc.En("architect.is_dead")));
            }
            if (ratio < 0.2)
            {
                return (Pronoun + (" " + Loc.En("architect.appears_on_the_verge_of_collapse")));
            }
            else if (ratio < 0.4)
            {
                return (Pronoun + (" " + Loc.En("architect.is_not_looking_very_healthy")));
            }
            else if (ratio < 0.6)
            {
                return (Pronoun + (" " + Loc.En("architect.is_looking_somewhat_dim")));
            }
            else if (ratio < 0.8)
            {
                return (Pronoun + (" " + Loc.En("architect.is_looking_just_fine")));
            }
            else
            {
                return (Pronoun + (" " + Loc.En("architect.looks_perfectly_healthy")));
            }
        }
        public string DescribeArchitectInventory()
        {
            Dictionary<string, int> inventoryItemCounts = new Dictionary<string, int>();
            Dictionary<string, int> clothingItemCounts = new Dictionary<string, int>();

            // Function to add an item to the dictionary
            void AddItem(Dictionary<string, int> itemCounts, Object item)
            {
                if (item != null && item.ReferredToNames.Any())
                {
                    string itemName = item.ReferredToNames[0];
                    if (!itemCounts.ContainsKey(itemName))
                    {
                        itemCounts[itemName] = 0;
                    }
                    itemCounts[itemName]++;
                }
            }

            // Add right and left hand objects
            AddItem(inventoryItemCounts, MainHeldObject);
            AddItem(inventoryItemCounts, OffHeldObject);

            // Add inventory items
            foreach (Object o in Inventory)
            {
                AddItem(inventoryItemCounts, o);
            }

            // Add clothing items
            foreach (Object c in Clothing)
            {
                if(c.Type != "undergarment" && c.Type != "brassiere")
                {
                    AddItem(clothingItemCounts, c);
                }
            }

            // Describe hand objects
            string DescribeAppendageObject(Object appendageObject, string appendage)
            {
                if (appendageObject != null && appendageObject.ReferredToNames.Any())
                {
                    string article = "aeiouAEIOU".Contains(appendageObject.ReferredToNames[0][0]) ? "an " : "a ";
                    return Loc.En("architect.has_in", ("pronoun", Pronoun), ("article", article), ("appendageObject", appendageObject.ReferredToNames[0]), ("possessivePronoun", PossessivePronoun), ("appendage", appendage));
                }
                else
                {
                    return Loc.En("architect.is_empty", ("possessivePronoun", PossessivePronoun), ("appendage", appendage));
                }
            }

            // Get the dominant and off appendages
            Object dominantAppendage = MainInteractionAppendage; // or whichever property refers to the dominant appendage
            Object dominantHeldObject = MainHeldObject;
            string dominantAppendageName = MainInteractionAppendage.Type;

            Object offAppendage = OffInteractionAppendage;
            Object offHeldObject = OffHeldObject;
            string offAppendageName = OffInteractionAppendage.Type;

            // Append the description
            StringBuilder description = new StringBuilder();
            description.Append(DescribeAppendageObject(dominantHeldObject, dominantAppendageName));
            description.Append((Loc.En("race.and") + " "));
            description.Append(DescribeAppendageObject(offHeldObject, offAppendageName));
            description.Append(".");

            // Describe inventory
            if (inventoryItemCounts.Count > 0)
            {
                description.Append((" " + Loc.En("architect.is_carrying", ("pronoun", Pronoun)) + " "));
                List<string> inventoryDescriptions = inventoryItemCounts.Select(kvp =>
                {
                    string itemName = kvp.Key;
                    int count = kvp.Value;
                    string article = "aeiouAEIOU".Contains(itemName[0]) ? "an " : "a ";
                    string pluralForm = itemName.EndsWith("s") ? itemName + Loc.En("architect.es") : itemName + "s";
                    return count == 1 ? $"{article}{itemName}" : $"{count} {pluralForm}";
                }).ToList();

                if (inventoryDescriptions.Count > 1)
                {
                    string lastItem = inventoryDescriptions.Last();
                    inventoryDescriptions.RemoveAt(inventoryDescriptions.Count - 1);
                    description.Append(string.Join(", ", inventoryDescriptions));
                    description.Append((Loc.En("race.and") + " ") + lastItem);
                }
                else
                {
                    description.Append(inventoryDescriptions[0]);
                }
            }

            if (description[description.Length - 1] != '.')
            {
                description.Append('.');
            }

            // Describe clothing
            if (clothingItemCounts.Count > 0)
            {
                description.Append((" " + Loc.En("architect.is_wearing", ("T", Game1.Capitalize(Pronoun))) + " "));
                List<string> clothingDescriptions = clothingItemCounts.Select(kvp =>
                {
                    string itemName = kvp.Key;
                    int count = kvp.Value;
                    string article = "aeiouAEIOU".Contains(itemName[0]) ? "an " : "a ";
                    string pluralForm = itemName.EndsWith("s") ? itemName + Loc.En("architect.es") : itemName + "s";
                    return count == 1 ? $"{article}{itemName}" : $"{count} {pluralForm}";
                }).ToList();

                if (clothingDescriptions.Count > 1)
                {
                    string lastClothingItem = clothingDescriptions.Last();
                    clothingDescriptions.RemoveAt(clothingDescriptions.Count - 1);
                    description.Append(string.Join(", ", clothingDescriptions));
                    description.Append((Loc.En("race.and") + " ") + lastClothingItem);
                }
                else
                {
                    description.Append(clothingDescriptions[0]);
                }
            }

            if (description[description.Length - 1] != '.')
            {
                description.Append('.');
            }

            return description.ToString();
        }   


        public (int sustain, int parry, int block, int duck, int jump, int roll, int disarm, int redirect) CalculateSuccessChances(Attack attack, int ReactionModifierInt, Architect Attacker, int attackersProficiency)
        {

            if (UnconsciousCycles > 0 || HoldCycles > 0)
            {
                return (0, 0, 0, 0, 0, 0, 0, 0);
            }

            if (!AbjuredThisDistrict && this.Invocations.Contains("abjuration"))
            {
                return (100, 100, 100, 100, 100, 100, 100, 100);
            }

            double GetResistance(string DamageType) => DamageType switch
            {
                "thrashing" => ExtraThrashingResistancePercentage,
                "piercing" => ExtraPiercingResistancePercentage,
                "slashing" => ExtraSlashingResistancePercentage,
                _ => ExtraBashingResistancePercentage,
            };

            double resistanceMultiplier = GetResistance(attack.Weapon?.DamageType ?? "bashing");

            int CalculateChance(double proficiency, int baseChance, int multiplier)
            {
                int chance = (int)Math.Round(baseChance + (proficiency * multiplier));
                chance = (int)(chance * resistanceMultiplier);
                return chance;
            }

            // Prepare raw (unmodified) chances
            int sustainChance = 0;

            bool targetAffectsJump = attack.Target.Type.Contains("head") || attack.Target.Type.Contains("neck") ||
                                     attack.Target.Type.Contains("eye") || attack.Target.Type.Contains("tooth") ||
                                     attack.Target.Type.Contains("core") || attack.Target.Type.Contains("shoulder");
            bool targetAffectsDuck = attack.Target.Type.Contains("shard") || attack.Target.Type.Contains("leg") ||
                                     attack.Target.Type.Contains("foot");

            int ModifyChanceBasedOnTarget(int chance, bool decrease) => (int)(chance * (decrease ? 0.8f : 1.0f));

            bool isNecessaryBodyPart = this.Race.NecessaryBodyParts.Contains(attack.Target.Type);
            float necessaryBodyPartMultiplier = isNecessaryBodyPart ? 1.15f : 1.0f;

            Architect targetOwner = attack.Target.Owner as Architect ?? this;   // (the defender: this character)

            int parryChance = ApplyRandomMultiplier(CalculateChance(ProficiencyEffect(GetProficiency("parrying")) * ExtraWeaponReactionChancePercentage, 50, 4), ReactionModifierInt, 1);
            string[] parryWeaponTypes = { "shortsword", "longsword", "battle axe", "rapier", "mace" };
            bool leftHandParryWeapon = targetOwner.OffHeldObject != null && parryWeaponTypes.Contains(targetOwner.OffHeldObject.Type);
            bool rightHandParryWeapon = targetOwner.MainHeldObject != null && parryWeaponTypes.Contains(targetOwner.MainHeldObject.Type);
            if (!leftHandParryWeapon)
            {
                parryChance = (int)(parryChance * 0.9f);
            }
            if (!rightHandParryWeapon)
            {
                parryChance = (int)(parryChance * 0.9f);
            }

            int blockChance = 0;
            if (targetOwner.OffHeldObject?.Type == "shield" || targetOwner.MainHeldObject?.Type == "shield")
            {
                int shieldToughness = (targetOwner.OffHeldObject?.Materials?[0].Toughness ?? 0) +
                                      (targetOwner.MainHeldObject?.Materials?[0].Toughness ?? 0);
                blockChance = ApplyRandomMultiplier(CalculateChance(ProficiencyEffect(GetProficiency("blocking")) * ExtraShieldEffectivenessPercentage, 50 + shieldToughness, 4), ReactionModifierInt, 2);
            }

            int baseDuckChance = CalculateChance(ProficiencyEffect(GetProficiency("dodging")) * (ExtraDodgeChancePercentage + (DismissalCycles > 0 ? 0.05 : 0)), 50, 4);
            int baseJumpChance = CalculateChance(ProficiencyEffect(GetProficiency("dodging")) * (ExtraDodgeChancePercentage + (DismissalCycles > 0 ? 0.05 : 0)), 50, 4);

            int duckChance = targetAffectsDuck ? ModifyChanceBasedOnTarget(baseDuckChance, true) : baseDuckChance;
            int jumpChance = targetAffectsJump ? ModifyChanceBasedOnTarget(baseJumpChance, true) : baseJumpChance;

            int rollChance = ApplyRandomMultiplier(CalculateChance(ProficiencyEffect(GetProficiency("dodging")) * ExtraDodgeChancePercentage, 30, 4), ReactionModifierInt, 5);
            int disarmChance = ApplyRandomMultiplier(CalculateChance(ProficiencyEffect(GetProficiency("disarming")), 15, 6), ReactionModifierInt, 6);
            int redirectChance = ApplyRandomMultiplier(CalculateChance(ProficiencyEffect(GetProficiency("redirection")) * ExtraWeaponReactionChancePercentage, 40, 4), ReactionModifierInt, 7);

            // === DEFERRED FINAL MODIFIERS ===

            // Base multiplier setup
            float multiplier = 1.0f;
            if (DestabilizedCycles > 0)
            {
                multiplier *= (ActiveGifts.Contains("stability") ? 0.7f : 0.5f);
            }
            if (Attacker.PlantCycles > 0)
            {
                multiplier *= 1.3f;
            }

            foreach (Object o in Attacker.Clothing)
                if (!o.IsWearable)
                {
                    multiplier *= 0.95f;
                }

            float attackersProficiencyImpact = 1.0f - (attackersProficiency * 0.03f);
            float blindnessModifier = BlindCycles > 0 ? 0.5f : 1f;

            // Weight
            int CalculateTotalWeight(IEnumerable<Object> objects)
            {
                int totalWeight = 0;
                foreach (var obj in objects)
                {
                    totalWeight += (int)(obj.Weight);
                    if (obj.ContainedObjects != null && obj.ContainedObjects.Any())
                    {
                        totalWeight += CalculateTotalWeight(obj.ContainedObjects);
                    }
                }
                return totalWeight;
            }

            int totalWeight = CalculateTotalWeight(this.Inventory)
                              + CalculateTotalWeight(this.Clothing)
                              + (this.OffHeldObject != null ? CalculateTotalWeight(new[] { this.OffHeldObject }) : 0)
                              + (this.MainHeldObject != null ? CalculateTotalWeight(new[] { this.MainHeldObject }) : 0);

            float weightImpact = 1.0f - (totalWeight / 1000f * 0.02f);
            multiplier *= weightImpact;

            // Exposure
            float exposureImpact = Math.Clamp(1.0f - (attack.Target.Exposure / 200f), 0f, 1f);
            multiplier *= exposureImpact;

            // Reaction bonus
            int backflipBonus = ReactionBoostCycles > 0 ? 30 : 0;

            // === APPLY FINAL MULTIPLIERS TO CHANCES ===
            float finalModifier = multiplier * attackersProficiencyImpact * necessaryBodyPartMultiplier * blindnessModifier;
            if (SoulburnCycles > 0)
            {
                finalModifier *= 1.1f; // Path of Soul: soulburn, +10% reaction chance
            }
            finalModifier *= PathLore.ReactionMult(this);    // Path of Lore: The Shade, x1.15 in low light
            int felae = PathLore.FelaeBonus(this);           // Path of Lore: The Felae, +5 points to roll and duck

            return (
                sustainChance,
                Math.Clamp((int)(parryChance * finalModifier) + backflipBonus, 0, 100),
                Math.Clamp((int)(blockChance * finalModifier) + backflipBonus, 0, 100),
                Math.Clamp((int)(duckChance * finalModifier) + backflipBonus + felae, 0, 100),
                Math.Clamp((int)(jumpChance * finalModifier) + backflipBonus, 0, 100),
                Math.Clamp((int)(rollChance * finalModifier) + backflipBonus + felae, 0, 100),
                Math.Clamp((int)(disarmChance * finalModifier) + backflipBonus, 0, 100),
                Math.Clamp((int)(redirectChance * finalModifier) + backflipBonus, 0, 100)
            );
        }


        // Random multiplier function
        private int ApplyRandomMultiplier(int baseChance, int ReactionModifierInt, int actionIndex)
        {
            // Create a unique seed based on ReactionModifierInt and actionIndex
            int uniqueSeed = ReactionModifierInt + actionIndex * 1000; // Ensure actionIndex significantly changes the seed
            Random random = new Random(uniqueSeed);

            // Generate a multiplier in the range of -15 to +15
            int adjustment = random.Next(-15, 16); // Random number between -15 and 15 (inclusive)

            // Apply this adjustment to the base chance
            int adjustedChance = baseChance + adjustment;

            // Ensure the adjusted chance is between 0 and 100
            return Math.Clamp(adjustedChance, 0, 100);
        }


        public double PainTolerance => 100 + 10 * Math.Max(0, Focus);

        public double PainTakenMultiplier => Math.Max(0.1, 1 - 0.1 * Focus);

        public bool CanStand()
        {
            HashSet<string> validTypes = new HashSet<string> { "leg", "tentacle", "wing", "fin", "sludge", "sphere", "shard" };

            return BodyParts
                .Where(bp => validTypes.Any(type => bp.Type.Contains(type)) && bp.Integrity >= PathLore.StandIntegrity(this))   // (The Moari: 15)
                .Take(2)
                .Count() == 2;
        }


        public int MaxEnergy
        {
            get
            {
                int max = (Endurance * 4) + 100;

                // racial trade-offs
                if (Race == Game1.GameWorld.GetRace("luminarch"))
                {
                    max += (int)(max * 0.1);    // +10% max energy (and 4% slower: GetSpeed)
                }
                else if (Race == Game1.GameWorld.GetRace("nightfell"))
                {
                    max -= (int)(max * 0.04);   // -4% max energy (for +12% attack power)
                }

                if (Game1.EnergySizeMultipliers.ContainsKey(Race.Size))
                {
                    max = (int)(max * Game1.EnergySizeMultipliers[Race.Size]);
                }

                // Path of Lore: The Prism +5%, The Day +5%, The Night -2% (PathLore.cs)
                double loreEnergy = PathLore.MaxEnergyMult(this);
                if (loreEnergy != 1)
                {
                    max = (int)(max * loreEnergy);
                }

                max += MaxEnergyMod;
                max += MaxEnergyInspiration ? 5 : 0;

                if(this.IsUndead)
                {
                    max /= 5;
                }

                // multiplayer scaling: everyone outside the party has m times the energy (EnemyScaling.cs)
                double scale = EnemyScaling.Of(this);
                if (scale != 1)
                {
                    max = (int)Math.Round(max * scale);
                }

                return max;
            }
        }

        public Room SearchRoom = null;


        public bool TemporarilyIncapacitated()
        {
            if (CooldownCycles == 0 && FractalCycles == 0)
            {
                return false;
            }
            else
            {
                return true;
            }
        }

        void ShedPlainClothes()
        {
            var w = Game1.GameWorld;
            if (w == null || w.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(this) == true)
            {
                return;
            }
            var shed = Clothing.Where(o => o != null && string.IsNullOrEmpty(o.Name) && !o.IsMagical && o.Imbuements.Count == 0
                                           && o.Type != "brassiere" && o.Type != "undergarment"
                                           && o.Materials.Count > 0 && w.Cloths.Contains(o.Materials[0]) && o.ID % 3 != 0).ToList();
            foreach (var o in shed) { Clothing.Remove(o); o.Delete(); }
        }

        public void DropInventory(bool dropUndergarments)
        {
            EntityList<Object> filteredClothing;
            if (dropUndergarments)
            {
                filteredClothing = new EntityList<Object>(Clothing);
            }
            else
            {
                filteredClothing = Clothing.Where(o => o.Type != "brassiere" && o.Type != "undergarment");
            }

            // everything carried, each object once
            var dropped = new List<Object>();
            void Collect(Object o)
            {
                if (o != null && !dropped.Contains(o))
                {
                    dropped.Add(o);
                }
            }
            foreach (Object o in Inventory) Collect(o);
            foreach (Object o in filteredClothing) Collect(o);
            Collect(MainHeldObject);
            Collect(OffHeldObject);
            MainHeldObject = null;
            OffHeldObject = null;

            if (Room != null)
            {
                foreach (Object o in dropped)
                {
                    if (!Room.Objects.Contains(o))
                    {
                        Room.Objects.Add(o);
                    }
                    o.Room = Room;
                    o.Block = Room.Structure.Block;
                }
            }
            else if (Block != null)
            {
                foreach (Object o in dropped)
                {
                    if (!Block.Objects.Contains(o))
                    {
                        Block.Objects.Add(o);
                    }
                    o.Block = Block;
                }
            }

            if (!dropUndergarments)
            {
                Clothing = Clothing.Where(o => o.Type == "brassiere" || o.Type == "undergarment");
            }
            else
            {
                Clothing.Clear();
            }
            Inventory.Clear();
        }

        public const int MaxUndead = 2;

        public void RaiseFromTheDead(Architect executor, string referredToName, int pathOfDeathLevel, int minPathOfDeathLevel)
        {
            int effectivePathOfDeathLevel = Math.Max(pathOfDeathLevel, minPathOfDeathLevel);

            // Count undead already in the party
            int shadeCount = 0;
            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                if (a.Race == Game1.GameWorld.GetRace("shade"))
                {
                    shadeCount++;
                }
            }

            ImportantThisLoad = true;

            // playtest 11-29: at most two servants (was one per Death level), weak and fairly temporary
            if (IsAlive == false && (Block == executor.Block && Room == executor.Room) && effectivePathOfDeathLevel >= 1 && shadeCount < MaxUndead)
            {
                Game1.Announcements.Add(new TextStorage(Loc.S("architect.rises_with_a_putrid_dark_energy", ("referred_to_name", referredToName)), Color.Purple, new EntityList<Entity>() { this }));
                IsAlive = true;
                IsImmortal = true;
                UnconsciousCycles = 0;
                HoldCycles = 0;
                Race = Game1.GameWorld.GetRace("shade");
                OppositionTags.Add("alllife");
                Energy = 30;   // (was 50)
                // fairly temporary
                Transient = true;
                TransientDrain = Math.Max(0.05m, Energy / 450m);
                Pain = 0;
                Bleeding = 0; 
                IsUndead = true;
                UndeadCreator = executor;
                CooldownCycles = 0;

                Task = "";
                TargetArchitect = null;
                Target = (Location, District, Block, Room);

                KnownArchitects.Clear();
                Opinions.Clear();
                ArchitectsForOpinions.Clear();

                for(int i = 0; i < 3; i++)
                {
                    BodyParts.Add(new Object(null, "sludge", new EntityList<Material>() { Game1.GameWorld.ShadeSludge}, false, false, null, this, 10, false, null, null, null, false));
                }
                // the new parts are this body's like the rest
                foreach (Object o in BodyParts) { o.IsBodyPart = true; o.Owner = this; o.Creator = this; }

                foreach (Object o in this.BodyParts)
                {
                    o.Integrity /= 2;
                    o.Materials.Clear();
                    o.Materials.Add(Game1.GameWorld.ShadeSludge);

                }
            }
            else
            {
                Game1.Announcements.Add(new TextStorage(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>(){}));
            }
        }

        public void TrySendCompMessageForObjective(string Task) { }

        public void UpdateNames()
        {
            bool PlayerKnowsArch = false;
            _referredToNames.Clear();

            string TrueProfession = Profession;

            if (Game1.GameWorld.GamePlayerAssociation == null || Game1.GameWorld.GamePlayerAssociation.ActiveParty == null || Game1.GameWorld.GameMode == "ascendant")
            {
                return;
            }

            if (IsAlive)
            {
                if(Game1.MostRecentPartyTurnArchitect.KnownArchitects.Contains(this) || Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    PlayerKnowsArch = true;
                }
                // the party knows its own illusions by name ("X's double", "phantasm ...")
                if (IsIllusion && PathIllusions.Owner(this) is Architect illusionOwner && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(illusionOwner))
                {
                    PlayerKnowsArch = true;
                }

                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    string firstName = Name.Split(' ').First();

                    bool firstNameExists = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects
                        .Any(a => a != this && a.Name.Split(' ').First() == firstName);

                    if (!firstNameExists)
                    {
                        AddReferredToName(firstName);
                    }
                }


                if (PlayerKnowsArch || Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    AddReferredToName(Name);
                    if (!string.IsNullOrEmpty(Task))
                    {
                        AddReferredToName(Game1.ConvertArchitectToDescription(this));
                    }
                }
                else
                {
                    string pather = EnemyAI.PatherName(this) ?? (IsThrower ? "thrower" : null);   // e.g. "the unknown heatpather sorcerer"
                    if (!string.IsNullOrEmpty(Profession))
                    {
                        AddReferredToName(string.Concat((Loc.En("architect.the_unknown") + " "), pather == null ? "" : pather + " ", Profession));
                        AddReferredToName(string.Concat("unknown ", pather == null ? "" : pather + " ", Profession));
                        AddReferredToName(Profession);
                    }
                    else if (pather != null)
                    {
                        AddReferredToName((Loc.En("architect.the_unknown") + " ") + pather);
                        AddReferredToName("unknown " + pather);
                    }
                    else
                    {
                        AddReferredToName("indolent");
                        AddReferredToName(Loc.En("architect.unknown_indolent"));
                        AddReferredToName(Loc.En("architect.the_unknown_indolent"));
                    }

                    if (string.IsNullOrEmpty(Task))
                    {
                        AddReferredToName(Game1.ConvertArchitectToDescription(this));
                    }
                }
                // "heatpather" is an extra name to type, added last
                if (EnemyAI.PatherName(this) is string patherTag)
                {
                    AddReferredToName(patherTag);
                }
                else if (IsThrower && !PlayerKnowsArch)
                {
                    AddReferredToName("thrower");
                }
                /*
                foreach (Object o in BodyParts)
                {
                    o.ClearReferredToNames();

                    foreach (string s in ReferredToNames)
                    {
                        o.AddReferredToName(s + "'s " + o.Type);
                        o.AddReferredToName(s + "' " + o.Type);
                        o.AddReferredToName(o.ID.ToString());
                    }
                }
                */

                ReferredToNames.RemoveAll(s => string.IsNullOrEmpty(s));
            }
            else
            {
                if (Game1.LoadedArchitects.Count() > 0)
                {
                    foreach (var opinion in Game1.LoadedArchitects[Game1.ArchitectIndex].ArchitectsForOpinions)
                    {
                        if (opinion == this)
                        {
                            PlayerKnowsArch = true;
                            break;
                        }
                    }

                    if (PlayerKnowsArch)
                    {
                        AddReferredToName(string.Concat(Name, Loc.En("architect.dead"))); 
                        AddReferredToName(string.Concat("dead ", Profession));

                    }
                    else
                    {
                        AddReferredToName(string.Concat("dead ", Profession));
                    }
                }

            }



            if (this.Profession == "scholar")
            {
                for (int i = 0; i < _referredToNames.Count; i++)
                {
                    _referredToNames[i] = _referredToNames[i].Replace("scholar", this.ScholarType);
                }
            }



            if (Game1.MostRecentPartyTurnArchitect == this)
            {
                foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                {
                    a.ReferredToNames.Remove("myself");
                    a.ReferredToNames.Remove("me");
                }
                AddReferredToName("myself");
                AddReferredToName("me");
            }

            if (Game1.SplitMode)
            {
                if (_referredToNames.Count() > 0)
                {
                    string firstName = ReferredToNames[0];
                    _referredToNames.Clear(); 
                    AddReferredToName(string.Concat(firstName, " (", ID.ToString(), ")"));
                    AddReferredToName(ID.ToString());
                    AddReferredToName(firstName);
                }
            }

            // we could have done this line earlier
            if (!_referredToNames.Contains(Name))
            {
                AddReferredToName(Name);
            }

            AddReferredToName(ID.ToString());

            AddReferredToName(FalsifiedName);
        }




        public void UpdateChildrenLocationsOnOneChildDeath()
        {
            if (this.IsCalamity)
            {
                // Iterate through all Architects in the Calamity list
                foreach (Architect a in Game1.GameWorld.Calamity)
                {
                    // Check if the current Architect is a direct subordinate of this
                    if (a.Master == this && a.IsAlive)
                    {
                        // Update the location of all direct and indirect subordinates up to 2 levels
                        UpdateSubordinatesMigrationLocation(a, this, 1);
                    }
                }
            }
        }

        // Recursive function to update the migration location for subordinates up to 2 levels
        public void UpdateSubordinatesMigrationLocation(Architect architect, Architect newMaster, int level)
        {
            if(newMaster.Location != null)
            {
                // Set the migration location to the new master's location
                architect.NextMigrationLocation = newMaster.Location;
                architect.MigrationReason = (Loc.En("architect.my_new_master") + " ") + newMaster.Name + (Loc.En("architect.awaits_me_in") + " ") + architect.NextMigrationLocation.Name + ".";
                architect.HomeLocation = newMaster.Location;

                // Stop the recursion after 2 levels
                if (level >= 2)
                {
                    return;
                }

                // Recursively update for all direct subordinates
                foreach (Architect a in Game1.GameWorld.Calamity)
                {
                    if (a.Master == architect)
                    {
                        UpdateSubordinatesMigrationLocation(a, newMaster, level + 1);
                    }
                }
            }
        }






        public int SelfMessageTracker = 0;







        public void AnnounceToParty(LocString announcement, Color color, EntityList<Entity> Entities)
        {
            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                if (a.Room == Room && a.Block == Block)
                {
                    var was = LogSight.Source; LogSight.Source = this;   // multiplayer: seen where this is (LogSight)
                    try { Game1.MakeObservation(announcement, color, Entities); } finally { LogSight.Source = was; }
                    break;
                }
            }
        }

        public Attack UpdateSelfActionsAndSuch()
        {
            // Path of Time "stop"
            if (TimeFreeze.IsFrozen(this))
            {
                CombatBrain.OnFrozen(this);
                return null;
            } // (P1: re-score on thaw)
            // path rework P4
            if (IsIllusion && PathIllusions.Tick(this))
            {
                return null;
            }

            //reset imbuements

            bool IsConstruct = Game1.GameWorld.ConstructRaces.Contains(this.Race);

            //adrenaline

            EntityList<Architect> ArchitectsToUse = (Room != null) ? Room.Architects : Block.Architects;

            Adrenaline = 1.0;
            if (Game1.GameWorld.GamePlayerAssociation != null &&
                Game1.GameWorld.GamePlayerAssociation.ActiveParty != null &&
                !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                int ExtraArchs = 0;
                bool invalid = false;

                foreach (Architect a in ArchitectsToUse)
                {
                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a))
                    {
                        ExtraArchs++;
                    }
                    else if (a != this)
                    {
                        invalid = true;
                        break;
                    }
                }

                if (!invalid && ExtraArchs > 1)
                {
                    // Apply logarithmic diminishing returns ln(n) grows slowly
                    int n = ExtraArchs - 1; // exclude the first architect (no bonus)
                    double baseBoost = 0.3; // initial boost at n = 1
                    Adrenaline = 1.0 + baseBoost * Math.Log(n + 1); // log(1) = 0 → start at baseBoost
                }
            }



            Speed = GetSpeed(false);

            ExtraAttackPowerPercentage = 1.0;
            ExtraShieldEffectivenessPercentage = 1.0;
            ExtraDodgeChancePercentage = 1.0;
            ExtraWeaponReactionChancePercentage = 1.0;
            ExtraBashingResistancePercentage = 1.0;
            ExtraPiercingResistancePercentage = 1.0;
            ExtraSlashingResistancePercentage = 1.0;
            ExtraThrashingResistancePercentage = 1.0;

            ExtraStealth = 0;
            ExtraEnergyRegen = 0;
            PassiveRegen = 0;

            //scan for if anyone can see me

            bool PlaySound = false;
            if (
            (this.Room == null && this.Block.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))) ||
            (this.Room != null && this.Room.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))))
            {
                PlaySound = true;
            }

            //description pls

            if (Block == null && Room == null)
            {
                //idk whats happening but I actually want to play my game;
                return null;
            }


            if(TimeSinceAttacked < 40 && Invocations.Contains("shadows"))
            {
                ExtraStealth += 10;
            }
            TimeSinceAttacked++;


            if (Invocations.Contains("alacrity") && !AlacrityStatIncrease)
            {
                AlacrityStatIncrease = true;

                Focus += 1;
                Charisma += 1;
                Creativity += 1;
            }
            else if (!Invocations.Contains("alacrity") && AlacrityStatIncrease)
            {
                AlacrityStatIncrease = false;

                Focus -= 1;
                Charisma -= 1;
                Creativity -= 1;
            }


            Attack ReturningAttack = null;

            //distancing

            // HashSet to keep track of current architects in the room or block
            HashSet<Architect> currentArchitects = new HashSet<Architect>(Room?.Architects ?? Block?.Architects);
            currentArchitects.Remove(this);

            // Remove architects that are no longer in the room or block from the distance list
            foreach (var architect in GetDistances().Keys.Except(currentArchitects))
            {
                RemoveDistance(architect);
            }

         
                



            if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                if(ArchitectsToUse.Any(a => a.Bound == true && a.IsAlive == true) && this.StepsTaken > 10)
                {
                    CompanionMessage("freebound", "");
                }
                if (OnGround)
                {
                    CompanionMessage("fallendown", "");
                }
                if (CombatCycles > 0)
                {
                    CompanionMessage("strikediagram", "");
                    if (BodySlamReady)
                    {
                        CompanionMessage("bodyslamready", "");
                    }
                    if (ArchitectsToUse.Any(e => e != this && e.IsAlive && e.TargetArchitect == this && e.MaxEnergy > 0 && e.Energy < e.MaxEnergy / 4 && Game1.GameWorld.HumanoidRaces.Contains(e.Race)))
                    {
                        CompanionMessage("surrender", "");
                    }
                    var exposed = BodyParts.Where(p => p != null && p.Exposure >= 60).OrderByDescending(p => p.Exposure).FirstOrDefault();
                    if (exposed != null)
                    {
                        CompanionMessage("repositionorretract", exposed.Type);
                    }
                }
                else if (Energy < MaxEnergy / 3 && IsAlive && UnconsciousCycles == 0)
                {
                    CompanionMessage("lowenergy", "");
                }
                if (ArchitectsWhoSurrenderedToMe.Any(e => e != null && e.IsAlive && !e.Bound && ArchitectsToUse.Contains(e)))
                {
                    CompanionMessage("captive", "");
                }
                if (Room != null && Fire.Burning(Room))
                {
                    CompanionMessage("fire", "");
                }
                if ((Room?.Objects ?? Block?.Objects)?.Any(o => o != null && Quests.Devices.TextureKey(o) != null) == true)
                {
                    CompanionMessage("device", "");
                }
                if (PathOfRealityLevel >= 2)
                {
                    CompanionMessage("fortify", "");
                }
                if(SpellsKnown.Count + SkillsKnown.Count >= 2)
                {
                    { }   // (tip removed)
                }

                if(SpellsKnown.Count > 0 && LocationsVisited > 1)
                {
                    CompanionMessage("spelldata", "");
                }

                if (Race.Name == "shiba" && NaturalArmor == 1337)
                {
                    AnnounceToParty(Loc.S("architect.the_shiba_inu_has_lost_divine", ("possessive_pronoun", PossessivePronoun)), Color.DarkRed, new EntityList<Entity>());
                    NaturalArmor = 30;
                }
            }


            if(MainHeldObject != null && MainHeldObject.Integrity <= 0)
            {
                AnnounceToParty(Loc.S("architect.is_destroyed", ("main_held_object", MainHeldObject.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { MainHeldObject});
                MainHeldObject = null;
            }

            if (OffHeldObject != null && OffHeldObject.Integrity <= 0)
            {
                AnnounceToParty(Loc.S("architect.is_destroyed_2", ("off_held_object", OffHeldObject.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { OffHeldObject });
                OffHeldObject = null;
            }

            if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 5 == 0)
            {
                var clothingToRemove = new List<Object>();
                foreach (Object o in Clothing)
                {
                    if (o.Integrity <= 0)
                    {
                        AnnounceToParty(Loc.S("architect.is_destroyed_3", ("name", o.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { o });
                        clothingToRemove.Add(o);
                    }


                    ActiveGifts.Clear();
                    if(o.Type == "amulet" && o.AmuletGift != "")
                    {
                        ActiveGifts.Add(o.AmuletGift);
                    }

                }
                foreach (Object o in clothingToRemove)
                {
                    Clothing.Remove(o);
                }

                var inventoryToRemove = new List<Object>();
                foreach (Object o in Inventory)
                {
                    if (o.Integrity <= 0)
                    {
                        AnnounceToParty(Loc.S("architect.is_destroyed_3", ("name", o.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { o });
                        inventoryToRemove.Add(o);
                    }
                }
                foreach (Object o in inventoryToRemove)
                {
                    Inventory.Remove(o);
                }
            }



            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                // Create a new list with the same contents as Inventory
                EntityList<Object> inv = new EntityList<Object>();
                foreach (Object obj in this.Inventory)
                    inv.Add(obj);

                if (MainHeldObject != null)
                {
                    inv.Add(MainHeldObject);
                }
                if (OffHeldObject != null)
                {
                    inv.Add(OffHeldObject);
                }

                // quest pointers
                for (int i = Game1.LoadedFinalPointers.Count - 1; i >= 0; i--)
                {
                    Entity e = Game1.LoadedFinalPointers[i];
                    if (e.HookedObjective.RequiredInteractionForLast == "pickup" && (this.Inventory.Contains(e) || this.MainHeldObject == e || this.OffHeldObject == e))
                    {
                        AnnounceToParty((e.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Text ?? e.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Data), e.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Color, e.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Entities);
                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(new TextStorage(e.IAmAFinalPointerThatFollowsAfterThisObjective.FinalIntrigue, Color.Magenta, new EntityList<Entity>()));

                        foreach (Party p in Game1.GameWorld.GamePlayerAssociation.Parties)
                            p.ActiveObjectives.Remove(e.IAmAFinalPointerThatFollowsAfterThisObjective);

                        Game1.LoadedFinalPointers.RemoveAt(i);
                    }
                }



                if (!BroadcastedDeathMessage && IsAlive == false)
                {
                    bool derivedFromRecentLoss = false;

                    if (DeathCause == "" && MostRecentHPLossReason != "")
                    {
                        DeathCause = MostRecentHPLossReason;
                        derivedFromRecentLoss = true;
                    }

                    if (DeathCause != "")
                    {
                        int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
                        int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);
                        string Date = "(" + Month + "/" + Year + ")";

                        BroadcastedDeathMessage = true;

                        string message;
                        if (Location != null)
                        {
                            message = derivedFromRecentLoss
                                ? Loc.En("architect.died_to_in", ("date", Date), ("T", Name), ("deathCause", DeathCause), ("location", Location.Name))
                                : $"{Date} {Name} {DeathCause} in {Location.Name}.";
                            Game1.GameWorld.HistoricalEvents.Add(new Event(message, Location.Region, new EntityList<Entity>() { this, Location }));
                        }
                        else
                        {
                            message = derivedFromRecentLoss
                                ? Loc.En("architect.died_to", ("date", Date), ("T", Name), ("deathCause", DeathCause))
                                : $"{Date} {Name} {DeathCause}.";
                            Game1.GameWorld.HistoricalEvents.Add(new Event(message, Game1.GameWorld.WorldMap[10000], new EntityList<Entity>() { this, Location }));
                        }
                    }
                }

            }

            //lose all combat cycls if you are out of combat.

            bool NoOneAliveAngy = true;

            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                foreach (Architect a in ArchitectsToUse)
                {
                    if (!Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a) && a.IsAlive)
                    {
                        NoOneAliveAngy = false;
                        break;
                    }
                }
                if (NoOneAliveAngy)
                {
                    if (CombatCycles > 0)
                    {
                        WasInCombat = true; // (the fight ends here: auto heal sees it below)
                    }
                    CombatCycles = 0;
                }
            }


            bool canStand = CanStand();

            if (OnGround == false && canStand == false)
            {
                OnGround = true;
                Animate("goprone");
                AnnounceToParty(Loc.S("architect.has_fallen_on_the_ground", ("name", ReferredToNames[0])), Color.Cyan, new EntityList<Entity>() { this });

                if (PlaySound)
                {
                    Game1.SFX.Add(Game1.Cloth);
                }
            }
            else if (canStand == true && OnGround == true && UnconsciousCycles == 0 && !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))   // (playtest 11-29: not while knocked out)
            {
                OnGround = false;
                Animate("getup");
                CooldownCycles += Math.Max(1, (int)Math.Round((20 - Agility) * Speed));   // (agility over 20 made it negative: no turn ever again)
                AnnounceToParty(Loc.S("architect.gets_back_up", ("name", ReferredToNames[0])), Color.Cyan, new EntityList<Entity>() { this });

                if (PlaySound)
                {
                    Game1.SFX.Add(Game1.Cloth);
                }
            }


            //die lmaoooo

            // Realmwalker: a disconnected player's character is held unconscious and can't die
            Realms.Realmwalker.HoldFrozen(this);
            ConsoleCommands.KeepUp(this);   // console /invincible
            TestEveryCycle?.Invoke(this);   // test-only

            // shades are sustained by their heart
            if (IsAlive && Race != null && Race.Name == "shade" && Game1.GameWorld.ShadeheartSlain && Energy > 0)
            {
                AnnounceToParty(Loc.S("architect.shudders_its_heart_long_silenced_and", ("name", ReferredToNames[0])), Color.DarkRed, new EntityList<Entity>() { this });
                Energy = -999;
            }



            if (Energy <= 0 && IsAlive == true && !Invincible)
            {
                bool canRevitalize = false;

                int currentYear = (int)(Game1.GameWorld.Cycle / 290304000);
                int currentMonth = ((int)(Game1.GameWorld.Cycle / 24192000) % 12) + 1;
                int currentDay = ((int)(Game1.GameWorld.Cycle / 864000) % 30) + 1;
                string currentDate = $"{currentYear:D4}-{currentMonth:D2}-{currentDay:D2}";

                double currentCycle = Timeline.ClockOf(this);   // the weekly revive runs on this character's own clock
                double oneWeek = 6048000.0; // 1 week in cycles

                if (PathOfDeathLevel >= 8)
                {
                    // If no prior revitalizations or the last one was long enough ago
                    if (RevitalizedDates.Count == 0 || (currentCycle - RevitalizedDates.Last()) >= oneWeek)
                    {
                        canRevitalize = true;
                    }
                }

                if (canRevitalize)
                {
                    Fx.DiamondFx.Passive("revitalize", this);
                    AnnounceToParty(Loc.S("architect.revitalizes_in_a_dark_cloud", ("name", this.Name)), Color.DarkRed, new EntityList<Entity>() { this });
                    RevitalizedDates.Add(currentCycle);

                    if (PlaySound)
                    {
                        Game1.SFX.Add(Game1.Extract);
                    }

                    Energy = 30;
                }
                else if (PathSoul.Sustains(this))
                {
                } // Path of Soul LVL 8
                else
                {
                    IsAlive = false;
                    // playtest 12-09: the killer's quip only for a real death (not a revive, not a corpse)
                    if (LastBlowById != 0 && Game1.GameWorld.Cycle - LastBlowCycle < 200 && Entity.EntityGetOrNull<Architect>(LastBlowById) is Architect killer && killer != this && killer.IsAlive)
                    {
                        killer.TryComment("onkill", 50);
                    }
                    FightLog.OnDied(this);   // the death recap (party only, local)
                    PathForge.OnKilled(this);   // Path of Forge
                    Game1.GameWorld.NoteSovereignDeath(this);
                    ShedPlainClothes();
                    DropInventory(false);
                    int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
                    int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);
                    string Date = "(" + Month + "/" + Year + ")";



                    // no death reactions for a beast or a summon that fades
                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this) && !Transient && Game1.GameWorld.HumanoidRaces.Contains(Race))
                    {
                        foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                        {
                            if (a.Room == this.Room && a.Block == this.Block)
                            {
                                if (a == this)
                                {
                                    a.TryComment("death", 100);
                                }
                                else
                                {
                                    a.TryComment("frienddeath", 75);
                                }
                            }
                        }
                    }



                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                    {
                        AnnounceToParty(Loc.S("architect.has_fallen", ("name", this.Name)), Color.Red, new EntityList<Entity>() { this });
                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(this);

                        if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.All(a => a.PartyActive == false))
                        {
                            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                            {
                                if (a.IsAlive && !a.PartyActive)
                                {
                                    AnnounceToParty(Loc.S("architect.has_been_automatically_reactivated", ("name", a.Name)), Color.Magenta, new EntityList<Entity>() { a });
                                }
                            }
                        }
                    }
                    else
                    {
                        AnnounceToParty(Loc.S("architect.has_fallen", ("name", this.Name)), Color.Goldenrod, new EntityList<Entity>() { this });
                        if (Master != null && this.Location.Government == this)
                        {
                            switch (Game1.GameWorld.rnd.Next(1, 6))
                            {
                                case 1:
                                    AnnounceToParty(Loc.S("architect.forgive_me_i_could_not_succeed", ("name", this.Name), ("master", Master.Name)), Color.Goldenrod, new EntityList<Entity>() { this, Master });
                                    break;
                                case 2:
                                    AnnounceToParty(Loc.S("architect.my_journey_ends_here", ("name", this.Name), ("master", Master.Name)), Color.Goldenrod, new EntityList<Entity>() { this, Master });
                                    break;
                                case 3:
                                    AnnounceToParty(Loc.S("architect.alas_i_have_fallen", ("name", this.Name), ("master", Master.Name)), Color.Goldenrod, new EntityList<Entity>() { this, Master });
                                    break;
                                case 4:
                                    AnnounceToParty(Loc.S("architect.i_apologize_i_ve_let_you", ("name", this.Name), ("master", Master.Name)), Color.Goldenrod, new EntityList<Entity>() { this, Master });
                                    break;
                                case 5:
                                    AnnounceToParty(Loc.S("architect.the_end_has_come_for_me", ("name", this.Name), ("master", Master.Name)), Color.Goldenrod, new EntityList<Entity>() { this, Master });
                                    break;
                            }

                            bool AlreadyKnows = false;

                            foreach (TextStorage t in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue)
                            {
                                if(t.Entities.Contains(Master))
                                {
                                    AlreadyKnows = true;
                                }
                            }

                            if(!AlreadyKnows)
                            {
                                AnnounceToParty(Loc.S("architect.you_sense_something_odd_about_the", ("master", Master.Name)), Color.Aqua, new EntityList<Entity>() { Master });
                                AnnounceToParty(Loc.S("architect.intrigue_updated_map_updated"), Color.Aqua, new EntityList<Entity>());

                                foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                {
                                    if (a.District == District)
                                    {
                                        if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Count == 0)
                                        {
                                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(new TextStorage(Loc.S("architect.you_could_ask_someone_the_whereabouts"), Color.LimeGreen, new EntityList<Entity>(){}));
                                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(new TextStorage("", Color.LimeGreen, new EntityList<Entity>() { }));

                                        }

                                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(new TextStorage(Loc.S("architect.mentioned_before_death", ("name", Name), ("master", Master.Name)), Color.LimeGreen, new EntityList<Entity>() { this, Master }));
                                        break;
                                    }

                                    a.ReadyToTriggerMessageForCalamityInfoAfterReturn = true;
                                }
                            }

                            if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Count > 20)
                            {
                                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.RemoveAt(0);
                            }

                            Master.UpdateChildrenLocationsOnOneChildDeath();
                        }
                        else if (Game1.GameWorld.Calamity.Count > 0 && this == Game1.GameWorld.Calamity[0])
                        {
                            AnnounceToParty(Loc.S("architect.so_this_is_how_it_ends", ("name", this.Name)), Color.PaleGoldenrod, new EntityList<Entity>());
                            AnnounceToParty(Loc.S("architect.my_legacy_ending_to_a_small", ("name", this.Name)), Color.PaleGoldenrod, new EntityList<Entity>());
                            AnnounceToParty(Loc.S("architect.my_ideology_shall_live_on_though", ("name", this.Name)), Color.PaleGoldenrod, new EntityList<Entity>());
                            AnnounceToParty(Loc.S("architect.won_t_it", ("name", this.Name)), Color.PaleGoldenrod, new EntityList<Entity>());
                            AnnounceToParty(Loc.S("architect.a_primeval_source_of_horror_throughout", ("name", this.Name)), Color.Coral, new EntityList<Entity>() { this });

                            if (!Game1._uiTestRun)
                            {
                                MediaPlayer.Play(Game1.Introspection);
                            }

                            foreach (Architect a in Game1.GameWorld.Calamity)
                            {
                                if (a.IsAlive)
                                {
                                    a.Master = null;
                                    a.MasterRelation = "";

                                    Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + a.Name + (" " + Loc.En("architect.left_behind_the_calamity_that") + " ") + this.Name + (" " + Loc.En("architect.had_caused")), Game1.GameWorld.AllLocations.First(l => l.Type == "stronghold").Region, new EntityList<Entity>(){a, this}));
                                }
                            }

                            foreach(Architect a in Game1.LoadedArchitects)
                            {
                                if(Game1.GameWorld.ConstructRaces.Contains(a.Race))
                                {
                                    a.UnconsciousCycles = 99999999;
                                    a.Task = "";
                                    a.AnnounceToParty(Loc.S("architect.has_deactivated", ("name", a.ReferredToNames[0])), Color.LimeGreen, new EntityList<Entity>() { a });
                                }
                            }

                            Game1.GameWorld.Calamity.Clear();
                        }

                    }

                    if(Transient && !LeavesBody)
                    {
                        AnnounceToParty(Loc.S("architect.fades_away", ("name", Name)), Color.PaleGoldenrod, new EntityList<Entity>() { this });

                        if (this.Room != null)
                        {
                            Room.ArchitectsToRemove.Add(this);
                        }
                        else
                        {
                            Block.ArchitectsToRemove.Add(this);
                        }
                    }
                    else
                    {
                        Realms.RealmRuntime.OnDeath(this);
                        LairSuccession.Rally(this);   // a calamity servant fell
                        // nearby people gain stuff when you die
                        foreach (Architect a in Room != null ? Room.Architects : Block.Architects)
                        {
                            if (a != this && a.IsAlive && a.CombatTag == "")
                            {
                                if (LastBlowById != 0 && a.ID == LastBlowById)
                                {
                                    AnnounceToParty(Loc.S("architect.has_absorbed_some_of_their_essence", ("name", a.Name)), Color.PaleGoldenrod, new EntityList<Entity>() { a });
                                    a.Energy = Math.Min(a.MaxEnergy, a.Energy + EssenceHeal);
                                    Fx.DiamondFx.Passive("essence", a, this);
                                }
                                a.CombatCycles = 0;

                                // Realmwalker: a character only levels up to the realm's level + 1 (Realms/RealmRules.cs)
                                if (a.Level < Level && Realms.RealmRules.MayLevelUp(a))
                                {
                                    AnnounceToParty(Loc.S("architect.has_defeated_a_powerful_foe_and", ("name", a.Name)), Color.PaleGoldenrod, new EntityList<Entity>() { a });
                                    a.Level++;
                                    a.SpendableLevels++;
                                    Fx.DiamondFx.LevelUp(a);
                                    Realms.Realmwalker.OnLevelUp(a);
                                }
                            }
                        }
                        PathSoul.Harvest(this);   // Path of Soul LVL 4: anyone present harvests a soul (up to 3)
                    }
                }
            }


            //please actually die though, regardless of if you're in a party or not.

            if(IsAlive == false)
            {
                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(this);
            }

            if(Pain < 0 || CombatBrain.IsConstruct(this))   // constructs can't feel pain
            {
                Pain = 0;
            }

            if (IsAlive)
            {

                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 20 == 0)
                {
                    // extra bleeding if your body parts are jacked up

                    // Precompile regex once for efficiency

                    bool allNecessaryPartsIntact = Race.NecessaryBodyParts.All(requiredType =>
                        BodyParts.Any(bp =>
                        {
                            string normalizedType = Game1.typeNormalizer.Replace(bp.Type, "");
                            return normalizedType == requiredType && bp.Integrity > 0;
                        }));

                    if (!allNecessaryPartsIntact)
                    {
                        Bleeding += 10;
                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                        {
                            AnnounceToParty(
                                Loc.S("architect.is_critically_wounded_and_bleeding_heavily", ("name", this.Name)),
                                Color.Red,
                                new EntityList<Entity>() { this }
                            );
                        }
                    }

                }



                if (Pain > 20 && Energy < MaxEnergy - 40 && CombatCycles == 0)
                {
                    CompanionMessage("orbheal", "");
                }
                else if (Pain > 60)
                {
                    CompanionMessage("pain", "");
                }
                else if (Bleeding > 8)
                {
                    CompanionMessage("bleeding", "");
                }



                FightLog.Tick(this);   // the death recap's fight record (party only, local)
                double painScale = EnemyScaling.Of(this);   // multiplayer scaling: more pain tolerance outside the party
                // focus raises how much pain it takes to pass out: 100 + 10 per point of focus
                if (Pain > PainTolerance * painScale)
                {
                    this.UnconsciousCycles = Math.Max(50, UnconsciousCycles);

                    this.Pain = 50 * painScale;
                    FightLog.PassedOut(this, UnconsciousCycles);

                    AnnounceToParty(Loc.S("architect.goes_unconscious_in_pain", ("name", this.ReferredToNames[0])), Color.DarkRed, new EntityList<Entity>() { this });
                }
                else if (Game1.GameWorld.rnd.Next(1, 1000) < (Pain / painScale - Focus * 10) && !Race.Name.StartsWith("shade") && IsAlive && !(ActiveGifts.Contains("carnage")))
                {
                    AnnounceToParty(Loc.S("architect.falters_in_pain", ("name", this.ReferredToNames[0])), Color.DarkRed, new EntityList<Entity>() { this });
                    CooldownCycles += 5;
                    FightLog.OnFaltered(this);
                }

                if (Pain > 0 && Game1.GameWorld.rnd.Next(10) == 0)
                {
                    Pain = Math.Max(0, Pain - painScale);   // (wears off m times faster with multiplayer scaling)
                }

                //regenerate

                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0 && !Transient && FireSeconds <= 0)   // (no regenerating while on fire)
                {
                    Energy = Math.Min(MaxEnergy, Energy + ExtraEnergyRegen + PathLore.ShobeRegen(this));   // (Path of Lore: The Shobe +3 every 2 s)
                }
                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 30 == 0 && !Transient && PassiveRegen > 0 && IsAlive && FireSeconds <= 0)
                {
                    Energy = Math.Min(MaxEnergy, Energy + PassiveRegen);
                }

                if(Transient && TransientDrain > 0)
                {
                    Energy -= TransientDrain;
                    MostRecentHPLossReason = "transience";
                }

                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 5 == 0 && !Race.Name.Contains("shade") && this.CombatCycles == 0)
                {
                    foreach (Object o in this.BodyParts)
                    {
                        if (o.Integrity < 100)
                        {
                            o.Integrity++;
                        }
                    }
                }

            }



            // path rework P3
            if (IsAlive)
            {
                PathStorms.Tick(this);
                PathSoul.Tick(this);
                PathTime.Tick(this);
                CombatBrain.Tick(this);
                ExtraPlaces.VineTick(this);
            }
            PathVoid.Tick(this);   // voids that closed while their district was away
            PathIllusions.OwnerTick(this);   // P4: Displacement's per-fight cap

            if (Energy > MaxEnergy)
            {
                Energy = MaxEnergy;
            }


            if(this.Profession == "calamity" && ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0)
            {
                //scan for active pylons

                // Only districts with pylons have these; elsewhere a calamity simply has none to draw on.
                if ((District?.PylonBlock1 != null && District.PylonBlock1.Objects.Any(o => o.Type == "pylon" && o.Integrity > 0))
                    || (District?.PylonBlock2 != null && District.PylonBlock2.Objects.Any(o => o.Type == "pylon" && o.Integrity > 0))
                    || (District?.PylonRoom != null && District.PylonRoom.Objects.Any(o => o.Type == "pylon" && o.Integrity > 0)))
                {
                    if (Energy < MaxEnergy / 2)
                    {
                        Energy = MaxEnergy;

                        AnnounceToParty(Loc.S("architect.calls_out", ("name", ReferredToNames[0])), Color.LightPink, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.dark_energy_flows_into_where_are", ("name", ReferredToNames[0])), Color.LightPink, new EntityList<Entity>() { this });
                    }

                    Protected = true;
                }
                else
                {
                    Protected = false;
                }
            }



            if (Bleeding > 0)
            {
                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0)
                {
                    Energy -= PathLore.BleedDrain(this, Bleeding);   // (Path of Lore: The Serpent drains 30% less)
                    MostRecentHPLossReason = "bleeding";

                    if (Energy <= 0)
                    {
                        DeathCause = Loc.En("architect.bled_to_death");
                    }

                    // multiplayer scaling
                    Bleeding = Math.Max(0, Bleeding - (decimal)EnemyScaling.Of(this));
                }
            }

            if (CombatCycles == 0 && Energy < MaxEnergy)
            {
                Energy += (decimal)(0.05);
            }

            if (HalfFocusTicks > 0)
            {
                HalfFocusTicks--;
            }


            if (MovementMode == "sprinting")
            {
                decimal previousEnergy = Energy;
                Energy -= 0.2m;
                MostRecentHPLossReason = Loc.En("architect.sprinting_energy_loss");

                if (previousEnergy > 30 && Energy < 30 && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    Game1.Announcements.Add(new TextStorage(Loc.S("architect.you_might_stop_sprinting_soon"), Color.Red, new EntityList<Entity>()));
                }
            }

            //racial benefits

            if (Race == Game1.GameWorld.GetRace("nightfell"))
            {
                ExtraAttackPowerPercentage *= 1.12;   // nightfell hit 12% harder (for 4% less max energy)
            }
            else if (Race == Game1.GameWorld.GetRace("luminarch"))
            {
                // luminarch
            }
            else if (Invocations.Contains("slashing"))
            {
                ExtraAttackPowerPercentage += 5;
            }

            ExtraAttackPowerPercentage *= PathLore.AttackPowerMult(this);   // Path of Lore: The Night +6% attack power

            //path of shadow

            if (PathOfShadowLevel >= 2)
            {
                ExtraStealth += 10;
            }

            if (MovementMode == "sneaking")
            {
                ExtraStealth += 30;
            }

            ExtraStealth += HideValue;
            if (IsProjecting)
            {
                ExtraStealth += 1000; // soul "project"
            }

            if (Invisible && IsAlive)
            {
                //lose this one only if you are low level
                if (PathOfShadowLevel < 8)
                {
                    Energy -= (decimal)(0.2);
                }

                //but then this one lmaoaooooo
                Energy -= (decimal)(0.2);
                MostRecentHPLossReason = "invisibility";

                if (Energy <= 0)
                {
                    DeathCause = Loc.En("architect.was_lost_to_the_shadows_2");
                    AnnounceToParty(Loc.S("architect.was_lost_to_the_shadows", ("name", this.ReferredToNames[0])), Color.DarkRed, new EntityList<Entity>() { this });
                }


                if ((Clothing.Where(o => o.Type != "brassiere" && o.Type != "undergarment").Count == 0 && Inventory.Count() == 0) || PathOfShadowLevel >= 6)
                {
                    ExtraStealth += 1000;
                }
            }


            // Drop stuff you can't hold

            bool isSameRoomOrBlockMatch = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(architect => architect.Room == this.Room)
    || Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(architect => architect.Block == this.Block);

            // handle OffHeldObject and MainHeldObject similarly
            double holdMult = PathLore.HoldThresholdMult(this);
            int offHold = (int)(50 * holdMult), mainHold = (int)(60 * holdMult);
            foreach (var held in new[] {
    new { HeldObject = OffHeldObject, InteractionAppendage = OffInteractionAppendage, AppendageName = Race.OffInteractionAppendage, Threshold = offHold, FocusAdjusted = true, IsMain = false },
    new { HeldObject = MainHeldObject, InteractionAppendage = MainInteractionAppendage, AppendageName = Race.MainInteractionAppendage, Threshold = mainHold, FocusAdjusted = false, IsMain = true }
})
            {
                if (held.HeldObject != null && held.InteractionAppendage != null)   // (no hand/appendage to hold with: nothing to check)
                {
                    held.InteractionAppendage.OopsIDroppedIt = false;

                    bool dropDueToObject = held.InteractionAppendage.Integrity < held.Threshold;
                    bool dropDueToArm = false;

                    if (held.AppendageName.EndsWith("hand"))
                    {
                        string armName = held.AppendageName.Replace("hand", "arm").ToLower();
                        Object arm = BodyParts.FirstOrDefault(x => x.Type.ToLower() == armName);
                        int threshold = held.FocusAdjusted ? held.Threshold - Focus * 3 : held.Threshold;
                        if (arm != null && arm.Integrity < threshold)
                        {
                            dropDueToArm = true;
                        }
                    }

                    bool shouldDrop = dropDueToObject || dropDueToArm;

                    // Special case for two-handed items
                    if (held.HeldObject.IsTwoHanded)
                    {
                        bool leftHandBroken = OffInteractionAppendage == null || OffInteractionAppendage.Integrity < offHold;
                        bool rightHandBroken = MainInteractionAppendage == null || MainInteractionAppendage.Integrity < mainHold;

                        bool leftArmBroken = false;
                        bool rightArmBroken = false;

                        if (Race.OffInteractionAppendage.EndsWith("hand"))
                        {
                            string leftArmName = Race.OffInteractionAppendage.Replace("hand", "arm").ToLower();
                            Object leftArm = BodyParts.FirstOrDefault(x => x.Type.ToLower() == leftArmName);
                            if (leftArm != null && leftArm.Integrity < offHold)
                            {
                                leftArmBroken = true;
                            }
                        }

                        if (Race.MainInteractionAppendage.EndsWith("hand"))
                        {
                            string rightArmName = Race.MainInteractionAppendage.Replace("hand", "arm").ToLower();
                            Object rightArm = BodyParts.FirstOrDefault(x => x.Type.ToLower() == rightArmName);
                            if (rightArm != null && rightArm.Integrity < mainHold)
                            {
                                rightArmBroken = true;
                            }
                        }

                        bool leftPairCompromised = leftHandBroken || leftArmBroken;
                        bool rightPairCompromised = rightHandBroken || rightArmBroken;

                        // Drop if one element from each pair is broken
                        shouldDrop = leftPairCompromised && rightPairCompromised;
                    }

                    if (shouldDrop)
                    {
                        if (isSameRoomOrBlockMatch)
                        {
                            AnnounceToParty(Loc.S("architect.can_no_longer_hold_the_stably", ("name", ReferredToNames[0]), ("held_object", held.HeldObject.ReferredToNames[0]), ("appendage_name", held.AppendageName)), Color.Orange, new EntityList<Entity>() { held.HeldObject, this, this });
                            CompanionMessage("paindropweapon", "");
                            held.InteractionAppendage.OopsIDroppedIt = true;
                        }

                        if (Room != null)
                        {
                            Room.Objects.Add(held.HeldObject);
                        }
                        else
                        {
                            Block.Objects.Add(held.HeldObject);
                        }

                        if (held.IsMain)
                        {
                            MainHeldObject = null;
                        }
                        else
                        {
                            OffHeldObject = null;
                        }
                    }
                }
            }

            // Drop items that are too hot

            if (PathOfHeatLevel < 4)
            {
                foreach (var held in new[] {
        new { HeldObject = OffHeldObject, InteractionAppendage = OffInteractionAppendage, AppendageName = Race.OffInteractionAppendage, IsMain = false },
        new { HeldObject = MainHeldObject, InteractionAppendage = MainInteractionAppendage, AppendageName = Race.MainInteractionAppendage, IsMain = true }
    })
                {
                    if (held.HeldObject != null && (held.HeldObject.FireSeconds > 0 || held.HeldObject.HeatInCelsius >= 30 + (Focus * 5)))
                    {
                        if (isSameRoomOrBlockMatch)
                        {
                            Game1.MakeObservation(Loc.S("architect.the_in_s_is_too_hot", ("held_object", held.HeldObject.ReferredToNames[0]), ("name", ReferredToNames[0]), ("appendage_name", held.AppendageName)), Color.Orange, new EntityList<Entity>() { held.HeldObject, this, this });
                        }

                        if (Room != null)
                        {
                            Room.Objects.Add(held.HeldObject);
                        }
                        else
                        {
                            Block.Objects.Add(held.HeldObject);
                        }

                        if (held.IsMain)
                        {
                            MainHeldObject = null;
                            if (MainInteractionAppendage != null)
                            {
                                MainInteractionAppendage.OopsIDroppedIt = true;
                            }
                        }
                        else
                        {
                            OffHeldObject = null;
                            if (OffInteractionAppendage != null)
                            {
                                OffInteractionAppendage.OopsIDroppedIt = true;
                            }
                        }
                    }
                }

                if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0 && this.IsAlive)
                {
                    foreach (Object clothingItem in Clothing)
                    {
                        if (clothingItem.FireSeconds > 0 || clothingItem.HeatInCelsius >= 30 + (Focus * 5))
                        {
                            Energy -= 1;
                            MostRecentHPLossReason = Loc.En("architect.clothing_burning");

                            if (isSameRoomOrBlockMatch)
                            {
                                Game1.MakeObservation(Loc.S("architect.the_on_is_too_hot_and", ("clothing_item", clothingItem.ReferredToNames[0]), ("name", ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { clothingItem, this, this });
                            }

                            if (Energy <= 0)
                            {
                                DeathCause = Loc.En("architect.was_burned_to_death_by_their");
                            }
                        }
                    }
                }
            }










            //blindness on low eye integrity

            if (BodyParts.Any(e => e.Type.Contains("eye")) && BodyParts.Where(e => e.Type.Contains("eye")).All(e => e.Integrity < 70) && BlindCycles == 0)
            {
                InflictBlind(500, BodyParts.Count(e => e.Type.Contains("eye")) > 1 ? Loc.En("architect.the_wounds_to_both_of_your") : Loc.En("architect.the_wound_to_your_eye"));
                AnnounceToParty(Loc.S("architect.has_been_struck_blind", ("name", ReferredToNames[0])), Color.Red, new EntityList<Entity>());
            }

























            double GetMaterialCoverageMultiplier(Material material)
            {
                switch (material.Type.ToLower())
                {
                    case "metal":
                        return 1.0;
                    case "cloth":
                        return 0.9;
                    case "wood":
                        return 0.8;
                    case "stone":
                        return 0.7;
                    case "glass":
                        return 0.5;
                    default:
                        return 1.0; // Default multiplier
                }
            }


            Dictionary<string, (int coverage, string itemName)> highestCoverageByItem = new Dictionary<string, (int coverage, string itemName)>();


            if(Clothing.Count != ClothingValueLastTick || Game1.GameWorld.Cycle % 20 == 0)
            {
                foreach (var clothingItem in this.Clothing)
                {
                    // Determine the strongest material for this clothing item
                    Material strongestMaterial = clothingItem.Materials.OrderByDescending(m => m.Toughness).First();

                    // Calculate coverage values taking material into account
                    foreach (var (bodyPart, coverage) in clothingItem.CoverageValues)
                    {
                        double materialMultiplier = GetMaterialCoverageMultiplier(strongestMaterial);
                        int adjustedCoverage = (int)((strongestMaterial.Toughness / 2.0) * materialMultiplier * coverage);

                        if (highestCoverageByItem.ContainsKey(bodyPart))
                        {
                            if (highestCoverageByItem[bodyPart].coverage < adjustedCoverage)
                            {
                                highestCoverageByItem[bodyPart] = (adjustedCoverage, clothingItem.ReferredToNames[0]); // Update with higher coverage and item name
                            }
                        }
                        else
                        {
                            highestCoverageByItem.Add(bodyPart, (adjustedCoverage, clothingItem.ReferredToNames[0])); // Add new entry with coverage and item name
                        }
                    }
                }
            }

            ClothingValueLastTick = Clothing.Count;


            foreach (var bodyPart in this.BodyParts)
            {
                if (highestCoverageByItem.TryGetValue(bodyPart.Type, out var highestCoverage))
                {
                    bodyPart.Coverage = highestCoverage.coverage;
                    bodyPart.CoverageName = highestCoverage.itemName; // Assign the name of the item providing the highest coverage
                }
            }


            // a captive on a rope stays at the end of it (Captives.cs)
            if (_draggedBy != 0)
            {
                Captives.Follow(this);
            }
            // someone a quest wants captured yields the moment they're beaten (Quests/)
            if (Quests.QuestRuntime.YieldWatch.Count > 0 && Quests.QuestRuntime.YieldWatch.Contains(ID))
            {
                Quests.QuestRuntime.WatchYield(this);
            }

            // auto heal: the fight is over (out of combat, nobody after us) - wait until healed
            if (CombatCycles > 0)
            {
                // the weapons in each hand during the fight (auto pick up puts them back)
                if (!WasInCombat)
                {
                    FightMainWeaponId = MainHeldObject?.ID ?? 0;
                    FightOffWeaponId = OffHeldObject?.ID ?? 0;
                }
                if (MainHeldObject != null && MainHeldObject.ID != FightOffWeaponId)
                {
                    FightMainWeaponId = MainHeldObject.ID;
                }
                if (OffHeldObject != null && OffHeldObject.ID != FightMainWeaponId)
                {
                    FightOffWeaponId = OffHeldObject.ID;
                }
                WasInCombat = true;
            }
            else if (WasInCombat)
            {
                WasInCombat = false;
                if (AutoPickup && IsAlive && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this)
                    && (FightMainWeaponId != 0 && MainHeldObject?.ID != FightMainWeaponId || FightOffWeaponId != 0 && OffHeldObject?.ID != FightOffWeaponId))
                {
                    PendingAutoPickup = true;   // after the auto heal (Game1 party turn, HudToggles.TryAutoPickup)
                }
                var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
                bool hunted = Game1.LoadedArchitects.Any(x => x != null && x.IsAlive && x.TargetArchitect == this && (x.Task == "killtarget" || x.Task == "disabletarget"));
                TestTrace?.Invoke($"{Name}: fight over - auto {AutoHeal}, alive {IsAlive}, in party {party?.Contains(this)}, hunted {hunted}, resting {HealTryCycles}, energy {Energy}/{MaxEnergy}");
                if (AutoHeal && IsAlive && party != null && party.Contains(this) && !hunted && HealTryCycles == 0 && Energy < MaxEnergy)
                {
                    HealTryCycles = 1000;
                    EnergyWhenStarted = Energy - 1;
                    AnnounceToParty(Loc.S("architect.rests_to_heal_after_the_fight", ("split", Name.Split(' ')[0])), Color.Lime, new EntityList<Entity>() { this });
                }
            }

            if (CombatCycles > 0)
            {
                CombatCycles--;  // Regular decrement for being in combat

                bool closeEnemies = false;  // Flag to check for close enemies

                foreach (Architect a in ArchitectsToUse)
                {
                    // Check if the Architect is targeting this and within a distance of 5
                    if (a.TargetArchitect == this && (a.Task == "killtarget" || a.Task == "disabletarget") && a.GetDistance(this) <= 5)
                    {
                        closeEnemies = true;
                        break;
                    }
                }

                // If there are no close enemies, decrement CombatCycles again
                if (!closeEnemies)
                {
                    CombatCycles--;
                }
            }


            AllImbuements = new List<Imbuement>();

            bool PossessorNearArch = (Room != null ? Room.Architects : Block.Architects).Any(a => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a));

            foreach (Object o in Clothing)
            {
                o.UpdateSelfActionsAndSuch(this, PossessorNearArch);
                AllImbuements.AddRange(o.Imbuements);
            }

            foreach (Object o in Inventory)
            {
                o.UpdateSelfActionsAndSuch(this, PossessorNearArch);
                if (!o.IsWearable)
                {
                    AllImbuements.AddRange(o.Imbuements);
                }
            }

            foreach (Object o in BodyParts)
            {
                o.UpdateSelfActionsAndSuch(this, PossessorNearArch);
            }



            bool appendHandedness = OffHeldObject != null && MainHeldObject != null &&
                        OffHeldObject.Type == MainHeldObject.Type &&
                        OffHeldObject.Materials.SequenceEqual(MainHeldObject.Materials);

            // detect handedness of each appendage
            bool mainIsLeft = this.MainInteractionAppendage?.Type == "left hand";
            bool offIsLeft = this.OffInteractionAppendage?.Type == "left hand";

            // handle OffHeldObject
            var off = OffHeldObject;
            if (off != null)
            {
                off.UpdateSelfActionsAndSuch(this, PossessorNearArch);

                if (appendHandedness)
                {
                    string label = offIsLeft ? " [L]" : " [R]";
                    for (int i = 0; i < off._referredToNames.Count; i++)
                    {
                        if (!off._referredToNames[i].EndsWith(label))
                        {
                            off._referredToNames[i] += label;
                        }
                    }
                }

                AllImbuements.AddRange(off.Imbuements);
            }

            // Handle MainHeldObject
            var main = MainHeldObject;
            if (main != null)
            {
                main.UpdateSelfActionsAndSuch(this, PossessorNearArch);

                if (appendHandedness)
                {
                    string label = mainIsLeft ? " [L]" : " [R]";
                    for (int i = 0; i < main._referredToNames.Count; i++)
                    {
                        if (!main._referredToNames[i].EndsWith(label))
                        {
                            main._referredToNames[i] += label;
                        }
                    }
                }

                AllImbuements.AddRange(main.Imbuements);
            }



            RunFragmentCheck();




            //activate or deactivate if necessary



            RememberImbuedItems();

            ApplyImbuementCap();
            int ImbuementCap = ImbuementCapNow;

            int TotalImbuements = AllImbuements.Count;

            if (TotalImbuements > ImbuementCap)
            {
                CompanionMessage("switchingimbuements", "");
            }


            foreach (Architect a in MeldedShibas)
            {
                int attributeToIncrease = Game1.GameWorld.rnd.Next(0, 9);
                switch (attributeToIncrease)
                {
                    case 0:
                        ExtraShieldEffectivenessPercentage += 0.01;
                        break;
                    case 1:
                        ExtraAttackPowerPercentage += 0.01;
                        break;
                    case 2:
                        ExtraDodgeChancePercentage += 0.01;
                        break;
                    case 3:
                        ExtraWeaponReactionChancePercentage += 0.01;
                        break;
                    case 4:
                        ExtraBashingResistancePercentage += 0.01;
                        break;
                    case 5:
                        ExtraPiercingResistancePercentage += 0.01;
                        break;
                    case 6:
                        ExtraSlashingResistancePercentage += 0.01;
                        break;
                    case 7:
                        ExtraThrashingResistancePercentage += 0.01;
                        break;
                    case 8:
                        ExtraStealth += 1;
                        break;
                    default:
                        // Just in case of an unexpected value
                        break;
                }
            }

            if (PathOfBodyLevel >= 2)
            {
                if (!RecievedBodyPhysicalStatIncrease)
                {
                    AnnounceToParty(Loc.S("architect.has_gained_increases_to_all_physical", ("name", Name)), Color.Pink, new EntityList<Entity>() { this });
                    Strength++;
                    Dexterity++;
                    Agility++;
                    Focus++;
                    NoteLevelStat("STR"); NoteLevelStat("DEX"); NoteLevelStat("AGL"); NoteLevelStat("FOC");
                    RecievedBodyPhysicalStatIncrease = true;
                }
            }
            if (PathOfBodyLevel >= 4)
            {
                if (!RecievedBodyPhysicalStatIncreaseTwo)
                {
                    AnnounceToParty(Loc.S("architect.has_gained_an_increased_agility", ("name", Name)), Color.Pink, new EntityList<Entity>() { this });
                    Agility++;
                    Agility++;
                    NoteLevelStat("AGL", 2);
                    RecievedBodyPhysicalStatIncreaseTwo = true;
                }
            }

            // Go ahead and apply the imbuement effect if its a passive imbuement
            var pctStacks = new Dictionary<string, List<int>>();
            void AddPct(string kind, Imbuement im)
            {
                if (!pctStacks.TryGetValue(kind, out var l))
                {
                    pctStacks[kind] = l = new List<int>();
                }
                l.Add(Imbuement.EffectivePower(im));
            }
            foreach (Imbuement i in AllImbuements)
            {
                bool MetCondition = false;
                // passives are always on
                if (!i.IsTrigger)
                {
                    MetCondition = true;
                }

                // First, check if the condition is met, regardless of whether the imbuement is active
                if (i.ConditionOrTrigger == "multipleenemies")
                {
                    var activeParty = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects;
                    bool isInParty = activeParty.Contains(this);
                    EntityList<Architect> nearbyArchitects = Room != null ? Room.Architects : Block.Architects;

                    if (isInParty)
                    {
                        int threatCount = 0;
                        foreach (Architect e in nearbyArchitects)
                        {
                            if (e != this && e.IsAlive && (e.Task == "killtarget" || e.Task == "disabletarget") && activeParty.Contains(e.TargetArchitect))
                            {
                                threatCount++;
                            }
                        }
                        if (threatCount >= 2)
                        {
                            MetCondition = true;
                        }
                    }
                    else
                    {
                        if ((Task == "killtarget" || Task == "disabletarget") && activeParty.Contains(TargetArchitect))
                        {
                            int partyInArea = nearbyArchitects.Count(a => activeParty.Contains(a));
                            if (partyInArea >= 2)
                            {
                                MetCondition = true;
                            }
                        }
                    }
                }

                else if (i.ConditionOrTrigger == "grounded")
                {
                    if (OnGround)
                    {
                        MetCondition = true;
                    }
                }
                else if (i.ConditionOrTrigger == "diminished")
                {
                    if (Energy < i.FirstPower)
                    {
                        MetCondition = true;
                    }
                }
                else if (i.ConditionOrTrigger == "lowlight")
                {
                    if (Room != null)
                    {
                        if (Room.Structure.LightLevelOf5 <= 3)
                        {
                            MetCondition = true;
                        }
                    }
                    else
                    {
                        if (Game1.GameWorld.IsNightTime())
                        {
                            MetCondition = true;
                        }
                    }
                }
                else if (i.ConditionOrTrigger == "stagnant")
                {
                    if (CyclesSinceMoved >= 50)   // 5 seconds
                    {
                        MetCondition = true;
                    }
                }
                else if (i.ConditionOrTrigger == "maxenergy")
                {
                    if (Energy == MaxEnergy)
                    {
                        MetCondition = true;
                    }
                }

                // Mark as satisfied based on condition, regardless of whether it's active
                if (MetCondition)
                {
                    i.IsSatisfied = true;

                    // Apply the buff only if the imbuement is active
                    if (i.IsActive)
                    {
                        switch (i.BuffOrResult)
                        {
                            case "+attack":
                            case "+shield":
                            case "+dodge":
                            case "+weaponreaction":
                            case "+bashpierce":
                            case "+slashthrash":
                                AddPct(i.BuffOrResult, i);
                                break;
                            case "+stealth":
                                ExtraStealth += 3;
                                break;
                            case "+regen":
                                PassiveRegen += Imbuement.EffectivePower(i);
                                break;
                            default:
                                // Handle unknown BuffOrResult
                                break;
                        }
                    }
                }
                else
                {
                    // If the condition is not met, mark as not satisfied
                    i.IsSatisfied = false;
                }
            }
            foreach (var (kind, powers) in pctStacks)
            {
                double m = 1 + Imbuement.Stack(powers) / 100.0;
                switch (kind)
                {
                    case "+attack": ExtraAttackPowerPercentage *= (float)m; break;
                    case "+shield": ExtraShieldEffectivenessPercentage *= m; break;
                    case "+dodge": ExtraDodgeChancePercentage *= m; break;
                    case "+weaponreaction": ExtraWeaponReactionChancePercentage *= m; break;
                    case "+bashpierce": ExtraBashingResistancePercentage *= m; ExtraPiercingResistancePercentage *= m; break;
                    case "+slashthrash": ExtraSlashingResistancePercentage *= m; ExtraThrashingResistancePercentage *= m; break;
                }
            }
            Potion.Apply(this);   // potions drunk in this district
            // Path of Death servants hit weaker than an unarmed person
            if (IsUndead && UndeadCreator != null)
            {
                ExtraAttackPowerPercentage *= UndeadCreator.PathOfDeathLevel >= 6 ? 0.8 : 0.55;
            }


            //SHOCK MINE

            if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0)
            {
                bool holdingShockMine = (MainHeldObject?.Type == "shock mine") ||
                                        (OffHeldObject?.Type == "shock mine") ||
                                        Inventory.Any(o => o.Type == "shock mine");

                if (holdingShockMine)
                {
                    IDidSomethingBadSoScanForShockMines();
                }
            }


            //Handle A variety of On Tick Effects

            if (WetCycles > 0)
            {
                FireSeconds = 0;
                WetCycles--;
            }
            // Fire (2026-11-27 rework)
            if (FireSeconds > 0 && ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 2 == 0)
            {
                if (PathOfHeatLevel < 8)
                {
                    double burn = 0.3 * Math.Sqrt(FireSeconds) * (ActiveGifts.Contains("extinguishing") ? 0.6 : 1);
                    Energy -= (decimal)burn;
                    Pain += 0.5 * Math.Sqrt(FireSeconds) * PainTakenMultiplier;
                    MostRecentHPLossReason = Loc.En("architect.imminent_flame_engulfment");

                    if (Energy <= 0)
                    {
                        DeathCause = Loc.En("architect.burned_to_death");
                    }
                }

                FireSeconds--;
            }
            if (BlindCycles > 0)
            {
                CompanionMessage("blind", "");
                BlindCycles--;
            }
            if (DismissalCycles > 0)
            {
                DismissalCycles--;
            }
            if (ImbuementBoltCooldown > 0)
            {
                ImbuementBoltCooldown--;
            }
            if (ImbuementStatusCooldown > 0)
            {
                ImbuementStatusCooldown--;
            }
            if (DestabilizedCycles > 0)
            {
                DestabilizedCycles--;
            }
            if(ImmuneToRopeTrapCycles > 0)
            {
                ImmuneToRopeTrapCycles--;
            }
            UnconsciousFor = UnconsciousCycles > 0 ? UnconsciousFor + 1 : 0;
            if (UnconsciousFor > 30 && !OnGround && IsAlive && (Room != null ? Room.Architects.Contains(this) : Block?.Architects.Contains(this) == true))   // (not while carried)
            {
                // out cold on their feet for 30 cycles: they slump to the ground (playtest 12-09)
                OnGround = true;
                Animate("goprone");
                AnnounceToParty(Loc.S("architect.has_fallen_on_the_ground", ("name", ReferredToNames[0])), Color.Cyan, new EntityList<Entity>() { this });
            }
            if (UnconsciousCycles > 0)
            {
                CompanionMessage("unconscious", "");
                UnconsciousCycles--;
                if (UnconsciousCycles == 0 && IsAlive && !Bound)
                {
                    CommandProcessor.WakeWhileCarried(this); // (playtest 11-29: they stayed in the carrier's arms)
                }
            }
            if (RadiantCycles > 0)
            {
                RadiantCycles--;
            }
            if (HoldCycles > 0)
            {
                HoldCycles--;
            }
            if (PlantCycles > 0)
            {
                PlantCycles--;
            }
            if (BoostedCycles > 0)
            {
                BoostedCycles--;
            }
            if (CloakCycles > 0)
            {
                ExtraStealth += 20;
                CloakCycles--;
            }


            if(!IsAlive)
            {
                ArchitectILookLike = this;
            }

            if (InFlight == false && (YLevelInFeet > 0 && (this.OnTopOfStructure == null || YLevelInFeet > 30)))
            {
                YVelocity = Math.Min(176.0, YVelocity + 3.2); // Increase YVelocity up to a cap of 27 (over 10 cycles)

                if (this.OnTopOfStructure != null && YLevelInFeet > 30)
                {
                    YLevelInFeet = Math.Max(30, YLevelInFeet - YVelocity / 10.0); // Fall until YLevelInFeet = 30 if on a structure
                }
                else
                {
                    YLevelInFeet = Math.Max(0, YLevelInFeet - YVelocity / 10.0); // Fall until YLevelInFeet = 0 if not on a structure
                }

                if (YLevelInFeet == 0 || (this.OnTopOfStructure != null && YLevelInFeet == 30))
                {
                    // Observation when the entity hits the ground
                    Game1.MakeObservation(Loc.S("architect.hits_the_ground", ("name", ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { this });

                    if (PlaySound)
                    {
                        Game1.SFX.Add(Game1.OpenInv);
                    }

                    // Damage calculation based on YVelocity
                    int DamageInstances = (int)Math.Round(YVelocity / 6.4); // Adjusted to align with YVelocity increments, but cut in half
                    for (int i = 0; i < DamageInstances; i++)
                    {
                        Object o = this.BodyParts[Game1.GameWorld.rnd.Next(BodyParts.Count())];

                        // Observation for body part damage
                        Game1.MakeObservation(Loc.S("architect.is_bruised_by_the_impact", ("name", o.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { o });

                        // Reduce body part integrity based on YVelocity
                        o.Integrity = (int)Math.Max(0, o.Integrity - YVelocity);
                        Energy -= Game1.GameWorld.rnd.Next(0, 6);
                        MostRecentHPLossReason = Loc.En("architect.falling_from_a_decent_height");
                        Bleeding += Game1.GameWorld.rnd.Next(0, 2);
                        Pain += Game1.GameWorld.rnd.Next(0, 6);
                    }

                    // Reset YVelocity after impact
                    YVelocity = 0;
                }
            }


            if(InFlight == true && YLevelInFeet > 0)
            {
                FlightTicks -= 1;
                if(FlightTicks <= 0)
                {
                    InFlight = false;
                    AnnounceToParty(Loc.S("architect.ran_out_of_flight_time", ("name", this.Name)), Color.OrangeRed, new EntityList<Entity>() { this });
                }
            }

            if (YLevelInFeet == 0 && FlightTicks != 200)
            {
                FlightTicks = 200;
                AnnounceToParty(Loc.S("architect.can_fly_again", ("name", this.Name)), Color.WhiteSmoke, new EntityList<Entity>() { this });
            }

            IEnumerable<Architect> architects = (Room == null) ? Block.Architects : Room.Architects;





            if ((IsAlive && !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this) && UnconsciousCycles == 0 && HoldCycles == 0))
            {

                // Clamp function to ensure a value stays within a specified range
                int Clamp(int value, int min, int max)
                {
                    return Math.Max(min, Math.Min(max, value));
                }

                // Respond to messages
                foreach (Message m in MessagesNotRespondedTo)
                {
                    // Check if the message has been seen before and is a question
                    bool messageSeenBefore = ResponseDatabase.Any(responseKvP => responseKvP.Key == m.MessageContent);


                    Architect ActualSender = m.Sender;
                    
                    if(m.Sender.ArchitectILookLike != m.Sender)
                    {
                        m.Sender = m.Sender.ArchitectILookLike;
                    }


                    if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(m.Sender) && Game1.PlanLoadedArchitects.Contains(this))
                    {
                        //try to find your plan

                        Plan p = Game1.GameWorld.AllFactions
                            .Where(f => f.CurrentPlan != null)
                            .Select(f => f.CurrentPlan)
                            .First(p => p.PlanInitiators.Contains(this));


                        if (p != null)
                        {
                            AnnounceToParty(Loc.S("architect.our_is_beyond_you_your_presence", ("name", ReferredToNames[0]), ("split", p.Name.Split(' ')[0].ToLower()), ("profession", m.Receiver.Profession)), Color.OrangeRed, new EntityList<Entity>() { this });
                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.ReceivedPlanMessageThisLoad = true;
                        }
                    }

                    LocString Header = "";

                    bool Darken = !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(m.Sender) && !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(m.Receiver);

                    if (messageSeenBefore &&
    !(m.Receiver.ArchitectsIWillTellTruthTo.Contains(m.Sender) ||
      m.Sender.ArchitectsWhoSurrenderedToMe.Contains(m.Receiver) ||
      m.MessageContent.StartsWith("Would you tell me where I can find")))
                    {
                        if (ResponseDatabase.Any(KvP => KvP.Key == m.MessageContent))
                        {
                            Header = m.IgnoreHeader ? "" : (ReferredToNames[0] + ": ");

                            Animate("generalresponse");

                            AnnounceToParty(Header + ResponseDatabase[m.MessageContent].Item1, new Color(0, 255, 0) * (Darken ? 0.3f : 1.0f), ResponseDatabase[m.MessageContent].Item2);
                        }
                    }


                    // Determine if the receiver can receive the message based on the new conditions
                    bool bothAreSapient = (Game1.GameWorld.HumanoidRaces.Contains(ActualSender.Race) ||
                                           Game1.GameWorld.ExtraRaces.Contains(ActualSender.Race)) &&
                                          (Game1.GameWorld.HumanoidRaces.Contains(this.Race) ||
                                           Game1.GameWorld.ExtraRaces.Contains(this.Race));

                    bool canReceiveMessage = bothAreSapient || this.PathOfLifeLevel >= 4 || m.Sender.PathOfLifeLevel >= 4;

                    if ((CombatCycles > 0 && !(m.MessageID == "surrender" || m.MessageID == "demand_surrender")) || !canReceiveMessage || Bound)
                    {
                        AnnounceToParty(Loc.S("architect.does_not_reply", ("name", ReferredToNames[0])), Color.Yellow * (Darken ? 0.3f : 1.0f), new EntityList<Entity>() { this });
                        continue;
                    }

                    int senderOpinion = GetOpinion(m.Sender.ArchitectILookLike);
                    int baseChanceToTruth = 60; // Increased base chance to tell the truth
                    int baseChanceToMakeUp = 20; // Decreased base chance to make up a lie
                    int baseChanceToClaimIgnorance = 10;
                    int baseChanceToDerail = 5;
                    int baseChanceToFlatter = 5;

                    // Adjust baseChanceToTruth by Sender.Charisma
                    baseChanceToTruth += m.Sender.Charisma * 3;

                    if (Game1.ProbablyWillTellTruth.Contains(Profession))
                    {
                        baseChanceToTruth += 15;
                        baseChanceToMakeUp -= 5;
                        baseChanceToClaimIgnorance -= 5;
                    }

                    if (m.Receiver.ArchitectsIWillTellTruthTo.Contains(m.Sender) || m.Sender.ArchitectsWhoSurrenderedToMe.Contains(m.Receiver) || Tutorial.Active)
                    {
                        baseChanceToTruth = 100;
                        baseChanceToMakeUp = 0;
                        baseChanceToClaimIgnorance = 0;
                        baseChanceToDerail = 0;
                        baseChanceToFlatter = 0;
                    }
                    else if (m.MessageContent.StartsWith("Would you tell me where I can find") && m.MessageID != "ask_generic_directions")
                    {
                        // List of professions that will always respond truthfully
                        var truthProfessions = new HashSet<string>
                        {
                            "scholar", "mage", "engineer", "entertainer", "artificer", "bard", "sage", "luminary",
                            "warlock", "sorcerer", "necromancer", "spatiomancer", "perceptomancer", "conjumancer",
                            "fractalmancer", "archmage", "magician", "archbard", "archsage", "archluminary", "archartificer", "scribe"
                        };





                        //the person will also tell the truth if the thing is nearby


                        bool Familiar = false;

                        if (
                            Game1.LoadedArchitects.Contains(m.Subjects[0]) ||

                            (m.Subjects[0] is Structure s && s.Block.District == this.District) ||

                            (m.Subjects[0] is Object targetObj &&
                                District.DistrictMap.Any(block =>
                                    block.Structures.Any(structure =>
                                        structure.Rooms.Any(room =>
                                            room.Objects.Contains(targetObj) ||
                                            room.Objects.Any(obj =>
                                                obj.ContainedObjects.Contains(targetObj)
                                            )
                                        )
                                    )
                                )
                            )
                        )
                        {
                            Familiar = true;
                        }


                        if (truthProfessions.Contains(Profession) || Familiar == true)
                        {
                            baseChanceToTruth = 100;
                            baseChanceToMakeUp = 0;
                            baseChanceToClaimIgnorance = 0;
                            baseChanceToDerail = 0;
                            baseChanceToFlatter = 0;
                        }
                        else
                        {
                            baseChanceToTruth = 0;
                            baseChanceToMakeUp = 0;
                            baseChanceToClaimIgnorance = 100;
                            baseChanceToDerail = 0;
                            baseChanceToFlatter = 0;
                        }
                    }
                    else if (m.MessageID == "challenge" && Level == 1)
                    {
                        baseChanceToTruth = 0;
                        baseChanceToMakeUp = 100;
                        baseChanceToClaimIgnorance = 0;
                        baseChanceToDerail = 0;
                        baseChanceToFlatter = 0;
                    }
                    else
                    {
                        if (senderOpinion > 50)
                        {
                            baseChanceToTruth += (senderOpinion - 50) / 2;
                            baseChanceToMakeUp -= (senderOpinion - 50) / 4;
                            baseChanceToClaimIgnorance -= (senderOpinion - 50) / 8;
                        }
                        else if (senderOpinion < -50)
                        {
                            baseChanceToTruth -= (-senderOpinion - 50) / 2;
                            baseChanceToMakeUp += (-senderOpinion - 50) / 4;
                            baseChanceToClaimIgnorance += (-senderOpinion - 50) / 8;
                        }
                        else if (senderOpinion == 0)
                        {
                            baseChanceToMakeUp = 5;
                        }

                        int focus = m.Receiver.Focus;
                        int charisma = m.Receiver.Charisma;

                        baseChanceToDerail -= (7 - focus) * 2;
                        baseChanceToFlatter += charisma;

                        baseChanceToTruth = Clamp(baseChanceToTruth, 0, 100);
                        baseChanceToMakeUp = Clamp(baseChanceToMakeUp, 0, 100);
                        baseChanceToClaimIgnorance = Clamp(baseChanceToClaimIgnorance, 0, 100);
                        baseChanceToDerail = Clamp(baseChanceToDerail, 0, 100);
                        baseChanceToFlatter = Clamp(baseChanceToFlatter, 0, 100);
                    }


                    //normalize

                    int total = baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance + baseChanceToDerail + baseChanceToFlatter;

                    if (total > 0)
                    {
                        float scale = 100f / total;
                        baseChanceToTruth = (int)(baseChanceToTruth * scale);
                        baseChanceToMakeUp = (int)(baseChanceToMakeUp * scale);
                        baseChanceToClaimIgnorance = (int)(baseChanceToClaimIgnorance * scale);
                        baseChanceToDerail = (int)(baseChanceToDerail * scale);
                        baseChanceToFlatter = 100 - (baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance + baseChanceToDerail); // Assign remainder
                    }





                    // Specific conditions based on message content
                    bool conditionMet = true;
                    switch (m.MessageID)
                    {
                        case "ask_them_join":
                            {
                                // If either participant is a debtshiba, always claim ignorance
                                if (m.Receiver.Race.Name == "debtshiba" || m.Sender.Race.Name == "debtshiba")
                                {
                                    conditionMet = false;
                                    baseChanceToTruth = 0;
                                    baseChanceToClaimIgnorance = 100;
                                    break;
                                }

                                // Check if the Receiver already has a group or if the Sender's group is full
                                if (m.Receiver.Group != null || (m.Sender.Group != null && m.Sender.Group.Architects.Count() >= 4))
                                {
                                    conditionMet = false;
                                    baseChanceToTruth = 0;
                                    baseChanceToClaimIgnorance = 100;
                                }
                                // Check for personality conflicts (Receiver is the new recruit, Sender is in the group)
                                else if (m.Sender.Group != null)
                                {
                                    var existingPersonalities = m.Sender.Group.Architects
                                        .SelectMany(a => a.Personalities)
                                        .ToList();
                                    var newPersonalities = m.Receiver.Personalities;

                                    if (existingPersonalities.Intersect(newPersonalities).Any())
                                    {
                                        conditionMet = false;
                                        baseChanceToTruth = 0;
                                        baseChanceToClaimIgnorance = 100;
                                    }
                                }
                                break;
                            }

                        case "ask_to_join":
                            {
                                // If either participant is a debtshiba, always claim ignorance
                                if (m.Receiver.Race.Name == "debtshiba" || m.Sender.Race.Name == "debtshiba")
                                {
                                    conditionMet = false;
                                    baseChanceToTruth = 0;
                                    baseChanceToClaimIgnorance = 100;
                                    break;
                                }

                                // Check if the Receiver's group is full
                                if (m.Receiver.Group == null || (m.Receiver.Group != null && m.Receiver.Group.Architects.Count() >= 4))
                                {
                                    conditionMet = false;
                                    baseChanceToTruth = 0;
                                    baseChanceToClaimIgnorance = 100;
                                }
                                // Check for personality conflicts (Sender is the new recruit, Receiver is in the group)
                                else if (m.Receiver.Group != null)
                                {
                                    var existingPersonalities = m.Receiver.Group.Architects
                                        .SelectMany(a => a.Personalities)
                                        .ToList();
                                    var newPersonalities = m.Sender.Personalities;

                                    if (existingPersonalities.Intersect(newPersonalities).Any())
                                    {
                                        conditionMet = false;
                                        baseChanceToTruth = 0;
                                        baseChanceToClaimIgnorance = 100;
                                    }
                                }
                                break;
                            }

                        case "demand_item":
                            var demandedItem = m.Subjects[0] as Object;
                            if (demandedItem == null ||
                                (!m.Receiver.Inventory.Contains(demandedItem) &&
                                 !m.Receiver.Clothing.Contains(demandedItem) &&
                                 m.Receiver.OffHeldObject != demandedItem &&
                                 m.Receiver.MainHeldObject != demandedItem))
                            {
                                conditionMet = false;
                                baseChanceToTruth = 0;
                                baseChanceToClaimIgnorance = 100;
                            }
                            else if (m.Receiver.ArchitectsWhoSurrenderedToMe != null && m.Receiver.ArchitectsWhoSurrenderedToMe.Contains(m.Sender))
                            {
                                baseChanceToClaimIgnorance = 0;
                                baseChanceToTruth = 100;
                            }
                            break;

                        case "demand_surrender":
                        case "surrender":
                            {
                                // Charisma decides surrenders
                                int cha = m.Sender.Charisma;
                                int chance;
                                if (m.MessageID == "demand_surrender")
                                {
                                    chance = Surrender.DemandChance(m.Sender, m.Receiver);   // charisma, how beaten, courage, level; calamity-sworn rarely
                                }
                                else
                                {
                                    chance = 35 + cha * 6 + senderOpinion / 5 - (m.Receiver.Task == "killtarget" ? 10 : 0);
                                    chance = Clamp(chance, 5, 98);
                                }
                                if (!(m.Sender.ArchitectsWhoSurrenderedToMe.Contains(m.Receiver) || Tutorial.Active))
                                {
                                    baseChanceToTruth = chance; baseChanceToMakeUp = 100 - chance;
                                    baseChanceToClaimIgnorance = baseChanceToDerail = baseChanceToFlatter = 0;
                                }
                            }
                            break;

                        case "ask_ruler":
                            if (m.Sender.Location.Government == null)
                            {
                                conditionMet = false;
                                baseChanceToTruth = 0;
                                baseChanceToClaimIgnorance = 100;
                            }
                            break;

                        case "ask_trade":
                            var nearestMarket = ActualSender.Block.FindNearestThing("market");
                            if (nearestMarket.Item1 != m.Receiver.Location)
                            {
                                conditionMet = false;
                                baseChanceToTruth = 0;
                                baseChanceToClaimIgnorance = 100;
                            }
                            break;

                        default:
                            // Other specific conditions can be added here
                            break;
                    }
                    if (!conditionMet)
                    {
                        // Respond with the IgnorantResponse if conditions are not met
                        AnnounceToParty(ReferredToNames[0] + ": " + m.IgnorantResponse, new Color(0, 255, 0) * (Darken ? 0.3f : 1.0f), new EntityList<Entity>() { this }.Union(m.ResponseEntitiesForThree));

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.TalkSounds[VoiceType]);
                        }

                        Game1.MessageWorldEdit(ActualSender, this, m.MessageID, m.Subjects, m.IgnorantResponse, m.StoredRevealLocations, m.StoredKnownArchs);
                        continue;
                    }

                    int randomNumber = Game1.GameWorld.rnd.Next(1, 101);
                    string response;

                    string ResponseType = "";

                    EntityList<Entity> ResponseSubjects = null;

                    if (randomNumber <= baseChanceToTruth)
                    {
                        response = m.PositiveResponse;
                        ResponseType = "truth";
                        ResponseSubjects = m.ResponseEntitiesForOne;
                        Animate("generalresponse");
                    }
                    else if (randomNumber <= baseChanceToTruth + baseChanceToMakeUp)
                    {
                        response = m.DirectRefusalResponse;
                        ResponseType = "lie";
                        ResponseSubjects = m.ResponseEntitiesForTwo;
                        Animate("generalresponse");
                    }
                    else if (randomNumber <= baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance)
                    {
                        response = m.IgnorantResponse;
                        ResponseType = "ignore";
                        ResponseSubjects = m.ResponseEntitiesForThree;
                        Animate("ignoranceconfusion");
                    }
                    else if (randomNumber <= baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance + baseChanceToDerail)
                    {
                        response = m.DerailingResponse;
                        ResponseType = "derail";
                        ResponseSubjects = m.ResponseEntitiesForFour;
                        Animate("derailconvo");
                    }
                    else
                    {
                        response = m.FlatteringResponse;
                        ResponseType = "flirt";
                        ResponseSubjects = m.ResponseEntitiesForFive;
                        Animate("flatter");
                    }

                    // 25% chance to announce the mannerism
                    if (Game1.GameWorld.rnd.Next(1, 101) <= 33)
                    {
                        LocString mannerism = "";
                        Color mannerismColor = (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(m.Sender)) ? Color.Gray * (Darken ? 0.3f : 1.0f) : new Color(100, 100, 100);

                        switch (ResponseType)
                        {
                            case "truth":
                                mannerism = TruthfulMannerism;
                                break;
                            case "lie":
                                mannerism = LyingMannerism;
                                break;
                            case "ignore":
                                mannerism = UnsureMannerism;
                                break;
                            case "derail":
                                mannerism = DerailingMannerism;
                                break;
                            case "flirt":
                                mannerism = FlirtatiousMannerism;
                                break;
                        }

                        AnnounceToParty(Loc.Cat(ReferredToNames[0], " ", mannerism, "."), mannerismColor, new EntityList<Entity> { this });
                    }


                    
                    Header = m.IgnoreHeader ? "" : (ReferredToNames[0] + ": ");

                    AnnounceToParty(Header + response, new Color(0,255,0) * (Darken ? 0.3f : 1.0f), new EntityList<Entity> { this }.Union(ResponseSubjects));


                    if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(m.Sender))
                    {
                        foreach (Entity E in Game1.LoadedHooks)
                        {
                            if (E.HookedObjective.Hook is Architect a && a == this && a.HookedObjective.RequiredInteraction == "offerassistance")
                            {
                                TextStorage t = new TextStorage(a.HookedObjective.PointerIntrigue, Color.White, new EntityList<Entity>());

                                t.AttachedQuest = E.HookedObjective.ParentQuest;

                                Game1.GameWorld.GamePlayerAssociation.ActiveParty.ActiveObjectives.Add(E.HookedObjective);

                                m.Sender.TrySendCompMessageForObjective(E.HookedObjective.ActualTask);

                                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(t);
                                AnnounceToParty(Loc.S("architect.intrigue_updated_map_updated"), Color.Magenta, new EntityList<Entity>());
                            }
                        }
                    }

                    if (PlaySound)
                    {
                        Game1.SFX.Add(Game1.TalkSounds[VoiceType]);
                    }

                    // Store the message and response
                    if (ResponseType != "flirt")
                    {
                        ResponseDatabase[m.MessageContent] = (response, ResponseSubjects);
                    }
                    Game1.MessageWorldEdit(ActualSender, m.Receiver, m.MessageID, m.Subjects, response, m.StoredRevealLocations, m.StoredKnownArchs);

                    CooldownCycles += (int)Math.Round(30 / Speed);

                    if(DieOnResponse)
                    {
                        Energy = -999;
                        IsAlive = false;
                    }
                }

                MessagesNotRespondedTo.Clear();
            }





            //actions

            string StoredAltMove = "";

           

            // a following party member (single player) acts by itself here instead (PartyFollow.cs)
            if (PartyFollow.Applies(this))
            {
                var followerAttack = PartyFollow.Tick(this);
                if (followerAttack != null)
                {
                    ReturningAttack = followerAttack;
                }
            }

            if (IsAlive && CooldownCycles == 0 && !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this) && UnconsciousCycles == 0 && HoldCycles == 0 && Race != Game1.GameWorld.GetRace("moari"))
            {
                //opinions

                // the Shadeheart and the Hypernexus go for anyone not their own on sight
                if (this == Game1.GameWorld.Shadeheart && !OppositionTags.Contains("alllife"))
                {
                    OppositionTags.Add("alllife");
                }
                if (this == Game1.GameWorld.Hypernexus && !OppositionTags.Contains("allunalike"))
                {
                    OppositionTags.Add("allunalike");
                }

                //have an opinion with everyone in the room


                foreach (Architect a in architects)
                {
                    if (OppositionTags.Contains("indebted") && HomeStructure != null && HomeStructure.MarketDebtOf(a.ArchitectILookLike) <= -1 && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a.ArchitectILookLike) && a.Structure == null && (!a.InvisibleCheck || IsConstruct))
                    {
                        if (GetOpinion(a.ArchitectILookLike) > -200)
                        {
                            NpcBarks.TurnedHostile(this, a.ArchitectILookLike, "indebted");
                        }
                        SetOpinion(a.ArchitectILookLike, -247, "anger");
                    }
                    else if (a.IsAlive == true && GetOpinion(a.ArchitectILookLike) is int currentOpinion && currentOpinion > -200 && currentOpinion < 50 && a != this && (!a.InvisibleCheck || IsConstruct) && !a.ArchitectILookLike.ArchitectsWhoSurrenderedToMe.Contains(this) && !this.ArchitectsWhoISurrenderedTo.Contains(a.ArchitectILookLike) && !this.ArchitectsWhoSurrenderedToMe.Contains(a.ArchitectILookLike))
                    {
                        int FinalOpinion = 0;
                        bool isOpposed = false;

                        if (OppositionTags.Contains("humanoids") && Game1.GameWorld.HumanoidRaces.Contains(a.ArchitectILookLike.Race))
                        {
                            FinalOpinion = Math.Min(FinalOpinion, -247);
                            isOpposed = true;
                        }

                        if (OppositionTags.Contains("alllife") && !a.ArchitectILookLike.Race.Name.Contains("shade"))
                        {
                            FinalOpinion = Math.Min(FinalOpinion, -247);
                            isOpposed = true;
                        }

                        if (OppositionTags.Contains("allsentient"))
                        {
                            FinalOpinion = Math.Min(FinalOpinion, -247);
                            isOpposed = true;
                        }

                        if (OppositionTags.Contains("allunalike") && a.ArchitectILookLike.Race != Race)
                        {
                            // Early exit: it's fine, don't become upset
                            if (Game1.GameWorld.ProcgenStructures.Contains(Location.Type) &&
                                Game1.GameWorld.WildRaces.Contains(Race) &&
                                a.HomeLocation == this.Location)
                            {
                                // they're both from the wild and from the same location - harmony
                            }
                            else
                            {
                                var hypernexus = Game1.GameWorld.GetRace("hypernexus");
                                var photonexus = Game1.GameWorld.GetRace("photonexus");
                                var isofractal = Game1.GameWorld.GetRace("isofractal");
                                var icosidodecahedron = Game1.GameWorld.GetRace("icosidodecahedron");
                                var shadebeast = Game1.GameWorld.GetRace("shadebeast");
                                var shade = Game1.GameWorld.GetRace("shade");
                                var shadeheart = Game1.GameWorld.GetRace("shadeheart");

                                bool exceptionFound = (Race == hypernexus && a.Race == photonexus) ||
                                                      (Race == photonexus && a.Race == hypernexus) ||
                                                      (Race == isofractal && a.Race == icosidodecahedron) ||
                                                      (Race == icosidodecahedron && a.Race == isofractal) ||
                                                      (Race == shadebeast && (a.Race == shade || a.Race == shadeheart)) ||
                                                      (Race == shade && (a.Race == shadebeast || a.Race == shadeheart)) ||
                                                      (Race == shadeheart && (a.Race == shadebeast || a.Race == shade));

                                if (!exceptionFound)
                                {
                                    FinalOpinion = Math.Min(FinalOpinion, -247);
                                    isOpposed = true;
                                }
                            }
                        }

                        if (OppositionTags.Contains("allunalikeignoreconstructs") && a.ArchitectILookLike.Race != Race)
                        {

                            if(Game1.GameWorld.ConstructRaces.Contains(a.Race))
                            {
                                //the shiba wont kill his babies
                            }
                            // Early exit: it's fine, don't become upset
                            else if (Game1.GameWorld.ProcgenStructures.Contains(Location.Type) &&
                                Game1.GameWorld.WildRaces.Contains(Race) &&
                                a.HomeLocation == this.Location)
                            {
                                // they're both from the wild and from the same location - harmony
                            }
                            else
                            {
                                var hypernexus = Game1.GameWorld.GetRace("hypernexus");
                                var photonexus = Game1.GameWorld.GetRace("photonexus");
                                var isofractal = Game1.GameWorld.GetRace("isofractal");
                                var icosidodecahedron = Game1.GameWorld.GetRace("icosidodecahedron");
                                var shadebeast = Game1.GameWorld.GetRace("shadebeast");
                                var shade = Game1.GameWorld.GetRace("shade");
                                var shadeheart = Game1.GameWorld.GetRace("shadeheart");

                                bool exceptionFound = (Race == hypernexus && a.Race == photonexus) ||
                                                      (Race == photonexus && a.Race == hypernexus) ||
                                                      (Race == isofractal && a.Race == icosidodecahedron) ||
                                                      (Race == icosidodecahedron && a.Race == isofractal) ||
                                                      (Race == shadebeast && (a.Race == shade || a.Race == shadeheart)) ||
                                                      (Race == shade && (a.Race == shadebeast || a.Race == shadeheart)) ||
                                                      (Race == shadeheart && (a.Race == shadebeast || a.Race == shade));

                                if (!exceptionFound)
                                {
                                    FinalOpinion = Math.Min(FinalOpinion, -247);
                                    isOpposed = true;
                                }
                            }
                        }

                        if (OppositionTags.Contains("allevil") && (a.ArchitectILookLike.Race.Name.Contains("shade") || (a.ArchitectILookLike.Group != null && a.ArchitectILookLike.Group.Reputation < -40) || a.ArchitectILookLike.Reputation < -40)
                            && !(Race?.Name == "isofractal" && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a.ArchitectILookLike) && !a.ArchitectILookLike.IsofractalThief))
                        {
                            FinalOpinion = Math.Min(FinalOpinion, -247);
                            isOpposed = true;
                        }

                        if (OppositionTags.Contains("intruders") && !a.Bound && !DriftDirector.Comrades(this, a.ArchitectILookLike) /*a Drift recruit is home in their faction's house or bastion*/ && !(Unit != null && a.ArchitectILookLike.Unit == Unit) /*crewmates of one unit (a pirate ship, a bandit gang) are never intruders to each other*/ && (a.ArchitectILookLike.HomeLocation != Location || (Game1.GameWorld.GamePlayerAssociation.ActiveParty.CurrentEvent != null && (Game1.GameWorld.GamePlayerAssociation.ActiveParty.CurrentEvent.UnitArchitects.Contains(this) && !Game1.GameWorld.GamePlayerAssociation.ActiveParty.CurrentEvent.UnitArchitects.Contains(a.ArchitectILookLike)))))
                        {
                            FinalOpinion = Math.Min(FinalOpinion, -247);
                            isOpposed = true;
                        }

                        // Path of Lore, The Shiba
                        if (isOpposed && PathLore.ShibaCalms(this, a.ArchitectILookLike, !ArchitectsForOpinions.Contains(a.ArchitectILookLike)))
                        {
                            if (currentOpinion == 0)
                            {
                                SetOpinion(a.ArchitectILookLike, 0, "none");
                            }
                        }
                        else if (isOpposed)
                        {
                            // say why (once): an intruder, evil, or just not one of them
                            if (FinalOpinion <= -200)
                            {
                                NpcBarks.TurnedHostile(this, a.ArchitectILookLike, OppositionTags.Contains("intruders") ? "intruders" : OppositionTags.Contains("allevil") ? "allevil" : "other");
                                Surprise.TurnedHostile(this, a);
                            }
                            SetOpinion(a.ArchitectILookLike, FinalOpinion, "anger");

                            if (FinalOpinion == -247 && Level > 1 && a.StepsTaken > 5)
                            {
                            } // (tip removed)
                        }
                        else if (currentOpinion == 0)
                        {
                            SetOpinion(a.ArchitectILookLike, 0, "none");   // as before
                        }
                    }

                }




                

                //stand up


                // beaten fighters may offer to give up
                Surrender.MaybeOffer(this);
                Surrender.MaybeDemand(this);   // at early places they may demand a beaten party member yield


                // send messages of your own send off messages of your own
                if (Game1.GameWorld.rnd.Next(1, 15) < Charisma && this.Task != "killtarget" && this.Task != "disabletarget" && Bound == false && MessageCooldown == 0 && !TutorialSickness)
                {
                    var ArchList = Room != null ? Room.Architects : Block.Architects;

                    MessageCooldown += Game1.GameWorld.rnd.Next(50, 100);

                    // Filter out the current Architect instance from ArchList
                    var OtherArchitects = ArchList.Where(arch => arch != this && (!arch.InvisibleCheck || IsConstruct));

                    if (OtherArchitects.Count() > 0)
                    {
                        Architect ChosenArchitect = OtherArchitects[Game1.GameWorld.rnd.Next(OtherArchitects.Count())];

                        bool isTargetPlayerArchitect = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(ChosenArchitect);

                        // 50 percent chance to ignore messages to a player
                        if (isTargetPlayerArchitect && Game1.GameWorld.rnd.Next(2) == 0)
                        {
                            // Skip sending message
                        }
                        else
                        {
                            // Check if sender can communicate with the target based on PathOfLifeLevel and race
                            bool canSendMessage = true;

                            // Both parties are in Talker category
                            if ((Game1.GameWorld.HumanoidRaces.Contains(this.Race) || Game1.GameWorld.ExtraRaces.Contains(this.Race)) &&
                                (Game1.GameWorld.HumanoidRaces.Contains(ChosenArchitect.Race) || Game1.GameWorld.ExtraRaces.Contains(ChosenArchitect.Race)))
                            {
                                canSendMessage = true;
                            }
                            // One party is not in Talker category
                            else if ((Game1.GameWorld.HumanoidRaces.Contains(this.Race) || Game1.GameWorld.ExtraRaces.Contains(this.Race)) &&
                                     (!Game1.GameWorld.HumanoidRaces.Contains(ChosenArchitect.Race) && !Game1.GameWorld.ExtraRaces.Contains(ChosenArchitect.Race)) ||
                                     (!Game1.GameWorld.HumanoidRaces.Contains(this.Race) && !Game1.GameWorld.ExtraRaces.Contains(this.Race)) &&
                                     (Game1.GameWorld.HumanoidRaces.Contains(ChosenArchitect.Race) || Game1.GameWorld.ExtraRaces.Contains(ChosenArchitect.Race)))
                            {
                                if (this.PathOfLifeLevel < 4 && ChosenArchitect.PathOfLifeLevel < 4)
                                {
                                    canSendMessage = false;
                                }
                            }
                            // Both parties are in Silent category
                            else
                            {
                                canSendMessage = false;
                            }

                            if (canSendMessage)
                            {
                                int Decider = Game1.GameWorld.rnd.Next(100); // Generate a random number between 0 and 99
                                string MType = "";

                                if (Decider < 10) // Greet: 10%
                                {
                                    MType = "greet";
                                    IDsICanGoodbye.Add(ChosenArchitect.ID);

                                    Animate("generalresponse");
                                }
                                else if (Decider < 20 && IDsICanGoodbye.Contains(ChosenArchitect.ID)) // Goodbye: 10%
                                {
                                    MType = "farewell";
                                    Animate("generalresponse");
                                }
                                else if (Decider < 25 && IDsICanThank.Contains(ChosenArchitect.ID)) // Thank: 5%
                                {
                                    MType = "thank";
                                    Animate("generalresponse");
                                }
                                else if (Decider < 30 && IDsICanApologizeTo.Contains(ChosenArchitect.ID)) // Apologize: 5%
                                {
                                    MType = "apologize";
                                    Animate("request");
                                }
                                else if (Decider < 35) // Ask Health: 5%
                                {
                                    MType = "ask_health";
                                    Animate("inquiry");
                                    IDsICanThank.Add(ChosenArchitect.ID);
                                }
                                else if (Decider < 45) // Ask News: 10%
                                {
                                    MType = "ask_news";
                                    Animate("inquiry");

                                    IDsICanThank.Add(ChosenArchitect.ID);
                                    ChosenArchitect.IDsICanApologizeTo.Add(ChosenArchitect.ID);
                                }
                                else if (Decider < 55) // Ask History: 10%
                                {
                                    MType = "ask_history";
                                    Animate("inquiry");

                                    IDsICanThank.Add(ChosenArchitect.ID);
                                    ChosenArchitect.IDsICanApologizeTo.Add(ChosenArchitect.ID);
                                }
                                else if (Decider < 65) // Ask Opinion: 10%
                                {
                                    MType = "ask_opinion";
                                    Animate("inquiry");

                                    IDsICanThank.Add(ChosenArchitect.ID);
                                    ChosenArchitect.IDsICanApologizeTo.Add(ChosenArchitect.ID);
                                }
                                else if (Decider < 85) // Ask Advice: 20%
                                {
                                    MType = "ask_advice";
                                    Animate("request");

                                    IDsICanThank.Add(ChosenArchitect.ID);
                                    ChosenArchitect.IDsICanApologizeTo.Add(ChosenArchitect.ID);
                                }
                                else if (Decider < 95) // Tell Story: 10%
                                {
                                    MType = "tell_story_about"; 
                                    Animate("generalresponse");

                                    IDsICanThank.Add(ChosenArchitect.ID);
                                }
                                else // Compliment: 5%
                                {
                                    MType = "compliment";
                                    Animate("generalresponse");

                                }

                                IDsICanThank = IDsICanThank.Distinct().ToList();

                                //if you're asking news, history, or telling a story don't include domains. otherwise do.

                                EntityList<Entity> AllImportantEntities;

                                if (!new List<string>() { "tell_story_about", "ask_news", "ask_history" }.Contains(MType) && Game1.GameWorld.rnd.Next(2) == 0)
                                {
                                    AllImportantEntities = Game1.AllImportantEntities_Domains;
                                }
                                else
                                {
                                    AllImportantEntities = Game1.AllImportantEntities_Locations;
                                }


                                CommandProcessor.SendMessage(MType, this, ChosenArchitect, new EntityList<Entity> { AllImportantEntities[Game1.GameWorld.rnd.Next(AllImportantEntities.Count())] }, Game1.GameWorld);

                                if (new List<string> { "tell_story_about", "ask_news", "ask_history" }.Contains(MType))
                                {
                                    var architect = ArchitectsToUse.FirstOrDefault(a =>
                                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a));

                                    if (architect != null)
                                    {
                                        int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);
                                    }
                                }

                            }
                        }
                    }
                }
                else if (MessageCooldown > 0)
                {
                    MessageCooldown--;
                }

                // shibas and felae in town
                bool critterMind = TownCritters.Think(this);

                //THIS IS SPECIFICALLY FOR FINDING A NEW TARGET.

                // Check for potential targets
                Architect killCandidate = null;
                Architect disableCandidate = null;

                if (!CombatBrain.Fleeing(this) && !critterMind)
                {
                    Architect pick = CombatBrain.Choose(this);
                    if (pick != null)
                    {
                        if (GetOpinion(pick.ArchitectILookLike) < -100)
                        {
                            killCandidate = pick;
                        }
                        else
                        {
                            disableCandidate = pick;
                        }
                    }
                }


                if(!Game1.LoadedHooks.Contains(this))
                {
                    // If low level and would've reacted, escape instead
                    if (this.Level <= 1 && (killCandidate != null || disableCandidate != null) && !Game1.GameWorld.WildRaces.Contains(Race) && Game1.CombatSimActive == false
                        && Profession != "mercenary" && Profession != "guard"
                        && !Surrender.CalamitySworn(this) && !OppositionTags.Contains("intruders")) // (they shouted "Invader!" and ran: whoever holds a place stands and fights)
                    {
                        Task = "escape";
                        CyclesLeftInTask = 1000;
                    }

                    // Set actual targets if not escaping
                    else if (killCandidate != null)
                    {
                        Task = "killtarget";
                        CyclesLeftInTask = 1000;
                        TargetArchitect = killCandidate;
                    }
                    else if (disableCandidate != null)
                    {
                        Task = "disabletarget";
                        CyclesLeftInTask = 1000;
                        TargetArchitect = disableCandidate;
                    }
                }


                // path rework P4: an illusion it has seen through (or a soul out of its body) is no target
                if (TargetArchitect != null && PathIllusions.Hidden(this, TargetArchitect))
                {
                    TargetArchitect = null;
                    Task = "";
                }

                //lose track of invisible targets

                if(!IsConstruct)
                {
                    if (((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0 && TargetArchitect != null && TargetArchitect.InvisibleCheck && !BlindCheck)
                    {
                        AnnounceToParty(Loc.S("architect.loses_track_of", ("name", this.ReferredToNames[0]), ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, TargetArchitect });
                        TargetArchitect = null;
                        Task = "";
                    }
                }

                // path rework P1
                if (!Game1.LoadedHooks.Contains(this) && !Game1.CombatSimActive && !Tutorial.Active && !TutorialSickness)
                {
                    CombatBrain.Morale(this);
                }

                string AlternateMove = "";


                // someone asking the party for help
                bool questPost = false;
                if (Quests.QuestRuntime.IsHook(this) && TargetArchitect == null && Task is not ("killtarget" or "disabletarget" or "escape") && !Bound && !CombatBrain.Fleeing(this))
                {
                    var post = Quests.QuestRuntime.HookPost(AssociatedQuest, this);
                    if (post != null)
                    {
                        questPost = true;
                        Task = "questwait"; CyclesLeftInTask = 9999999; TargetObject = null;
                        Target = (Location, District, post, null);
                    }
                }
                else if (Task == "questwait")
                {
                    Task = "";
                    CyclesLeftInTask = 0;
                }

                // Set task if you need to, or copy your leader's task :) (not while fleeing: P1 morale)
                if (questPost)
                {
                }
                else if (Group != null && Group.Leader.Loaded && Group.Leader.Task != "" && !PathIllusions.Hidden(this, Group.Leader.TargetArchitect) && !CombatBrain.Fleeing(this))
                {
                    Task = Group.Leader.Task;
                    Target = Group.Leader.Target;
                    TargetArchitect = Group.Leader.TargetArchitect;
                    TargetObject = Group.Leader.TargetObject;
                    CyclesLeftInTask = Group.Leader.CyclesLeftInTask;
                }
                else if (!TutorialSickness && Game1.CombatSimActive == false && Task == "" && BlindCycles == 0 && Game1.GameWorld.SettlementTypes.Contains(this.Location.Type) && Race != Game1.GameWorld.GetRace("debtshiba") && !Bound && !Game1.LoadedHooks.Contains(this) /*no games if you're a quest dummy*/)
                {
                    if (IsLoadedTrader && DaysSinceLiquid < 2 && DaysSinceFood < 2)
                    {
                        Task = "vacantfortrade";
                        CyclesLeftInTask = 600;
                        Target = Block.FindNearestThing("market");
                    }
                    else
                    {
                        if (Profession == "druidcrafter" || (Profession == "gardener" && Game1.GameWorld.rnd.Next(3) == 0))
                        {
                            Task = "druidcrafting";
                        }
                        else if (DaysSinceLiquid > 0 && Task != "drinking")
                        {
                            Task = "drinking";
                        }
                        else if (DaysSinceCoffeeOrTea > 0 && Task != "drinkingcaffeine")
                        {
                            Task = "drinkingcaffeine";
                        }
                        else if (DaysSinceFood > 0 && Task != "eating")
                        {
                            Task = "eating";
                        }
                        else if (NightsSinceSleep > 0 && Task != "sleeping")
                        {
                            Task = "sleeping";
                        }
                        else if (Group == Location.Government || this == Location.Government || this == Location.HomeCivilization.Alpha)
                        {
                            Task = "discussion";
                        }
                        else if (Profession == "scholar")
                        {
                            Task = "study";
                        }
                        else if (DaysSinceSocialized > 0 && Task != "socializing")
                        {
                            Task = "socializing";
                        }
                        else if ((DaysSincePerforming > 5 || (Profession == "musician" && DaysSincePerforming > 0)) && Task != "performmusic" && Task != "performdance" && Task != "performtheater" && Task != "performpoetry")
                        {
                            Task = new List<string>() { "performmusic", "performpoetry" }[Game1.GameWorld.rnd.Next(2)];
                        }
                        else if (Game1.GameWorld.rnd.Next(1, 5) == 1)
                        {
                            Task = "industry";
                        }
                        else if (Game1.GameWorld.rnd.Next(1, 4) == 1 && NearestTavernThisLoad != (null, null, null, null))
                        {
                            // Pick random tavern task
                            int TaskDecider = Game1.GameWorld.rnd.Next(0, 30);

                            if (TaskDecider == 0)
                            {
                                Task = new List<string>() { "performmusic", "performpoetry" }[Game1.GameWorld.rnd.Next(2)];
                            }
                            else if (TaskDecider < 7)
                            {
                                Task = "socializing";
                            }
                            else if (TaskDecider < 12)
                            {
                                Task = "drinking";
                            }
                            else if (TaskDecider < 15)
                            {
                                Task = "drinkingcaffeine";
                            }
                            else if (TaskDecider < 20)
                            {
                                Task = "eating";
                            }
                            else if (TaskDecider < 25)
                            {
                                Task = "waitforgame";
                            }
                            else
                            {
                                Task = "contemplate";
                                CurrentContemplationTopic = Game1.GameWorld.Domains[Game1.GameWorld.rnd.Next(Game1.GameWorld.Domains.Count)].Name;
                            }
                        }
                        else
                        {
                            // Pick random general task
                            int TaskDecider = Game1.GameWorld.rnd.Next(0, 30);

                            if (TaskDecider < 7)
                            {
                                Task = "socializing";
                            }
                            else if (TaskDecider < 12)
                            {
                                Task = "drinking";
                            }
                            else if (TaskDecider < 15)
                            {
                                Task = "drinkingcaffeine";
                            }
                            else if (TaskDecider < 25)
                            {
                                Task = "eating";
                            }
                            else
                            {
                                Task = "contemplate";
                                CurrentContemplationTopic = Game1.GameWorld.Domains[Game1.GameWorld.rnd.Next(Game1.GameWorld.Domains.Count)].Name;
                            }
                        }

                        // Assign target and CyclesLeftInTask based on the chosen task
                        switch (Task)
                        {
                            case "vacantfortrade":
                                Target = Block.FindNearestThing("market");
                                CyclesLeftInTask = 600;
                                break;
                            case "druidcrafting":
                                Target = (Location, District, Block, Room);
                                CyclesLeftInTask = 300; //druidcraft for 30 seconds
                                break;
                            case "drinking":
                                Target = Game1.GameWorld.rnd.Next(1, 3) == 1 ? Block.FindNearestThing("well") : Block.FindRandomThingInCurrentDistrict("tavern");
                                CyclesLeftInTask = 300;
                                break;
                            case "drinkingcaffeine":
                                Target = Block.FindRandomThingInCurrentDistrict("tavern");
                                CyclesLeftInTask = 500; // savor caffeine a bit, though. also its hote.
                                break;
                            case "eating":
                                Target = Game1.GameWorld.rnd.Next(0, 3) == 1 ? (Location, District, District.DistrictMap[Game1.GameWorld.rnd.Next(49)], null) : Block.FindRandomThingInCurrentDistrict("tavern");
                                CyclesLeftInTask = 500; // this takes longer for a similar reason, also its food.
                                break;
                            case "sleeping":
                                Target = Block.FindRandomThingInCurrentDistrict("house");
                                CyclesLeftInTask = 350000;
                                break;
                            case "waitforgame":
                                var newTarget = Block.FindRandomThingInCurrentDistrict("tavern");

                                Target = newTarget;

                                if (newTarget.Item4 != null && newTarget.Item4.Structure.Rooms.Count > 0)
                                {
                                    Target = (newTarget.Item1, newTarget.Item2, newTarget.Item3, newTarget.Item4.Structure.Rooms[0]);
                                }

                                CyclesLeftInTask = 1000;
                                break;

                            case "discussion":
                                Target = Block.FindNearestThing("prism");
                                CyclesLeftInTask = 500; //chat chat chat chat
                                break;
                            case "study":
                                Target = Block.FindNearestThing("library");
                                CyclesLeftInTask = 3000; //takes five minutes at minimum
                                AssignStudyTopic();
                                break;
                            case "socializing":
                                Target = Game1.GameWorld.rnd.Next(0, 4) != 1 ? Block.FindRandomThingInCurrentDistrict("tavern") : Block.FindNearestThing("well");
                                CyclesLeftInTask = 300; // conversations don't last too long
                                break;
                            case "performmusic":
                            case "performdance":
                            case "performtheater":
                            case "performpoetry":
                                Target = Game1.GameWorld.rnd.Next(1, 3) == 1 ? Block.FindRandomThingInCurrentDistrict("tavern") : Block.FindNearestThing("well");
                                CyclesLeftInTask = 500;
                                break;
                            case "industry":
                                Target = Game1.GameWorld.rnd.Next(0, 3) == 1 ? (Location, District, District.DistrictMap[Game1.GameWorld.rnd.Next(49)], null) : Block.FindRandomThingInCurrentDistrict("house");
                                CyclesLeftInTask = 300; //one single instance might take half a minute
                                break;
                            case "contemplate":
                                Target = Game1.GameWorld.rnd.Next(0, 3) == 1 ? (Location, District, District.DistrictMap[Game1.GameWorld.rnd.Next(49)], null) : Block.FindNearestThing("well");
                                CyclesLeftInTask = 300; //stare off into the sunset for about a minute.
                                break;
                        }

                        // Additional check to ensure Target is in the same district
                        if (Target.Item2 != this.District)
                        {
                            Target = Block.FindNearestThing("structure");
                        }

                        CyclesLeftInTask = Math.Max(CyclesLeftInTask + Game1.GameWorld.rnd.Next(-50, 51), 50);
                    }
                }



                if ((Task == "disabletarget" || Task == "killtarget") && TargetArchitect != null && ShieldTokens.Contains(TargetArchitect) && TargetArchitect.Energy < 60)
                {
                    AnnounceToParty(Loc.S("architect.has_defeated_his_opponent_proclaiming_victory", ("name", ReferredToNames[0])), Color.DeepPink, new EntityList<Entity>() { this });
                    ShieldTokens.Remove(TargetArchitect);
                    TargetArchitect.ShieldTokens.Remove(this);
                    Task = "";
                    SetOpinion(TargetArchitect.ArchitectILookLike, 0, "pleased");
                    CyclesLeftInTask = 0;
                    TargetArchitect.Task = "";
                    TargetArchitect.CyclesLeftInTask = 0;
                    TargetArchitect = null;
                }
                else if ((Task == "disabletarget" || Task == "killtarget") && TargetArchitect != null && TargetArchitect.ShieldTokens.Contains(this) && Energy < 60)
                {
                    AnnounceToParty(Loc.S("architect.okay_you_win", ("name", ReferredToNames[0])), Color.DeepPink, new EntityList<Entity>() { this });
                    ShieldTokens.Remove(TargetArchitect);
                    TargetArchitect.ShieldTokens.Remove(this);
                    Task = "";
                    SetOpinion(TargetArchitect.ArchitectILookLike, 0, "shock");
                    CyclesLeftInTask = 0;
                    TargetArchitect.Task = "";
                    TargetArchitect.CyclesLeftInTask = 0;
                    TargetArchitect = null;
                }



                if (Task == "killtarget" && TargetArchitect != null)
                {
                    //update the targetting system so you go to where they are naturally
                    Target = (TargetArchitect.Location, TargetArchitect.District, TargetArchitect.Block, TargetArchitect.Room);
                }
                if (Task == "disabletarget" && TargetArchitect != null)
                {
                    Target = (TargetArchitect.Location, TargetArchitect.District, TargetArchitect.Block, TargetArchitect.Room);
                }
                
                if (Task == "escape")
                {
                    // somewhere people live
                    var w = Game1.GameWorld;
                    var havens = w.AllLocations.Where(x => x != null && x.Districts.Count > 0 && w.SettlementTypes.Contains(x.Type)).ToList();
                    if (havens.Count == 0)
                    {
                        havens = w.AllLocations.Where(x => x != null && x.Districts.Count > 0).ToList();
                    }
                    Location l = havens[w.rnd.Next(havens.Count)];
                    District d = l.Districts[Game1.r.Next(l.Districts.Count)];
                    Block b = d.DistrictMap[Game1.r.Next(49)];

                    // a renounced calamity heads for one place
                    if (RetireTo != null && RetireTo.Districts.Count > 0)
                    {
                        l = RetireTo;
                        d = l.Districts[0];
                        b = d.DistrictMap[24];
                    }
                    Target = (l, d, b, null);
                    MovementMode = "sprinting";
                }

                //have you finished task? then reap the benefits
                if (CyclesLeftInTask <= 0 && (Location, District, Block, Room) == Target)
                {
                    //CONGRATULATIONS! you're done with your task, you can reap the benefits.

                    //tasks not listed here don't have benefits
                    switch (Task)
                    {
                        case "drinking":
                            DaysSinceLiquid = 0;
                            break;
                        case "drinkingcaffeine":
                            DaysSinceCoffeeOrTea = 0;
                            DaysSinceLiquid = 0;
                            break;
                        case "sleeping":
                            NightsSinceSleep = 0;
                            break;
                        case "discussion":
                            DaysSinceSocialized = 0;
                            break;
                        case "socializing":
                            DaysSinceSocialized = 0;
                            break;
                        case "performmusic":
                            DaysSincePerforming = 0;
                            Perform("song");
                            break;
                        case "performpoetry":
                            DaysSincePerforming = 0;
                            Perform("poem");
                            break;
                        case "performdance":
                            DaysSincePerforming = 0;
                            break;
                        case "performtheater":
                            DaysSincePerforming = 0;
                            break;
                        case "cook":
                            //add cooking stuff <3
                            break;
                        case "industry":
                            var generatedItemStrings = District.GenerateItems(District.Industry, 1);
                            EntityList<Object> generatedItems = new EntityList<Object>();

                            foreach (var itemString in generatedItemStrings)
                            {
                                generatedItems.AddRange(Game1.ConvertStringToObjects(itemString));
                            }

                            if (Room != null)
                            {
                                Room.Objects.AddRange(generatedItems);
                            }
                            else
                            {
                                Block.Objects.AddRange(generatedItems);
                            }
                            break;

                        default:
                            break;
                    }

                    Task = "";
                }



                //but nope if you're bound you're bound.

                if (Bound)
                {
                    Task = "bound";
                    CyclesLeftInTask = 9999999;
                    Target = (Location, District, Block, Room);
                }



                //otherwise, youre at the right place so either kill someone or finish your task
                else if (Task != "" && (Location, District, Block, Room) == Target)
                {
                    string DetermineAttackVerb(string weaponType)
                    {

                        var verbMappings = new Dictionary<string, List<string>>
                        {
                            {"slashing", new List<string> {"slash", "slice"}},
                            {"piercing", new List<string> {"pierce", "stab"}},
                            {"bashing", new List<string> {"bash", "crush"}},
                            {"thrashing", new List<string> {"scourge", "lash", "thrash"}}
                        };

                        if (verbMappings.ContainsKey(weaponType))
                        {
                            var verbs = verbMappings[weaponType];
                            return verbs[Game1.GameWorld.rnd.Next(verbs.Count())]; // Randomly select a verb
                        }

                        return "attack"; // Default verb if weapon type is not found
                    }

                    if (Task == "killtarget" || Task == "disabletarget")
                    {
                        bool CastedASpell = false;
                        int SpellCastingDistance = 3;

                        // Now, you can use ArchitectsToUse to check for proximity, interactions, etc.

                        if(TargetArchitect != null && TargetArchitect.IsAlive == false)
                        {
                            TargetArchitect = null;
                        }
                        else if (TargetArchitect != null && ArchitectsToUse.Contains(TargetArchitect)) // Check if the target is in the same area
                        {
                            List<string> OffensiveSpells = new List<string> { "water bolt", "chaos flare", "flash flame", "ice shock" };

                            // smarter enemies
                            if (EnemyAI.TryAct(this, TargetArchitect))
                            {
                                CastedASpell = true;
                            }
                            // P1 (CombatBrain)
                            bool meleeOnly = CombatBrain.MeleeOnly(this, TargetArchitect);
                            if (!CastedASpell && CombatBrain.GuardThisTurn(this))
                            {
                                CastedASpell = true;
                                if (Game1.GameWorld.rnd.Next(4) == 0)
                                {
                                    AnnounceToParty(Loc.S("architect.keeps_their_guard_up_giving_ground", ("name", ReferredToNames[0])), Color.MediumPurple, new EntityList<Entity>() { this });
                                }
                            }

                            // reposition / retract takes the turn, as it does for the player
                            if (!CastedASpell && EnemyAI.TryFixStance(this))
                            {
                                CastedASpell = true;
                            }

                            if (!CastedASpell && !meleeOnly && ((SpellsKnown.Count() > 0 && Game1.GameWorld.rnd.Next(2) == 0) || Profession == "sorcerer" || Profession == "warlock" || Race == Game1.GameWorld.GetRace("debtshiba")))
                            {
                                EntityList<Entity> offensiveSpellsInKit;

                                if (Race == Game1.GameWorld.GetRace("debtshiba"))
                                {
                                    offensiveSpellsInKit = SpellsKnown.Where(spell => OffensiveSpells.Contains(spell.Metadata));
                                }
                                else
                                {
                                    offensiveSpellsInKit = SpellsKnown.Where(spell => OffensiveSpells.Contains(spell.Metadata));
                                }

                                if (offensiveSpellsInKit.Any() && GetDistance(TargetArchitect) <= SpellCastingDistance)
                                {
                                    // playtest 11-29
                                    int casts = SpellcastingPower;
                                    if ((Profession == "sorcerer" || Profession == "warlock") && casts > 1 && Game1.GameWorld.rnd.Next(3) != 0)
                                    {
                                        casts = 1;
                                    }
                                    for (int i = casts; i > 0; i--)
                                    {
                                        Entity spellToCast = offensiveSpellsInKit[Game1.GameWorld.rnd.Next(offensiveSpellsInKit.Count())];
                                        CastedASpell = true;

                                        List<TextStorage> text = CastSpell(spellToCast.Metadata, new EntityList<Entity>() { TargetArchitect });

                                        foreach(TextStorage t in text)
                                        {
                                            AnnounceToParty((t.Text ?? t.Data), t.Color, t.Entities);
                                        }
                                    }
                                }
                            }

                            if (!CastedASpell) // If no spell was cast, try a melee attack
                            {
                                if (Powers.Count > 0 && Game1.GameWorld.rnd.Next(4) != 0)
                                {
                                    //use epic ability
                                    EntityList<Object> objects = Room != null ? Room.Objects : Block.Objects;

                                    CooldownCycles += (int)Math.Round(25 / Speed);

                                    string Ability = Powers[Game1.GameWorld.rnd.Next(Powers.Count)];   // own list: arena/summon edits differ from Race.Powers

                                    EntityList<Architect> nearbyArchitects = this.Room != null
                                    ? this.Room.Architects
                                    : this.Block != null
                                        ? this.Block.Architects
                                        : new EntityList<Architect>();

                                    bool anyPartyArchitectsPresent = nearbyArchitects
                                        .Any(a => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a));

                                    if (anyPartyArchitectsPresent)
                                    {
                                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Clear();

                                        foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                        {
                                            a.CancelSearch();
                                            a.TryComment("abilitysee", 15);
                                        }
                                    }

                                    TargetArchitect.ChangeOpinion(this, -80, TargetArchitect.TargetArchitect == this ? "anger" : "shock");

                                    if (Ability == "energybolts")
                                    {
                                        for (int i = Game1.GameWorld.rnd.Next(1, 4); i != 0; i--)
                                        {
                                            Object o = new Object(null, "bolt", new EntityList<Material>() {Game1.GameWorld.Energy }, this);
                                            objects.Add(o);
                                            o.Owner = this;
                                            o.Thrower = this; //whatever...
                                            o.AirborneTarget = TargetArchitect;

                                            o.IsConstructBolt = true;

                                            o.AirborneCyclesToHitTarget = 15 - Focus;
                                            AnnounceToParty(Loc.S("architect.fires_a_bolt_at", ("name", ReferredToNames[0]), ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, TargetArchitect });
                                        }

                                        if (TargetArchitect.Invocations.Contains("siphoning"))
                                        {
                                            Fx.DiamondFx.Passive("siphon", TargetArchitect); TargetArchitect.AnnounceToParty(Loc.S("architect.heals_some_energy_from_the_power", ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { TargetArchitect });
                                            TargetArchitect.Energy += 5;
                                        }

                                        Animate("energybolts");

                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.StarStrike);
                                        }
                                    }
                                    else if (Ability == "cloaking")
                                    {
                                        CloakCycles += Game1.GameWorld.rnd.Next(30, 60);   // (was 5-15: gone before anyone swung)
                                        AnnounceToParty(Loc.S("architect.partially_phases_out_of_reality", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                        Animate("cloaking");

                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.Invisibility);
                                        }
                                    }
                                    else if (Ability == "magneticfield")
                                    {
                                        AnnounceToParty(Loc.S("architect.radiates_magnetic_energy", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                        foreach (Object o in objects)
                                        {
                                            if (o.Owner != this)
                                            {
                                                if(o.AirborneTarget != null)
                                                {
                                                    AnnounceToParty(Loc.S("architect.falls_to_the_ground", ("name", o.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { o });
                                                }

                                                o.AirborneTarget = null;
                                                o.AirborneCyclesToHitTarget = 0;
                                                o.AirbornePower = 0;
                                            }
                                        }

                                        // playtest 11-29
                                        foreach (Architect a in ArchitectsToUse)
                                        {
                                            if (a == this || a.Race.Name.EndsWith(Loc.En("world.guardian")) || a.HomeLocation == this.Location)
                                            {
                                                continue;
                                            }
                                            bool metal = (a.MainHeldObject?.Materials.Any(m => m.Type == "metal") ?? false)
                                                      || (a.OffHeldObject?.Materials.Any(m => m.Type == "metal") ?? false);
                                            if (!metal)
                                            {
                                                continue;
                                            }
                                            a.Energy -= 4;
                                            a.DestabilizedCycles += Game1.GameWorld.rnd.Next(15, 30);
                                            if (a.Energy <= 0)
                                            {
                                                a.DeathCause = Loc.En("architect.was_wrenched_by_a_construct_s");
                                            }
                                            AnnounceToParty(Loc.S("architect.is_destabilized", ("name", a.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { a });
                                        }

                                        Animate("magneticfield");


                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.Hold);
                                        }
                                    }
                                    else if (Ability == "shockwave")
                                    {
                                        AnnounceToParty(Loc.S("architect.radiates_an_explosive_shockwave", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                        foreach (Architect a in ArchitectsToUse)
                                        {
                                            if (!a.Race.Name.EndsWith(Loc.En("world.guardian")) && a.HomeLocation != this.Location)
                                            {
                                                AnnounceToParty(Loc.S("architect.is_destabilized", ("name", a.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { a });
                                                a.DestabilizedCycles += Game1.GameWorld.rnd.Next(30, 50);   // (was 10-20)
                                                a.Energy -= 3;
                                                if (a.Energy <= 0)
                                                {
                                                    a.DeathCause = Loc.En("architect.was_blasted_by_a_construct_s");
                                                }

                                                if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a))
                                                {
                                                    Game1.Flash(new Color(150, 0, 255), true, false);
                                                }

                                                if (a.Invocations.Contains("siphoning"))
                                                {
                                                    Fx.DiamondFx.Passive("siphon", a); a.AnnounceToParty(Loc.S("architect.heals_some_energy_from_the_power_2", ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { a });
                                                    a.Energy += 5;
                                                }
                                            }
                                        }

                                        Animate("shockwave");


                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.Tremor);
                                        }
                                    }
                                    else if (Ability == "slowray")
                                    {
                                        AnnounceToParty(Loc.S("architect.fires_an_array_of_brilliant_white", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                        Animate("slowray");
                                        foreach (Architect a in ArchitectsToUse)
                                        {
                                            if (!a.Race.Name.EndsWith(Loc.En("world.guardian")) && a.HomeLocation != this.Location)
                                            {
                                                AnnounceToParty(Loc.S("architect.is_frozen_temporarily", ("name", a.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                                a.HoldCycles += Game1.GameWorld.rnd.Next(15, 30);   // (was 2-5: a fifth of a second)

                                                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a))
                                                {
                                                    Game1.Flash(new Color(255, 255, 255), false, true);
                                                }

                                                if (a.Invocations.Contains("siphoning"))
                                                {
                                                    Fx.DiamondFx.Passive("siphon", a); a.AnnounceToParty(Loc.S("architect.heals_some_energy_from_the_power_2", ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { a });
                                                    a.Energy += 5;
                                                }
                                            }
                                        }

                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.Immortalize);
                                        }
                                    }
                                    else if (Ability == "pulsebash")
                                    {
                                        AnnounceToParty(Loc.S("architect.charges_up_a_devastating_energy_bash", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                        PulseCharge += 1;

                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.EvokeSpark);
                                        }
                                        
                                        Animate("pulsebashcharge");

                                        if (PulseCharge >= 2)
                                        {
                                            PulseCharge = 0;
                                            AnnounceToParty(Loc.S("architect.pulse_bashes", ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
                                            Animate("pulsebashhit");

                                            TargetArchitect.DestabilizedCycles += 200;
                                            TargetArchitect.Energy -= 16;
                                            if (TargetArchitect.Energy <= 0)
                                            {
                                                TargetArchitect.DeathCause = Loc.En("architect.was_pulse_bashed_by_a_construct");
                                            }

                                            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(TargetArchitect))
                                            {
                                                Game1.Flash(new Color(255, 154, 193), true, true);
                                            }


                                            if (TargetArchitect.Invocations.Contains("siphoning"))
                                            {
                                                Fx.DiamondFx.Passive("siphon", TargetArchitect); TargetArchitect.AnnounceToParty(Loc.S("architect.heals_some_energy_from_the_power", ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { TargetArchitect });
                                                TargetArchitect.Energy += 5;
                                            }

                                            if (PlaySound)
                                            {
                                                Game1.SFX.Add(Game1.Block);
                                            }
                                        }
                                    }
                                    else if (Ability == "harvest")
                                    {
                                        Animate("extractcast");

                                        AnnounceToParty(Loc.S("architect.siphons_energy_from_with_a_translucent", ("name", ReferredToNames[0]), ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, TargetArchitect });
                                        TargetArchitect.Energy -= 8;   // (was 4 / +5)

                                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(TargetArchitect))
                                        {
                                            Game1.Flash(new Color(174, 255, 173), true, false);
                                        }

                                        if (TargetArchitect.Invocations.Contains("siphoning"))
                                        {
                                            Fx.DiamondFx.Passive("siphon", TargetArchitect); TargetArchitect.AnnounceToParty(Loc.S("architect.heals_some_energy_from_the_power", ("target_architect", TargetArchitect.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { TargetArchitect });
                                            TargetArchitect.Energy += 4;
                                        }


                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.ConjureSpark);
                                        }

                                        if (TargetArchitect.Energy <= 0)
                                        {
                                            TargetArchitect.DeathCause = Loc.En("architect.was_siphoned_by_a_construct");
                                        }
                                        this.Energy = Math.Min(MaxEnergy, this.Energy + 8);
                                    }
                                }
                                else
                                {
                                    Object Weapon;
                                    Object mainHand = MainHeldObject;
                                    Object offHand = OffHeldObject;

                                    if (mainHand != null && mainHand.IsWeapon && offHand != null && offHand.IsWeapon)
                                    {
                                        // Both are weapons, pick one randomly
                                        Weapon = Game1.GameWorld.rnd.Next(2) == 0 ? mainHand : offHand;
                                    }
                                    else if (mainHand != null && mainHand.IsWeapon)
                                    {
                                        Weapon = mainHand;
                                    }
                                    else if (offHand != null && offHand.IsWeapon)
                                    {
                                        Weapon = offHand;
                                    }
                                    else
                                    {
                                        Weapon = BodyParts[Game1.GameWorld.rnd.Next(BodyParts.Count())]; // Assuming unarmed combat uses body parts as weapons
                                    }

                                    // EnemyAI: a body pather strikes unarmed more often
                                    if (PathOfBodyLevel >= 4 && BodyParts.Count() > 0 && Game1.GameWorld.rnd.Next(100) < (EnemyPaths.Unarmed(this) ? 100 : PathOfBodyLevel >= 6 ? 70 : 40))
                                    {
                                        var limbs = BodyParts.Where(b => b.Type != null && (b.Type.EndsWith("hand") || b.Type.EndsWith("foot") || b.Type.EndsWith("leg") || b.Type.EndsWith("arm"))).ToList();
                                        if (limbs.Count > 0)
                                        {
                                            Weapon = limbs[Game1.GameWorld.rnd.Next(limbs.Count)];
                                        }
                                    }
                                    if (!string.IsNullOrEmpty(FollowUpWeapon))
                                    {
                                        var part = BodyParts.FirstOrDefault(b => b.Type != null && (b.Type == FollowUpWeapon || b.Type.EndsWith(FollowUpWeapon)));
                                        if (part != null)
                                        {
                                            Weapon = part;
                                        }
                                        FollowUpWeapon = null;
                                    }

                                    if (Pirates.ShipFight(this, TargetArchitect))
                                    {
                                    } // across the water from a boat
                                    else if (Tutorial.Active || ((Weapon.WeaponMaximumRange + (Invocations.Contains("slashing") ? 2 : 0)) >= GetDistance(TargetArchitect) && Math.Abs(TargetArchitect.YLevelInFeet - YLevelInFeet) <= 5))
                                    {
                                        string attackVerb = DetermineAttackVerb(Weapon.DamageType);

                                        // Define base likelihood for each body part
                                        int baseLikelihood = 25;

                                        // Determine if we're using piercing or bashing
                                        bool isPiercingOrBashing = Weapon.DamageType == "piercing" || Weapon.DamageType == "bashing";

                                        // Pre-calculate likelihoods
                                        List<(Object bp, int likelihood)> partChances = new();

                                        foreach (var bodyPart in TargetArchitect.BodyParts)
                                        {
                                            // blind: still knows who to hit, but can't see what's exposed
                                            int exposureBonus = BlindCycles > 0 ? 0 : bodyPart.Exposure;

                                            int integrityPenalty = 0;
                                            if (isPiercingOrBashing)
                                            {
                                                // Scale penalty so low integrity increases chance of hit e.g., 100
                                                integrityPenalty = (100 - bodyPart.Integrity) / 2; // Adjust divisor to tune impact
                                            }

                                            int totalLikelihoodForPart = baseLikelihood + exposureBonus + integrityPenalty;
                                            partChances.Add((bodyPart, totalLikelihoodForPart));
                                        }

                                        // Calculate total weight
                                        int totalLikelihood = partChances.Sum(pc => pc.likelihood);

                                        // Random selection
                                        int randomValue = Game1.GameWorld.rnd.Next(totalLikelihood);
                                        int cumulativeLikelihood = 0;
                                        Object targetBodyPart = TargetArchitect.BodyParts.First();

                                        foreach (var pc in partChances)
                                        {
                                            cumulativeLikelihood += pc.likelihood;
                                            if (randomValue < cumulativeLikelihood)
                                            {
                                                targetBodyPart = pc.bp;
                                                break;
                                            }
                                        }


                                        ReturningAttack = new Attack(attackVerb, this, targetBodyPart, Weapon);
                                    }
                                    else if (GetDistance(TargetArchitect) > Weapon.WeaponMaximumRange + (Invocations.Contains("slashing") ? 2 : 0) && !CombatBrain.HasSlot(this, TargetArchitect))
                                    {
                                        // P1 (A2): two already in melee on them
                                        CooldownCycles += (int)Math.Round(10 / Math.Max(0.1, Speed));
                                        if (Game1.GameWorld.rnd.Next(6) == 0)
                                        {
                                            AnnounceToParty(Loc.S("architect.circles_waiting_for_an_opening", ("name", ReferredToNames[0]), ("target_architect", TargetArchitect.ReferredToNames[0])), Color.DarkMagenta, new EntityList<Entity>() { this, TargetArchitect });
                                        }
                                    }
                                    else if (GetDistance(TargetArchitect) > Weapon.WeaponMaximumRange + (Invocations.Contains("slashing") ? 2 : 0))
                                    {
                                        // Move closer due to distance being too great
                                        ModifyDistance(TargetArchitect, -2);

                                        CooldownCycles += (int)(15 / Math.Round(Speed));

                                        if (PlaySound)
                                        {
                                            StepSound(2);
                                            Rig.RigPlayer.Walk(this);
                                        }

                                        AnnounceToParty(Loc.S("architect.gets_closer_to", ("name", ReferredToNames[0]), ("target_architect", TargetArchitect.ReferredToNames[0])),
                                            Color.DarkMagenta, new EntityList<Entity>() { this, TargetArchitect });
                                    }
                                    else if (Math.Abs(TargetArchitect.YLevelInFeet - YLevelInFeet) > 5)
                                    {
                                        bool trythrow = false; 

                                        // Target is within weapon range horizontally, but too high or too low vertically
                                        if (TargetArchitect.YLevelInFeet > YLevelInFeet )
                                        {
                                            if(Room == null && OnTopOfStructure == null && TargetArchitect.OnTopOfStructure != null)
                                            {
                                                CommandProcessor.RunCommand(this, "climb", new List<Entity>() { TargetArchitect.OnTopOfStructure }, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "climb");
                                            }
                                            else
                                            {
                                                trythrow = true;
                                            }
                                        }
                                        else if (TargetArchitect.YLevelInFeet < YLevelInFeet)
                                        {
                                            if (Room == null && OnTopOfStructure != null && TargetArchitect.OnTopOfStructure == null)
                                            {
                                                CommandProcessor.RunCommand(this, "get_down", new List<Entity>() { }, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, Loc.En("game1.get_down"));
                                            }
                                            else
                                            {
                                                trythrow = true;
                                            }
                                        }

                                        if(trythrow)
                                        {
                                            Object ThrowObject = null;

                                            if(OffHeldObject != null)
                                            {
                                                ThrowObject = OffHeldObject;
                                            }
                                            else if (Inventory.Count > 0)
                                            {
                                                ThrowObject = Inventory[0];
                                            }
                                            else if (Clothing.Where(o => o.Materials[0].Type == "metal").Count > 0)
                                            {
                                                // throw a worn metal piece
                                                ThrowObject = Clothing.LastOrDefault(o => o.Materials.Count > 0 && o.Materials[0].Type == "metal");
                                                if (ThrowObject != null)
                                                {
                                                    CommandProcessor.RunCommand(this, "remove_worn_item", new List<Entity>() {ThrowObject}, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "doff");
                                                }
                                            }

                                            if(ThrowObject != null)
                                            {
                                                CommandProcessor.RunCommand(this, "throw_item_at", new List<Entity>() { ThrowObject, TargetArchitect }, Game1.LoadedArchitects, Game1.GameWorld, Game1.r, "throw");
                                            }
                                        }
                                    }

                                }
                            }
                        }
                        else if (TargetArchitect != null)
                        {
                            Target = (TargetArchitect.Location, TargetArchitect.District, TargetArchitect.Block, TargetArchitect.Room);
                        }
                    }
                    
                    
                    
                    //sepoarating bc its like yk dude
                    
                    
                    
                    // the extra races' sovereigns erupt sentinels from an ancient era
                    if (Task == "sentinel" || this == Game1.GameWorld.Icosidodecahedron || this == Game1.GameWorld.Hypernexus || this == Game1.GameWorld.Shadeheart)
                    {
                        // Initialize a new list for ArchitectsToUse
                        List<Architect> ArchitectsToScan = new List<Architect>();
                        ArchitectsToScan.AddRange(ArchitectsToUse);

                        if (this.Room != null)
                        {
                            ArchitectsToScan.AddRange(this.Room.Structure.Block.Architects);
                            ArchitectsToScan = ArchitectsToScan.Distinct().ToList(); // Ensure uniqueness
                        }

                        // this runs only on the cycles this architect acts
                        if (Game1.GameWorld.Cycle >= NextSentinelEruptCycle)
                        {
                            foreach (Architect a in ArchitectsToScan)
                            {
                                if (a.IsAlive && a.Location != null && a.Race != a.Location.PrimaryRace && a != this)
                                {
                                    bool killThemPlease = false;

                                    if (Race.Name == "icosidodecahedron")
                                    {
                                        bool carriesOurs(Object item) => item != null && (item.Owner == this || (Location != null && item.Owner == Location.Government && Location.Government != null));
                                        if (a.IsofractalThief || a.Inventory.Any(carriesOurs) || carriesOurs(a.MainHeldObject) || carriesOurs(a.OffHeldObject) || a.Clothing.Any(carriesOurs))
                                        {
                                            if (!a.IsofractalThief)
                                            {
                                                AnnounceToParty(Loc.S("architect.senses_what_has_taken_is_marked", ("name", this.ReferredToNames[0]), ("name2", a.ReferredToNames[0])), Color.Red, new EntityList<Entity>() { this, a });
                                            }
                                            a.IsofractalThief = true;
                                            killThemPlease = true;
                                            SetOpinion(a.ArchitectILookLike, -247, "anger");
                                        }
                                        else if (Task == "killtarget" && TargetArchitect == a)
                                        {
                                            killThemPlease = true;
                                        }
                                    }
                                    else if (this == Game1.GameWorld.Shadeheart || this == Game1.GameWorld.Hypernexus)
                                    {
                                        // on sight
                                        killThemPlease = !Kin(this, a.ArchitectILookLike) && !(a.InvisibleCheck);
                                    }
                                    else
                                    {
                                        killThemPlease = true;
                                    }

                                    if (killThemPlease)
                                    {
                                        NextSentinelEruptCycle = Game1.GameWorld.Cycle + 90;   // erupt again after a while, not every move
                                        if (this == Game1.GameWorld.Shadeheart || this == Game1.GameWorld.Hypernexus)
                                        {
                                            SetOpinion(a.ArchitectILookLike, -247, "anger");
                                            if (Task != "killtarget")
                                            {
                                                Task = "killtarget";
                                                TargetArchitect = a;
                                                CyclesLeftInTask = 1000;
                                                Target = (a.Location, a.District, a.Block, a.Room);
                                            }
                                        }

                                        // Spawn sentinel architects
                                        int count = Game1.GameWorld.rnd.Next(1, 3);

                                        AnnounceToParty(Loc.S("architect.erupts_sentinels_from_an_ancient_era", ("name", this.ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity>());

                                        if (PlaySound)
                                        {
                                            Game1.SFX.Add(Game1.ConjureSpark);
                                        }

                                        for (int i = 0; i < count; i++)
                                        {
                                            Architect A = new Architect("", "male", Location.PrimaryRace, 0, "sentinel", new EntityList<Object>(), Location, District, Block, "none", 4, false);
                                            A.Name = Game1.GameWorld.GenerateUniqueArchitectName(A);

                                            A.PopulateSelf(false);

                                            A.Room = this.Room;
                                            A.Block = this.Block;

                                            if (A.Room != null)
                                            {
                                                A.Room.Architects.Add(A);
                                            }
                                            else
                                            {
                                                A.Block.Architects.Add(A);
                                            }

                                            A.Task = "killtarget";
                                            A.TargetArchitect = a;
                                            A.Target = (a.Location, a.District, a.Block, a.Room);
                                            A.CyclesLeftInTask = 500;

                                            A.Transient = true;

                                            A.UpdateNames();

                                            Game1.LoadedArchitects.Add(A);
                                        }

                                        // Exit the loop to avoid spawning more sentinels
                                        break;
                                    }
                                }
                            }
                        }
                    }

                    else if (Task == "druidcrafting")
                    {
                        if (CyclesLeftInTask % 10 == 1)
                        {
                            EntityList<Entity> targetEntities = new EntityList<Entity>();
                            string spellName = "emergent growth";

                            if (this.Block.Objects.Count() > 0)
                            {
                                int randomIndex = Game1.GameWorld.rnd.Next(this.Block.Objects.Count());
                                targetEntities.Add(this.Block.Objects[randomIndex]);
                            }
                            else if (this.Block.Architects.Count() > 0)
                            {
                                int randomIndex = Game1.GameWorld.rnd.Next(this.Block.Architects.Count());
                                targetEntities.Add(this.Block.Architects[randomIndex]);
                            }

                            if (targetEntities.Count() > 0)
                            {
                                List<TextStorage> spellResults = CastSpell(spellName, targetEntities);
                                foreach (var result in spellResults)
                                {
                                    AnnounceToParty((result.Text ?? result.Data), result.Color, result.Entities);
                                }
                            }
                        }
                    }
                    else if (Task == "waitforgame")
                    {
                        if (Game1.GameWorld.Games.Count != 0)
                        {
                            foreach (Architect a in architects)
                            {
                                if (a != this && a.Task == "waitforgame")
                                {
                                    Boardgame b = new Boardgame(Game1.GameWorld.Games[Game1.GameWorld.rnd.Next(Game1.GameWorld.Games.Count)], new EntityList<Architect>() { a, this }, Game1.GameWorld.rnd.Next(5, 15));

                                    this.Task = "playgame";
                                    this.CyclesLeftInTask = 90000;
                                    this.CurrentlyParticipatingGame = b;

                                    a.Task = "playgame";
                                    a.CyclesLeftInTask = 90000;
                                    a.CurrentlyParticipatingGame = b;

                                    break;
                                }
                            }
                        }
                        else
                        {
                            CyclesLeftInTask = 0;
                        }
                    }
                    else if (Task == "playgame")
                    {
                        if(CurrentlyParticipatingGame != null)
                        {
                            if (CyclesLeftInTask % 50 == 0)
                            {
                                StringBuilder ThrowawayGarbage = new StringBuilder();

                                // Progress one round of the game
                                LocString turnResult = CurrentlyParticipatingGame.SimulateTurn(ThrowawayGarbage);  // Capture the result of the turn

                                // Announce the turn result to the party
                                this.AnnounceToParty(turnResult, Color.Orange, new EntityList<Entity>() { this });

                                // Check if the game has concluded
                                if (CurrentlyParticipatingGame.CurrentTurn >= CurrentlyParticipatingGame.MaxTurns)
                                {
                                    var winner = CurrentlyParticipatingGame.playerPoints.OrderByDescending(kvp => kvp.Value).First().Key;

                                    Boardgame finishedGame = CurrentlyParticipatingGame;
                                    finishedGame.Players.RemoveMissing();
                                    foreach (Architect a in finishedGame.Players.ToList())
                                    {
                                        a.Task = "";
                                        a.CyclesLeftInTask = 0;
                                        a.CurrentlyParticipatingGame = null;
                                    }
                                    CurrentlyParticipatingGame = null;
                                    if (Game1.GameWorld.EntityLedger.ContainsKey(finishedGame.ID))
                                    {
                                        finishedGame.Delete();
                                    }
                                }
                            }
                        }
                    }



                    CyclesLeftInTask--;
                }

                Dictionary<(int, int), string> CoordsToDirection = new Dictionary<(int, int), string>()
                {
                    {(1, 1), "southeast"},
                    {(1, 0), "east"},
                    {(1, -1), "northeast"},
                    {(0, 1), "south"},
                    {(0, -1), "north"},
                    {(-1, 1), "southwest"},
                    {(-1, 0), "west"},
                    {(-1, -1), "northwest"}
                };


                if(!TutorialSickness)
                {
                    //all movement

                    if (Task != "" && Target != (Location, District, Block, Room) && Target != (null, null, null, null) && BlindCycles == 0)
                    {
                        if (Room != null && (Target.Item4 == null || Target.Item4.Structure != Structure || Target.Item1 != Location || Target.Item2 != District))
                        {
                            //oh crap im in a building, but I don't want to be in this one. I should find the exit.

                            if (Room.Structure.Rooms.IndexOf(Room) == 0)
                            {
                                AlternateMove = "leavebuilding";
                            }
                            else
                            {
                                AlternateMove = "findexit";
                            }
                        }
                        else if (Room == null && (Location != Target.Item1 || District != Target.Item2))
                        {
                            //leave if it makes sense to

                            int distWest = Block.X;
                            int distEast = 6 - Block.X;
                            int distNorth = Block.Z;
                            int distSouth = 6 - Block.Z;

                            int minDist = Math.Min(Math.Min(distWest, distEast), Math.Min(distNorth, distSouth));

                            string direction = minDist switch
                            {
                                var d when d == distWest => "west",
                                var d when d == distEast => "east",
                                var d when d == distNorth => "north",
                                var d when d == distSouth => "south",
                                _ => "none"
                            };

                            // always keep trying to move in that direction
                            if (direction != "none")
                            {
                                Move(direction);
                            }
                        }


                        else if (Room == null && Target.Item3 != null && Block != Target.Item3)
                        {
                            // I have a block I'm supposed to go to, but its not my current block

                            // Calculate direction based on angle
                            int deltaX = Target.Item3.X - Block.X;
                            int deltaZ = Target.Item3.Z - Block.Z;

                            double angleRadians = Math.Atan2(deltaX, -deltaZ);
                            double angleDegrees = angleRadians * (180.0 / Math.PI);

                            if (angleDegrees < 0)
                            {
                                angleDegrees += 360;
                            }

                            // Determine direction based on the angle
                            string direction = angleDegrees switch
                            {
                                >= 337.5 or < 22.5 => "north",
                                >= 22.5 and < 67.5 => "northeast",
                                >= 67.5 and < 112.5 => "east",
                                >= 112.5 and < 157.5 => "southeast",
                                >= 157.5 and < 202.5 => "south",
                                >= 202.5 and < 247.5 => "southwest",
                                >= 247.5 and < 292.5 => "west",
                                _ => "northwest"
                            };

                            Move(direction);
                        }
                        else if (Room == null && Target.Item4 != null && Block.Structures.Contains(Target.Item4.Structure))
                        {
                            // i am in the correct block

                            AlternateMove = Target.Item4.Structure.Name;
                        }
                        else if (Structure != null && Room != Target.Item4)
                        {
                            // i am inside a structure, I am not in a block

                            // Find the nearest door to the target room
                            Door doorToTargetRoom = Room.FindQuickestDoorToRoom(Target.Item4);
                            if (doorToTargetRoom != null)
                            {
                                AlternateMove = doorToTargetRoom.ID.ToString(); // Set the alternate move to the door ID
                            }
                        }
                        else
                        {
                            // No movement needed, you're in the right place.
                        }
                    }

                   
                    if (AlternateMove == "leavebuilding")
                    {
                        // Check if there's an exit door in the room
                        var exitDoor = Room?.Objects.FirstOrDefault(o => o.Type == "exit door");

                        if (exitDoor != null)
                        {
                            if (exitDoor.Reinforced)
                            {
                                AnnounceToParty(Loc.S("architect.bashes_the_reinforced_exit_door", ("name", ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity> { this });

                                PlaySound = false;
                                if (
                                    (Room == null && Block.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))) ||
                                    (Room != null && Room.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))))
                                {
                                    PlaySound = true;
                                }

                                if (PlaySound)
                                {
                                    Game1.SFX.Add(Game1.Craft);
                                }

                                exitDoor.Integrity -= 15;
                                CooldownCycles += (int)(Math.Round(30 / Speed));

                                if (exitDoor.Integrity < 0)
                                {
                                    exitDoor.Integrity = 50;
                                    exitDoor.Reinforced = false;

                                    if (exitDoor.Structure != null)
                                    {
                                        exitDoor.Structure.Reinforced = false;
                                        exitDoor.Structure.DoorIntegrity = 50;
                                    }

                                    AnnounceToParty(Loc.S("architect.the_reinforced_exit_door_is_broken"), Color.Red, new EntityList<Entity> { this });
                                }
                            }
                            else
                            {
                                CooldownCycles += (int)(Math.Round(25 / Speed));
                                Exit();
                            }
                        }
                    }

                    else if (AlternateMove == "findexit")
                    {
                        Door exitDoor = Room.FindQuickestExitDoor();
                        if (exitDoor != null)
                        {
                            if (exitDoor.Reinforced)
                            {
                                // Bash the reinforced exit door before attempting to leave
                                AnnounceToParty(Loc.S("architect.bashes_the_reinforced_exit_door", ("name", ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity> { this });

                                if (PlaySound)
                                {
                                    Game1.SFX.Add(Game1.Craft);
                                }

                                exitDoor.Integrity -= 15;
                                CooldownCycles += (int)(Math.Round(30 / Speed));

                                if (exitDoor.Integrity < 0)
                                {
                                    // Exit door loses reinforcement and resets integrity
                                    exitDoor.Integrity = 50;
                                    exitDoor.Reinforced = false;

                                    // Break structure reinforcement as well
                                    if (exitDoor.Structure != null)
                                    {
                                        exitDoor.Structure.Reinforced = false;
                                        exitDoor.Structure.DoorIntegrity = 50;
                                    }

                                    AnnounceToParty(Loc.S("architect.the_reinforced_exit_door_is_broken"), Color.Red, new EntityList<Entity> { this });
                                }
                            }
                            else
                            {
                                // Move through the door as it's not reinforced
                                Room.Architects.Remove(this);
                                Room = exitDoor.DestinationRoom;
                                Room.Architects.Add(this);
                                CooldownCycles += (int)(Math.Round(25 / Speed));

                                if (PlaySound)
                                {
                                    Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                                    StepSound(1);
                                }
                            }
                        }
                        else
                        {
                            //BUSTIN OUT A HERE WITH THIS ONE
                            Bash();
                        }
                    }
                    else if (AlternateMove != "")
                    {
                        if (int.TryParse(AlternateMove, out int doorId))
                        {
                            MoveThroughDoor(doorId.ToString());
                            AlternateMove = ""; // Clear alternate move after using it
                        }
                        else if (Target.Item4 != null && Target.Item4.Structure.Name == AlternateMove)
                        {
                            if (Target.Item4.Structure.Reinforced)
                            {
                                // Bash the reinforced structure door before attempting to enter
                                AnnounceToParty(Loc.S("architect.bashes_the_reinforced_structure_door", ("name", ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity> { this });

                                if (PlaySound)
                                {
                                    Game1.SFX.Add(Game1.Craft);
                                }

                                Target.Item4.Structure.DoorIntegrity -= 20;
                                CooldownCycles += (int)(Math.Round(30 / Speed));

                                if (Target.Item4.Structure.DoorIntegrity <= 0)
                                {
                                    // Reset structure integrity and remove reinforcement
                                    Target.Item4.Structure.DoorIntegrity = 50;
                                    Target.Item4.Structure.Reinforced = false;
                                    AnnounceToParty(Loc.S("architect.the_reinforced_structure_door_is_broken"), Color.Red, new EntityList<Entity> { this });

                                    // Also break the exit door reinforcement
                                    var exitDoor = Target.Item4.Structure.Rooms[0].Objects.FirstOrDefault(o => o.Type == "exit door");
                                    if (exitDoor != null)
                                    {
                                        exitDoor.Reinforced = false;
                                        exitDoor.Integrity = 50;
                                    }
                                }
                            }
                            else
                            {
                                // The door is not reinforced, proceed with entering the structure
                                if (PlaySound)
                                {
                                    Game1.SFX.Add(Game1.FxRandom.Next(2) == 0 ? Game1.DoorSound2 : Game1.DoorSound1);
                                    StepSound(1);
                                }

                                Block.Architects.Remove(this);
                                CooldownCycles += (int)(Math.Round(25 / Speed));
                                Room = Target.Item4.Structure.Rooms[0];
                                Room.Architects.Add(this);
                            }
                        }
                    }


                    StoredAltMove = AlternateMove;
                }
            }
            else if (CooldownCycles > 0 && HoldCycles == 0) // a held architect is frozen in time
            {
                CooldownCycles--;
            }
            else if (CooldownCycles < 0)
            {
                CooldownCycles = 0; // a turn only comes at exactly 0: below it, never again
            }






            if (BlockLastCycle != Block || RoomLastCycle != Room)
            {
                CyclesSinceMoved = 0;
            }
            else
            {
                CyclesSinceMoved++;
            }

            BlockLastCycle = Block;
            RoomLastCycle = Room;


            CyclesSinceJump++;

            if (CyclesSinceJump > 30)
            {
                DropKickReady = false;
            }

            if (ReactionBoostCycles > 0)
            {
                ReactionBoostCycles--;
            }
            if (ExtraFocusTicks > 0)
            {
                ExtraFocusTicks--;
            }

            return ReturningAttack;
        }







        public void Bash()
        {
            if (Room == null)
            {
                return;
            }

            LocString message;

            if (Room.Integrity > 3)
            {
                message = Loc.S("architect.slams_into_the_wall", ("name", ReferredToNames[0]));
            }
            else if (Room.Integrity > 2)
            {
                message = Loc.S("architect.bashes_the_wall_and_cracks_form", ("name", ReferredToNames[0]));
            }
            else if (Room.Integrity > 1)
            {
                message = Loc.S("architect.bashes_the_wall_once_more_forming", ("name", ReferredToNames[0]));
            }
            else
            {
                message = Loc.S("architect.bashes_the_wall_and_crashes_through", ("name", ReferredToNames[0]));
            }

            AnnounceToParty(message, Color.Orange, new EntityList<Entity>());
            Room.Integrity -= 1;
            CooldownCycles += (int)Math.Round(25 / Speed);
            Game1.SFX.Add(Game1.Swing);

            if (Room.Integrity < 1)
            {
                Room.Architects.Remove(this);
                Room = null;
                Block.Architects.Add(this);
                Game1.SFX.Add(Game1.IceShock);

                //do it again for the people outside the structure.
                AnnounceToParty(message, Color.Orange, new EntityList<Entity>());

                Energy -= 30;
            }
        }




        public Architect()
        {
            //for serialization
        }

        public List<TextStorage> CastSpell(string Spell, EntityList<Entity> Targets)
        {
            bool outer = _castingSpell;
            if (!outer)
            {
                FightLog.Spell(this, Spell);
                PathSuggest.Cast(this, Spell);
                Tutorial.Cast(this);
            } // recap / path suggestions (local)
            _castingSpell = true;   // (the vine outfit: Focus counts double while casting)
            try { return CastSpellCore(Spell, Targets); }
            finally { _castingSpell = outer; }
        }

        List<TextStorage> CastSpellCore(string Spell, EntityList<Entity> Targets) // the list of strings are the announcements
        {
            List<TextStorage> Announcements = new List<TextStorage>();
            int cooldownBeforeCast = CooldownCycles;

            RuinInvisibility();

            LocString casterName = this.ReferredToNames[0];
            Entity ForceThrowTarget = null;

            List<string> AggressiveSpells = new List<string>() { "water bolt", "chaos flare", "flash flame", "ice shock", "rise", "hold", "force throw", "shatter", "expel", "emergent growth" };

            bool PlaySound = false;
            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this) ||
                (this.Room == null && this.Block.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))) ||
                (this.Room != null && this.Room.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))))
            {
                PlaySound = true;
            }

            if (Targets.Any(T => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(T)))
            {
                Architect AAA = (Targets.First(T => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(T)) as Architect);
                AAA.CancelSearch();
            }



            EntityList<Entity> TargetsToPurge = new EntityList<Entity>();
            foreach (Entity e in Targets)
            {
                if (!Game1.GameWorld.AllLegendarySpells.Any(e => e.Metadata == Spell) && e is Architect architect && GetDistance(architect) >= 4 && this != e && Spell != "extract")
                {
                    TargetsToPurge.Add(e);

                    if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                    {
                        Announcements.Add(new TextStorage(Loc.S("architect.is_outside_of_casting_range", ("name", e.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { e }));
                    }
                }
            }
            foreach (Entity e in TargetsToPurge)
            {
                Targets.Remove(e);
            }

            foreach (Entity e in Targets)
            {
                if (e is Architect a && AggressiveSpells.Contains(Spell))
                {
                    a.CombatCycles = 250;
                    CombatCycles = 250;
                    a.ChangeOpinion(this, -100, "shock");
                    CombatBrain.NoteDamage(this, a, 8);   // P1: threat memory (an aggressive spell)
                }

                if (e is Architect A && A.Invocations.Contains("siphoning"))
                {
                    A.AnnounceToParty(Loc.S("architect.heals_some_energy_from_the_spell", ("name", A.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { A });
                    A.Energy += 5;
                }

                if(e is Object o && o.Type == "shock mine")
                {
                    Shock(o);
                    Shock(o);
                }

                if(e is Architect AA && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(AA))
                {
                    Dictionary<string, (Color, bool, bool)> SpellTemplate = new Dictionary<string, (Color, bool, bool)>
                    {
                        { "water bolt", (Color.Blue, false, true) },
                        { "chaos flare", (Color.White, true, false) },
                        { "flash flame", (Color.OrangeRed, true, true) },
                        { "tremor", (Color.Gray, true, false) },
                        { "ice shock", (new Color(0,215,255), true, true) },
                        { "truthfulness", (Color.White, true, true) },
                        { "rise", (Color.White, false, true) },
                        { "hold", (Color.White, true, true) },
                        { "force throw", (Color.White, true, false) },
                        { "shatter", (Color.White, true, true) },
                        { "intercept", (Color.White, true, true) },
                        { "expel", (Color.White, true, true) },
                        { "extract", (Color.White, true, true) },
                        { "emergent growth", (new Color(0,255,0), true, false) },
                        { "animate", (new Color(50,50,50), true, true) },
                        { "immortalize", (new Color(255,0,255), true, true) },
                        { "revive", (Color.White, true, true) },
                        { "resurrect", (Color.White, true, true) },
                        { "ethereal rupture", (Color.White, true, true) },
                        { "emergence", (Color.White, true, true) },
                        { "eternal bind", (Color.White, true, true) },
                        { "expunge", (Color.White, true, true) },
                        { "echo", (Color.White, true, true) }
                    };

                    Game1.Flash(SpellTemplate[Spell].Item1, SpellTemplate[Spell].Item2, SpellTemplate[Spell].Item3);

                    if(Spell == "chaos flare")
                    {
                        Game1.Flash(new Color(50,50,50), false, true);
                    }
                }
            }

            if (VoidEjecting)
            {
                // Path of Void "eject": the void spits back a spell it swallowed - it was already paid for
            }
            else if (Game1.GameWorld.AllLegendarySpells.Any(e => e.Metadata == Spell) && Targets.Count > 0)
            {
                if (this.Energy != this.MaxEnergy)
                {
                    Announcements.Add(new TextStorage(Loc.S("architect.you_need_to_be_fully_energized"), Color.OrangeRed, new EntityList<Entity>() { }));

                    return (Announcements);
                }
                else
                {
                    // an ancient spell takes 60% of the caster's energy
                    Energy = Math.Max(1, Math.Round(MaxEnergy * 0.4m));
                    HalfFocusTicks = 5000;
                    Announcements.Add(new TextStorage(Loc.S("architect.you_feel_incredibly_drained"), Color.OrangeRed, new EntityList<Entity>() { }));
                }
            }
            else
            {
                double baseCost = Math.Max(1, (10 - (SpellcastingPower + (Focus / 2))));
                double totalCost = 0;

                for (int i = 0; i < Targets.Count; i++)
                {
                    totalCost += baseCost * Math.Pow(0.4, i); // each target costs 60% less than the one before
                }

                int EnergyDec = (int)Math.Round(totalCost);

                if (this.Race.Name == "debtshiba")
                {
                    EnergyDec /= 10;
                }

                Energy -= EnergyDec;
            }

            // Path of Void
            int voidSwallowed = 0;
            foreach (var hit in Targets.OfType<Architect>()) hit.NoteBlowBy(this);   // energy flux: an ability on them counts as a blow
            // path rework P4
            foreach (var it in Targets.OfType<Architect>().ToList())
                if (it != this && (IsIllusion || it.IsIllusion))
                {
                    if (!IsIllusion)
                    {
                        PathIllusions.OnStruck(this, it, "spell");
                    }
                    Targets.Remove(it);
                    voidSwallowed++;
                }
            foreach (var vt in Targets.OfType<Architect>().ToList())
                if (vt != this && PathVoid.TryEat(vt, "spell", Spell, this, null))
                {
                    Targets.Remove(vt);
                    voidSwallowed++;
                }
            if (voidSwallowed > 0 && Targets.Count == 0)
            {
                CooldownCycles += (int)Math.Round(10 / Speed);
                if (VoidEjecting)
                {
                    CooldownCycles = cooldownBeforeCast;
                }
                return Announcements;
            }

            if (Game1.GameWorld.AllLegendarySpells.Any(s => s.Metadata == Spell))
            {
                int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
                int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);

                string Date = "(" + Month + "/" + Year + ")";

                List<string> Names = new List<string>();

                foreach (Entity e in Targets)
                {
                    Names.Add(e.Name);
                }



                Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + this.Name + (" " + Loc.En("architect.casted") + " ") + Spell + " at " + Game1.FormatAndList(Names), Location.Region, new EntityList<Entity>(){this}.Union(Targets)));
            }

            if(Spell == "force throw" && Targets.Count == 1)
            {
                AnnounceToParty(Loc.S("architect.force_throw_requires_at_least_two"), Color.Magenta, new EntityList<Entity>() { });
            }
            else
            {
                if(Targets.Count > 0)
                {
                    TryComment("magiccast", 33);
                }



                Animate(Spell.Replace(" ", "") + "cast");
                Fx.DiamondFx.Spell(Spell, this, Targets);



                foreach (Entity CurrentTarget in Targets)
                {
                    if(CurrentTarget is Architect AAAA)
                    {
                        AAAA.Animate(Spell.Replace(" ", "") + "hit");
                    }

                    if (Spell == "water bolt")
                    {
                        CooldownCycles += (int)Math.Round(15 / Speed);
                        AnnounceToParty(Loc.S("architect.curves_their_hand_inwards_accumulating_vapor", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.it_crashes_into_splashing_into_them", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        if (CurrentTarget is Object)
                        {
                            ((Object)CurrentTarget).Integrity = ((Object)CurrentTarget).Integrity - Game1.GameWorld.rnd.Next(3, 6 + Focus);
                            ((Object)CurrentTarget).WetCycles += Game1.GameWorld.rnd.Next(50, 100);
                        }
                        else
                        {
                            ((Architect)CurrentTarget).Energy -= Game1.GameWorld.rnd.Next(3, 6 + Focus) * (decimal)PathLore.DealtMult(this, (Architect)CurrentTarget);   // (Path of Lore: spell damage too)
                            ((Architect)CurrentTarget).DestabilizedCycles += Game1.GameWorld.rnd.Next(0, 50);
                            ((Architect)CurrentTarget).WetCycles += Game1.GameWorld.rnd.Next(50, 100);


                            if(!(((Architect)CurrentTarget).ActiveGifts.Contains("sight")))
                            {
                                ((Architect)CurrentTarget).InflictBlind(Game1.GameWorld.rnd.Next(20, 40 + Focus*5), Loc.En("architect.s_water_bolt_splashing_into_your", ("T", ReferredToNames[0])));
                            }

                            foreach (Object o in ((Architect)CurrentTarget).BodyParts)
                            {
                                o.Integrity = o.Integrity - 2;
                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.WaterBolt);
                        }
                    }
                    else if (Spell == "chaos flare")
                    {
                        CooldownCycles += (int)Math.Round(15 / Speed);
                        AnnounceToParty(Loc.S("architect.makes_a_fist_and_jerks_their", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.they_crash_into_and_react_explosively", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        if (CurrentTarget is Object)
                        {
                            ((Object)CurrentTarget).FireSeconds += Game1.GameWorld.rnd.Next(2, 4);
                            ((Object)CurrentTarget).DestabilizedCycles += Game1.GameWorld.rnd.Next(0, 50);
                            ((Object)CurrentTarget).Integrity = ((Object)CurrentTarget).Integrity - 50;
                        }
                        else
                        {
                            ((Architect)CurrentTarget).AddFire(5 * Game1.GameWorld.rnd.Next(2, 4));
                            ((Architect)CurrentTarget).Energy -= Game1.GameWorld.rnd.Next(4, 8 + Focus*2) * (decimal)PathLore.DealtMult(this, (Architect)CurrentTarget);
                            ((Architect)CurrentTarget).DestabilizedCycles += Game1.GameWorld.rnd.Next(0, 50);
                            foreach (Object o in ((Architect)CurrentTarget).BodyParts)
                            {
                                if (Game1.GameWorld.rnd.Next(0, 2) == 0)
                                {
                                    o.Integrity = Math.Max(0, o.Integrity - (10 + Focus*2));   // was "- 10+Focus*2": more focus did less damage
                                }
                            }
                        }


                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.ChaosFlare);
                        }
                    }
                    else if (Spell == "ice shock")
                    {
                        CooldownCycles += (int)Math.Round(15 / Speed);
                        AnnounceToParty(Loc.S("architect.lifts_up_frozen_particles", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.a_swirl_of_icy_magic_envelops", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        if (CurrentTarget is Object)
                        {
                            ((Object)CurrentTarget).WetCycles += Game1.GameWorld.rnd.Next(0, 100 + Focus*10);
                            ((Object)CurrentTarget).DestabilizedCycles += Game1.GameWorld.rnd.Next(0, 100 + Focus*10);
                            ((Object)CurrentTarget).Integrity = ((Object)CurrentTarget).Integrity - 50;
                        }
                        else
                        {
                            ((Architect)CurrentTarget).WetCycles += Game1.GameWorld.rnd.Next(0, 50+Focus*10);
                            ((Architect)CurrentTarget).DestabilizedCycles += Game1.GameWorld.rnd.Next(50, 101+Focus*10);
                            foreach (Object o in ((Architect)CurrentTarget).BodyParts)
                            {
                                if (Game1.GameWorld.rnd.Next(0, 2) == 0)
                                {
                                    o.Integrity = Math.Max(0, o.Integrity - (10 + Focus));   // was "- 10+Focus": more focus did less damage
                                }
                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.IceShock);
                        }
                    }
                    else if (Spell == "flash flame")
                    {
                        CooldownCycles += (int)Math.Round(15 / Speed);
                        AnnounceToParty(Loc.S("architect.holds_their_palms_one_over_the", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.it_quickly_dissipates_reassembling_itself_at", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        // kept simple: they catch fire and the heat saps their energy
                        int burn = Game1.GameWorld.rnd.Next(6, 10 + Focus / 2);
                        if (CurrentTarget is Object)
                        {
                            ((Object)CurrentTarget).FireSeconds += burn;
                            ((Object)CurrentTarget).HeatInCelsius += 20 + Focus * 5;
                        }
                        else
                        {
                            var burning = (Architect)CurrentTarget;
                            burning.AddFire(3 * burn);
                            burning.Energy -= Game1.GameWorld.rnd.Next(4, 8 + Focus) * (decimal)PathLore.DealtMult(this, burning);
                            burning.MostRecentHPLossReason = Loc.En("architect.a_flash_flame");
                            if (burning.Energy <= 0)
                            {
                                burning.DeathCause = Loc.En("architect.burned_to_death");
                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.FlashFlame);
                        }
                    }




                    else if (Spell == "emergent growth")
                    {
                        CooldownCycles += (int)Math.Round(15 / Speed);
                        AnnounceToParty(Loc.S("architect.holds_out_a_hand_absorbing_green", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.it_grows_into_leafy_tendrils_that", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        if (CurrentTarget is Object)
                        {
                            ((Object)CurrentTarget).PlantCycles += 1000;
                        }
                        else
                        {
                            ((Architect)CurrentTarget).PlantCycles += 100;
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.EmergentGrowth);
                        }
                    }
                    else if (Spell == "tremor")
                    {
                        CooldownCycles += (int)Math.Round(30 / Speed);
                        AnnounceToParty(Loc.S("architect.holds_out_their_hands_palms_down", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });
                        AnnounceToParty(Loc.S("architect.a_massive_tremor_shakes_the_ground", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        EntityList<Object> Objects = Room != null ? Room.Objects : Block.Objects;
                        EntityList<Architect> Architects = Room != null ? Room.Architects : Block.Architects;

                        foreach (Object o in Objects)
                        {
                            if (!Targets.Contains(o))
                            {
                                o.DestabilizedCycles += Game1.GameWorld.rnd.Next(100, 200);
                                Announcements.Add(new TextStorage(Loc.S("architect.is_destabilized", ("name", o.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { o }));
                            }
                        }
                        foreach (Architect a in Architects)
                        {
                            if (!Targets.Contains(a))
                            {
                                a.DestabilizedCycles += Game1.GameWorld.rnd.Next(100, 200);
                                Announcements.Add(new TextStorage(Loc.S("architect.is_destabilized", ("name", a.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { a }));
                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Tremor);
                        }
                    }
                    else if (Spell == "immobile illusion" || Spell == "shadow veil" || Spell == "mobile illusion" || Spell == "reactive illusion")
                    {
                        CooldownCycles += (int)Math.Round(5 / Speed);
                        AnnounceToParty(Loc.S("architect.you_have_only_deceived_yourself"), Color.Purple, new EntityList<Entity>());

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Invisibility);
                        }
                    }
                    else if (Spell == "truthfulness")
                    {
                        CooldownCycles += (int)Math.Round(30 / Speed);
                        AnnounceToParty(Loc.S("architect.waves_across", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (CurrentTarget is Object)
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }
                        else if (CurrentTarget is Architect)
                        {
                            AnnounceToParty(Loc.S("architect.looks_at_you_with_a_loyal", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).ArchitectsIWillTellTruthTo.Add(this);
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Truthfulness);
                        }
                    }
                    else if (Spell == "rise")
                    {
                        CooldownCycles += (int)Math.Round(20 / Speed);
                        Energy -= 10;
                        AnnounceToParty(Loc.S("architect.gestures_their_hand_towards_the_sky", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });

                        if (CurrentTarget is Object)
                        {
                            ((Object)CurrentTarget).YLevelInFeet += Game1.GameWorld.rnd.Next(30, 50);
                            AnnounceToParty(Loc.S("architect.flies_into_the_air", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                        }
                        else
                        {
                            Architect a = ((Architect)CurrentTarget);

                            if (a.Energy < a.MaxEnergy / 2)
                            {
                                ((Architect)CurrentTarget).YLevelInFeet += Game1.GameWorld.rnd.Next(30, 50); 
                                AnnounceToParty(Loc.S("architect.flies_into_the_air", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            }
                            else
                            {
                                AnnounceToParty(Loc.S("architect.is_too_heavy_to_fly_their", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this });

                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Rise);
                        }
                    }
                    else if (Spell == "immortalize")
                    {
                        CooldownCycles += (int)Math.Round(30 / Speed);
                        AnnounceToParty(Loc.S("architect.conjures_a_magenta_light_in_their", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });

                        if (CurrentTarget is Architect)
                        {
                            AnnounceToParty(Loc.S("architect.is_enveloped_in_a_beautiful_purple", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).IsImmortal = true;
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.cannot_grant_immortality", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                    }
                    else if (Spell == "hold")
                    {
                        CooldownCycles += (int)Math.Round(30 / Speed);
                        Energy -= 8;   // on top of the usual casting cost
                        AnnounceToParty(Loc.S("architect.clenches_their_fist_violently", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });

                        if (CurrentTarget is Object)
                        {
                            AnnounceToParty(Loc.S("architect.stagnates", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Object)CurrentTarget).AirborneTarget = null;
                            ((Object)CurrentTarget).AirborneCyclesToHitTarget = 0;
                        }
                        else if (CurrentTarget is Architect a && a.Energy < 60)
                        {
                            AnnounceToParty(Loc.S("architect.freezes_in_time", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).HoldCycles = 40 + Focus * 5;
                            // they come out of it disoriented
                            ((Architect)CurrentTarget).CooldownCycles += 15;
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Hold);
                        }
                    }
                    if (Spell == "force throw")
                    {
                        CooldownCycles += (int)Math.Round(15 / Speed);

                        if (ForceThrowTarget == null)
                        {
                            ForceThrowTarget = CurrentTarget;
                            AnnounceToParty(Loc.S("architect.clenches_their_fist_at_gathering_material", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });
                            AnnounceToParty(Loc.S("architect.they_thrust_it_at", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.flies_at", ("current_target", CurrentTarget.ReferredToNames[0]), ("force_throw_target", ForceThrowTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget, ForceThrowTarget });

                            if (CurrentTarget is Object)
                            {
                                ((Object)CurrentTarget).AirborneTarget = ForceThrowTarget;
                                ((Object)CurrentTarget).AirborneCyclesToHitTarget = 15 - Focus;
                                ((Object)CurrentTarget).Thrower = this;
                                ((Object)CurrentTarget).UpdateNames(true, null, true);
                            }
                            else if (CurrentTarget is Architect)
                            {
                                ((Architect)CurrentTarget).DestabilizedCycles += 50;
                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.ForceThrow);
                        }
                    }
                    else if (Spell == "shatter")
                    {
                        CooldownCycles += (int)Math.Round(30 / Speed);
                        AnnounceToParty(Loc.S("architect.brings_his_arms_inward_and_swings", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });

                        if (CurrentTarget is Object o)
                        {
                            if(o.Room != null)
                            {
                                o.Room.ObjectsToRemove.Add(o);
                                AnnounceToParty(Loc.S("architect.dissipates_across_the_area", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            }
                            else if (o.Block != null)
                            {
                                o.Block.ObjectsToRemove.Add(o);
                                AnnounceToParty(Loc.S("architect.dissipates_across_the_area", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            }
                            else if (Game1.LoadedArchitects.Any(a => a.Clothing.Contains(o) || a.Inventory.Contains(o) || a.MainHeldObject == o || a.OffHeldObject == o))
                            {
                                AnnounceToParty(Loc.S("architect.that_object_is_too_difficult_to"), Color.Magenta, new EntityList<Entity>() { CurrentTarget });
                            }
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.struggles_to_hold_together_destabilizing", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).DestabilizedCycles += 100;
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Shatter);
                        }
                    }
                    else if (Spell == "intercept")
                    {
                        AnnounceToParty(Loc.S("architect.reaches_their_hand_towards_and_grasps", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (CurrentTarget is Object && ((Object)CurrentTarget).AirborneTarget != null)
                        {
                            AnnounceToParty(Loc.S("architect.disappears_in_a_web_of_fractals", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Object)CurrentTarget).Fractallize(Fractal.Permanent, this);
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Intercept);
                        }
                    }
                    else if (Spell == "expel")
                    {
                        CooldownCycles += (int)Math.Round(20 / Speed);
                        AnnounceToParty(Loc.S("architect.reaches_their_hand_towards_and_grasps", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (CurrentTarget is Object o)
                        {
                            if (Game1.LoadedArchitects.Any(a => a.Clothing.Contains(o) || a.Inventory.Contains(o) || a.MainHeldObject == o || a.OffHeldObject == o))
                            {
                                AnnounceToParty(Loc.S("architect.that_object_is_too_difficult_to"), Color.Magenta, new EntityList<Entity>() { CurrentTarget });
                            }
                            else
                            {
                                AnnounceToParty(Loc.S("architect.disappears_in_a_web_of_fractals", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                                ((Object)CurrentTarget).Fractallize(Fractal.Permanent, this);
                            }
                        }
                        else if (CurrentTarget is Architect)
                        {
                            if (((Architect)CurrentTarget).Energy < (((Architect)CurrentTarget).MaxEnergy / 3))
                            {
                                AnnounceToParty(Loc.S("architect.disappears_in_a_web_of_fractals", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                                ((Architect)CurrentTarget).Fractallize(Fractal.Permanent);
                            }
                            else
                            {
                                AnnounceToParty(Loc.S("architect.resists_the_fractallization", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            }
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.is_enveloped_in_fractals_but_does", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Expel);
                        }
                    }
                    else if (Spell == "extract")
                    {
                        CooldownCycles += (int)Math.Round(20 / Speed);
                        AnnounceToParty(Loc.S("architect.speaks_the_name_of", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (CurrentTarget is Object && Game1.GameWorld.FractalObjects.Contains((Object)CurrentTarget))
                        {
                            AnnounceToParty(Loc.S("architect.reappears_in_a_web_of_fractals", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Object)CurrentTarget).RematerializeLocation = (Location, District, Block, Structure, Room);
                            ((Object)CurrentTarget).FractalCycles = 0;
                        }
                        else if (CurrentTarget is Architect && Game1.GameWorld.FractalArchitects.Contains((Architect)CurrentTarget))
                        {
                            AnnounceToParty(Loc.S("architect.reappears_in_a_web_of_fractals", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).RematerializeLocation = (Location, District, Block, Structure, Room);
                            ((Architect)CurrentTarget).FractalCycles = 0;
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Extract);
                        }
                    }
                    else if (Spell == "revive")
                    {
                        CooldownCycles += (int)Math.Round(100 / Speed);
                        AnnounceToParty(Loc.S("architect.speaks_the_name_of", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (CurrentTarget is Architect && ((Architect)CurrentTarget).IsAlive == false && (((Architect)CurrentTarget).Block == Block && ((Architect)CurrentTarget).Room == this.Room))
                        {
                            AnnounceToParty(Loc.S("architect.rises_from_the_dead", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).IsAlive = true;
                            ((Architect)CurrentTarget).IsImmortal = true;
                            ((Architect)CurrentTarget).Energy = Math.Min(50, ((Architect)CurrentTarget).MaxEnergy);

                            if (!Game1.LoadedArchitects.Contains(CurrentTarget))
                            {
                                Game1.LoadedArchitects.Add((Architect)CurrentTarget);
                            }
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Revive);
                        }
                    }
                    else if (Spell == "resurrect")
                    {
                        CooldownCycles += (int)Math.Round(500 / Speed);
                        AnnounceToParty(Loc.S("architect.speaks_the_name_of_and_meditates", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (CurrentTarget is Architect && ((Architect)CurrentTarget).IsAlive == false && (((Architect)CurrentTarget).Block == Block && ((Architect)CurrentTarget).Room == this.Room))
                        {
                            AnnounceToParty(Loc.S("architect.is_surrounded_in_crystals_and_returns", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            ((Architect)CurrentTarget).IsAlive = true;
                            ((Architect)CurrentTarget).IsImmortal = true;
                            ((Architect)CurrentTarget).Energy = 100;

                            ((Architect)CurrentTarget).ImportantThisLoad = true;

                            foreach (Object o in ((Architect)CurrentTarget).BodyParts)
                            {
                                o.Integrity = 100;
                            }

                            if (!Game1.LoadedArchitects.Contains(CurrentTarget))
                            {
                                Game1.LoadedArchitects.Add((Architect)CurrentTarget);
                            }
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Resurrect);
                        }
                    }
                    else if (Spell == "animate")
                    {
                        CooldownCycles += (int)Math.Round(5 / Speed);
                        AnnounceToParty(Loc.S("architect.conjures_a_spark_of_necromantic_energy", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        Animate("animatecast");

                        if (CurrentTarget is Architect architect)
                        {
                            architect.RaiseFromTheDead(this, CurrentTarget.ReferredToNames[0], PathOfDeathLevel, 2);

                            architect.Animate("animatehit");

                            if (architect.IsAlive)
                            {
                                // the caster's side
                                EnemyAI.JoinSide(this, architect);
                            }
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Animate);
                        }
                    }
                    else if (Spell == "ethereal rupture")
                    {
                        RuptureMode = true;
                        CooldownCycles += 2;
                        AnnounceToParty(Loc.S("architect.drives_their_will_into_the_ether", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });
                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.EtherealRupture);
                        }
                    }
                    else if (Spell == "emergence")
                    {
                        CooldownCycles += (int)Math.Round(5 / Speed);
                        AnnounceToParty(Loc.S("architect.holds_out_a_hand_and_speaks", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if (!(CurrentTarget is Architect) || ((Architect)CurrentTarget).IsAlive == true)
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }
                        else
                        {
                            Architect target = (Architect)CurrentTarget;
                            AnnounceToParty(Loc.S("architect.appears_in_front_of_them", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });


                            //remove them from any place you might have found them previously

                            target.District.DistrictArchitects.Remove(target);
                            target.Location = this.Location;
                            target.District = this.District;

                            //return them from death

                            target.Block = Block;
                            target.IsAlive = true;
                            target.BodyParts.Clear();
                            target.PopulateSelf(false);
                            target.Inventory = new EntityList<Object>();
                            target.Clothing = new EntityList<Object>();
                            target.Energy = target.MaxEnergy;


                            if (!Game1.LoadedArchitects.Contains(target))
                            {
                                Game1.LoadedArchitects.Add(target);
                            }

                            if (Room != null)
                            {
                                Room.Architects.Add(target);
                                target.Room = Room;

                                foreach(Architect a in Room.Architects)
                                {
                                    this.ModifyDistance(a, 3);
                                }
                            }
                            else
                            {
                                Block.Architects.Add(target);
                                foreach (Architect a in Block.Architects)
                                {
                                    this.ModifyDistance(a, 3);
                                }
                            }
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.Emergence);
                        }
                    }
                    else if (Spell == "eternal bind")
                    {
                        CooldownCycles += (int)Math.Round(5 / Speed);
                        AnnounceToParty(Loc.S("architect.stares_deeply_into_s_eyes", ("caster_name", casterName), ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { this, CurrentTarget });

                        if ((!(CurrentTarget is Architect) || ((Architect)CurrentTarget).IsAlive == false) && ((Architect)CurrentTarget).Block == Block && ((Architect)CurrentTarget).Room == Room)
                        {
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                        }
                        else if(CurrentTarget is Architect a && a.Race.Name == "debtshiba")
                        {
                            AnnounceToParty(Loc.S("architect.one_does_not_simply_bind_a"), Color.Red, new EntityList<Entity>());
                        }
                        else
                        {
                            Architect target = (Architect)CurrentTarget;
                            AnnounceToParty(Loc.S("architect.s_expression_becomes_vacant", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                            target.ChangeOpinion(this, 999999, "shock");

                            if (target.TargetArchitect == this && (target.Task == "killtarget" || target.Task == "disabletarget"))
                            {
                                target.Task = "";
                                target.TargetArchitect = null;
                            }

                            if (!Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(target))
                            {
                                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Add(target);
                                MultiplayerGame.Adopt(target, this);   // the binder's player
                                PartyFollow.JoinFollowing(target);   // single player: follows rather than taking turns
                            }

                            if (target.Group != null && target.Group.Leader == target)
                            {
                                target.Group.Leader = null;
                            }

                            target.Group = null;
                            target.GroupLoyalty = 0;

                            if (Game1.GameWorld.Calamity.Contains(target))
                            {
                                Game1.GameWorld.Calamity.Remove(target);
                            }

                            target.Master = null;
                            target.Opinions = new List<int>();
                            target.ArchitectsForOpinions = new EntityList<Architect>();

                            target.ArchitectsWhoIAttemptedToSurrenderTo.Clear();
                            target.ArchitectsWhoISurrenderedTo.Clear();
                            target.ArchitectsWhoSurrenderedToMe.Clear();
                        }

                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.EternalBind);
                        }
                    }
                    else if (Spell == "expunge")
                    {
                        CooldownCycles += (int)Math.Round(5 / Speed);
                        AnnounceToParty(Loc.S("architect.gestures_aggressively", ("caster_name", casterName)), Color.Purple, new EntityList<Entity>() { this });


                        CurrentTarget.Expunged = true;

                        if (CurrentTarget is Civilization)
                        {
                            AnnounceToParty(Loc.S("architect.and_its_legacy_have_been_erased", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            foreach (Location l in Game1.GameWorld.AllLocations.ToList()) // Create a copy to avoid modification during iteration
                            {
                                if (l.HomeCivilization == CurrentTarget)
                                {
                                    // Announce and nullify the region's location
                                    AnnounceToParty(Loc.S("architect.detaches_from_the_ground_and_levitates", ("name", l.Name)), Color.Purple, new EntityList<Entity>() { l });
                                    l.Region.Location = null;

                                    // Handle architects related to this location
                                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => a.Location == l))
                                    {
                                        var architectsToRemove = new List<Architect>();

                                        foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                        {
                                            if (a.Location == l)
                                            {
                                                Game1.MakeObservation(Loc.S("architect.was_successfully_teleported_into_oblivion_how", ("name", a.Name)), Color.Magenta, new EntityList<Entity>() { a });
                                                a.IsAlive = false;
                                                architectsToRemove.Add(a);
                                            }
                                        }

                                        foreach (Architect a in architectsToRemove)
                                        {
                                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(a);
                                        }

                                        // If all architects are removed, switch state to "dead"
                                        if (!Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any())
                                        {
                                            Game1.SwitchState("dead", false);
                                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("alldeath", "");
                                        }
                                    }
                                }
                            }
                        }
                        else if (CurrentTarget is World || (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(CurrentTarget) && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Count == 1))
                        {
                            Game1.SwitchState("mainscreen", false);
                            Game1.GameWorld = null;
                            return new List<TextStorage>();
                        }
                        else if (Game1.GameWorld.AllSpells.Contains(CurrentTarget))
                        {
                            AnnounceToParty(Loc.S("architect.the_knowledge_of_has_been_erased", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            foreach (Architect a in Game1.GameWorld.AllHistoricalArchitects)
                            {
                                a.SpellsKnown.Remove(CurrentTarget);
                            }
                            foreach(Architect a in Game1.LoadedArchitects)
                            {
                                a.SpellsKnown.Remove(CurrentTarget);
                            }
                            foreach(Object o in Game1.GameWorld.AllArtifacts)
                            {
                                if(o.SpecialKnowledge == CurrentTarget)
                                {
                                    o.SpecialKnowledge = null;
                                }
                            }

                            Game1.GameWorld.AllSpells.Remove(CurrentTarget);
                        }
                        else if (Game1.GameWorld.AllSkills.Contains(CurrentTarget))
                        {
                            AnnounceToParty(Loc.S("architect.the_knowledge_of_has_been_erased", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            foreach (Architect a in Game1.GameWorld.AllHistoricalArchitects)
                            {
                                a.SkillsKnown.Remove(CurrentTarget);
                            }
                            foreach (Architect a in Game1.LoadedArchitects)
                            {
                                a.SkillsKnown.Remove(CurrentTarget);
                            }
                            foreach (Object o in Game1.GameWorld.AllArtifacts)
                            {
                                if (o.SpecialKnowledge == CurrentTarget)
                                {
                                    o.SpecialKnowledge = null;
                                }
                            }

                            Game1.GameWorld.AllSkills.Remove(CurrentTarget);
                        }
                        else if (Game1.GameWorld.AllLegendarySpells.Contains(CurrentTarget))
                        {
                            AnnounceToParty(Loc.S("architect.an_accursed_relic_locks_this_spell"), Color.Purple, new EntityList<Entity>());
                        }
                        else if (CurrentTarget is Blight)
                        {
                            AnnounceToParty(Loc.S("architect.has_been_entirely_purified", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            for (int x = 0; x < Game1.GameWorld.Width; x++)
                            {
                                for (int z = 0; z < Game1.GameWorld.Width; z++)
                                {
                                    if (Game1.GameWorld.WorldMap[x + z * Game1.GameWorld.Width].Blight == CurrentTarget)
                                    {
                                        Game1.GameWorld.WorldMap[x + z * Game1.GameWorld.Width].Blight = Game1.GameWorld.Purity;
                                    }
                                }
                            }
                        }
                        else if (CurrentTarget is Composition)
                        {
                            AnnounceToParty(Loc.S("architect.the_knowledge_of_has_been_erased", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            foreach (Architect a in Game1.GameWorld.AllHistoricalArchitects)
                            {
                                a.CultureBank.Remove((Composition)CurrentTarget);
                            }
                            foreach (Architect a in Game1.LoadedArchitects)
                            {
                                a.CultureBank.Remove((Composition)CurrentTarget);
                            }
                            foreach (Object o in Game1.GameWorld.AllArtifacts)
                            {
                                if(o.CompositionContent == CurrentTarget)
                                {
                                    o.CompositionContent = null;
                                }
                            }
                        }
                        else if (CurrentTarget is Deity)
                        {
                            AnnounceToParty(Loc.S("architect.you_feel_an_intense_pain"), Color.Purple, new EntityList<Entity>());
                            Pain += 1000;
                        }
                        else if (CurrentTarget is District)
                        {
                            AnnounceToParty(Loc.S("architect.detaches_from_the_ground_and_levitates_2", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            ((District)CurrentTarget).Location.Districts.Remove(((District)CurrentTarget));

                            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                            {
                                var architectsToRemove = new List<Architect>();

                                foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                {
                                    if (a.District == CurrentTarget)
                                    {
                                        Game1.MakeObservation(Loc.S("architect.was_successfully_teleported_into_oblivion_how", ("name", a.Name)), Color.Magenta, new EntityList<Entity>() { a });
                                        a.IsAlive = false;
                                        architectsToRemove.Add(a);
                                    }
                                }

                                foreach (Architect a in architectsToRemove)
                                {
                                    Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(a);
                                }

                                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Count() == 0)
                                {
                                    Game1.SwitchState("dead", false);
                                    Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("alldeath", "");
                                }
                            }
                        }
                        else if (CurrentTarget is Location)
                        {
                            AnnounceToParty(Loc.S("architect.detaches_from_the_ground_and_levitates_2", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            ((Location)CurrentTarget).Region.Location = null;

                            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                            {
                                var architectsToRemove = new List<Architect>();

                                foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                {
                                    if (a.Location == (Location)CurrentTarget)
                                    {
                                        Game1.MakeObservation(Loc.S("architect.was_successfully_teleported_into_oblivion_how", ("name", a.Name)), Color.Magenta, new EntityList<Entity>() { a });
                                        a.IsAlive = false;
                                        architectsToRemove.Add(a);
                                    }
                                }

                                foreach (Architect a in architectsToRemove)
                                {
                                    Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(a);
                                }

                                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Count() == 0)
                                {
                                    Game1.SwitchState("dead", false);
                                    Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].CompanionMessage("alldeath", "");
                                }
                            }
                        }

                        else if (CurrentTarget is Party)
                        {
                            AnnounceToParty(Loc.S("architect.your_party_has_disbanded"), Color.Purple, new EntityList<Entity>());

                            EntityList<Architect> ArchitectsToBanish = new EntityList<Architect>();
                            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                            {
                                if (a != this)
                                {
                                    ArchitectsToBanish.Add(a);
                                }
                            }

                            foreach (Architect a in ArchitectsToBanish)
                            {
                                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(a);
                            }

                            Game1.GameWorld.GamePlayerAssociation.Parties.Remove(CurrentTarget as Party);
                        }
                        else if (CurrentTarget is Group g)
                        {
                            // disbands the group, removes it from any power, does not kill the members
                            AnnounceToParty(Loc.S("architect.s_relationship_has_fractured", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            Game1.GameWorld.Groups.Remove((Group)CurrentTarget);
                            Game1.GameWorld.TradingGroups.Remove((Group)CurrentTarget);

                            foreach (Location l in Game1.GameWorld.AllLocations)
                            {
                                if (l.Government == CurrentTarget)
                                {
                                    l.Government = null;
                                }
                                if (l.TradersAtThisLocation.Contains(CurrentTarget))
                                {
                                    l.TradersAtThisLocation.Remove((Group)CurrentTarget);
                                }
                                if (l.GroupsAtThisLocation.Contains(CurrentTarget))
                                {
                                    l.GroupsAtThisLocation.Remove((Group)CurrentTarget);
                                }
                                if (l.Government == CurrentTarget)
                                {
                                    l.Government = null;
                                }
                            }

                            foreach (Architect a in ((Group)CurrentTarget).Architects)
                            {
                                a.Group = null;
                            }

                            foreach(Faction f in Game1.GameWorld.AllFactions)
                            {
                                if(f.SatelliteGroups.Contains(g))
                                {
                                    f.SatelliteGroups.Remove(g);
                                }
                            }
                        }
                        else if (CurrentTarget is Architect)
                        {
                            AnnounceToParty(Loc.S("architect.is_banished_and_forgotten", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            Architect a = (Architect)CurrentTarget;

                            if (District.DistrictArchitects.Contains(a))
                            {
                                District.DistrictArchitects.Remove(a);
                            }

                            Game1.GameWorld.AllHistoricalArchitects.Remove(a);

                            foreach (Architect A in Game1.GameWorld.AllHistoricalArchitects)
                            {
                                var indicesToRemove = new List<int>();

                                // Find indices to remove
                                for (int i = 0; i < A.ArchitectsForOpinions.Count; i++)
                                {
                                    if (A.ArchitectsForOpinions[i] == a)
                                    {
                                        indicesToRemove.Add(i);
                                    }
                                }

                                // Remove the indices in reverse order to maintain list integrity
                                for (int i = indicesToRemove.Count - 1; i >= 0; i--)
                                {
                                    int index = indicesToRemove[i];
                                    A.ArchitectsForOpinions.RemoveAt(index);
                                    A.Opinions.RemoveAt(index);
                                }
                            }

                            if (Game1.GameWorld.Colossals.Contains(a))
                            {
                                Game1.GameWorld.Colossals.Remove(a);
                            }

                            if (Game1.LoadedArchitects.Contains(a))
                            {
                                Game1.LoadedArchitects.Remove(a);
                            }

                            foreach (Location l in Game1.GameWorld.AllLocations)
                            {
                                if (l.Government == a)
                                {
                                    l.Government = null;
                                }

                                l.DebtShibas.Remove(a);
                            }

                            for (int x = 0; x < Game1.GameWorld.Width; x++)
                            {
                                for (int z = 0; z < Game1.GameWorld.Width; z++)
                                {
                                    foreach (Unit e in Game1.GameWorld.WorldMap[x + z * Game1.GameWorld.Width].Units)
                                    {
                                        if (e.UnitArchitects.Contains(a))
                                        {
                                            e.UnitArchitects.Remove(a);
                                            break;
                                        }
                                    }
                                }
                            }

                            a.IsAlive = false;
                            a.Location = null;
                            a.District = null;

                            if (a.Room != null)
                            {
                                a.Room.Architects.Remove(a);
                                a.DropInventory(true);
                                a.Room = null;
                            }
                            else if (a.Block != null)
                            {
                                a.Block.Architects.Remove(a);
                                a.DropInventory(true);
                                a.Block = null;
                            }

                            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(a))
                            {
                                Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Remove(a);
                            }

                            if (a.Group != null)
                            {
                                if (a.Group.Leader == a)
                                {
                                    // disbands the group, removes it from any power, does not kill the members
                                    AnnounceToParty(Loc.S("architect.s_relationship_has_fractured", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                                    Game1.GameWorld.Groups.Remove((Group)CurrentTarget);
                                    Game1.GameWorld.TradingGroups.Remove((Group)CurrentTarget);

                                    foreach (Location l in Game1.GameWorld.AllLocations)
                                    {
                                        if (l.Government == CurrentTarget)
                                        {
                                            l.Government = null;
                                        }
                                    }

                                    foreach (Architect A in ((Group)CurrentTarget).Architects)
                                    {
                                        A.Group = null;
                                    }
                                }
                                else
                                {
                                    a.Group.Architects.Remove(a);
                                }
                            }

                            Game1.GameWorld.NoteSovereignDeath(a);
                            if (Game1.GameWorld.Hypernexus == a)
                            {
                                Game1.GameWorld.Hypernexus = null;
                            }
                            if (Game1.GameWorld.Icosidodecahedron == a)
                            {
                                Game1.GameWorld.Icosidodecahedron = null;
                            }
                            if (Game1.GameWorld.Shadeheart == a)
                            {
                                Game1.GameWorld.Shadeheart = null;
                            }
                        }
                        else if (CurrentTarget is Object)
                        {
                            AnnounceToParty(Loc.S("architect.collapses_into_a_singularity", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            List<Architect> Architects = Game1.GameWorld.AllHistoricalArchitects.Union(Game1.LoadedArchitects).ToList();

                            foreach (Architect a in Architects)
                            {
                                if (a.Inventory.Contains(CurrentTarget))
                                {
                                    a.Inventory.Remove((Object)CurrentTarget);
                                    break;
                                }
                                else if (a.Clothing.Contains(CurrentTarget))
                                {
                                    a.Clothing.Remove((Object)CurrentTarget);
                                    break;
                                }
                                else if (a.OffHeldObject == CurrentTarget)
                                {
                                    a.OffHeldObject = null;
                                    break;
                                }
                                else if (a.MainHeldObject == CurrentTarget)
                                {
                                    a.MainHeldObject = null;
                                    break;
                                }
                                else if (a.BodyParts.Contains(CurrentTarget))
                                {
                                    a.BodyParts.Remove((Object)CurrentTarget);
                                    break;
                                }
                            }

                            foreach(Block b in District.DistrictMap)
                            {
                                b.ObjectsToRemove.Add((Object)CurrentTarget);

                                foreach (Structure s in b.Structures)
                                {
                                    foreach(Room r in s.Rooms)
                                    {
                                        r.ObjectsToRemove.Add((Object)CurrentTarget);
                                    }
                                }
                            }

                            foreach(Location l in Game1.GameWorld.AllLocations)
                            {
                                foreach(Structure s in l.AllStructures)
                                {
                                    s.HistoricalObjects.Remove((Object)CurrentTarget);
                                }
                            }

                            Game1.GameWorld.AllArtifacts.Remove((Object)CurrentTarget);
                        }
                        else if (CurrentTarget is Material)
                        {
                            // add the material to a list of banished materials
                            AnnounceToParty(Loc.S("architect.s_properties_have_been_reduced_to", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            Material m = CurrentTarget as Material;

                            m.Name = "void";
                            m.Type = "metaphysic";
                            m.Toughness = 0;
                            m.Rarity = 0;
                            m.Color = "purple";
                        }
                        else if (CurrentTarget is Race R)
                        {
                            AnnounceToParty(Loc.S("architect.the_members_of_have_been_reduced", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            // a banished race makes all members of that race shades. this is stored in a static list.

                            //when you load an accursed race, its body parts get updated to shade parts.

                            R.Accursed = true;

                            foreach (Architect a in Game1.LoadedArchitects.Union(Game1.GameWorld.AllHistoricalArchitects))
                            {
                                a.SpellsKnown = a.SpellsKnown.Distinct();
                                a.SkillsKnown = a.SkillsKnown.Distinct();

                                foreach (Object o in a.BodyParts)
                                {
                                    o.Owner = a;
                                }

                                if (a.Race.Accursed && a.Race.Name != "shade")
                                {
                                    a.BodyParts.Clear();
                                    a.Race = Game1.GameWorld.GetRace("shade");
                                    a.PopulateSelf(false);
                                }
                            }
                        }
                        else if (CurrentTarget is Structure)
                        {
                            AnnounceToParty(Loc.S("architect.vanishes", ("current_target", CurrentTarget.Name)), Color.Purple, new EntityList<Entity>() { CurrentTarget });

                            Structure s = ((Structure)CurrentTarget);

                            foreach (Room r in s.Rooms)
                            {
                                foreach (Architect a in r.Architects)
                                {
                                    s.Block.Architects.Add(a);
                                    a.Room = null;
                                }
                                foreach (Object o in r.Objects)
                                {
                                    s.Block.Objects.Add(o);
                                    o.Room = null;
                                }
                            }

                            if (s.Block.District.IsLoaded)
                            {
                                foreach (Object o in s.HistoricalObjects)
                                {
                                    s.Block.Objects.Add(o);
                                    o.Room = null;
                                }
                            }

                            s.Block.Structures.Remove(s);
                        }
                        else
                        {
                            CurrentTarget.Expunged = false;
                            AnnounceToParty(Loc.S("architect.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                            PlaySound = false;
                        }


                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.EternalBind);
                        }
                    }
                    else if (Spell == "echo")
                    {
                        AnnounceToParty(Loc.S("architect.you_manifest_spatial_particles"), Color.Purple, new EntityList<Entity>());

                        if (CurrentTarget is Architect)
                        {
                            Architect Base = (Architect)CurrentTarget;
                            string NameAlteration = Game1.GameWorld.GenerateUniqueName("1S3s", new Entity(Loc.En("architect.this_is_a_tag_for_a")), Game1.GameWorld.rnd);
                            Architect ArchitectClone = new Architect(
                                Base.Name + " " + NameAlteration,
                                Base.Sex, Base.Race, Base.Age, Base.Profession,
                                new EntityList<Object>(), Base.Location, Base.District, Base.Block,
                                Base.Destiny, Base.Level, Base.Historical
                            );
                            Game1.GameWorld.AddHistorical(ArchitectClone);

                            // Core stats
                            ArchitectClone.MoralCompass = Base.MoralCompass;
                            ArchitectClone.StabilityCompass = Base.StabilityCompass;
                            ArchitectClone.PropertyValue = Base.PropertyValue;
                            ArchitectClone.FamilyValue = Base.FamilyValue;
                            ArchitectClone.PowerValue = Base.PowerValue;
                            ArchitectClone.MoneyValue = Base.MoneyValue;
                            ArchitectClone.KnowledgeValue = Base.KnowledgeValue;
                            ArchitectClone.SpiritualityValue = Base.SpiritualityValue;
                            ArchitectClone.ProwessValue = Base.ProwessValue;
                            ArchitectClone.PatriotismValue = Base.PatriotismValue;
                            ArchitectClone.CourageValue = Base.CourageValue;
                            ArchitectClone.CreativityValue = Base.CreativityValue;

                            ArchitectClone.Dexterity = Base.Dexterity;
                            ArchitectClone.Strength = Base.Strength;
                            ArchitectClone.Charisma = Base.Charisma;
                            ArchitectClone.Focus = Base.Focus;
                            ArchitectClone.Endurance = Base.Endurance;
                            ArchitectClone.Agility = Base.Agility;
                            ArchitectClone.Creativity = Base.Creativity;

                            // Skills, spells, memory
                            ArchitectClone.CultureBank = new EntityList<Composition>(Base.CultureBank);
                            ArchitectClone.Proficiencies = new List<(string, int)>(Base.Proficiencies);
                            ArchitectClone.ArchitectsForOpinions = new EntityList<Architect>(Base.ArchitectsForOpinions);
                            ArchitectClone.Opinions = new List<int>(Base.Opinions);

                            ArchitectClone.SpellsKnown = new EntityList<Entity>(Base.SpellsKnown);
                            ArchitectClone.SkillsKnown = new EntityList<Entity>(Base.SkillsKnown);
                            ArchitectClone.UsedSkills = new EntityList<Entity>();
                            ArchitectClone.Invocations = new List<string>(Base.Invocations);
                            ArchitectClone.AllImbuements = new List<Imbuement>(Base.AllImbuements);

                            // Deep clone object-related data
                            if (Base.MainHeldObject != null)
                            {
                                ArchitectClone.MainHeldObject = Game1.Clone(Base.MainHeldObject);
                            }

                            if (Base.OffHeldObject != null)
                            {
                                ArchitectClone.OffHeldObject = Game1.Clone(Base.OffHeldObject);
                            }

                            ArchitectClone.Inventory = new EntityList<Object>();
                            foreach (var obj in Base.Inventory)
                                ArchitectClone.Inventory.Add(Game1.Clone(obj));

                            ArchitectClone.Clothing = new EntityList<Object>();
                            foreach (var obj in Base.Clothing)
                                ArchitectClone.Clothing.Add(Game1.Clone(obj));

                            ArchitectClone.BodyParts = new EntityList<Object>();
                            foreach (var obj in Base.BodyParts)
                                ArchitectClone.BodyParts.Add(Game1.Clone(obj));
                            foreach (var obj in ArchitectClone.BodyParts) { obj.Owner = ArchitectClone; obj.Creator = ArchitectClone; }   // the clone's own body (they pointed at the original)

                            // Interaction appendages (assign by Object.Type)
                            if (Base.MainInteractionAppendage != null)
                            {
                                ArchitectClone.MainInteractionAppendage = ArchitectClone.BodyParts.FirstOrDefault(x => x.Type == Base.MainInteractionAppendage.Type);
                            }
                            if (Base.OffInteractionAppendage != null)
                            {
                                ArchitectClone.OffInteractionAppendage = ArchitectClone.BodyParts.FirstOrDefault(x => x.Type == Base.OffInteractionAppendage.Type);
                            }

                            // Combat state
                            ArchitectClone.Sparks = new EntityList<Object>();
                            ArchitectClone.CooldownCycles = 0;
                            ArchitectClone.CombatCycles = 0;
                            ArchitectClone.DoubleStrikeReady = false;
                            ArchitectClone.QuickStrikeReady = false;
                            ArchitectClone.SeveringStrikeReady = false;
                            ArchitectClone.FinaleReady = false;
                            ArchitectClone.BodySlamReady = false;
                            ArchitectClone.LegSweepReady = false;
                            ArchitectClone.DropKickReady = false;

                            // Personality, memory, etc.
                            ArchitectClone.Personalities = new List<string>(Base.Personalities);
                            ArchitectClone.SentCompanionMessages = new List<string>(Base.SentCompanionMessages);
                            ArchitectClone.MessagesNotRespondedTo = new List<Message>();
                            ArchitectClone.KnownArchitects = new EntityList<Architect>(Base.KnownArchitects);

                            // Path levels
                            ArchitectClone.PathOfShadowLevel = Base.PathOfShadowLevel;
                            ArchitectClone.PathOfLifeLevel = Base.PathOfLifeLevel;
                            ArchitectClone.PathOfRealityLevel = Base.PathOfRealityLevel;
                            ArchitectClone.PathOfLightLevel = Base.PathOfLightLevel;
                            ArchitectClone.PathOfDeathLevel = Base.PathOfDeathLevel;
                            ArchitectClone.PathOfStarsLevel = Base.PathOfStarsLevel;
                            ArchitectClone.PathOfHeatLevel = Base.PathOfHeatLevel;
                            ArchitectClone.PathOfBodyLevel = Base.PathOfBodyLevel;
                            ArchitectClone.PathOfTimeLevel = Base.PathOfTimeLevel;
                            ArchitectClone.PathOfIllusionsLevel = Base.PathOfIllusionsLevel;
                            ArchitectClone.PathOfEtherealityLevel = Base.PathOfEtherealityLevel;
                            ArchitectClone.PathOfVoidLevel = Base.PathOfVoidLevel;
                            ArchitectClone.PathOfStormsLevel = Base.PathOfStormsLevel;
                            ArchitectClone.PathOfForgeLevel = Base.PathOfForgeLevel;
                            ArchitectClone.PathOfLoreLevel = Base.PathOfLoreLevel;
                            ArchitectClone.PathOfSoulLevel = Base.PathOfSoulLevel;
                            // Levels and age
                            ArchitectClone.SpendableLevels = Base.SpendableLevels;
                            ArchitectClone.TerminalAge = Base.TerminalAge;
                            ArchitectClone.Level = Base.Level;
                            ArchitectClone.AlreadyMadeAGame = Base.AlreadyMadeAGame;
                            ArchitectClone.HasMadeALegendaryArtifact = Base.HasMadeALegendaryArtifact;
                            ArchitectClone.HadChildren = Base.HadChildren;

                            // Reset task logic
                            ArchitectClone.CurrentStudyTopic = null;
                            ArchitectClone.CurrentContemplationTopic = null;
                            ArchitectClone.Task = "";
                            ArchitectClone.CyclesLeftInTask = 0;
                            ArchitectClone.NextMoveOrder = ("", null);
                            ArchitectClone.CurrentlyMovingPlace = "";
                            ArchitectClone.NextMigrationLocation = null;
                            ArchitectClone.MigrationReason = "";
                            ArchitectClone.TryingToTravel = false;
                            ArchitectClone.TriedAscend = false;
                            ArchitectClone.MigrationKitted = false;

                            // Body state
                            ArchitectClone.Energy = Base.Energy;
                            ArchitectClone.MaxEnergyMod = Base.MaxEnergyMod;
                            ArchitectClone.Bleeding = Base.Bleeding;
                            ArchitectClone.Pain = Base.Pain;
                            ArchitectClone.WetCycles = Base.WetCycles;
                            ArchitectClone.UnconsciousCycles = Base.UnconsciousCycles;
                            ArchitectClone.DestabilizedCycles = Base.DestabilizedCycles;
                            ArchitectClone.IsImmortal = Base.IsImmortal;
                            ArchitectClone.DeathCause = Base.DeathCause;
                            ArchitectClone.OnGround = Base.OnGround;

                            // Group and division
                            ArchitectClone.Group = Base.Group;
                            ArchitectClone.GroupLoyalty = Base.GroupLoyalty;
                            ArchitectClone.Division = Base.Division;

                            if (ArchitectClone.Group != null)
                            {
                                ArchitectClone.Group.Architects.Add(ArchitectClone);
                            }

                            // Game state
                            ArchitectClone.Historical = Base.Historical;
                            ArchitectClone.IsAlive = Base.IsAlive;

                            ArchitectClone.ArchitectsWhoSurrenderedToMe = new EntityHashSet<Architect>(Base.ArchitectsWhoSurrenderedToMe);
                            ArchitectClone.ArchitectsWhoISurrenderedTo = new EntityHashSet<Architect>(Base.ArchitectsWhoISurrenderedTo);
                            ArchitectClone.ArchitectsWhoIAttemptedToSurrenderTo = new EntityHashSet<Architect>(Base.ArchitectsWhoIAttemptedToSurrenderTo);
                            ArchitectClone.ArchitectsIWillTellTruthTo = new EntityHashSet<Architect>(Base.ArchitectsIWillTellTruthTo);

                            ArchitectClone.ExploredLocations = new EntityHashSet<Location>(Base.ExploredLocations);
                            ArchitectClone.TakenLocations = new EntityList<Location>(Base.TakenLocations);

                            // Misc data
                            ArchitectClone.Brand = Base.Brand;
                            ArchitectClone.BrandColor = Base.BrandColor;
                            ArchitectClone.LegendaryTarget = null;
                            ArchitectClone.FavoriteBook = Base.FavoriteBook;

                            ArchitectClone.ShadowStorage = new EntityList<Object>();
                            foreach (var obj in Base.ShadowStorage)
                                ArchitectClone.ShadowStorage.Add(Game1.Clone(obj));

                            ArchitectClone.Wealth = 0;

                            ArchitectClone.OppositionTags = new List<string>(Base.OppositionTags);
                            ArchitectClone.SuperTrustedArchitects = new EntityList<Architect>(Base.SuperTrustedArchitects);

                            ArchitectClone.HomeLocation = Base.HomeLocation;
                            ArchitectClone.HomeDistrict = Base.HomeDistrict;
                            ArchitectClone.HomeStructure = Base.HomeStructure;

                            // Final placement
                            if (this.Room != null)
                            {
                                this.Room.Architects.Add(ArchitectClone);
                            }
                            else
                            {
                                this.Block.Architects.Add(ArchitectClone);
                            }

                            Game1.LoadedArchitects.Add(ArchitectClone);

                            AnnounceToParty(Loc.S("architect.an_echo_of_appears", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });


                            ArchitectClone.UpdateNames();
                        }

                        else if (CurrentTarget is Object)
                        {

                            Object baseObject = (Object)CurrentTarget;
                            Object clone = Game1.Clone(baseObject);

                            if (this.Room != null)
                            {
                                this.Room.Objects.Add(clone);
                            }
                            else
                            {
                                this.Block.Objects.Add(clone);
                            }

                            clone.UpdateNames(true, null, true);

                            AnnounceToParty(Loc.S("architect.an_echo_of_appears", ("current_target", CurrentTarget.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { CurrentTarget });
                        }
                        else
                        {
                            AnnounceToParty(Loc.S("architect.you_manifest_spatial_particles"), Color.Purple, new EntityList<Entity>());
                            AnnounceToParty(Loc.S("architect.but_they_just_aren_t_strong"), Color.Purple, new EntityList<Entity>());
                            PlaySound = false;
                        }


                        if (PlaySound)
                        {
                            Game1.SFX.Add(Game1.EternalBind);
                        }
                    }


                    if (CurrentTarget is Architect AAAAA && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(AAAAA) && this.Race.Name == "debtshiba")
                    {
                        if(AAAAA.Energy <= 0)
                        {
                            Game1.CompanionMessages.Clear();
                            AAAAA.CompanionMessage("debtshibadeath", "");
                        }
                    }
                }

                foreach (Imbuement i in AllImbuements)
                {
                    if (i.IsTrigger && i.ConditionOrTrigger == "oncast" && i.IsActive)
                    {
                        ActivatePower(i.BuffOrResult);
                    }
                }


            }

            // spellcasting power shortens the spell's own cooldown
            int spellCost = CooldownCycles - cooldownBeforeCast;
            if (spellCost > 0 && SpellcastingPower > 1)
            {
                CooldownCycles = cooldownBeforeCast + Math.Max(1, (int)Math.Round(spellCost / (1 + 0.25 * (SpellcastingPower - 1))));
            }
            if (VoidEjecting)
            {
                CooldownCycles = cooldownBeforeCast; // (the eject's own cooldown covers it)
            }


            return Announcements;
        }

        public void ActivatePower(string Power)
        {
            Fx.DiamondFx.Imbuement(this);   // a very light glint
            EntityList<Architect> hostiles = new EntityList<Architect>();
            IEnumerable<Architect> architects = Room != null ? Room.Architects : Block.Architects;

            foreach (Architect a in architects)
            {
                if (((a.Task == "killtarget" || a.Task == "disabletarget") && a.TargetArchitect == this) || ((Task == "killtarget" || Task == "disabletarget") && this.TargetArchitect == a))
                {
                    hostiles.Add(a);
                }
            }

            hostiles.Sort((a, b) => a.GetDistance(this).CompareTo(b.GetDistance(this)));

            if (Power == "barrier")
            {
                BarrierStacks++;
                AnnounceToParty(Loc.S("architect.generates_a_barrier_stack", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
            }
            else if (Power == "projectile" && hostiles.Count() > 0 && ImbuementBoltCooldown <= 0)
            {
                // playtest 11-29
                ImbuementBoltCooldown = 30;
                EntityList<Object> objects = Room != null ? Room.Objects : Block.Objects;
                Architect target = hostiles[0];

                Object o = new Object(null, "bolt", new EntityList<Material>() { Game1.GameWorld.Energy }, this);
                objects.Add(o);
                o.AirborneTarget = target;
                o.Thrower = this;
                o.IsImbuementBolt = true;
                o.AirborneCyclesToHitTarget = 15 - Focus;
                AnnounceToParty(Loc.S("architect.fires_a_bolt_at_2", ("name", ReferredToNames[0]), ("target", target.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, target });
            }
            else if (Power == "ignite" && hostiles.Count() > 0 && ImbuementStatusCooldown <= 0)
            {
                ImbuementStatusCooldown = 30;
                Architect target = hostiles[0];
                target.AddFire(10);
                AnnounceToParty(Loc.S("architect.ignites", ("name", ReferredToNames[0]), ("target", target.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, target });
            }
            else if (Power == "destabilize" && hostiles.Count() > 0 && ImbuementStatusCooldown <= 0)
            {
                ImbuementStatusCooldown = 30;
                Architect target = hostiles[0];
                target.DestabilizedCycles += 20;
                AnnounceToParty(Loc.S("architect.destabilizes", ("name", ReferredToNames[0]), ("target", target.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, target });
            }
            else if (Power == "dismiss")
            {
                DismissalCycles += 30;
                AnnounceToParty(Loc.S("architect.becomes_partially_intangible", ("name", ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this });
            }
        }


        public void Fractallize(int Cycles, bool keepInventory = false)
        {
            if (!keepInventory)
            {
                DropInventory(true); // hostile expel drops it; phase / veil / crossing keep it
            }
            FractalCycles = Cycles;
            RematerializeLocation = (this.Location, this.District, this.Block, this.Structure, this.Room);
            Game1.GameWorld.FractalArchitects.Add(this);

            if (Room != null)
            {
                Room.Architects.Remove(this);
            }
            else if (Block != null)
            {
                Block.Architects.Remove(this);
            }

            if(Game1.LoadedArchitects.Contains(this))
            {
                Game1.LoadedArchitectsToRemove.Add(this);
            }
        }

        public void Move(string direction)
        {
            Room fromRoom = Room; Block fromBlock = Block;
            MoveInner(direction);
            if (Block?.District == fromBlock?.District)
            {
                EvenFootingOnArrival(fromRoom, fromBlock); // (not a district change)
            }
        }

        void MoveInner(string direction)
        {
            if (Pirates.SteerRefused(this))
            {
                return; // aboard, only the captain moves (the boat carries the rest)
            }
            if (TurnActions.InterceptMove(this, direction))
            {
                return; // multiplayer: sent as an action
            }
            HideValue = 0;
            TriedAscend = false;
            var directionOffsets = new Dictionary<string, (int dx, int dz)>
            {
                {"north", (0, -1)},
                {"northeast", (1, -1)},
                {"east", (1, 0)},
                {"southeast", (1, 1)},
                {"south", (0, 1)},
                {"southwest", (-1, 1)},
                {"west", (-1, 0)},
                {"northwest", (-1, -1)}
            };

            if(YLevelInFeet > 0 && InFlight == false)
            {
                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                {
                    AnnounceToParty(Loc.S("architect.you_are_falling_too_fast_to"), Color.Orange, new EntityList<Entity>());
                }
                return;
            }

            if(this.Structure != null)
            {
                return;
            }

            bool PlaySound = true;
            if (!Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                PlaySound = false;
            }

            this.StepsTaken++;

            if(this.StepsTaken == 20 && Game1.GameWorld.SettlementTypes.Contains(this.Location.Type))
            {
                CompanionMessage("askaround", "");
            }

            if (directionOffsets.TryGetValue(direction, out var offset))
            {
                int newX = Block.X + offset.dx;
                int newZ = Block.Z + offset.dz;

                // Handle boundary and travel logic
                if (newX < 0 || newX >= 7 || newZ < 0 || newZ >= 7)
                {
                    // Soul "project": the soul can't stray beyond the district its body is in
                    if (IsProjecting)
                    {
                        AnnounceToParty(Loc.S("architect.your_soul_can_t_stray_that"), Color.Yellow, new EntityList<Entity>());
                        return;
                    }
                    if (CurrentlyMovingPlace == direction)
                    {
                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                        {
                            if (Tutorial.Active)
                            {
                                Tutorial.TryLeave(this);   // the tutorial's end: into Drift (Tutorial/Tutorial.cs)
                                return;
                            }
                            if (Game1.CombatSimActive)
                            {
                                Game1.GameState = "worldgenscreen";

                                //still some cleanup we need to do tho
                                Game1.GameWorld = null;
                                Game1.MostRecentPartyTurnArchitect = null;
                                Game1.CombatLocation = null;
                                Game1.CombatDistrict = null;
                                Game1.CombatSimActive = false;
                                Game1.RecognizedCommands.Remove("level_up");
                                Game1.GameWorld = null;
                                Game1.MostRecentPartyTurnArchitect = null;
                                Game1.LoadedArchitects = new List<Architect>();

                            }
                            else if (PathSoul.BlockLeaving(this))
                            {
                                TryingToTravel = false;
                                return;
                            } // a phylactery left lying here
                            else
                            {
                                TryingToTravel = true;
                                // everyone active must be trying to leave AND standing on an edge block outside
                                static bool AtEdge(Architect a) => a.Block != null && a.Room == null && (a.Block.X == 0 || a.Block.X == 6 || a.Block.Z == 0 || a.Block.Z == 6);
                                bool allTryingToTravel = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.All(a => (a.TryingToTravel && a.PartyActive && AtEdge(a)) || a.FractalCycles > 0 || PartyFollow.CarriedAlong(a));   // (following / stationary members come along: PartyFollow)




                                if(Game1.GaveInactiveWarningMessage == false && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.All(a => !a.PartyActive || a.TryingToTravel) && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Any(a => a.PartyActive == false && !PartyFollow.CarriedAlong(a)))
                                {
                                    AnnounceToParty(Loc.S("architect.a_member_of_your_party_is"), Color.Orange, new EntityList<Entity>());

                                    Game1.GaveInactiveWarningMessage = true;
                                }



                                if (allTryingToTravel)
                                {
                                    if (Game1.GameWorld.GameMode == "chronicle")
                                    {
                                        // the shared leave sequence (LocationTransfer.cs): path transfers run the same one
                                        LocationTransfer.LeaveLocation(Location, true);
                                    }
                                    else
                                    {
                                        Game1.SwitchState("ascendant", false);
                                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.ClearSkillData();

                                        foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                        {
                                            int Month = ((int)Math.Round((decimal)(Game1.GameWorld.Cycle / 24192000)) % 12) + 1;
                                            int Year = (int)Math.Round((decimal)(Game1.GameWorld.Cycle / 290304000), MidpointRounding.ToZero);
                                            string Date = "(" + Month + "/" + Year + ")";
                                            Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + a.Name + (" " + Loc.En("architect.completed_their_mission_in") + "  ") + a.Location.Name + ".", a.Location.Region, new EntityList<Entity>() { a, a.Location }));
                                            a.AbjuredThisDistrict = false;
                                        }

                                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].District.Unload();

                                        foreach (var architect in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                                        {
                                            architect.CurrentlyMovingPlace = "none"; // Reset movement place after successful travel
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            // Non-party members logic for moving to a new district/location
                            Game1.LoadedArchitects.Remove(this);

                            if (this.Unit != null)
                            {
                                this.Unit.AllowsReplacement = true ;
                            }

                            this.MovementMode = "walking";

                            if (Location != Target.Item1)
                            {
                                NextMigrationLocation = Target.Item1;
                                MigrationReason = (Loc.En("architect.i_am_going_to") + " ") + Target.Item1;

                                if (Task == "escape")
                                {
                                    MigrationReason += (" " + Loc.En("architect.to_escape_from_danger"));
                                }
                                else if (Target.Item3 != null)
                                {
                                    MigrationReason += (" " + Loc.En("architect.to_visit") + " ") + Target.Item2.Name;

                                }
                                if (Target.Item4 != null)
                                {
                                    MigrationReason += (" " + Loc.En("architect.for_the") + " ") + Target.Item4.Structure.Type + (" " + Loc.En("architect.named") + " ") + Target.Item4.Structure.Name;
                                }

                                MigrationReason += ".";
                            }
                            else if (District != Target.Item2)
                            {
                                District.DistrictArchitects.Remove(this);
                                District = Target.Item2;
                                District.DistrictArchitects.Add(this);
                            }
                            else if (District != null && !District.DistrictArchitects.Contains(this))
                            {
                                // left by the edge but staying in this district
                                District.DistrictArchitects.Add(this);
                            }

                            // wipe memories of architects who are on death row

                            for (int i = ArchitectsForOpinions.Count - 1; i >= 0; i--)
                            {
                                Architect a = ArchitectsForOpinions[i];
                                if (a.AddToNumberOnReload || !a.ImportantThisLoad)
                                {
                                    ArchitectsForOpinions.RemoveAt(i);
                                    Opinions.RemoveAt(i);
                                }
                            }



                            this.Block.ArchitectsToRemove.Add(this);
                            this.Task = "";
                            this.CyclesLeftInTask = 0;
                            this.Block = null;
                            this.MovementMode = "walking";
                        }

                        CurrentlyMovingPlace = "none";  // Reset after successful movement
                    }
                    else
                    {
                        if (BreakAway())
                        { 
                            // Set or update CurrentlyMovingPlace to the new intended direction for boundary crossing
                            CurrentlyMovingPlace = direction;
                            CooldownCycles += (int)Math.Round(25 / Speed);
                        }
                        else
                        {
                            CutOff();
                        }
                    }
                }
                else
                {
                    // Handle in-district movement
                    if (CurrentlyMovingPlace == direction)
                    {

                        if (StillFree())
                        {
                            var fromBlock = Block;
                            Block.Architects.Remove(this);
                            Block = District.DistrictMap[newX + newZ * 7];
                            Block.Architects.Add(this);
                            Pirates.AfterBlockMove(this, fromBlock);   // the party's vessel sails along over water / they step ashore

                            HealStrikes = 0;

                            foreach (Object o in BodyParts)
                            {
                                o.UpdateExposure(-9999);
                            }
                            CombatCycles = 0;

                            // Update structures in the new block
                            foreach (Structure s in Block.Structures)
                            {
                                if (s.Type != "house" && s.Type != "big house")
                                {
                                    if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                                    {
                                        AnnounceToParty(s.GetStructureDescription(), Color.DarkGray, new EntityList<Entity>() { s });
                                    }
                                }
                            }

                            CurrentlyMovingPlace = "none";  // Reset after successful movement
                            TryingToTravel = false;          // walked back into the district
                            CooldownCycles += (int)Math.Round(25 / Speed);


                            var chromaObject = Block.Objects.FirstOrDefault(o => o.CompositionContent != null && o.Materials[0].Name == "enchromalite");

                            if (Block.Objects.Any(o => o.Type == "shadow fountain") && this.LocationsVisited > 1)
                            {
                                CompanionMessage("shadowstorage", "");
                            }
                            if (Block.Objects.Any(o => o.Type == "chromaweaver"))
                            {
                                { }   // (tip removed)
                            }
                            if (Block.Objects.Any(o => o.Type == "pylon" && o.AnnouncedSelfThisLoad == false))
                            {
                                Object o = Block.Objects.First(o => o.Type == "pylon" && o.AnnouncedSelfThisLoad == false);
                                AnnounceToParty(Loc.S("architect.this_pylon_radiates_with_a_repulsive"), Color.Red, new EntityList<Entity>());
                                o.AnnouncedSelfThisLoad = true;
                            }
                            if (LocationsVisited <= 2 && Block.Structures.Any(s => s.Type == "forge" || s.Type == "tavern" || s.Type == "prism" || s.Block.District.Location.AllStructures.Count == 1))
                            {
                                { }   // (tip removed)
                            }
                            if (chromaObject != null)
                            {
                                CompanionMessage("enchromalite", chromaObject.Type);
                            }

                            if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
                            {
                                foreach (Entity e in Game1.LoadedHooks)
                                {
                                    if ((Block.Architects.Contains(e) || Block.Objects.Contains(e)) && e.AnnouncedSelfThisLoad == false)
                                    {
                                        AnnounceToParty((e.HookedObjective.SightMessage.Text ?? e.HookedObjective.SightMessage.Data), e.HookedObjective.SightMessage.Color, e.HookedObjective.SightMessage.Entities);
                                        e.AnnouncedSelfThisLoad = true;

                                        if(e.HookedObjective.RequiredInteraction == "offerassistance")
                                        {
                                            CompanionMessage("hookrequiresofferassistance", "");
                                        }
                                        if (e.HookedObjective.RequiredInteraction == "read")
                                        {
                                            CompanionMessage("hookrequiresread", "");
                                        }
                                        if (e.HookedObjective.RequiredInteraction == "examine")
                                        {
                                            CompanionMessage("hookrequiresexamine", "");
                                        }
                                    }
                                }
                            }
                        }
                        else
                        {
                            CutOff();
                        }
                    }
                    else
                    {
                        // Set or update CurrentlyMovingPlace to the new intended direction
                        if (BreakAway())
                        {
                            CurrentlyMovingPlace = direction;
                            CooldownCycles += (int)Math.Round(25 / Speed);
                        }
                        else
                        {
                            CutOff();
                        }
                    }


                    if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this) && this.StepsTaken > 12)
                    {
                        if (LocationsVisited > 1 && this.District.Location.Market != null && this.District.Location.Market.Block.District == this.District &&
                            ((this.Block.X == 1 || this.Block.X == 5) && (this.Block.Z >= 1 && this.Block.Z <= 5)) ||
                            ((this.Block.Z == 1 || this.Block.Z == 5) && (this.Block.X >= 1 && this.Block.X <= 5)))
                        {
                            CompanionMessage("buystuff", "");
                        }
                    }

                }
            } 
            else
            {
                AnnounceToParty(Loc.S("architect.you_can_t_go_that_way"), Color.Yellow, new EntityList<Entity>());
                PlaySound = false;
            }

            

            if (PlaySound && Game1.GameWorld != null)
            {
                StepSound(1);
                Rig.RigPlayer.Walk(this);   // a couple of strides as they arrive (display only)
            }
        }

        string GetOpposingDirection(string direction)
        {
            return direction switch
            {
                "north" => "south",
                "south" => "north",
                "east" => "west",
                "west" => "east",
                "up" => "down",
                "down" => "up",
                _ => direction
            };
        }


        public void IDidSomethingBadSoScanForShockMines()
        {
            NoticeIsofractalTheft();
            // Scan current room or block
            (this.Room?.Objects ?? this.Block.Objects)
                .Where(o => o.Type == "shock mine")
                .ToList()
                .ForEach(Shock);

            // Check held objects
            if (this.MainHeldObject?.Type == "shock mine")
            {
                Shock(this.MainHeldObject);
            }

            if (this.OffHeldObject?.Type == "shock mine")
            {
                Shock(this.OffHeldObject);
            }

            // Check inventory
            this.Inventory
                .Where(o => o.Type == "shock mine")
                .ToList()
                .ForEach(Shock);
        }


        public static bool Kin(Architect x, Architect y)
        {
            if (x?.Race == null || y?.Race == null)
            {
                return false;
            }
            if (x.Race == y.Race)
            {
                return true;
            }
            static int Family(string n) => n switch
            {
                "shade" or "shadebeast" or "shadeheart" => 1,
                "photonexus" or "hypernexus" => 2,
                "isofractal" or "icosidodecahedron" => 3,
                _ => 0,
            };
            int f = Family(x.Race.Name);
            return f != 0 && f == Family(y.Race.Name);
        }

        void NoticeIsofractalTheft()
        {
            var w = Game1.GameWorld;
            var party = w?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || !party.Contains(this) || HideValue > 0 || Structure?.Type == "market")
            {
                return;
            }
            var here = Room != null ? Room.Architects : Block?.Architects;
            if (here == null)
            {
                return;
            }
            var witness = here.Where(a => a != null && a.IsAlive && !party.Contains(a) && a.Race?.Name == "isofractal"
                                          && a.UnconsciousCycles == 0 && a.BlindCycles == 0).OrderBy(a => a.ID).FirstOrDefault();
            if (witness == null)
            {
                return;
            }
            bool isofractalPlace = Location?.PrimaryRace?.Name == "isofractal" || Structure?.Type == "garrison";
            if (!isofractalPlace)
            {
                return;
            }
            if (!IsofractalThief)
            {
                AnnounceToParty(Loc.S("architect.sees_take_what_isn_t_theirs", ("witness", witness.ReferredToNames[0]), ("name", ReferredToNames[0])), Color.Red, new EntityList<Entity>() { witness, this });
            }
            IsofractalThief = true;
            witness.SetOpinion(ArchitectILookLike, -247, "anger");
            if (witness.Task != "killtarget")
            {
                witness.Task = "killtarget";
                witness.TargetArchitect = this;
                witness.CyclesLeftInTask = 1000;
            }
        }

        public void Shock(Object shocker)
        {
            AnnounceToParty(Loc.S("architect.is_zapped_with_overwhelming_pain_by", ("name", ReferredToNames[0]), ("shocker", shocker.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { this, shocker });

            this.Pain += 200;
            this.Energy /= 3;
            this.Bleeding += 5;
            this.AddFire(15);
            this.DestabilizedCycles += 1000;
            this.InflictBlind(200, Loc.En("architect.the_shock_from", ("shocker", shocker.ReferredToNames[0])));

            if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(this))
            {
                Game1.Flash(Color.White, true, true);
            }
        }

        public void MoveThroughDoor(string doorId)
        {
            Door door = Room?.Objects.OfType<Door>().FirstOrDefault(d => d.ID.ToString() == doorId) ??
                        Block?.Objects.OfType<Door>().FirstOrDefault(d => d.ID.ToString() == doorId);

            if (door == null)
            {
                AnnounceToParty(Loc.S("architect.couldn_t_find_anything_like_that", ("name", ReferredToNames[0])), Color.Yellow, new EntityList<Entity> { this });
                return;
            }

            if (door.Reinforced)
            {
                AnnounceToParty(Loc.S("architect.bashes_the_reinforced_door", ("name", ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity> { this });
                Game1.SFX.Add(Game1.Craft);

                door.Integrity -= 15;
                CooldownCycles += (int)(Math.Round(50 / Speed)); // 20 base + 30 for bashing

                if (door.Integrity < 0)
                {
                    door.Integrity = 50;
                    door.Reinforced = false;
                    AnnounceToParty(Loc.S("architect.the_reinforced_door_is_broken_down"), Color.Red, new EntityList<Entity> { this });

                    // Break opposing door
                    if (door.DestinationRoom != null)
                    {
                        string opposingDirection = GetOpposingDirection(door.Direction);
                        var pairedDoor = door.DestinationRoom.Objects
                            .OfType<Door>()
                            .FirstOrDefault(d => d.Direction == opposingDirection && d.DestinationRoom == Room);

                        if (pairedDoor != null)
                        {
                            pairedDoor.Reinforced = false;
                            pairedDoor.Integrity = 50;
                            AnnounceToParty(Loc.S("architect.is_also_no_longer_reinforced", ("paired_door", pairedDoor.ReferredToNames[0])), Color.Orange, new EntityList<Entity> { this });
                        }
                    }
                }
            }
            else
            {
                // Delegate the rest to the core enter logic
                Enter(door, false);
            }
        }


    }
}
