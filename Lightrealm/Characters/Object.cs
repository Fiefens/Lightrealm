using Microsoft.VisualBasic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Security.AccessControl;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Xml;

namespace Lightrealm
{
    [Serializable]
    public class Object : Entity
    {
        [System.Runtime.Serialization.OptionalField] public Realms.RgbaTexture CustomTexture;

        public string Type { get; set; }

        public EntityList<Material> Materials { get; set; } = new EntityList<Material>();

        public bool IsConstructBolt = false;
        public bool IsImbuementBolt = false;   // fired by a "fire a bolt" imbuement
        public bool Relevant = false;

        public string Description { get; set; } = "???";
        [System.Runtime.Serialization.OptionalField] public List<string> Provenance;
        [System.Runtime.Serialization.OptionalField] public int StolenFromId;
        public void AddProvenance(string line)
        {
            Provenance ??= new List<string>();
            if (Provenance.Count == 0 || Provenance[Provenance.Count - 1] != line)
            {
                Provenance.Add(line);
            }
            if (Provenance.Count > 8)
            {
                Provenance.RemoveAt(1); // (keep where it came from, and the latest)
            }
        }

        public bool IsContainer { get; set; }

        public bool OopsIDroppedIt { get; set; } = false;

        public bool IsTwoHanded { get; set; } = false;
        public bool IsLight { get; set; } = false;

        public string AmuletGift = "";

        public Location ConsoleDropLocation = null;

        public Quest QuestConsoleUsedFor = null;

        public Letter LetterContent { get; set; } = null;
        public int SpawnRoomID { get; set; } = 0;
        public int MapToLocationID { get; set; } = 0;

        public List<string> GetMaterialNames()
        {
            if (Materials == null)
            {
                return new List<string>(); // Return an empty list if Materials is null
            }

            return Materials.Select(material => material?.Name).Where(name => name != null).ToList();
        }

        public Architect LastToggler = null;

        public override void Delete()
        {
            // Path of Void
            if (Type == "void" && !PathVoid.Closing)
            {
                PathVoid.Rescue(this);
                return;
            }
            foreach(Object o in ContainedObjects)
            {
                o.Delete();
            }

            Game1.GameWorld.EntityLedger.Remove(ID);
            Game1.AnnouncementEntitiesToDeleteThisCycle.Add(ID);
        }

        public bool ClothingVisible = true;

        public bool Burnt { get; set; }

        public static void UpgradeTool(Object o)
        {
            if (o != null && o.Type == "pike")
            {
                o.IsTwoHanded = true;
                return;
            }
            if (o == null || !(o.Type == "pickaxe" || o.Type == "shovel" || o.Type == "scythe"))
            {
                return;
            }
            o.IsWeapon = true;
            if (o.Type == "scythe")
            {
                o.IsTwoHanded = true;
            }
        }

        public bool IsPlainClothing => IsWearable && Type != "amulet" && string.IsNullOrEmpty(Name) && Significance == 0
            && string.IsNullOrEmpty(AmuletGift) && ContainedObjects.Count == 0 && HookedObjective == null && IAmAFinalPointerThatFollowsAfterThisObjective == null;


        public double Rotation = Game1.GameWorld.rnd.NextDouble() * 2 * Math.PI;
        public int Distance;

        public bool SpecialLooted;

        public string StoredInvocation = null;

        public bool ConsoleOn = false;
        [System.Runtime.Serialization.OptionalField] public string DevicePurpose;
        [System.Runtime.Serialization.OptionalField] public string DeviceNetwork;
        [System.Runtime.Serialization.OptionalField] public bool ConsoleBroken;
        [System.Runtime.Serialization.OptionalField] public string RepairPart;

        public EntityList<Object> ContainedObjects { get; set; } = new EntityList<Object>();

        public bool IfTrueUseInIfFalseUseOn { get; set; } = false;
        public double LatestUpdateCycle { get; set; } = 0;
        public List<string> Tags { get; set; } = new List<string>();
        public string DyedColor { get; set; } = "none";
        public bool IsMagical { get; set; } = false;
        public int YLevelInFeet { get; set; } = 0;
        public int YVelocity { get; set; } = 0;
        public double Weight { get; set; } = 0;
        public int WeaponMaximumRange { get; set; } = 0;
        public bool RealityAugmented { get; set; } = false;

        public Structure TemporaryStructureStorage { get; set; } = null;

        public EntityList<Architect> AwareArchitects = new EntityList<Architect>();
        [System.Runtime.Serialization.OptionalField] public bool Fixture;
        public bool ForPlayers;

        public EntityList<Entity> CarvedSymbols = new EntityList<Entity>();
        public string Symbols = "";

        public void UpdateCarvedSymbols()
        {
            Symbols = Game1.FormatAndList(CarvedSymbols.Select(s => s.ReferredToNames[0]).ToList());
        }

        public Structure Structure => Room?.Structure;
        public bool Polished = false;
        public bool Cleaned = false;
        public Block Block;
        public Room Room;



        public void PlaySound()
        {
            if (Materials[0].Type == "cloth")
            {
                Game1.SFX.Add(Game1.Cloth);
            }
            else if (Materials[0].Type == "fiber")
            {
                Game1.SFX.Add(Game1.Cloth);
            }
            else if (Materials[0].Type == "gemstone")
            {
                Game1.SFX.Add(Game1.LightMetalOrGlass);
            }
            else if (Materials[0].Type == "glass")
            {
                Game1.SFX.Add(Game1.LightMetalOrGlass);
            }
            else if (Materials[0].Type == "ice")
            {
                Game1.SFX.Add(Game1.Metal);
            }
            else if (Materials[0].Type == "organic")
            {
                Game1.SFX.Add(Game1.Leather);
            }
            else if (Materials[0].Type == "metal")
            {
                Game1.SFX.Add(Game1.Metal);
            }
            else if (Materials[0].Type == "metaphysic")
            {
                Game1.SFX.Add(Game1.Leather);
            }
            else if (Materials[0].Type == "sand")
            {
                Game1.SFX.Add(Game1.Leather);
            }
            else if (Materials[0].Type == "stone")
            {
                Game1.SFX.Add(Game1.OpenInv);
            }
            else if (Materials[0].Type == "wood")
            {
                Game1.SFX.Add(Game1.Leather);
            }
            else if (Materials[0].Name == "vitalium")
            {
                Game1.SFX.Add(Game1.Money);
            }
            else
            {
                Game1.SFX.Add(Game1.Cloth);
            }
        }



        public int HeatInCelsius { get; set; } = 20;
        public bool IsConsumable { get; set; } = false;

        public List<Imbuement> Imbuements { get; set; } = new List<Imbuement>();
        [System.Runtime.Serialization.OptionalField] public int ImbueLeftFrom;
        [System.Runtime.Serialization.OptionalField] public int ImbueLeftAtEdits;

        public bool IsWearable { get; set; }
        public string Rarity { get; set; }
        public int Exposure { get; set; } = 0;
        public bool IsBodyPart { get; set; } = false;
        public bool MajorArteryIsSevered { get; set; } = false;
        public Entity AirborneTarget;
        public int AirbornePower { get; set; } = 0;
        public int AirborneCyclesToHitTarget { get; set; } = 0;
        public Architect Thrower;
        public Entity Creator;

        public int FireSeconds { get; set; } = 0;
        public int WetCycles { get; set; } = 0;
        public int DestabilizedCycles { get; set; } = 0;
        public int FractalCycles { get; set; } = 0;
        public (Location, District, Block, Structure, Room) RematerializeLocation;


        public int PlantCycles { get; set; } = 0;

        public List<(string, int)> CoverageValues { get; set; } = new List<(string, int)>();
        public int Coverage { get; set; } = 0;
        public string CoverageName { get; set; } = "";

        public bool IsWeapon { get; set; } = false;
        public string DamageType { get; set; } = "bashing";
        public bool ProjectileAerodynamic { get; set; } = false;
        public int Strength { get; set; } = 1;
        public Composition CompositionContent;
        public Entity SpecialKnowledge;
        public bool IsGeneralGood { get; set; } = false;
        public Entity Owner;

        public bool Dissipating { get; set; } = false;
        public int Integrity { get; set; } = 100;
        [System.Runtime.Serialization.OptionalField] public int PhylacteryOf;
        public bool CanRestoreIntegrity => PhylacteryOf == 0;
        [System.Runtime.Serialization.OptionalField] public int ItemLevel;
        [System.Runtime.Serialization.OptionalField] public int BlessedById;
        [System.Runtime.Serialization.OptionalField] public string BlessedByName;
        // Path of Forge "temper": +5% damage until this cycle
        [System.Runtime.Serialization.OptionalField] public double TemperUntilCycle;
        public int VeiledById;
        public int VoidOwnerId;
        // Path of Void: the cycle the void closes at (0 = permanent, The Deep)
        public double VoidExpiresCycle;
        public bool VoidEjected;
        public bool IsWritable { get; set; } = false;

        public virtual int Value()
        {
            if (Materials.Count() == 0)
            {
                return 0;
            }


            if (this.Type == "fragment" && Materials[0].Name == "vitalium")
            {
                return 10;
            }
            if (this.Type == "prism" && Materials[0].Name == "vitalium")
            {
                return 500;
            }
            // a spell tome is for reading: shelves refill, so it can't be a living
            if (Tomes.Is(this))
            {
                return 200;
            }
            // a banner is a trophy, not a fortune
            if (this.Type == "banner")
            {
                return Math.Min(Name != null && Name.StartsWith(Loc.En("division.standard_of")) ? 120 : 60, 10 + (int)Math.Round(Materials.Average(m => m.Rarity) * 25));
            }

            if (this.Type == "log" || this.Type == "stone" || this.Type == "ore" || this.Type == "pile" || this.Type == "bunch" || this.Type == "block")
            {
                return 1;
            }

            double totalRarity = 0;
            foreach (Material m in Materials)
            {
                totalRarity += m.Rarity;
            }

            double averageMaterialRarity = (double)totalRarity / Materials.Count();
            int value = (int)Math.Round(((averageMaterialRarity * (Weight/2)) + (5 * (averageMaterialRarity + 1))));

            if (Polished)
            {
                value = (int)Math.Round(value * 1.2);
            }
            if (Cleaned)
            {
                value = (int)Math.Round(value * 1.1);
            }

            value += ContainedObjects.Sum(o => o.Value());

            return value;
        }

        public virtual int FindObjectGenericStrength()
        {
            List<string> MaterialStrings = new List<string>();
            foreach (Material m in Materials)
            {
                MaterialStrings.Add(m.Type);
            }

            int BasePower = 0;

            if (MaterialStrings.Contains("metal"))
            {
                BasePower = 5;
            }
            else if (MaterialStrings.Contains("gemstone"))
            {
                BasePower = 4;
            }
            else if (MaterialStrings.Contains("stone"))
            {
                BasePower = 3;
            }
            else if (MaterialStrings.Contains("glass"))
            {
                BasePower = 3;
            }
            else if (MaterialStrings.Contains("wood"))
            {
                BasePower = 2;
            }
            else if (MaterialStrings.Contains("cloth"))
            {
                BasePower = 1;
            }
            else
            {
                BasePower = 3;
            }

            return BasePower + Materials.Max(m => m.Toughness);
        }

        public TextStorage UpdateExposure(int IncreaseDecrease)
        {
            int InitialExposure = Exposure;
            Exposure = Math.Max(0, Exposure + IncreaseDecrease); // Ensure exposure doesn't go below 0

            // Related body-part logic
            if (Owner != null && ((Architect)Owner).BodyParts != null)
            {
                if (Type == "left arm")
                {
                    var leftHand = ((Architect)Owner).FindBodyPart("left hand");
                    if (leftHand != null)
                    {
                        leftHand.Exposure = Math.Max(0, leftHand.Exposure + (int)(IncreaseDecrease * 0.5));
                    }
                }
                else if (Type == "right arm")
                {
                    var rightHand = ((Architect)Owner).FindBodyPart("right hand");
                    if (rightHand != null)
                    {
                        rightHand.Exposure = Math.Max(0, rightHand.Exposure + (int)(IncreaseDecrease * 0.5));
                    }
                }
                else if (Type == "left leg")
                {
                    var leftFoot = ((Architect)Owner).FindBodyPart("left foot");
                    if (leftFoot != null)
                    {
                        leftFoot.Exposure = Math.Max(0, leftFoot.Exposure + (int)(IncreaseDecrease * 0.5));
                    }
                }
                else if (Type == "right leg")
                {
                    var rightFoot = ((Architect)Owner).FindBodyPart("right foot");
                    if (rightFoot != null)
                    {
                        rightFoot.Exposure = Math.Max(0, rightFoot.Exposure + (int)(IncreaseDecrease * 0.5));
                    }
                }
                // Inverse relationships
                else if (Type == "left hand")
                {
                    var leftArm = ((Architect)Owner).FindBodyPart("left arm");
                    if (leftArm != null)
                    {
                        leftArm.Exposure = Math.Max(0, leftArm.Exposure + (int)(IncreaseDecrease * 2));
                    }
                }
                else if (Type == "right hand")
                {
                    var rightArm = ((Architect)Owner).FindBodyPart("right arm");
                    if (rightArm != null)
                    {
                        rightArm.Exposure = Math.Max(0, rightArm.Exposure + (int)(IncreaseDecrease * 2));
                    }
                }
                else if (Type == "left foot")
                {
                    var leftLeg = ((Architect)Owner).FindBodyPart("left leg");
                    if (leftLeg != null)
                    {
                        leftLeg.Exposure = Math.Max(0, leftLeg.Exposure + (int)(IncreaseDecrease * 2));
                    }
                }
                else if (Type == "right foot")
                {
                    var rightLeg = ((Architect)Owner).FindBodyPart("right leg");
                    if (rightLeg != null)
                    {
                        rightLeg.Exposure = Math.Max(0, rightLeg.Exposure + (int)(IncreaseDecrease * 2));
                    }
                }
            }

            if (Exposure > 50)
            {
                ((Architect)Creator).CompanionMessage("repositionorretract", this.Type);
            }

            if (Exposure > 50 && InitialExposure <= 50)
            {
                return new TextStorage(Loc.S("object.is_very_exposed", ("name", ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { this });
            }
            else
            {
                return null;
            }
        }

        public void AnnounceToParty(LocString announcement, Color color, EntityList<Entity> Entities)
        {
            foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
            {
                if ((a.Room != null && a.Room.Objects.Contains(this)) || (a.Room == null && a.Block.Objects.Contains(this)))
                {
                    var was = LogSight.Source; LogSight.Source = this;   // multiplayer: seen where this is (LogSight)
                    try { Game1.MakeObservation(announcement, color, Entities); } finally { LogSight.Source = was; }
                    break;
                }
            }
        }

        public virtual List<TextStorage> TakeDamageFromObject(Object o, double Power,  /*only used for announcements*/   Architect MeleeAttacker, string DescriptiveVerb)
        {
            List<TextStorage> Announcements = new List<TextStorage>();

            if (IsBodyPart)
            {
                UpdateExposure(-(15 * ((Architect)Owner).Dexterity));
                if (MeleeAttacker != null && MeleeAttacker.FinaleReady)
                {
                    Power *= 1.15; // Finale: the readied strike hits 15% harder
                }
                FightLog.Hit((Architect)Owner, this, MeleeAttacker ?? o?.Thrower);
                PathSuggest.Landed(MeleeAttacker ?? o?.Thrower, MeleeAttacker == null && o?.Thrower != null, (Architect)Owner, Power);   // path suggestions
                ((Architect)Owner).NoteBlowBy(MeleeAttacker ?? o?.Thrower);   // energy flux: the last one to land a blow
                Quests.QuestRuntime.Struck(MeleeAttacker ?? o?.Thrower, (Architect)Owner);   // journey duels: who struck the champion
                Surrender.YielderStrikes(MeleeAttacker ?? o?.Thrower, (Architect)Owner);   // (throws too) one who yielded, striking: terms broken
                Power *= PathLore.TakenPowerMult(Owner as Architect, MeleeAttacker, o);   // Path of Lore: The Guardian, constructs hit 15% softer


                // Base damage values
                double basePain = 20;
                double baseIntegrityLoss = 20;
                double baseBleeding = 2;
                double baseEnergyLoss = 10;

                // Get modifiers from Game1
                var (painModifier, integrityModifier, bleedingModifier, energyLossModifier) = Game1.GetModifiers(o.DamageType);

                // Proficiency factor
                double PowerFactor = 1 + (Power * 0.05);
                double weaponFactor = 1 + (o.FindObjectGenericStrength() * 0.05);
                double targetFocusMod = ((Architect)Owner).PainTakenMultiplier;   // focus: 10% less pain per point, floor 10%

                // Calculate damage outcomes
                int Pain = (int)(basePain * painModifier * PowerFactor * weaponFactor * targetFocusMod);
                int IntegrityDamage = (int)(baseIntegrityLoss * integrityModifier * weaponFactor * PowerFactor);
                int Bleeding = (int)(baseBleeding * bleedingModifier * PowerFactor * weaponFactor);
                int EnergyLoss = (int)(baseEnergyLoss * energyLossModifier * PowerFactor * weaponFactor);



                if (o.IsConstructBolt || o.IsImbuementBolt || o.Type == "star")
                {
                    Pain /= 2;
                    IntegrityDamage /= 2;
                    Bleeding /= 2;
                    EnergyLoss /= 2;
                }

                //heat damage
                if (o.HeatInCelsius > 50)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.the_weapon_sears", ("name", o.ReferredToNames[0])), Color.OrangeRed, new EntityList<Entity>(){}));
                    EnergyLoss += 8;
                }


                string EnsureThePrefix(string phrase)
                {
                    if (string.IsNullOrWhiteSpace(phrase))
                    {
                        return phrase;
                    }

                    // Trim and check if it starts with "the" (case-insensitive)
                    string trimmedPhrase = phrase.Trim();
                    if (trimmedPhrase.StartsWith("the ", StringComparison.OrdinalIgnoreCase))
                    {
                        return trimmedPhrase;
                    }

                    return "The " + trimmedPhrase;
                }

                if (Game1.GameWorld.rnd.Next(100) < Coverage && !Tutorial.Active)
                {
                    // Roll again to determine full deflection or partial reduction
                    int deflectRoll = Game1.GameWorld.rnd.Next(100);

                    if (deflectRoll < 20)
                    {
                        // Fully deflected
                        Announcements.Add(new TextStorage(Loc.S("object.is_fully_deflected_by", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0])), ("coverage_name", CoverageName)), Color.Green, new EntityList<Entity>() { o }));
                        return Announcements;
                    }
                    else
                    {
                        // Half damage applied
                        Pain /= 2;
                        IntegrityDamage /= 2;
                        Bleeding /= 2;
                        EnergyLoss /= 2;

                        Announcements.Add(new TextStorage(Loc.S("object.s_strike_is_stifled_by", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0])), ("coverage_name", CoverageName)), Color.Green, new EntityList<Entity>() { o }));
                    }
                }

                if (Owner != null && Owner is Architect a && IsBodyPart && !Tutorial.Active)
                {
                    if (Game1.GameWorld.rnd.Next(100) < Math.Min(50, a.BarrierStacks * 10))
                    {
                        Announcements.Add(new TextStorage(Loc.S("object.is_blocked_by_a_barrier_stack", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0]))), Color.LimeGreen, new EntityList<Entity>() { o }));
                        a.BarrierStacks--;
                        return Announcements;
                    }

                    int armorDamage = Game1.GameWorld.rnd.Next(3, Math.Max((int)Math.Round(Power), 1) + 4);
                    if (Game1.GameWorld.rnd.Next(100) < a.NaturalArmor)
                    {
                        Announcements.Add(new TextStorage(Loc.S("object.breaks_through_s_natural_armor", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0])), ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { o, a }));
                        a.NaturalArmor -= armorDamage;
                    }
                    else if (a.NaturalArmor > 0)
                    {
                        Announcements.Add(new TextStorage(Loc.S("object.damages_but_does_not_pierce_s", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0])), ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { o, a }));
                        a.NaturalArmor -= armorDamage;
                        return Announcements;
                    }
                }

                CompanionDirector.Hit(this);   // a blow on an open part is when it teaches repositioning
                Tutorial.Protect(this, ref Pain, ref IntegrityDamage, ref Bleeding, ref EnergyLoss);   // the tutorial's fight can't be lost (Tutorial/Tutorial.cs)

                // Apply damage to integrity
                IntegrityDamage = PathLore.IntegrityTaken(Owner as Architect, IntegrityDamage);   // Path of Lore: The Photonexus, 20% less
                IntegrityDamage = Pirates.HullTakes(Owner as Architect, IntegrityDamage);   // aboard a vessel: the hull takes 80%
                Integrity = Math.Max(0, Integrity - IntegrityDamage);
   // was o.Integrity (the weapon's), so body-part damage never accumulated

                if (IntegrityDamage > 0)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.damages", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0])), ("name", ReferredToNames[0])), Color.Red, new EntityList<Entity>() { o, this }));
                }

                if(IsBodyPart && Integrity <= 0)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.is_a_broken_lifeless_husk", ("name", ReferredToNames[0])), Color.Red, new EntityList<Entity>() { this }));
                }

                if (Bleeding > 5)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.pierces_multiple_membranes_causing_heavy_bleeding", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0]))), Color.Red, new EntityList<Entity>() { o }));
                }
                else if (Bleeding > 3)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.pierces_a_membrane_causing_bleeding", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0]))), Color.Red, new EntityList<Entity>() { o }));
                }
                else if (Bleeding > 1)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.draws_a_small_amount_of_blood", ("ensure_the_prefix", EnsureThePrefix(o.ReferredToNames[0]))), Color.Red, new EntityList<Entity>() {  o }));
                }


                if(((Architect)Creator).IsAlive)
                {
                    if (Pain > 20)
                    {
                        Announcements.Add(new TextStorage(Loc.S("object.yelps_very_audibly", ("creator", ((Architect)Creator).ReferredToNames[0])), Color.Red, new EntityList<Entity>() { ((Architect)Creator) }));
                    }
                    else if (Pain > 14)
                    {
                        Announcements.Add(new TextStorage(Loc.S("object.winces", ("creator", ((Architect)Creator).ReferredToNames[0])), Color.Red, new EntityList<Entity>() { ((Architect)Creator) }));
                    }
                    else if (Pain > 7)
                    {
                        Announcements.Add(new TextStorage(Loc.S("object.takes_a_breath", ("creator", ((Architect)Creator).ReferredToNames[0])), Color.Red, new EntityList<Entity>() { ((Architect)Creator) }));
                    }
                }

                ((Architect)Owner).Bleeding += Bleeding;
                ((Architect)Owner).Pain += Pain;

                bool wasStanding = ((Architect)Owner).IsAlive && ((Architect)Owner).Energy > 0;   // playtest 12-09: hacking at a corpse is no kill
                ((Architect)Owner).Energy -= EnergyLoss;
                if (((Architect)Owner).Energy <= 0 && wasStanding)
                {
                    if (MeleeAttacker != null)
                    {
                        if (DescriptiveVerb.EndsWith("e"))
                        {
                            ((Architect)Owner).DeathCause = "was " + DescriptiveVerb + (Loc.En("object.d_to_death_by") + " ") + MeleeAttacker.Name;
                        }
                        else
                        {
                            ((Architect)Owner).DeathCause = "was " + DescriptiveVerb + (Loc.En("object.ed_to_death_by") + " ") + MeleeAttacker.Name;
                        }
                    }
                    else if (o.Thrower != null)
                    {
                        ((Architect)Owner).DeathCause = (Loc.En("object.was_brought_down_by_a") + " ") + o.Type + (" " + Loc.En("object.thrown_by") + " ") + o.Thrower.Name;
                    }
                    else if (!string.IsNullOrEmpty(DescriptiveVerb))
                    {
                        if (DescriptiveVerb.EndsWith("e"))
                        {
                            ((Architect)Owner).DeathCause = "was " + DescriptiveVerb + Loc.En("object.d_to_death");
                        }
                        else
                        {
                            ((Architect)Owner).DeathCause = "was " + DescriptiveVerb + Loc.En("object.ed_to_death");
                        }
                    }
                    else
                    {
                        ((Architect)Owner).DeathCause = Loc.En("object.died_mysteriously");
                    }



                    // (the "onkill" quip moved to the real death in Architect: a hit to 0 isn't always a death)
                }
                


                // Finale (reworked, planning doc)
                if (((Architect)Owner).Energy < 1 && MeleeAttacker != null && MeleeAttacker.FinaleReady)
                {
                    Announcements.Add(new TextStorage(Loc.S("object.radiates_energy_in_a_grand_finale", ("owner", ((Architect)Owner).ReferredToNames[0])), Color.Green, new EntityList<Entity>() { ((Architect)Owner) }));
                    if (MeleeAttacker.LastStrikeXpType != null && MeleeAttacker.LastStrikeXp > 0)
                    {
                        MeleeAttacker.ChangeXP(MeleeAttacker.LastStrikeXpType, MeleeAttacker.LastStrikeXp * 11);
                    }
                }

                if(MeleeAttacker != null)
                {
                    MeleeAttacker.FinaleReady = false;
                }
            }
            else
            {
                // Calculate toughness for both the throwing object and the target
                int throwingObjectToughness = o.Materials.Max(material => material.Toughness) / 2 + 5;
                int targetToughness = this.Materials.Max(material => material.Toughness) / 2 + 5;

                // Base integrity loss calculation
                double throwingObjectIntegrityLoss = 0;
                double targetIntegrityLoss = 0;

                // Calculate weight-based factors
                double weightFactor = o.Weight / this.Weight;

                foreach (var material in o.Materials)
                {
                    double integrityLossFactor = GetMaterialIntegrityLossFactor(material.Type);
                    throwingObjectIntegrityLoss += material.Toughness * integrityLossFactor * weightFactor;
                }

                foreach (var material in this.Materials)
                {
                    double integrityLossFactor = GetMaterialIntegrityLossFactor(material.Type);
                    targetIntegrityLoss += material.Toughness * integrityLossFactor / weightFactor;
                }

                // Adjust integrity loss based on airborne power
                throwingObjectIntegrityLoss += o.AirbornePower * 0.4;
                targetIntegrityLoss += o.AirbornePower;

                // Apply general reduction
                throwingObjectIntegrityLoss *= 0.6;
                targetIntegrityLoss *= 1.0;

                // Apply projectile aerodynamic reduction
                if (o.ProjectileAerodynamic)
                {
                    throwingObjectIntegrityLoss *= 0.2;
                }

                // Ensure minimum integrity loss is 0
                throwingObjectIntegrityLoss = Math.Max(throwingObjectIntegrityLoss, 0);
                targetIntegrityLoss = Math.Max(targetIntegrityLoss, 0);

                // Round the integrity loss
                int roundedThrowingObjectIntegrityLoss = (int)Math.Round(throwingObjectIntegrityLoss);
                int roundedTargetIntegrityLoss = (int)Math.Round(targetIntegrityLoss);

                // Announce damage for throwing object
                AnnounceDamage(o, roundedThrowingObjectIntegrityLoss);

                // Announce damage for target (this)
                AnnounceDamage(this, roundedTargetIntegrityLoss);

                // Apply integrity loss
                o.Integrity -= roundedThrowingObjectIntegrityLoss;
                this.Integrity -= roundedTargetIntegrityLoss;

                // Ensure integrity doesn't go below 0
                o.Integrity = Math.Max(o.Integrity, 0);
                this.Integrity = Math.Max(this.Integrity, 0);
            }

            // Helper method to get integrity loss factor based on material type
            double GetMaterialIntegrityLossFactor(string materialType)
            {
                switch (materialType.ToLower())
                {
                    case "metal":
                        return 0.5; // half damage
                    case "cloth":
                        return 0.7; // resists
                    case "wood":
                        return 1.0; // normal
                    case "stone":
                        return 0.8; // slightly resists
                    case "glass":
                        return 10.0; // very susceptible
                    default:
                        return 1.0; // default multiplier
                }
            }

            void AnnounceDamage(Object obj, int damage)
            {
                string severity;
                if (damage < 10)
                {
                    severity = "minor";
                }
                else if (damage < 25)
                {
                    severity = "moderate";
                }
                else if (damage < 50)
                {
                    severity = "considerable";
                }
                else
                {
                    severity = "heavy";
                }

                LocString message = Loc.S("object.takes_damage", ("obj", obj.ReferredToNames[0]), ("severity", severity));
                Announcements.Add(new TextStorage(message, Color.Orange, new EntityList<Entity> { obj }));
            }


            return Announcements;
        }

        public void UpdateNames(bool IgnoreLUC, Architect Possessor, bool Loaded)
        {
            if (LatestUpdateCycle == Game1.GameWorld.Cycle && !IgnoreLUC)
            {
                return;
            }

            LatestUpdateCycle = Game1.GameWorld.Cycle;
            _referredToNames.Clear();

            if (!string.IsNullOrWhiteSpace(Name) && !Loaded)
            {
                AddReferredToName(Name);
            }

            string engravedPrefix = string.IsNullOrEmpty(Symbols) ? "" : string.Concat(Symbols, "-engraved ");
            string statueSuffix = string.IsNullOrEmpty(Symbols) ? "statue" : string.Concat((Loc.En("object.statue_of") + " "), Symbols);

            if (this is Door door && door.SourceRoom != null)
            {
                AddReferredToName(string.Concat(engravedPrefix, door.Direction, " ", Game1.FormatMaterialList(Materials), " ", Type, (" " + Loc.En("object.door_2") + " "), door.Number, ")"));
                AddReferredToName(string.Concat("door ", door.Number.ToString()));

                if (door.IsQuickestExit)
                {
                    string quickestName = string.Concat(ReferredToNames[0], " [<]");
                    ReferredToNames.Insert(0, quickestName);
                }

                AddReferredToName(ID.ToString());
                return;
            }
            else if (this.IsBodyPart)
            {
                foreach (string s in Creator.ReferredToNames)
                {
                    AddReferredToName(string.Concat(s, "'s ", Type));
                }

                AddReferredToName(ID.ToString());
                return;
            }
            else if (LetterContent != null)
            {
                AddReferredToName(Name);
                AddReferredToName(ID.ToString());
                return;
            }

            if (!string.IsNullOrEmpty(Name))
            {
                if (Type == "statue")
                {
                    AddReferredToName(string.Concat(Name, ", ", Game1.FormatMaterialList(Materials), " ", statueSuffix));
                }
                else
                {
                    AddReferredToName(string.Concat(engravedPrefix, Name, ", ", Game1.FormatMaterialList(Materials), " ", Type));
                    AddReferredToName(string.Concat(engravedPrefix, Name));
                }
            }
            else
            {
                if (Type == "statue")
                {
                    AddReferredToName(string.Concat(Game1.FormatMaterialList(Materials), " ", statueSuffix));
                    AddReferredToName(statueSuffix);
                    AddReferredToName(string.Concat("the ", Game1.FormatMaterialList(Materials), " ", statueSuffix));
                }
                else
                {
                    AddReferredToName(string.Concat(engravedPrefix, Game1.FormatMaterialList(Materials), " ", Type));
                    AddReferredToName(Type);
                    AddReferredToName(string.Concat("the ", engravedPrefix, Game1.FormatMaterialList(Materials), " ", Type));
                }
            }

            if (Game1.MostRecentPartyTurnArchitect != null && Game1.GameWorld.GamePlayerAssociation != null &&
                Game1.GameWorld.GamePlayerAssociation.ActiveParty != null &&
                (Game1.MostRecentPartyTurnArchitect.OffHeldObject == this ||
                 Game1.MostRecentPartyTurnArchitect.MainHeldObject == this ||
                 Game1.MostRecentPartyTurnArchitect.Inventory.Contains(this)))
            {
                List<string> newItems = new List<string>();

                foreach (string s in ReferredToNames)
                {
                    newItems.Add(string.Concat("my ", engravedPrefix, s));
                }

                foreach (string newItem in newItems)
                {
                    AddReferredToName(newItem);
                }
            }

            if (this.Type == "exit door")
            {
                string quickestName = string.Concat(ReferredToNames[0], " [<]");
                ReferredToNames.Insert(0, quickestName);
            }
            else if (Type == "shadow fountain" && ReferredToNames.Contains("shadow fountain"))
            {
                ReferredToNames.Remove("shadow fountain");
            }

            if (AirborneTarget != null)
            {
                List<string> newNames = new List<string>();
                foreach (string s in ReferredToNames)
                {
                    newNames.Add(string.Concat((Loc.En("object.airborne") + " "), s));
                }
                _referredToNames.Clear();
                foreach (string newName in newNames)
                {
                    AddReferredToName(newName);
                }
            }
            foreach (Object o in ContainedObjects)
            {
                o.UpdateNames(true, Possessor, Loaded);
            }

            if (Game1.SplitMode)
            {
                if (ReferredToNames.Count > 0)
                {
                    string firstName = ReferredToNames[0];
                    _referredToNames.Clear();
                    AddReferredToName(string.Concat(firstName, " (", ID.ToString(), ")"));
                    AddReferredToName(firstName);
                }
            }

            if (Possessor != null)
            {
                var referredToNamesCopy = new List<string>(ReferredToNames);

                foreach (string s in referredToNamesCopy)
                {
                    if (s.StartsWith("the "))
                    {
                        continue;
                    }

                    string prefix = Possessor.ReferredToNames[0];
                    if (prefix.EndsWith("s"))
                    {
                        AddReferredToName(string.Concat(prefix, "' ", s));
                    }
                    else
                    {
                        AddReferredToName(string.Concat(prefix, "'s ", s));
                    }
                }
            }

            // burnt (Fire.cs)
            if (Burnt && !(this is Door) && !IsBodyPart)
            {
                string Burn(string n) => n.StartsWith("the ") ? (Loc.En("object.the_burnt") + " ") + n.Substring(4) : n.StartsWith("my ") ? (Loc.En("object.my_burnt") + " ") + n.Substring(3) : (Loc.En("object.burnt") + " ") + n;
                var burnt = _referredToNames.Where(n => !string.IsNullOrEmpty(n) && !n.StartsWith((Loc.En("object.burnt") + " ")) && !n.Contains((Loc.En("object.burnt") + " "))).Select(Burn).ToList();
                _referredToNames.InsertRange(0, burnt);
            }

            _referredToNames = _referredToNames.Distinct().ToList();

            for (int i = ReferredToNames.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrEmpty(ReferredToNames[i]))
                {
                    ReferredToNames.RemoveAt(i);
                }
            }

            AddReferredToName(ID.ToString());
        }





        public void UpdateSelfActionsAndSuch(Architect Possessor, bool PossessorNearArch)
        {
            if (Type == "void")
            {
                PathVoid.ObjectTick(this);
                return;
            } // a hole in the world: no heat, fire or wear
            // heated things cool back towards room temperature, 3 degrees a second
            if (HeatInCelsius > 20 && FireSeconds <= 0 && ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0)
            {
                HeatInCelsius = Math.Max(20, HeatInCelsius - 3);
            }

            //gravity

            if (YLevelInFeet > 0)
            {
                YVelocity += Math.Min(0, YLevelInFeet - 300);
                YLevelInFeet = Math.Min(0, YLevelInFeet - 300);

                if (YLevelInFeet == 0)
                {
                    Integrity = Integrity - YVelocity;

                    if (Game1.LoadedArchitects[Game1.ArchitectIndex].Structure == this.Structure || Game1.LoadedArchitects[Game1.ArchitectIndex].Block == Block)
                    {
                        if (Integrity > 0)
                        {
                            Game1.MakeObservation(Loc.S("object.vibrates_intensely", ("name", ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { this });
                        }
                        else
                        {
                            Game1.MakeObservation(Loc.S("object.vibrates_intensely", ("name", ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { this });
                        }
                    }
                }
            }

            //burn

            if (FireSeconds > 0 && ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 10 == 0)
            {
                Integrity -= FireSeconds;
                FireSeconds--;
            }


            //plants

            if (PlantCycles > 0)
            {
                PlantCycles--;
            }

            //rope traps

            if (this.Type == "rope trap")
            {
                if (this.Room != null || this.Block != null)
                {
                    EntityList<Architect> ArchRelevant = this.Room != null ? Room.Architects : Block.Architects;
                    List<Architect> unawareArchitects = ArchRelevant.Where(a => !AwareArchitects.Contains(a) && (!ForPlayers || Traps.IsPlayer(a))).ToList();

                    if (unawareArchitects.Any())
                    {
                        if (Room != null)
                        {
                            Room.ObjectsToRemove.Add(this);
                            Room.ObjectsToAdd.Add(new Object(null, "bunch", this.Materials, null));
                        }
                        else
                        {
                            Block.ObjectsToRemove.Add(this);
                            Block.ObjectsToAdd.Add(new Object(null, "bunch", this.Materials, null));
                        }

                        Architect triggeringArchitect = unawareArchitects.First();
                        triggeringArchitect.AnnounceToParty(Loc.S("object.triggers_a_rope_trap", ("triggering_architect", triggeringArchitect.ReferredToNames[0])), Color.Red, new EntityList<Entity>(ArchRelevant));

                        foreach (Architect a in unawareArchitects)
                        {
                            if (a.ImmuneToRopeTrapCycles == 0)
                            {
                                a.ImmuneToRopeTrapCycles += 30;
                                a.DestabilizedCycles += 200;
                                a.AnnounceToParty(Loc.S("object.is_destabilized", ("name", a.ReferredToNames[0])), Color.Red, new EntityList<Entity>(ArchRelevant));

                                if (Game1.GameWorld.rnd.Next(4) == 1)
                                {
                                    a.Bound = true;
                                    a.AnnounceToParty(Loc.S("object.was_bound", ("name", a.ReferredToNames[0])), Color.Red, new EntityList<Entity>(ArchRelevant));
                                }
                                else
                                {
                                    a.AnnounceToParty(Loc.S("object.managed_to_escape", ("name", a.ReferredToNames[0])), Color.Red, new EntityList<Entity>(ArchRelevant));
                                }
                            }
                        }
                    }
                }
            }

            // the other trap kinds (Traps.cs)
            if (Traps.IsTrap(this) && this.Type != "rope trap")
            {
                Traps.Update(this);
            }

            if (PossessorNearArch)
            {
                UpdateNames(false, Possessor, true);
            }
        }

        public Object(string name, string type, EntityList<Material> materials, bool InOrOn, bool isContainer, Composition content, Entity creator, double weight, bool isGeneralGood, Block b, Structure s, Room r, bool IsWearable)
        {
            Weight = weight;
            Type = type;
            Materials = materials;
            IfTrueUseInIfFalseUseOn = InOrOn;
            IsContainer = isContainer;
            IsGeneralGood = isGeneralGood;
            Creator = creator;

            Distance = Game1.FurnitureItems.Contains(type) ? Game1.GameWorld.rnd.Next(400, 500) : Game1.GameWorld.rnd.Next(200, 400);

            if (type == "console")
            {
                ConsoleOn = Game1.GameWorld.rnd.Next(2) == 0;
            }

            if(name != null && Game1.GameWorld != null)
            {
                Game1.GameWorld.SubjectsToWriteAbout.Add(this);
            }



            Block = b;
            Room = r;

            Name = name;

            if(Name != null)
            {
                Game1.GameWorld.AllArtifacts.Add(this);
            }

            if (IsContainer)
            {
                ContainedObjects = new EntityList<Object>();
            }

            ApplyImbuements(0);
            UpdateNames(true, null, Game1.LoadedArchitects.Count > 0);
        }

        public Object(string name, string type, EntityList<Material> materials, Entity creator)
        {
            Name = name;
            Type = type;
            Materials = materials;
            Creator = creator;

            Distance = Game1.FurnitureItems.Contains(type) ? Game1.GameWorld.rnd.Next(300, 450) : Game1.GameWorld.rnd.Next(100, 300);

            if (Name != null)
            {
                Game1.GameWorld.AllArtifacts.Add(this);
                Game1.GameWorld.SubjectsToWriteAbout.Add(this);
            }


            // Default values for common properties
            IfTrueUseInIfFalseUseOn = false;
            IsContainer = false;
            IsGeneralGood = false;
            IsWritable = false;
            IsWeapon = false;

            // Determine properties based on Type
            switch (Type.ToLower())
            {
                // Basic resource types
                case "bar":
                    Weight = 1000; // e.g., in grams
                    IsGeneralGood = true;
                    Description = Loc.En("object.an_ingot_used_to_efficiently_store");
                    break;
                case "star":
                    Weight = 10000; // e.g., in grams
                    Description = Loc.En("object.a_bright_concentration_of_energy_it");
                    break;
                case "fragment":
                    Weight = 1;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_shard_of_m");
                    IsConsumable = true;
                    break;
                case "prism":
                    Weight = 50;
                    Description = Loc.En("object.a_large_shard_of_m");
                    break;
                case "log":
                    Weight = 3000;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_long_cylinderical_piece_of_m");
                    break;
                case "stone":
                    Weight = 3000;
                    Description = Loc.En("object.a_hand_sized_chunk_of_m");
                    break;
                case "ore":
                    Weight = 3000;
                    Description = Loc.En("object.a_hand_sized_chunk_of_m");
                    break;
                case "pile":
                    Weight = 3000;
                    Description = Loc.En("object.a_pile_of_m");
                    break;
                case "raft":
                    Weight = 10000;
                    Description = Loc.En("object.a_raft_made_of_m_that");
                    break;
                case "bunch":
                    Weight = 300;
                    Description = Loc.En("object.a_bunch_of_m");
                    break;
                case "roll":
                    Weight = 300;
                    Description = Loc.En("object.a_roll_of_cloth_made_of");
                    IsGeneralGood = true;
                    break;


                //writables, make sure you implement content afterward if using this!!!
                case "scroll":
                    IsWritable = true;
                    CompositionContent = null;
                    IsGeneralGood = true;
                    Weight = 100; // example weight in grams
                    Description = Loc.En("object.a_sheet_attached_to_a_roller");
                    break;
                case "skill scroll":
                    Weight = 100; // example weight in grams
                    Description = Loc.En("object.a_sheet_attached_to_a_roller_2");
                    break;
                case "map":
                    Weight = 60;
                    Description = Loc.En("object.a_creased_hand_inked_map_a");
                    break;
                case "book":
                    IsWritable = true;
                    CompositionContent = null;
                    Description = Loc.En("object.a_bound_collection_of_sheets");
                    Weight = 500; // example weight
                    break;
                case "sheet":
                    IsWritable = true;
                    CompositionContent = null;
                    Description = Loc.En("object.a_sheet_of_m");
                    Weight = 50; // example weight
                    break;
                case "wax tablet":
                    IsWritable = true;
                    CompositionContent = null;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_tablet_on_which_can_be");
                    Weight = 300; // example weight
                    break;


                case "jar":
                    Weight = 200;
                    IsGeneralGood = true;
                    IsContainer = true;
                    Description = Loc.En("object.a_small_container_made_of_m");
                    break;
                case "salt pouch":
                    Weight = 300;
                    IsGeneralGood = true;
                    IsContainer = true;
                    Description = Loc.En("object.a_small_pouch_the_inscription_shows");
                    break;
                case "bottle":
                    Weight = 200;
                    IsGeneralGood = true;
                    IsContainer = true;
                    Description = Loc.En("object.a_narrow_necked_container_made_of");
                    break;
                case "pepper pouch":
                    Weight = 150;
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_pouch_the_inscription_shows_2");
                    break;
                case "paprika pouch":
                    Weight = 150;
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_pouch_the_inscription_shows_3");
                    break;
                case "isodust pouch":
                    Weight = 150;
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_pouch_the_inscription_shows_4");
                    break;
                case "coffee crate":
                    Weight = 2000;
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_crate_the_icon_on");
                    break;
                case "tea crate":
                    Weight = 2000;
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_crate_the_icon_on_2");
                    break;
                case "small urn":
                    Weight = 1000;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_decorative_urn_made_of");
                    IsContainer = true;
                    break;
                case "big urn":
                    Weight = 1000;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_decorative_urn_made_of");
                    IsContainer = true;
                    break;
                case "small pot":
                    Weight = 1000;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_cooking_pot_made_of");
                    IsContainer = true;
                    break;
                case "big pot":
                    Weight = 1000;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_cooking_pot_made_of");
                    IsContainer = true;
                    break;
                case "small mug":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_mug_made_of_m");
                    IsContainer = true;
                    break;
                case "big mug":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_mug_made_of_m");
                    IsContainer = true;
                    break;
                case "small bowl":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_bowl_made_of_m");
                    IsContainer = true;
                    break;
                case "big bowl":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_bowl_made_of_m");
                    IsContainer = true;
                    break;
                case "small cup":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_cup_made_of_m");
                    IsContainer = true;
                    break;
                case "big cup":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_large_cup_made_of_m");
                    IsContainer = true;
                    break;
                case "candle":
                    Weight = 500;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_wax_candle_for_lighting");
                    break;
                case "brick":
                    Weight = 500;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_solid_block_made_of_m");
                    break;
                case "portion":
                    Weight = 300;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_portion_of_m");
                    break;
                case "spice":
                    Weight = 5;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_quantity_of_ground_m");
                    break;
                case "cut gem":
                    Weight = 50;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_finely_cut_m_gemstone");
                    break;
                case "dye":
                    Weight = 50;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_dye_made_from_m");
                    break;
                case "gem":
                    Weight = 50;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_raw_uncut_m_gemstone");
                    break;




                case "shortsword":
                    Weight = 1200;
                    IsGeneralGood = true;
                    IsWeapon = true;
                    DamageType = "slashing";
                    Description = Loc.En("object.a_balanced_slashing_weapon_that_causes");
                    break;
                case "knife":
                    Weight = 300;
                    IsWeapon = true;
                    IsLight = true;
                    DamageType = "slashing";
                    Description = Loc.En("object.a_versatile_tool_used_for_cutting");
                    break;
                case "dagger":
                    Weight = 150;
                    IsWeapon = true;
                    IsLight = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.an_aerodynamic_weapon_often_used_for");
                    ProjectileAerodynamic = true;
                    break;
                case "longsword":
                    Weight = 1800;
                    IsWeapon = true;
                    IsGeneralGood = true;
                    DamageType = "slashing";
                    Description = Loc.En("object.a_heavy_two_handed_slashing_weapon");
                    IsTwoHanded = true;
                    break;
                case "battle axe":
                    Weight = 1200;
                    IsGeneralGood = true;
                    IsWeapon = true;
                    DamageType = "slashing";
                    Description = Loc.En("object.a_compact_axe_that_delivers_painful");
                    break;
                case "work axe":
                    Weight = 1800;
                    IsWeapon = true;
                    IsGeneralGood = true;
                    DamageType = "slashing";
                    Description = Loc.En("object.a_heavy_two_handed_axe_typically");
                    IsTwoHanded = true;
                    break;
                case "greataxe":
                    WeaponMaximumRange = 1;
                    IsGeneralGood = true;
                    Weight = 1800;
                    IsWeapon = true;
                    DamageType = "slashing";
                    Description = Loc.En("object.an_enormous_two_handed_axe_ideal");
                    IsTwoHanded = true;
                    break;
                case "rapier":
                    Weight = 1200;
                    IsWeapon = true;
                    IsGeneralGood = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.a_precision_piercing_weapon_that_disables");
                    break;
                case "spear":
                    WeaponMaximumRange = 1;
                    Weight = 1200;
                    IsGeneralGood = true;
                    IsWeapon = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.a_long_piercing_weapon_ideal_for");
                    break;
                case "pike":
                    WeaponMaximumRange = 2;
                    Weight = 1800;
                    IsWeapon = true;
                    IsTwoHanded = true;
                    IsGeneralGood = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.a_long_range_two_handed_piercing");
                    break;
                case "pickaxe":
                    Weight = 1200;
                    IsWeapon = true;   // a tool hits as hard as a weapon of its kind
                    DamageType = "piercing";
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_useful_mining_tool_can_be");
                    break;
                case "shovel":
                    Weight = 1200;
                    IsWeapon = true;
                    DamageType = "piercing";
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_tool_used_for_digging_ideal");
                    break;
                case "scythe":
                    Weight = 1200;
                    IsGeneralGood = true;
                    IsWeapon = true;
                    IsTwoHanded = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.a_two_handed_tool_with_a");
                    break;
                case "mace":
                    Weight = 1200;
                    IsWeapon = true;
                    IsGeneralGood = true;
                    DamageType = "bashing";
                    Description = Loc.En("object.a_solid_bashing_weapon_causing_functional");
                    break;
                case "war hammer":
                    Weight = 1200;
                    IsWeapon = true;
                    IsGeneralGood = true;
                    DamageType = "bashing";
                    Description = Loc.En("object.a_bashing_weapon_that_causes_major");
                    break;
                case "staff":
                    Weight = 800;
                    IsLight = true;
                    IsWeapon = true;
                    DamageType = "bashing";
                    Description = Loc.En("object.a_long_polished_rod_suitable_for");
                    break;
                case "shield":
                    Weight = 1200;
                    IsGeneralGood = true;
                    IsWeapon = true;
                    DamageType = "bashing";
                    Description = Loc.En("object.a_defensive_tool_that_can_be");
                    break;
                case "whip":
                    Weight = 1200;
                    IsWeapon = true;
                    IsGeneralGood = true;
                    DamageType = "thrashing";
                    Description = Loc.En("object.a_flexible_weapon_that_causes_high");
                    break;
                case "scourge":
                    Weight = 1200;
                    IsGeneralGood = true;
                    IsWeapon = true;
                    DamageType = "thrashing";
                    Description = Loc.En("object.a_multi_tailed_whip_causing_extensive");
                    break;
                case "flail":
                    Weight = 1200;
                    IsWeapon = true;
                    DamageType = "thrashing";
                    Description = Loc.En("object.a_medium_spiked_ball_attached_to");
                    break;
                case "chain":
                    Weight = 1200;
                    WeaponMaximumRange = 1;
                    IsWeapon = true;
                    DamageType = "thrashing";
                    Description = Loc.En("object.a_lengthy_chain_capable_causing_extensive");
                    break;




                case "console":
                    Weight = 9999999;
                    Description = Loc.En("object.a_device_that_fell_from_the");
                    break;
                case "banner":
                    Weight = 250;
                    Description = Loc.En("object.a_cloth_banner_on_a_pole");
                    break;
                case "key":
                    Weight = 40;
                    Description = Loc.En("object.an_iron_key_it_opens_a");
                    break;
                case "rope trap":
                    Weight = 1000000;
                    Description = Loc.En("object.a_trap_made_of_rope");
                    break;
                case "caltrops":
                case "flash trap":
                case "snare pit":
                case "noise trap":
                case "gas trap":
                case "spark trap":
                    Weight = 1000000;   // set where they lie (disarm them, don't carry them)
                    Description = Traps.Describe(Type);
                    break;
                case "bolt":
                    Weight = 10;
                    IsWeapon = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.a_small_projectile_fired_from_an");
                    break;

                case "shock mine":
                    Weight = 100;
                    Description = Loc.En("object.an_explosive_device_that_protects_certain");
                    break;

                case "wave":
                    Weight = 10;
                    IsWeapon = true;
                    DamageType = "bashing";
                    Description = Loc.En("object.a_flying_wave_of_m");
                    break;
                case "spark":
                    Weight = 10;
                    IsWeapon = true;
                    DamageType = "piercing";
                    Description = Loc.En("object.a_mysterious_concentration_of_photonic_energy");
                    break;
                case "void":   // Path of Void
                    Weight = 0;
                    IsWeapon = false;
                    Description = Loc.En("object.a_hole_in_the_world_that");
                    break;
                // other amror


                case "small hat":
                    Weight = 100;
                    IsWearable = true;
                    Description = Loc.En("object.a_small_head_covering_made_of");
                    CoverageValues.Add(("head", 4)); // Smaller coverage than a large hat
                    CoverageValues.Add((Loc.En("object.left_eye"), 2));
                    CoverageValues.Add((Loc.En("object.right_eye"), 2));
                    break;

                case "large hat":
                    Weight = 200;
                    IsWearable = true;
                    Description = Loc.En("object.a_larger_head_covering_made_of");
                    CoverageValues.Add(("head", 6)); // Smaller coverage than a large hat
                    CoverageValues.Add((Loc.En("object.left_eye"), 2));
                    CoverageValues.Add((Loc.En("object.right_eye"), 2));

                    break;
                case "hood":
                    Weight = 150;
                    IsGeneralGood = true;
                    IsWearable = true;
                    Description = Loc.En("object.a_head_and_neck_covering_made");
                    CoverageValues.Add(("head", 5));
                    CoverageValues.Add(("neck", 6));
                    CoverageValues.Add((Loc.En("object.left_eye"), 8));
                    CoverageValues.Add((Loc.En("object.right_eye"), 8));
                    break;
                case "cape":
                    Weight = 150;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_long_flowing_back_garment_made");
                    CoverageValues.Add(("left shoulder", 3));
                    CoverageValues.Add(("right shoulder", 3));
                    CoverageValues.Add(("neck", 5));
                    CoverageValues.Add(("torso", 2)); // Minimal torso coverage as it's open at the front
                    break;
                case "robe":
                    Weight = 150;
                    IsGeneralGood = true;
                    IsWearable = true;
                    Description = Loc.En("object.a_long_flowing_back_garment_made");
                    CoverageValues.Add(("left shoulder", 5));
                    CoverageValues.Add(("right shoulder", 5));
                    CoverageValues.Add(("torso", 5)); // Minimal torso coverage as it's open at the front
                    CoverageValues.Add(("left leg", 3));
                    CoverageValues.Add(("right leg", 3));
                    break;
                case "amulet":
                    Weight = 50;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_wearable_ornament_made_of");
                    // Amulets do not provide coverage in the context of physical protection
                    break;
                case "flair":
                    Weight = 50;
                    IsGeneralGood = true;
                    IsWearable = true;
                    Description = Loc.En("object.a_decorative_wearable_item_made_of");
                    CoverageValues.Add(("neck", 4));
                    // Flairs, like amulets, typically do not provide coverage
                    break;
                case "left glove":
                    Weight = 200;
                    IsWearable = true;
                    Description = Loc.En("object.a_left_hand_covering_made_of");
                    CoverageValues.Add(("left hand", 8));
                    break;
                case "right glove":
                    Weight = 200;
                    IsWearable = true;
                    Description = Loc.En("object.a_left_hand_covering_made_of");
                    CoverageValues.Add(("right hand", 8));
                    break;
                case "left wristwrap":
                    Weight = 200;
                    IsWearable = true;
                    Description = Loc.En("object.a_left_wrapping_for_a_wrist");
                    CoverageValues.Add(("left arm", 2)); // Assuming wrist wraps cover a bit of the lower arm
                    break;
                case "right wristwrap":
                    Weight = 200;
                    IsWearable = true;
                    Description = Loc.En("object.a_right_wrapping_for_a_wrist");
                    CoverageValues.Add(("right arm", 2));
                    break;
                case "skirt":
                    Weight = 200;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_free_flowing_lower_body_garment");
                    CoverageValues.Add(("left leg", 4)); // Assuming wrist wraps cover a bit of the lower arm
                    CoverageValues.Add(("right leg", 4));
                    break;
                case "shortsleeve shirt":
                    Weight = 250;
                    IsGeneralGood = true;
                    IsWearable = true;
                    Description = Loc.En("object.a_shirt_with_short_sleeves_made");
                    CoverageValues.Add(("torso", 7));
                    CoverageValues.Add(("left shoulder", 4));
                    CoverageValues.Add(("right shoulder", 4));
                    break;
                case "longsleeve shirt":
                    Weight = 250;
                    IsWearable = true;
                    Description = Loc.En("object.a_shirt_with_long_sleeves_made");
                    CoverageValues.Add(("torso", 7));
                    CoverageValues.Add(("left arm", 7));
                    CoverageValues.Add(("right arm", 7));
                    break;
                case "uppershirt":
                    Weight = 250;
                    IsWearable = true;
                    Description = Loc.En("object.an_upper_body_garment_made_of");
                    CoverageValues.Add(("torso", 8));
                    break;
                case "brassiere":
                    Weight = 0;
                    IsWearable = true;
                    Description = Loc.En("object.an_undergarment_for_the_upper_body");
                    break;
                case "undergarment":
                    Weight = 0;
                    IsWearable = true;
                    Description = Loc.En("object.an_undergarment_for_the_lower_body");
                    break;
                case "straps":
                    Weight = 300;
                    IsWearable = true;
                    Description = Loc.En("object.body_straps_made_of_m");
                    CoverageValues.Add(("torso", 2));
                    break;
                case "pants":
                    Weight = 400;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_lower_body_garment_made_of");
                    CoverageValues.Add(("left leg", 9));
                    CoverageValues.Add(("right leg", 9));
                    break;
                case "shorts":
                    Weight = 400;
                    IsWearable = true;
                    Description = Loc.En("object.a_shorter_lower_body_garment_made");
                    CoverageValues.Add(("left leg", 5));
                    CoverageValues.Add(("right leg", 5));
                    break;
                case "kilt":
                    Weight = 350;
                    IsWearable = true;
                    Description = Loc.En("object.a_knee_length_skirt_made_of");
                    CoverageValues.Add(("left leg", 6)); // Assuming it covers both legs equally
                    CoverageValues.Add(("right leg", 6));
                    break;
                case "wraps":
                    Weight = 350;
                    IsWearable = true;
                    Description = Loc.En("object.body_wraps_made_of_m");
                    CoverageValues.Add(("torso", 2));
                    break;
                case "left boot":
                    Weight = 250;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_sturdy_tall_foot_covering_made");
                    CoverageValues.Add(("left foot", 9));
                    break;
                case "right boot":
                    Weight = 250;
                    IsGeneralGood = true;
                    IsWearable = true;
                    Description = Loc.En("object.a_sturdy_tall_foot_covering_made");
                    CoverageValues.Add(("right foot", 9));
                    break;
                case "left shoe":
                    Weight = 250;
                    IsWearable = true;
                    Description = Loc.En("object.a_standard_foot_covering_made_of");
                    CoverageValues.Add(("left foot", 7));
                    break;
                case "right shoe":
                    Weight = 250;
                    IsWearable = true;
                    Description = Loc.En("object.a_standard_foot_covering_made_of");
                    CoverageValues.Add(("right foot", 7));
                    break;
                // Inside the switch statement of your object constructor
                case "helmet":
                    Weight = 1500;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_protective_headgear_made_of_m");
                    CoverageValues.Add(("head", 7)); // High protection for the head
                    CoverageValues.Add((Loc.En("object.left_eye"), 7));
                    CoverageValues.Add((Loc.En("object.right_eye"), 7));
                    break;

                case "chestplate":
                    Weight = 3000;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_sturdy_torso_armor_made_of");
                    CoverageValues.Add(("torso", 8)); // Maximum protection for the torso
                    CoverageValues.Add(("left shoulder", 8)); // Maximum protection for the torso
                    CoverageValues.Add(("right shoulder", 8)); // Maximum protection for the torso
                    CoverageValues.Add(("neck", 6)); // Maximum protection for the torso
                    break;

                case "left gauntlet":
                    Weight = 500;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.armored_gloves_for_hand_and_wrist");
                    CoverageValues.Add(("left hand", 7)); // High protection for the left hand
                    CoverageValues.Add(("left arm", 7)); // Additional protection for the lower arm
                    break;

                case "right gauntlet":
                    Weight = 500;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.armored_gloves_for_hand_and_wrist");
                    CoverageValues.Add(("right hand", 7)); // High protection for the right hand
                    CoverageValues.Add(("right arm", 7)); // Additional protection for the lower arm
                    break;

                case "leggings":
                    Weight = 2000;
                    IsWearable = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.armor_for_leg_protection_made_of");
                    CoverageValues.Add(("left leg", 8)); // Maximum protection for the left leg
                    CoverageValues.Add(("right leg", 8)); // Maximum protection for the right leg
                    break;

                case "drink":
                    Weight = 300; // Approximate weight for a mug-sized liquid in grams
                    IsContainer = false; // Assuming the object is just the liquid, not the container
                    Description = Loc.En("object.an_average_portion_of_m");
                    IsConsumable = true;
                    break;

                case "cube":
                    Weight = 10; // approximate weight for a small cube
                    IsContainer = false; // This is a solid object, not a container
                    Description = Loc.En("object.a_small_cube_of_m");
                    IsGeneralGood = true;
                    IsConsumable = true;
                    break;
                case "block":
                    Weight = 1000; // approximate weight for a small cube
                    IsContainer = false; // This is a solid object, not a container
                    Description = Loc.En("object.a_block_of_m");
                    break;

                // the anarchists' softer grenades (ExtraPlaces.SoftGrenade)
                case "fire grenade":
                    Weight = 250;
                    IsWeapon = false;
                    Description = Loc.En("object.a_m_capsule_sloshing_with_something");
                    break;
                case "vine grenade":
                    Weight = 250;
                    IsWeapon = false;
                    Description = Loc.En("object.a_m_capsule_packed_with_seeds");
                    break;
                // the druids' vine outfit (ExtraPlaces.cs): worn alone; +2 Agility, double Focus for spells
                case "vine outfit":
                    Weight = 300;
                    IsWearable = true;
                    Description = Loc.En("object.living_vines_woven_to_the_body");
                    CoverageValues.Add(("torso", 5)); CoverageValues.Add(("left arm", 5)); CoverageValues.Add(("right arm", 5));
                    CoverageValues.Add(("left leg", 5)); CoverageValues.Add(("right leg", 5));
                    break;

                // Case for a "spatial grenade"
                case "spatial grenade":
                    Weight = 250;
                    IsWeapon = false; // Considering its grenade nature
                    Description = Loc.En("object.a_strange_m_capsule_with_an");
                    break;

                // Case for a "lightning grenade"
                case "lightning grenade":
                    Weight = 250;
                    IsWeapon = false;
                    Description = Loc.En("object.a_strange_m_capsule_with_an");
                    break;



                // potions (Potion.cs): one power until you leave the district
                case "potion of might":
                case "potion of stoneskin":
                case "potion of swiftness":
                case "potion of vigor":
                case "potion of shadows":
                case "potion of mending":
                case "potion of deflection":
                case "elixir of fervor":
                case "elixir of the unseen":
                case "elixir of iron faith":
                case "potion of the grove":
                    Weight = 60;
                    IsGeneralGood = true;
                    IsWeapon = false;
                    IsConsumable = true;
                    Description = Potion.Description(Type);
                    break;

                // healing
                case "salve":
                    Weight = 75;
                    IsGeneralGood = true;
                    IsWeapon = false;
                    IsConsumable = true;
                    Description = Loc.En("object.a_salve_of_m_that_can");
                    break;
                case "bandage":
                    Weight = 75;
                    IsGeneralGood = true;
                    IsWeapon = false;
                    IsConsumable = true;
                    Description = Loc.En("object.a_bandage_made_of_m_that");
                    break;
                case "vial":
                    Weight = 75;
                    IsGeneralGood = true;
                    IsWeapon = false;
                    IsContainer = true;
                    IsConsumable = true;
                    Description = Loc.En("object.a_vial_of_vitality_a_fast");
                    break;



                case "urn":
                    Weight = 1500; // Example weight for an urn
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.an_urn_often_used_for_storing");
                    break;

                case "small chalice":
                    Weight = 200; // Example weight for a chalice
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_small_chalice_often_used_for");
                    break;

                case "big chalice":
                    Weight = 500; // Example weight for a chalice
                    IsContainer = true;
                    IsGeneralGood = true;
                    Description = Loc.En("object.a_big_chalice_typically_used_in");
                    break;



                //furniture

                // Inside the switch statement of your object constructor


                // Add any additional missing types here...
                case "bookcase":
                    Weight = 15000;
                    IsContainer = true;
                    Description = Loc.En("object.a_large_furniture_piece_for_storing");
                    break;

                case "altar":
                    Weight = 20000;
                    IsContainer = true;
                    Description = Loc.En("object.a_sacred_table_used_for_religious");
                    break;

                case "table":
                    Weight = 10000;
                    IsContainer = true;
                    Description = Loc.En("object.a_sturdy_piece_of_furniture_for");
                    break;

                case "cartography table":   // a pirate cove's (Pirates.cs)
                    Weight = 12000;
                    IsContainer = true;
                    Description = Loc.En("object.cartography_table_desc");
                    break;

                case "ship catalog":   // a pirate cove's (Pirates.cs): "buy vessel" on it
                    Weight = 40000;
                    IsContainer = false;
                    Description = Loc.En("object.ship_catalog_desc");
                    break;

                case "cannonball":
                    Weight = 6000;
                    IsContainer = false;
                    Description = Loc.En("object.cannonball_desc");
                    break;

                case "chair":
                    Weight = 5000;
                    IsContainer = false;
                    Description = Loc.En("object.a_seating_furniture_for_one_person");
                    break;

                case "door":
                    Weight = 30000;
                    IsContainer = false;
                    Description = Loc.En("object.a_large_swinging_barrier_for_entry");
                    break;

                case "exit door":
                    Weight = 30000;
                    IsContainer = false;
                    Description = Loc.En("object.a_large_swinging_barrier_you_entered");
                    break;

                case "bed":
                    Weight = 20000;
                    IsContainer = true;
                    Description = Loc.En("object.a_piece_of_furniture_for_sleeping");
                    break;

                case "keg":
                    Weight = 10000;
                    IsContainer = true;
                    Description = Loc.En("object.a_barrel_like_container_for_storing");
                    break;

                case "chest":
                    Weight = 8000;
                    IsContainer = true;
                    Description = Loc.En("object.a_storage_box_for_valuables_and");
                    break;

                case "shadow fountain":
                    Weight = 10000000;
                    IsContainer = false;
                    Description = Loc.En("object.a_fountain_that_flows_from_a");
                    break;

                case "chromaweaver":
                    Weight = 10000000;
                    IsContainer = false;
                    Description = Loc.En("object.a_mysterious_device_that_bends_light");
                    break;

                case "forge":
                    Weight = 100000;
                    IsContainer = false;
                    Description = Loc.En("object.a_heavy_structure_for_smelting_and");
                    break;

                case "weapon rack":
                    Weight = 10000;
                    IsContainer = true;
                    Description = Loc.En("object.a_rack_for_storing_and_displaying");
                    break;

                case "tool rack":
                    Weight = 7000;
                    IsContainer = true;
                    Description = Loc.En("object.a_rack_designed_for_organizing_tools");
                    break;

                case "armor stand":
                    Weight = 7000;
                    IsContainer = true;
                    Description = Loc.En("object.a_stand_for_holding_and_displaying");
                    break;

                case "magma channel":
                    Weight = 30000;
                    IsContainer = true;
                    Description = Loc.En("object.a_large_structured_passage_for_directing");
                    break;

                case "statue":
                    Weight = 5000;
                    IsContainer = true;
                    Description = Loc.En("object.a_base_structure_for_displaying_significant");
                    break;

                case "pylon":
                    Weight = 50000;
                    IsContainer = true;
                    Description = Loc.En("object.an_ancient_device_that_seems_to");
                    break;

                case "pedestal":
                    Weight = 15000;
                    IsContainer = true;
                    Description = Loc.En("object.a_base_structure_for_displaying_significant");
                    break;

                case "pillar":
                    Weight = 25000;
                    IsContainer = false;
                    Description = Loc.En("object.a_large_column_used_for_structural");
                    break;

                case "barrel":
                    Weight = 12000;
                    IsContainer = true;
                    Description = Loc.En("object.a_cylindrical_container_for_storing_and");
                    break;

                case "bin":
                    Weight = 6000;
                    IsContainer = true;
                    Description = Loc.En("object.a_container_for_storing_various_items");
                    break;

                case "target board":
                    Weight = 3000;
                    IsContainer = false;
                    Description = Loc.En("object.a_board_used_for_target_practice");
                    break;

                case "rug":
                    Weight = 2000;
                    IsContainer = false;
                    Description = Loc.En("object.a_decorative_floor_covering");
                    break;

                case "plant":
                    Weight = 1000;
                    IsContainer = false;
                    Description = Loc.En("object.a_large_living_organism_typically_used");
                    break;

                case "orb":
                    Weight = 0;
                    IsContainer = false;
                    Description = Loc.En("object.a_levitating_glistening_orb_it_feels");
                    break;

                case "tree":
                    Weight = 9000000;
                    IsContainer = true;
                    Description = Loc.En("object.a_huge_membranous_organism_that_grows");
                    break;
                case "bush":
                    Weight = 1000;
                    IsContainer = true;
                    Description = Loc.En("object.a_flowering_leafy_membranous_organism_that");
                    break;
                case "imbuement store":
                    Weight = 0;
                    Description = Loc.En("object.where_a_forger_keeps_imbuements_they");
                    break;

               

                default:
                    int shibe = 1;
                    throw new Exception(Loc.En("object.trying_to_create_an_unimplemented_object"));

            }

            List<string> Mater = new List<string>();
            foreach (Material m in Materials)
            {
               Mater.Add(m.Name);
            }
            string MaterialList = Game1.FormatAndList(Mater);

            Description = Description.Replace("/m", MaterialList);

            //rarity

            if (IsWearable || IsWeapon)
            {
                int CoolioNumber = 500;
                if (Creator is Architect)
                {
                    CoolioNumber -= ((Architect)Creator).Creativity * 25;
                }



                int rarityInt = Game1.GameWorld.rnd.Next(1, Math.Max(2, CoolioNumber));   // (creativity 20+ took the top below 1: a crash)

                if (rarityInt == 1)
                {
                    Rarity = "epic";
                }
                else if (rarityInt < 5)
                {
                    Rarity = "rare";
                }
                else if (rarityInt < 200)
                {
                    Rarity = "uncommon";
                }
                else
                {
                    Rarity = "common";
                }
            }

            if(Name != null)
            {
                IsGeneralGood = false;
            }

            ApplyImbuements(0);
            UpdateNames(false, null, Game1.LoadedArchitects.Count > 0);
        }

        public void ApplyImbuements(int Extra)
        {
            int Imbuements = Extra;

            if (Type == "dagger")
            {
                return;
            }

            this.Imbuements.Clear();

            switch (this.Rarity)
            {
                case "common": Imbuements += 0; break;
                case "uncommon": Imbuements += 1; break;
                case "rare": Imbuements += 2; break;
                case "epic": Imbuements += 3; break;
                case "legendary": Imbuements += 4; break;
                case "mythical": Imbuements += 5; break;
                case "exalted": Imbuements += 7; break;
                default: break; // Handle unknown rarity
            }

            List<string> PassiveConditions = new List<string>()
            {
                "multipleenemies", // when fighting multiple enemies
                "grounded",        // when on the ground
                "diminished",      // when energy is below 40-60%
                "lowlight",        // when in low light
                "stagnant",        // when you have spent 5 seconds in a block/room
                "maxenergy"        // when energy is maxed
            };
                    List<string> PassiveEffects = new List<string>()
            {
                "+attack",         // +% attack power
                "+shield",         // +% shield effectiveness
                "+dodge",          // +% dodge chance
                "+weaponreaction",    // +% redirection chance
                "+bashpierce",     // +% bashing resistance
                "+slashthrash",    // +% slashing resistance
                "+stealth",        // become harder to see and target
                "+regen"           // +X energy regen/cycle
            };
                    List<string> TriggerConditions = new List<string>()
            {
                "onroll",         // when you roll
                "onduck",         // when you duck
                "onjump",         // when you jump
                "onblock",        // when you block
                "onparry",        // when you parry
                "onredirect",     // when you redirect
                "oncast",         // when you cast a spell
                "ondamage",       // when you take damage
                "onattack"        // when you successfully attack
            };
                    List<string> TriggerEffects = new List<string>()
            {
                "barrier",         // generate a barrier stack
                "projectile",      // launch projectile at nearest hostile
                "ignite",          // ignite the nearest hostile
                "destabilize",     // destabilize the nearest hostile
                "dismiss"          // gain dismissal for one turn
            };

            for (int i = 0; i < Imbuements; i++)
            {
                // weapons (not shields) can also carry strike imbuements
                if (IsWeapon && Type != "shield" && Game1.GameWorld.rnd.Next(3) == 0)
                {
                    var rr = Game1.GameWorld.rnd;
                    string state, effect;
                    do
                    {
                        state = Imbuement.StrikeStates[rr.Next(Imbuement.StrikeStates.Length)];
                        effect = Imbuement.StrikeEffects[rr.Next(Imbuement.StrikeEffects.Length)];
                    } while ((state == "downed" && effect == "topple") || (state == "staggered" && effect == "destabilize") || (state == "blinded" && effect == "blind"));
                    this.Imbuements.Add(new Imbuement(true, Loc.En("object.strike") + state, effect, Imbuement.RollStrikePower(effect, rr), 0, this));
                    continue;
                }

                bool isTrigger = Game1.GameWorld.rnd.Next(2) == 0;
                string conditionOrTrigger = "";
                string buffOrEffect = "";
                int firstPower = 0;
                int secondPower = 0;

                if (isTrigger)
                {
                    int triggerIndex = Game1.GameWorld.rnd.Next(TriggerConditions.Count());
                    conditionOrTrigger = TriggerConditions[triggerIndex];
                    int effectIndex = Game1.GameWorld.rnd.Next(TriggerEffects.Count());
                    buffOrEffect = TriggerEffects[effectIndex];
                    // No power values assigned for triggers in this example
                }
                else
                {
                    int passiveIndex;
                    int buffIndex;

                    // Ensure "maxenergy" is never paired with "+regen"
                    do
                    {
                        passiveIndex = Game1.GameWorld.rnd.Next(PassiveConditions.Count());
                        buffIndex = Game1.GameWorld.rnd.Next(PassiveEffects.Count());
                        conditionOrTrigger = PassiveConditions[passiveIndex];
                        buffOrEffect = PassiveEffects[buffIndex];
                    } while (conditionOrTrigger == "maxenergy" && buffOrEffect == "+regen");

                    // passives are always on now
                    conditionOrTrigger = "always";

                    // === Assign power levels based on effect ===
                    if (buffOrEffect == "+regen")
                    {
                        secondPower = Game1.GameWorld.rnd.Next(1, 3);   // energy every 3 seconds
                    }
                    else if (
                        buffOrEffect == "+bashpierce" ||
                        buffOrEffect == "+slashthrash"
                    )
                    {
                        secondPower = Game1.GameWorld.rnd.Next(6, 10); // resistances
                    }
                    else if (buffOrEffect == "+dodge")
                    {
                        secondPower = Game1.GameWorld.rnd.Next(2, 5); // duck, jump and roll (three reactions at once: the smallest)
                    }
                    else if (buffOrEffect == "+weaponreaction")
                    {
                        secondPower = Game1.GameWorld.rnd.Next(3, 6); // parry and redirect
                    }
                    else if (buffOrEffect == "+shield")
                    {
                        secondPower = Game1.GameWorld.rnd.Next(4, 8); // shield effectiveness
                    }
                    else if (
                        buffOrEffect == "+attack"
                    )
                    {
                        secondPower = Game1.GameWorld.rnd.Next(5, 9); // attack power
                    }

                    // === Optional: Assign firstPower for specific conditions ===
                    if (conditionOrTrigger == "diminished")
                    {
                        firstPower = Game1.GameWorld.rnd.Next(50, 71); // Threshold for low energy
                    }
                }

                this.Imbuements.Add(new Imbuement(isTrigger, conditionOrTrigger, buffOrEffect, firstPower, secondPower, this));
            }
        }

        public void Fractallize(int Cycles, Architect Executor)
        {
            FractalCycles = Cycles;
            RematerializeLocation = (Executor.Block.District.Location, Executor.Block.District, Executor.Block, Executor.Structure, Executor.Room);
            Game1.GameWorld.FractalObjects.Add(this);

            if (Executor.Room != null)
            {
                Executor.Room.Objects.Remove(this);
            }
            else if (Executor.Block != null)
            {
                Executor.Block.Objects.Remove(this);
            }
        }

        public Object()
        {

        }
    }

    [Serializable]
    public class Material : Entity
    {
        public string Type { get; set; } // wood, stone, metal, or cloth
        public int Toughness { get; set; } // 0-20
        public int Rarity { get; set; }
        public string Color = "white";

        public Material(string name, string type, int toughness, int rarity, string color)
        {
            Name = name;
            Type = type;
            Toughness = toughness;
            Rarity = rarity;
            AddReferredToName(Name);
            Color = color;

            Game1.MaterialsToAddToWorld.Add(this);
        }

        public Material()
        {
            //default constructor for serialization
        }
    }
}