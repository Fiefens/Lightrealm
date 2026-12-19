using Humanizer;
using Microsoft.VisualBasic;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using static System.Net.WebRequestMethods;

namespace Lightrealm
{
    public class CommandProcessor
    {
        public static T EntityGet<T>(int entityId) where T : Entity
        {
            if (entityId < 0)
            {
                return Entity.EntityGetOrNull<T>(entityId); // a screen's helper entity (Entity.Transient)
            }
            if (Game1.GameWorld == null || Game1.GameWorld.EntityLedger == null)
            {
                return (T)Convert.ChangeType(Game1.TemporaryEntityLedger[entityId], typeof(T));
            }

            return (T)Convert.ChangeType(Game1.GameWorld.EntityLedger[entityId], typeof(T));
        }

static Dictionary<string, string[]> ChapterReadText = new Dictionary<string, string[]>
{
    { Loc.En("command_processor.chapter_1_basic_combat"), new[]
        {
            " ",
            Loc.En("command_processor.basic_combat"),
            Loc.En("command_processor.to_defeat_an_architect_you_must"),
            Loc.En("command_processor.creatures_in_lightrealm_have_the_ability")
        }
    },
    { Loc.En("command_processor.chapter_2_stats"), new[]
        {
            " ",
            Loc.En("command_processor.stats"),
            (Loc.En("command_processor.certain_stats_improve_your_characters_combat") + " "),
            Loc.En("command_processor.strength_generally_improves_melee_power_and"),
            Loc.En("command_processor.agility_increases_action_speed_every_cooldown"),
            Loc.En("command_processor.dexterity_increases_exposure_loss_and_slows"),
            Loc.En("command_processor.endurance_improves_your_maximum_energy_and"),
            Loc.En("command_processor.creativity_increases_the_maximum_imbuements_you"),
            Loc.En("command_processor.focus_improves_your_magic_effectiveness_decreases")
        }
    },
    { Loc.En("command_processor.chapter_3_weapons"), new[]
        {
            " ",
            Loc.En("command_processor.weapons"),
            Loc.En("command_processor.weapons_have_a_damage_type_that")
        }
    },

    { Loc.En("command_processor.chapter_4_imbuements"), new[]
        {
            " ",
            Loc.En("command_processor.imbuements"),
            Loc.En("command_processor.certain_objects_you_find_in_a_2"),
            Loc.En("command_processor.your_character_can_channel_imbuements_equal")
        }
    },
    { Loc.En("command_processor.chapter_5_strike_targeting"), new[]
        {
            " ",
            Loc.En("command_processor.strike_targeting"),
            Loc.En("command_processor.depending_on_your_target_you_might")
        }
    },
    { Loc.En("command_processor.chapter_6_reactions"), new[]
        {
            " ",
            Loc.En("command_processor.reactions"),
            Loc.En("command_processor.when_you_are_being_attacked_by"),
            Loc.En("command_processor.sustaining_a_hit_is_default_you")
        }
    },
    { Loc.En("command_processor.chapter_7_armor"), new[]
        {
            " ",
            Loc.En("command_processor.armor"),
            Loc.En("command_processor.armor_grants_certain_body_parts_coverage"),
            Loc.En("command_processor.materials_have_a_toughness_value_usually"),
            Loc.En("command_processor.for_example_a_copper_chestplate_that")
        }
    },
    { Loc.En("command_processor.chapter_8_exposure"), new[]
        {
            " ",
            Loc.En("command_processor.exposure"),
            Loc.En("command_processor.when_you_make_an_attack_with"),
            Loc.En("command_processor.while_not_directly_visible_your_opponent")
        }
    },
    { Loc.En("command_processor.chapter_9_throwing_and_projectiles"), new[]
        {
            " ",
            Loc.En("command_processor.throwing_and_projectiles"),
            Loc.En("command_processor.objects_that_are_airborne_have_a"),
            Loc.En("command_processor.a_thrown_object_is_dodged_30")
        }
    },
    { Loc.En("command_processor.chapter_10_conditions"), new[]
        {
            " ",
            Loc.En("command_processor.conditions"),
            Loc.En("command_processor.a_variety_of_effects_can_cause"),
            Loc.En("command_processor.if_you_are_in_combat_or"),
            Loc.En("command_processor.if_you_are_ignited_you_will"),
            Loc.En("command_processor.if_you_are_wet_w_any"),
            Loc.En("command_processor.if_you_are_blind_b_your"),
            Loc.En("command_processor.if_you_are_destabilized_d_your"),
            Loc.En("command_processor.if_you_are_knocked_out_or"),
            Loc.En("command_processor.if_you_are_radiant_r_you"),
            Loc.En("command_processor.if_someone_uses_a_cloak_ability"),
            Loc.En("command_processor.when_something_is_fractal_t_it"),
            Loc.En("command_processor.if_someone_is_covered_in_plants"),
            Loc.En("command_processor.when_something_is_held_h_it"),
            Loc.En("command_processor.if_something_is_dismissed_s_it")
        }
    },
    { Loc.En("command_processor.chapter_11_spells"), new[]
        {
            " ",
            Loc.En("command_processor.spells"),
            Loc.En("command_processor.if_you_know_a_spell_and"),
            Loc.En("command_processor.focus_improves_most_spell_effects_the")
        }
    },
    { Loc.En("command_processor.chapter_12_skills"), new[]
        {
            " ",
            Loc.En("command_processor.skills"),
            Loc.En("command_processor.skills_are_technical_combat_maneuvers_that")
        }
    },
    { Loc.En("command_processor.chapter_13_health_and_healing_items"), new[]
        {
            " ",
            Loc.En("command_processor.health_and_healing_items"),
            Loc.En("command_processor.several_items_can_be_used_in"),
            Loc.En("command_processor.energy_is_required_to_live_if"),
            Loc.En("command_processor.pain_will_cause_you_to_falter"),
            Loc.En("command_processor.bleeding_will_cause_energy_loss_every"),
            Loc.En("command_processor.body_parts_have_an_integrity_that"),
            Loc.En("command_processor.using_any_healing_items_in_combat"),
            Loc.En("command_processor.patching_yourself_up_mid_fight_also"),
            Loc.En("command_processor.healing_items_lose_strength_the_more"),
            Loc.En("command_processor.you_can_also_only_use_3")
        }
    },
    { Loc.En("command_processor.chapter_14_nerd_stuff"), new[]
        {
            " ",
            Loc.En("command_processor.nerd_stuff"),
            Loc.En("command_processor.grenades_are_thrown_items_that_create"),
            Loc.En("command_processor.you_can_shove_an_enemy_to"),
            Loc.En("command_processor.you_can_use_a_fiber_bunch")
        }
    },
    { Loc.En("command_processor.chapter_15_path_magic"), new[]
        {
            " ",
            Loc.En("command_processor.path_magic"),
            Loc.En("command_processor.if_you_defeat_an_architect_of")
        }
    }
};


        // the character running the current command (null outside RunCommand)
        public static Architect CurrentExecutor;
        public static string CurrentCommandId;
        public static List<Entity> CurrentSubjects;

        public static void MakeObservation(LocString data, Color color, EntityList<Entity> entities)
        {
            // a non-party character running a player command
            if (EnemyAI.Acting)
            {
                return;
            }
            Game1.Announcements.Add(new TextStorage(data, color, entities, true));
        }

        public static bool CanUnderstandEachOther(Entity sender, Entity receiver)
        {
            // Ensure both sender and receiver are Architects
            if (!(receiver is Architect recArch) || !(sender is Architect senderArch))
            {
                return false; // They cannot understand each other
            }

            // Path of Life Level >= 4 overrides everything
            if (senderArch.PathOfLifeLevel >= 4 || recArch.PathOfLifeLevel >= 4)
            {
                return true;
            }

            bool senderIsHumanoid = Game1.GameWorld.HumanoidRaces.Contains(senderArch.Race);
            bool receiverIsHumanoid = Game1.GameWorld.HumanoidRaces.Contains(recArch.Race);

            if (senderIsHumanoid && receiverIsHumanoid)
            {
                return true; // All humanoids understand each other
            }

            bool senderIsExtra = Game1.GameWorld.ExtraRaces.Contains(senderArch.Race);
            bool receiverIsExtra = Game1.GameWorld.ExtraRaces.Contains(recArch.Race);

            if (senderIsExtra && receiverIsExtra && senderArch.Race == recArch.Race)
            {
                return true; // ExtraRaces only understand others of the same race
            }

            if (((senderIsExtra && receiverIsHumanoid) || (receiverIsExtra && senderIsHumanoid)) && (senderArch.PathOfLifeLevel >= 2 || recArch.PathOfLifeLevel >= 2))
            {
                return true; // ExtraRaces can understatns dpathoflifers 2.
            }

            return false;
        }



        // Path abilities that pick out "enemies" around the caster: is
        public static bool PathHostile(Architect caster, Architect x)
        {
            if (caster == null || x == null || x == caster || !x.IsAlive || EnemyAI.SameSide(caster, x))
            {
                return false;
            }
            bool hunting(Architect h) => h.Task == "killtarget" || h.Task == "disabletarget";
            if (x.TargetArchitect != null && hunting(x) && EnemyAI.SameSide(caster, x.TargetArchitect))
            {
                return true;
            }
            if (caster.TargetArchitect != null && hunting(caster) && EnemyAI.SameSide(x, caster.TargetArchitect))
            {
                return true;
            }
            // a party member's flash: anyone fighting the party
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party != null && party.Contains(caster) && x.TargetArchitect != null && hunting(x) && party.Contains(x.TargetArchitect))
            {
                return true;
            }
            return false;
        }

        public static bool RunCommand(Architect Executor, string CommandID, List<Entity> Subjects, List<Architect> LoadedArchitects, World GameWorld, Random r, string OriginalCommand)
        {
            if (Executor != null && Executor == CompanionDirector.Me)
            {
                CompanionDirector.Progress(); // the companion's stuck clock
                CompanionDirector.Acted(Executor, CommandID);
                Tutorial.Acted(Executor, CommandID, Subjects);
            }
            var outerExecutor = CurrentExecutor; var outerId = CurrentCommandId; var outerSubjects = CurrentSubjects;
            CurrentExecutor = Executor; CurrentCommandId = CommandID; CurrentSubjects = Subjects;
            RoomWatch.Used(Executor, Subjects);   // their comings and goings get announced in this district
            WorldWatch.Note($"{Executor?.Name}: {CommandID} [{string.Join(", ", Subjects?.Select(s => s?.ReferredToNames?.FirstOrDefault() ?? s?.ID.ToString()) ?? Enumerable.Empty<string>())}]");
            try { return RunCommandInner(Executor, CommandID, Subjects, LoadedArchitects, GameWorld, r, OriginalCommand); }
            finally { CurrentExecutor = outerExecutor; CurrentCommandId = outerId; CurrentSubjects = outerSubjects; JourneyActs.Flush(Executor, CommandID); }
        }

        public static void WakeWhileCarried(Architect carried)
        {
            var carrier = Game1.LoadedArchitects.FirstOrDefault(c => c != null && c != carried && c.CarryingEntity == carried);
            if (carrier == null)
            {
                return;
            }
            PlaceCarriedArchitect(carrier, carried);
            carried.ChangeOpinion(carrier, -10, "shock");
            carried.AnnounceToParty(Loc.S("command_processor.carried_wakes", ("carried", Game1.Capitalize(carried.ReferredToNames[0])), ("carrier", carrier.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { carried, carrier });
        }

        static void PlaceCarriedArchitect(Architect carrier, Architect carried)
        {
            carried.Location = carrier.Location;
            carried.District = carrier.District;
            carried.Room = null; carried.Block = null;   // carry removed them from their old lists already
            Relocation.MoveWithin(carried, carrier.Block, carrier.Room?.Structure, carrier.Room);
            if (carrier.CarryingEntity == carried)
            {
                carrier.CarryingEntity = null;
            }
        }

        static bool SameStack(Object a, Object b) => a != null && b != null && a.Type == b.Type && a.Materials.SequenceEqual(b.Materials)
            // and nothing that names them apart
            && (a.Name ?? "") == (b.Name ?? "") && (a.Symbols ?? "") == (b.Symbols ?? "")
            && a.LetterContent == null && b.LetterContent == null && a.SpecialKnowledge == b.SpecialKnowledge;

        public const string ClickShortcut = "click";

        static readonly HashSet<string> BodyPartCommands = new HashSet<string> { "basic_attack", "attack_with_weapon", "throw_item_at", "evoke_strike" };

        static readonly HashSet<string> BlindBlocked = new HashSet<string> { "throw_item", "throw_item_at", "shove" };

        public static void ItemPickupPopup(Architect Executor, Object obj)
        {
            if (obj == null || obj.Materials.Count == 0)
            {
                return;
            }
            if (obj.Imbuements.Count() > 0 || obj.IsWeapon || obj.AmuletGift != "")
            {
                if (Game1.LocalUi(Executor))
                {
                    Game1.IsInGui = true; // (the item popup: the acting player's screen only)
                }
                if (obj.Name != null)
                {
                    Game1.ItemPickupGuiLines.Add(
                        Game1.Capitalize(obj.Name) + ", " +
                        Game1.Capitalize(obj.Materials[0].Name) + " " +
                        Game1.Capitalize(obj.Type)
                    );
                }
                else
                {
                    Game1.ItemPickupGuiLines.Add(
                        Game1.Capitalize(obj.Materials[0].Name) + " " +
                        Game1.Capitalize(obj.Type)
                    );
                }

                if (obj.Materials[0].Type == "metal")
                {
                    { }   // (tip removed)
                }

                if (obj.Imbuements.Count() == 0)
                {
                    Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_object_has_no_imbuements"));
                }
                else
                {
                    Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_object_has_some_intriguing_properties"));
                    foreach (Imbuement i in obj.Imbuements)
                    {
                        Game1.ItemPickupGuiLines.Add(i.GetDescription());
                    }
                }

                if(obj.AmuletGift != "")
                {
                    Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_amulet_provides_a_divine_power"));
                    Game1.ItemPickupGuiLines.Add(obj.Description);
                }

                Game1.ShowItemCard(Executor);
            }
        }

        static bool RunCommandInner(Architect Executor, string CommandID, List<Entity> Subjects, List<Architect> LoadedArchitects, World GameWorld, Random r, string OriginalCommand)
        {
            // blind: only basic attacks
            if (Executor.BlindCycles > 0 && BlindBlocked.Contains(CommandID)
                && Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(Executor) == true)
            {
                MakeObservation(Loc.S("command_processor.while_blind_you_can_only_make", ("blind_message", Executor.BlindMessage())), Color.Magenta, new EntityList<Entity>());
                return false;
            }
            // aboard a boat
            if (Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects?.Contains(Executor) == true && Pirates.Gate(Executor, CommandID, Subjects))
            {
                return false;
            }
            // your own cannon shot is aimed first
            if (CommandID == "fire_cannon" && CannonGame.Begin(Executor, Subjects, OriginalCommand))
            {
                return true;
            }
            // multiplayer
            if (TurnActions.InterceptCommand(Executor, CommandID, Subjects, OriginalCommand))
            {
                return true;
            }
            // Path of Void
            CommandID = PathVoid.Reroute(Executor, CommandID, Subjects, OriginalCommand);
            // Path of Illusions / Soul "project"
            if (PathIllusions.Gate(Executor, CommandID, Subjects))
            {
                return false;
            }
            FightLog.Command(Executor, CommandID, Subjects);   // death recap: what was used this fight (local)
            PathSuggest.Command(Executor, CommandID, Subjects);   // path suggestions: how this character plays (local)
            JourneyActs.Pending(Executor, CommandID, Subjects);   // journey ways
            // picking anything up in front of someone you surrendered to breaks the terms
            if (CommandID == "pick_up_item" || CommandID == "take_item_from" || CommandID == "carry")
            {
                Surrender.BrokeTerms(Executor);
                ExtraPlaces.Took(Executor, CommandID, Subjects);
            }
            // realms: scripted items, books, conversations and quests (Realms/RealmRuntime.cs)
            if (Realms.RealmRuntime.OnCommand(Executor, CommandID, Subjects))
            {
                return true;
            }
            // commands that strike a random body part of their target
            if (BodyPartCommands.Contains(CommandID))
            {
                var bodiless = Subjects.OfType<Architect>().FirstOrDefault(x => !x.BodyParts.Any(bp => bp != null));
                if (bodiless != null || !Executor.BodyParts.Any(bp => bp != null))
                {
                    MakeObservation((bodiless != null ? Loc.S("command_processor.there_s_nothing_left_of_to", ("bodiless", bodiless.ReferredToNames[0])) : Loc.S("command_processor.you_have_nothing_to_strike_with")), Color.Yellow, new EntityList<Entity>());
                    return false;
                }
            }
            // Any command may rename, dye, fill or empty objects; tell cached UI lists to rebuild.
            Game1.CommandsRunCounter++;

            //replace inside command pronouns
            int Month = ((int)Math.Round((decimal)(GameWorld.Cycle / 24192000)) % 12) + 1;
            int Year = (int)Math.Round((decimal)(GameWorld.Cycle / 290304000), MidpointRounding.ToZero);


            //importance
            if (Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects != null &&
        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
            {
                Executor.ImportantThisLoad = true;

                foreach (var subject in Subjects)
                {
                    if (subject is Architect arch)
                    {
                        arch.ImportantThisLoad = true;
                    }
                    if (subject is Object obj)
                    {
                        obj.Relevant = true;
                    }
                    if (subject is Structure s)
                    {
                        s.Regenerate = false;
                    }
                }
            }


            Game1.LastRanCommand = OriginalCommand;
            Game1.LastRanCommandBlockX = Executor.Block.X;
            Game1.LastRanCommandBlockZ = Executor.Block.Z;
            Game1.ReferredToNamesOfLastCommandEntities = Subjects
    .Select((s, index) => $"Subject {index + 1}: {s.ReferredToNames[0]}")
    .ToList();

            Game1.StructureIsNullIfNull = Executor.Structure;
            Game1.RoomIndexIsNegativeOneIfNull = Executor.Room == null ? -1 : Executor.Room.Structure.Rooms.IndexOf(Executor.Room);

            string Date = "(" + Month + "/" + Year + ")";

            bool CanMessageSubject = Subjects.Count() > 0 && (Subjects[0] is Architect) && (GameWorld.HumanoidRaces.Contains(((Architect)Subjects[0]).Race) || (GameWorld.ExtraRaces.Contains(((Architect)Subjects[0]).Race) && Executor.PathOfLifeLevel >= 2) || Executor.PathOfLifeLevel >= 4);

            if (Subjects == null)
            {
                Subjects = new List<Entity>();
            }

            EntityList<Architect> ArchitectsToUse; 
            EntityList<Object> ObjectsToUse;


            if (Executor.Room != null)
            {
                ArchitectsToUse = Executor.Room.Architects; // Use architects from the room if it's not null
                ObjectsToUse = Executor.Room.Objects;
            }
            else
            {
                ArchitectsToUse = Executor.Block.Architects; // Otherwise, use architects from the block
                ObjectsToUse = Executor.Block.Objects;
            }


            if (CommandID != null && Game1.RecognizedMessages.ContainsKey(CommandID) && Subjects[0] is Architect Reciever)
            {
                var trimmedSubjects = new List<Entity>(Subjects.Skip(1));

                if (ArchitectsToUse.Contains(Reciever) || Executor.Invocations.Contains("telepathy"))
                {
                    SendMessage(CommandID, Executor, Reciever, new EntityList<Entity>(trimmedSubjects), GameWorld);
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.that_person_is_not_nearby"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "enter_gateway")
            {
                if (Realms.Realmwalker.CanEnterGateway(Executor))
                {
                    Realms.Realmwalker.EnterGateway(Executor);
                }
                else
                {
                    MakeObservation((Realms.Realmwalker.Active ? Loc.S("command_processor.there_is_no_gateway_here") : Loc.S("command_processor.there_is_no_gateway_in_this")), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "leave_structure")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));
                Executor.HideValue = 0;

                Object exitDoor = null;
                if (Executor.Structure != null)
                {
                    exitDoor = Executor.Room.Objects.FirstOrDefault(o => o.Type == "exit door");
                }

                if (Executor.Structure == null)
                {
                    Executor.AnnounceToParty(Loc.S("command_processor.is_not_in_a_structure", ("executor", Executor.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Executor });
                }
                else if (exitDoor == null)
                {
                    Executor.CooldownCycles += (int)Math.Round(25 / Executor.Speed);

                    if (!Executor.Room.TriedBreak)
                    {
                        Executor.AnnounceToParty(Loc.S("command_processor.there_is_not_a_way_for", ("executor", Executor.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Executor });
                        Executor.Room.TriedBreak = true;
                    }
                    else
                    {
                        Executor.Bash();

                    }
                }
                else
                {
                    if (exitDoor.Reinforced)
                    {
                        Executor.AnnounceToParty(Loc.S("command_processor.the_door_won_t_budge_might", ("executor", Executor.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Executor });
                    }
                    else
                    {
                        // Reuse enter logic for exiting through the door
                        Executor.Enter(exitDoor, false);

                        if (Executor.Room == null)
                        {
                            Game1.SwitchState("otherturn", false);
                        }
                    }
                }
            }
            else if (CommandID == "enter")
            {
                Executor.Enter(Subjects[0], false);

            }
            else if (CommandID == "go_prone" && (Subjects.Count() == 0 || Subjects[0].Metadata == "down"))
            {
                MakeObservation(Loc.S("command_processor.you_get_on_the_ground"), Color.Orange, new EntityList<Entity>());
                Executor.OnGround = true;

                Executor.Animate("goprone");
                Game1.SFX.Add(Game1.Cloth);
            }
            else if (CommandID == "stand_up" && (Subjects.Count() == 0 || Subjects[0].Metadata == "up"))
            {
                MakeObservation(Loc.S("command_processor.you_stand_up"), Color.Green, new EntityList<Entity>());
                Executor.CooldownCycles += Math.Max(1, (int)Math.Round((20 - Executor.Agility) * Executor.Speed));   // (agility over 20 made it negative)
                Executor.OnGround = false;

                Executor.Animate("getup");
                Game1.SFX.Add(Game1.Cloth);
            }
            else if (CommandID == "move_direction")
            {
                if (!Game1.TriedFakeMove)
                {
                    MakeObservation(Loc.S("command_processor.some_commands_have_shortcuts_for_instance"), Color.Lime, new EntityList<Entity>());
                    Game1.TriedFakeMove = true;
                }

                if (Executor.YLevelInFeet > 0)
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_be_on_the"), Color.Yellow, new EntityList<Entity>());
                }
                else if (Executor.Structure != null)
                {
                    MakeObservation(Loc.S("command_processor.you_must_be_outside_to_move"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    Executor.Move(Subjects[0].Metadata);
                }
            }
            else if (CommandID == "attack_specific_body_part")
            {
                Object Weapon;

                // Check the player's main hand based on their handedness
                Object mainHand = LoadedArchitects[Game1.ArchitectIndex].MainHeldObject;
                Object offHand = LoadedArchitects[Game1.ArchitectIndex].OffHeldObject;

                if (mainHand != null && mainHand.IsWeapon)
                {
                    // If the main hand has a weapon, use it
                    Weapon = mainHand;
                }
                else if (offHand != null && offHand.IsWeapon)
                {
                    // If the off hand has a weapon, use it
                    Weapon = offHand;
                }
                else
                {
                    // If both hands are empty or don't have weapons, find a weapon on the body
                    Weapon = LoadedArchitects[Game1.ArchitectIndex].BodyParts[Game1.GameWorld.rnd.Next(LoadedArchitects[Game1.ArchitectIndex].BodyParts.Count())];
                }

                if (Subjects[0] is Architect a && ((Executor.Room != null && Executor.Room.Architects.Contains(a)) || (Executor.Block.Architects.Contains(a) && Executor.Room == null)))
                {
                    Object targetBodyPart = a.FindBodyPart(Subjects[1].Metadata);

                    if (targetBodyPart != null && ((Weapon.WeaponMaximumRange + (Executor.Invocations.Contains("slashing") ? 2 : 0)) >= Executor.GetDistance(a)) && Math.Abs(a.YLevelInFeet - Executor.YLevelInFeet) <= 5)
                    {
                        Game1.CalculateAttack(Game1.DetermineAttackVerb(Weapon.DamageType), Executor, targetBodyPart, "decideforme", Weapon);
                        if (Executor.DoubleStrikeReady)
                        {
                            MakeObservation(Loc.S("command_processor.you_double_strike"), Color.Pink, new EntityList<Entity>());
                            Game1.CalculateAttack(Game1.DetermineAttackVerb(Weapon.DamageType), Executor, targetBodyPart, "decideforme", Weapon);
                            Executor.DoubleStrikeReady = false;
                        }
                    }
                    else if (targetBodyPart == null)
                    {
                        MakeObservation(Loc.S("command_processor.the_targeted_creature_doesn_t_have"), Color.Yellow, new EntityList<Entity>());
                    }
                    else
                    {
                        Game1.Announcements.Add(new TextStorage(Loc.S("command_processor.you_wave_your_hands_around_but"), Color.Yellow, new EntityList<Entity>() { })); CompanionDirector.TooFar(Executor);
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_t_target_body_parts"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "basic_attack")
            {
                // Find weapon and then calculate the attack

                if (!Game1.GameWorld.GamePlayerAssociation.HasAttacked)
                {
                    Game1.GameWorld.GamePlayerAssociation.HasAttacked = true;
                    MakeObservation(Loc.S("command_processor.for_more_control_try_attacking_a"), Color.Green, new EntityList<Entity>());
                }

                Object Weapon;

                // Check the player's main hand based on their handedness
                Object MainHandObject = LoadedArchitects[Game1.ArchitectIndex].MainHeldObject;
                Object OffHandObject = LoadedArchitects[Game1.ArchitectIndex].OffHeldObject;

                if (MainHandObject != null && MainHandObject.IsWeapon)
                {
                    // If the main hand has a weapon, use it
                    Weapon = MainHandObject;
                }
                else if (OffHandObject != null && OffHandObject.IsWeapon)
                {
                    // If the off hand has a weapon, use it
                    Weapon = OffHandObject;
                }
                else
                {
                    // If both hands are empty or don't have weapons, find a weapon on the body
                    Weapon = LoadedArchitects[Game1.ArchitectIndex].BodyParts[Game1.GameWorld.rnd.Next(LoadedArchitects[Game1.ArchitectIndex].BodyParts.Count())];
                }

                Object Target;

                if (Subjects[0] is Architect a && (Executor.Room != null && Executor.Room.Architects.Contains(a) || (Executor.Block.Architects.Contains(a) && Executor.Room == null)))
                {
                    Target = ((Architect)(Subjects[0])).BodyParts[Game1.GameWorld.rnd.Next(((Architect)(Subjects[0])).BodyParts.Count())];
                }
                else if (Subjects[0] is Object o && (((Executor.Room != null && Executor.Room.Objects.Contains(o)) || (Executor.Block.Objects.Contains(o) && Executor.Room == null))))
                {
                    Target = (Object)(Subjects[0]);
                }
                else if (Subjects[0] is Structure s)
                {
                    if (Executor.Room == null && Executor.Block == s.Block)
                    {
                        if (s.Reinforced)
                        {
                            MakeObservation(Loc.S("command_processor.you_attack_the_structure_weakening_its"), Color.Yellow, new EntityList<Entity>());
                            s.DoorIntegrity -= 20;
                            Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                            if (s.DoorIntegrity < 0)
                            {
                                // Reset structure integrity and break reinforcement
                                s.DoorIntegrity = 50;
                                s.Reinforced = false;
                                MakeObservation(Loc.S("command_processor.is_no_longer_reinforced", ("name", s.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());

                                // Find the exit door in the structure's primary room
                                var exitDoor = s.Rooms[0].Objects.FirstOrDefault(obj => obj.Type == "exit door");

                                if (exitDoor != null)
                                {
                                    exitDoor.Reinforced = false;
                                    exitDoor.Integrity = 50;
                                }
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_attack_it_seems_ineffective", ("choice", (!string.IsNullOrEmpty(s.Name) ? s.Name : Loc.S("command_processor.the", ("choice", (s.ReferredToNames.Count > 0 ? s.ReferredToNames[0] : Loc.S("command_processor.structure"))))))), Color.Yellow, new EntityList<Entity>() { s });
                        }

                        return true;
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.that_structure_is_too_far_away"), Color.Yellow, new EntityList<Entity>());
                        return false;
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_t_attack_that"), Color.Yellow, new EntityList<Entity>());
                    return false;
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

                // Check if the target is reinforced
                if (Target.Reinforced)
                {
                    Target.Integrity -= 20; // Drop integrity by 20
                    Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));


                    if (Target.Integrity < 0)
                    {
                        // Reset integrity and unreinforce
                        Target.Integrity = 50;
                        Target.Reinforced = false;

                        MakeObservation(Loc.S("command_processor.is_no_longer_reinforced_2", ("target", Target.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());

                        // If the target is an exit door, also unreinforce its structure
                        if (Target is Object exitDoor && exitDoor.Type == "exit door" && exitDoor.Structure != null)
                        {
                            exitDoor.Structure.Reinforced = false;
                            exitDoor.Structure.DoorIntegrity = 50;
                        }
                        // If the target is a door, find and unreinforce its paired door
                        else if (Target is Door door && door.DestinationRoom != null)
                        {
                            string opposingDirection = GetOpposingDirection(door.Direction);
                            var pairedDoor = door.DestinationRoom.Objects
                                .OfType<Door>()
                                .FirstOrDefault(d => d.Direction == opposingDirection && d.DestinationRoom == door.SourceRoom);

                            if (pairedDoor != null)
                            {
                                pairedDoor.Reinforced = false;
                                pairedDoor.Integrity = 50;
                            }
                        }
                    }
                    return true;
                }


                if (((Target.Owner == null) || ((Weapon.WeaponMaximumRange + (Executor.Invocations.Contains("slashing") ? 2 : 0)) >= Executor.GetDistance((Architect)(Target.Owner)) && Math.Abs(((Architect)(Target.Owner)).YLevelInFeet - Executor.YLevelInFeet) <= 5)))
                {
                    Game1.CalculateAttack(Game1.DetermineAttackVerb(Weapon.DamageType), Executor, Target, "decideforme", Weapon);
                    if (Executor.DoubleStrikeReady)
                    {
                        MakeObservation(Loc.S("command_processor.you_double_strike"), Color.Pink, new EntityList<Entity>());
                        Game1.CalculateAttack(Game1.DetermineAttackVerb(Weapon.DamageType), Executor, Target, "decideforme", Weapon);
                        Executor.DoubleStrikeReady = false;
                    }
                }
                else
                {
                    Game1.Announcements.Add(new TextStorage(Loc.S("command_processor.you_wave_your_hands_around_but"), Color.Yellow, new EntityList<Entity>() { })); CompanionDirector.TooFar(Executor);
                }
            }
            else if (CommandID == "attack_with_weapon")
            {
                if (Subjects == null || Subjects.Count < 2 || Subjects[0] == null || Subjects[1] == null || Subjects[0] == Executor)
                {
                    MakeObservation(Loc.S("command_processor.you_cannot_attack_that"), Color.Yellow, new EntityList<Entity>());
                    return false;
                }

                Object Weapon = LoadedArchitects[Game1.ArchitectIndex].MainHeldObject == Subjects[1] ? LoadedArchitects[Game1.ArchitectIndex].MainHeldObject :
                                LoadedArchitects[Game1.ArchitectIndex].OffHeldObject == Subjects[1] ? LoadedArchitects[Game1.ArchitectIndex].OffHeldObject :
                                Executor.BodyParts.FirstOrDefault(bp => bp == Subjects[1]) ??
                                Executor.FindBodyPart(Subjects[1].Metadata);

                Object Target;

                if (Subjects[0] is Architect a && (Executor.Room != null && Executor.Room.Architects.Contains(a) || (Executor.Block.Architects.Contains(a) && Executor.Room == null)))
                {
                    if (a.BodyParts.Count == 0)
                    {
                        MakeObservation(Loc.S("command_processor.you_cannot_attack_that"), Color.Yellow, new EntityList<Entity>());
                        return false;
                    }
                    Target = a.BodyParts[Game1.GameWorld.rnd.Next(a.BodyParts.Count())];
                }
                else if (Subjects[0] is Object o && (Executor.Room != null && Executor.Room.Objects.Contains(o) || (Executor.Block.Objects.Contains(o) && Executor.Room == null)))
                {
                    Target = (Object)(Subjects[0]);
                }
                else if (Subjects[0] is Structure s)
                {
                    if (Executor.Room == null && Executor.Block == s.Block)
                    {
                        if (s.Reinforced)
                        {
                            MakeObservation(Loc.S("command_processor.you_attack_the_structure_weakening_its"), Color.Yellow, new EntityList<Entity>());
                            s.DoorIntegrity -= 20;
                            Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));


                            if (s.DoorIntegrity < 0)
                            {
                                // Reset structure integrity and break reinforcement
                                s.DoorIntegrity = 50;
                                s.Reinforced = false;
                                MakeObservation(Loc.S("command_processor.is_no_longer_reinforced", ("name", s.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());

                                // Find the exit door in the structure's primary room
                                var exitDoor = s.Rooms[0].Objects.FirstOrDefault(obj => obj.Type == "exit door");

                                if (exitDoor != null)
                                {
                                    exitDoor.Reinforced = false;
                                    exitDoor.Integrity = 50;
                                }
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_attack_it_seems_ineffective", ("choice", (!string.IsNullOrEmpty(s.Name) ? s.Name : Loc.S("command_processor.the", ("choice", (s.ReferredToNames.Count > 0 ? s.ReferredToNames[0] : Loc.S("command_processor.structure"))))))), Color.Yellow, new EntityList<Entity>() { s });
                        }

                        return true;
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.that_structure_is_too_far_away"), Color.Yellow, new EntityList<Entity>());
                        return false;
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_cannot_attack_that"), Color.Yellow, new EntityList<Entity>());
                    return false;
                }

                if (Target == null)
                {
                    MakeObservation(Loc.S("command_processor.you_cannot_attack_that"), Color.Yellow, new EntityList<Entity>());
                    return false;
                }

                if (Target.Reinforced)
                {
                    Target.Integrity -= 20;

                    if (Target.Integrity < 0)
                    {
                        Target.Integrity = 50;
                        Target.Reinforced = false;

                        MakeObservation(Loc.S("command_processor.is_no_longer_reinforced_2", ("target", Target.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());

                        Object pairedObject = (Object)(Target.PairedObject());
                        if (pairedObject != null && pairedObject.Reinforced)
                        {
                            pairedObject.Reinforced = false;
                            pairedObject.Integrity = 50;
                        }
                    }
                    return true;
                }

                // Height of whatever is being hit
                double targetHeight = Target.Owner is Architect targetOwner ? targetOwner.YLevelInFeet
                                 : Target.IsBodyPart && Target.Creator is Architect bodyOwner ? bodyOwner.YLevelInFeet
                                 : Target.YLevelInFeet;

                if (
                    Weapon != null &&
                    (
                        !Target.IsBodyPart ||
                        (
                            Target.Creator is not Architect targetCreator ||
                            (Weapon.WeaponMaximumRange + (Executor.Invocations.Contains("slashing") ? 2 : 0)) >= Executor.GetDistance(targetCreator)
                        )
                    ) &&
                    Math.Abs(targetHeight - Executor.YLevelInFeet) <= 5
                )
                {
                    Game1.CalculateAttack(Game1.DetermineAttackVerb(Weapon.DamageType), Executor, Target, "decideforme", Weapon);
                    if (Executor.DoubleStrikeReady)
                    {
                        MakeObservation(Loc.S("command_processor.you_double_strike"), Color.Pink, new EntityList<Entity>());
                        Game1.CalculateAttack(Game1.DetermineAttackVerb(Weapon.DamageType), Executor, Target, "decideforme", Weapon);
                        Executor.DoubleStrikeReady = false;
                    }
                }
                else if (Weapon == null)
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_have_that_object"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    Game1.Announcements.Add(new TextStorage(Loc.S("command_processor.you_wave_your_hands_around_but"), Color.Yellow, new EntityList<Entity>() { })); CompanionDirector.TooFar(Executor);
                }
            }
            else if (CommandID == "attack_body_part_with_item")
            {
                if (Subjects[0] is Architect a)
                {
                    if ((Executor.Room != null && Executor.Room.Architects.Contains(a) || (Executor.Block.Architects.Contains(a) && Executor.Room == null)))
                    {
                        if (a.BodyParts.Any(bodyPart => bodyPart.Type == Subjects[1].Metadata))
                        {
                            Object item = null;

                            if (Subjects[2] is Object)
                            {
                                item = LoadedArchitects[Game1.ArchitectIndex].MainHeldObject == Subjects[2] ? LoadedArchitects[Game1.ArchitectIndex].MainHeldObject :
                                       LoadedArchitects[Game1.ArchitectIndex].OffHeldObject == Subjects[2] ? LoadedArchitects[Game1.ArchitectIndex].OffHeldObject :
                                       Executor.BodyParts.FirstOrDefault(bp => bp == Subjects[2]) ??
                                       Executor.FindBodyPart(Subjects[2].Metadata);
                            }
                            else if (Subjects[2] is Entity)
                            {
                                item = Executor.FindBodyPart(Subjects[2].Metadata);
                            }

                            if (item == null)
                            {
                                // Item not accessible
                                MakeObservation(Loc.S("command_processor.you_need_to_have_that_object"), Color.Yellow, new EntityList<Entity>());
                            }
                            else if (((item.WeaponMaximumRange + (Executor.Invocations.Contains("slashing") ? 2 : 0)) < Executor.GetDistance(a) || Math.Abs(a.YLevelInFeet - Executor.YLevelInFeet) > 5))
                            {
                                // Target too far away (distance or height)
                                Game1.Announcements.Add(new TextStorage(Loc.S("command_processor.you_wave_your_hands_around_but"), Color.Yellow, new EntityList<Entity>() { })); CompanionDirector.TooFar(Executor);
                            }
                            else
                            {
                                // Valid attack
                                Game1.CalculateAttack(Game1.DetermineAttackVerb(item.DamageType), Executor, a.FindBodyPart(Subjects[1].Metadata), "decideforme", item);
                                if (Executor.DoubleStrikeReady)
                                {
                                    MakeObservation(Loc.S("command_processor.you_double_strike"), Color.Pink, new EntityList<Entity>());
                                    Game1.CalculateAttack(Game1.DetermineAttackVerb(item.DamageType), Executor, a.FindBodyPart(Subjects[1].Metadata), "decideforme", item);
                                    Executor.DoubleStrikeReady = false;
                                }
                            }
                        }
                        else
                        {
                            // Target doesn't have the specified body part
                            MakeObservation(Loc.S("command_processor.the_targeted_creature_doesn_t_have"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        // Can't attack the specified target
                        MakeObservation(Loc.S("command_processor.you_can_t_attack_that"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else if (Subjects[0] is Object)
                {
                    // Body parts of objects cannot be attacked
                    MakeObservation(Loc.S("command_processor.you_can_t_target_body_parts_2"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    // Default fallback for invalid targets
                    MakeObservation(Loc.S("command_processor.you_can_t_attack_that"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "fix_hair")
            {
                MakeObservation(Loc.S("command_processor.you_change_your_flamestyle"), Color.MediumPurple, new EntityList<Entity>());

                Executor.HairID += 1;

                if (Executor.HairID == 4)
                {
                    Executor.HairID = 0;
                }
            }
            else if (CommandID == "game_menu")
            {
                if (Game1.LocalUi(Executor))
                {
                    Game1.InInventory = true;
                    Game1.Inventory.Text = "Return";
                }
                Game1.Inventory.Hitbox.X = 1174;
                Game1.SFX.Add(Game1.MenuSelect);
            }
            else if (CommandID == "become_shadow")
            {
                if (Executor.Invisible)
                {
                    MakeObservation(Loc.S("command_processor.you_are_already_in_the_shadows"), Color.Yellow, new EntityList<Entity>());
                }
                else if (Executor.PathOfShadowLevel >= 4)
                {
                    MakeObservation(Loc.S("command_processor.you_enter_the_darkness"), Color.Gray, new EntityList<Entity>());
                    Fx.DiamondFx.OnAnimate(Executor, "becomeshadow");

                    Executor.TryComment("useshadow", 50);

                    Executor.Invisible = true;
                    Game1.SFX.Add(Game1.Invisibility);
                    Executor.ExtraStealth += 1000;
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_are_not_experienced_enough_in"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "exit_invisibility")
            {
                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));
                if (Executor.Invisible)
                {
                    MakeObservation(Loc.S("command_processor.you_exit_the_shadows"), Color.Gray, new EntityList<Entity>());
                    Fx.DiamondFx.OnAnimate(Executor, "exitshadow");
                    Game1.SFX.Add(Game1.Invisibility);
                    Executor.TryComment("useshadow", 50);
                    Executor.Invisible = false;
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_are_not_in_the_shadows"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "level_up")
            {
                if (Subjects[0].Metadata == "up")
                {
                    Executor.Level++;
                    Executor.SpendableLevels++;
                    Fx.DiamondFx.LevelUp(Executor);
                    MakeObservation(Loc.S("command_processor.you_divine_a_soul_from_above"), Color.Yellow, new EntityList<Entity>());
                }
                else if (Subjects[0].Metadata == "down")
                {
                    Executor.Level = 1;
                    Executor.SpendableLevels = 0;

                    // all 16 paths, and every stat point the levels gave (playtest 11-29: the raises stayed)
                    foreach (var p in PathScreen.Paths) p.Set(Executor, 0);
                    if (Executor.LevelStatRaises != null)
                    {
                        foreach (var kv in Executor.LevelStatRaises)
                        {
                            switch (kv.Key)
                            {
                                case "STR": Executor.Strength -= kv.Value; break;
                                case "DEX": Executor.Dexterity -= kv.Value; break;
                                case "AGL": Executor.Agility -= kv.Value; break;
                                case "END": Executor.Endurance -= kv.Value; break;
                                case "FOC": Executor.Focus -= kv.Value; break;
                                case "CHA": Executor.Charisma -= kv.Value; break;
                                case "CRE": Executor.Creativity -= kv.Value; break;
                            }
                        }
                        Executor.LevelStatRaises.Clear();
                    }
                    Executor.RecievedBodyPhysicalStatIncrease = false;
                    Executor.RecievedBodyPhysicalStatIncreaseTwo = false;
                    Executor.ReceivedSoulStatIncrease = false;
                    Executor.LoreConstellations?.Clear();
                    MakeObservation(Loc.S("command_processor.you_lose_all_souls"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.what_in_the_name_of_doge"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "engage_target")
            {
                if (Subjects[0] is Architect targetArchitect)
                {
                    if (ArchitectsToUse.Contains(targetArchitect))
                    {
                        foreach (var architect in ArchitectsToUse)
                        {
                            if (architect == targetArchitect) // The target architect
                            {
                                Executor.ModifyDistance(architect, -1); // Decrease distance by 1
                            }
                            else
                            {
                                Executor.ModifyDistance(architect, 2); // Increase Up all others by 2
                            }
                        }
                        MakeObservation(Loc.S("command_processor.you_focus_your_target_shifting_distances"), Color.Green, new EntityList<Entity>());
                        Executor.CooldownCycles += (int)Math.Round((10 / Executor.Speed));

                        Executor.StepSound(2);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_target_architect_is_not_in"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.the_target_is_not_an_architect"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "approach_target")
            {
                if (Subjects[0] == Executor)
                {
                    MakeObservation(Loc.S("command_processor.i_think_you_re_already_close"), Color.Yellow, new EntityList<Entity>());
                }
                else if (Subjects[0] is Architect targetArchitect)
                {
                    if (ArchitectsToUse.Contains(targetArchitect))
                    {
                        Executor.ModifyDistance(targetArchitect, -2); // Decrease distance by 2
                        MakeObservation(Loc.S("command_processor.you_move_closer_to_the_target"), Color.Green, new EntityList<Entity>());
                        Executor.CooldownCycles += (int)Math.Round((15 / Executor.Speed));

                        Executor.StepSound(2);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_target_architect_is_not_in"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.the_target_is_not_an_architect"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "distance_from_target")
            {
                if (Subjects[0] == Executor)
                {
                    MakeObservation(Loc.S("command_processor.you_cannot_run_away_from_yourself"), Color.Yellow, new EntityList<Entity>());
                }
                else if (Subjects[0] is Architect targetArchitect)
                {
                    if (ArchitectsToUse.Contains(targetArchitect))
                    {
                        Executor.ModifyDistance(targetArchitect, 2); // Increase distance by 2
                        MakeObservation(Loc.S("command_processor.you_increase_your_distance_from_the"), Color.Green, new EntityList<Entity>());
                        Executor.CooldownCycles += (int)Math.Round((15 / Executor.Speed));

                        Executor.StepSound(2);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_target_architect_is_not_in"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.the_target_is_not_an_architect"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "pet")
            {
                if (Subjects[0] is Architect targetArchitect)
                {
                    if (ArchitectsToUse.Contains(targetArchitect))
                    {
                        Executor.CooldownCycles += (int)Math.Round((15 / Executor.Speed));
                        MakeObservation(Loc.S("command_processor.you_deliver_headpats_to", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Green, new EntityList<Entity>());

                        if (!Game1.GameWorld.HumanoidRaces.Contains(targetArchitect.Race) && !Game1.GameWorld.ExtraRaces.Contains(targetArchitect.Race))
                        {
                            if (targetArchitect.CombatCycles == 0)
                            {
                                MakeObservation(Loc.S("command_processor.happy_shibesque_noises", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Lime, new EntityList<Entity>());
                                targetArchitect.Animate("loveresponse");
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.doesn_t_appear_to_be_in", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.looks_very_uncomfortable", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_target_is_not_in_the"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_weren_t_supposed_to_pet"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "wield_item")
            {
                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));

                if (Executor.CarryingEntity != null)
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_drop_your_carried"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    if (Subjects[0] is Object item && Executor.Inventory.Contains(item))
                    {
                        Object.UpgradeTool(item);   // (tools made before they counted as weapons)
                        bool mainArmFunctional = Executor.MainInteractionAppendage.Integrity >= 60;
                        bool offArmFunctional = Executor.OffInteractionAppendage.Integrity >= 50;

                        if (Executor.Race.MainInteractionAppendage.EndsWith("hand"))
                        {
                            string mainArmName = Executor.Race.MainInteractionAppendage.Replace("hand", "arm").ToLower();
                            Object mainArm = Executor.BodyParts.FirstOrDefault(x => x.Type.ToLower() == mainArmName);
                            if (mainArm != null && mainArm.Integrity < 60)
                            {
                                mainArmFunctional = false;
                            }
                        }

                        if (Executor.Race.OffInteractionAppendage.EndsWith("hand"))
                        {
                            string offArmName = Executor.Race.OffInteractionAppendage.Replace("hand", "arm").ToLower();
                            Object offArm = Executor.BodyParts.FirstOrDefault(x => x.Type.ToLower() == offArmName);
                            if (offArm != null && offArm.Integrity < 50)
                            {
                                offArmFunctional = false;
                            }
                        }

                        bool determineFailureMessage = false;

                        // Check if the item is two-handed and both hands are empty
                        if (item.IsTwoHanded)
                        {
                            if (mainArmFunctional && offArmFunctional && Executor.MainHeldObject == null && Executor.OffHeldObject == null)
                            {
                                Executor.MainHeldObject = item;
                                Executor.Inventory.Remove(item);
                                MakeObservation(Loc.S("command_processor.you_wield_the", ("item", item.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { item });
                                Game1.SFX.Add(Game1.Wield);
                                determineFailureMessage = true;
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_need_both_empty_hands_to"), Color.Yellow, new EntityList<Entity>());
                                determineFailureMessage = true;
                                
                            }
                        }
                        else // Single-handed item logic remains the same
                        {
                            if (Executor.MainHeldObject != null && Executor.MainHeldObject.IsTwoHanded && Executor.OffHeldObject == null)
                            {
                                MakeObservation(Loc.S("command_processor.you_cannot_wield_another_item_in"), Color.Yellow, new EntityList<Entity>());
                            }
                            else
                            {
                                if (mainArmFunctional && Executor.MainHeldObject == null)
                                {
                                    Executor.MainHeldObject = item;
                                    Executor.Inventory.Remove(item);
                                    MakeObservation(Loc.S("command_processor.you_wield_the", ("item", item.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { item });
                                    Game1.SFX.Add(Game1.Wield);
                                    determineFailureMessage = true;
                                }
                                else if (offArmFunctional && Executor.OffHeldObject == null)
                                {
                                    Executor.OffHeldObject = item;
                                    Executor.Inventory.Remove(item);
                                    MakeObservation(Loc.S("command_processor.you_wield_the", ("item", item.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { item });
                                    Game1.SFX.Add(Game1.Wield);
                                    determineFailureMessage = true;
                                }
                            }
                        }

                        if (!determineFailureMessage)
                        {
                            if (Executor.MainHeldObject != null && Executor.OffHeldObject != null)
                            {
                                MakeObservation(Loc.S("command_processor.your_hands_are_full"), Color.Yellow, new EntityList<Entity>());
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_have_no_functional_arm_hand"), Color.Yellow, new EntityList<Entity>());
                            }
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.that_is_not_an_object_in"), Color.Yellow, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "holster_item")
            {
                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));

                if (Subjects[0] is Object itemToHolster)
                {
                    // Check if the item is in one of the Executor's hands
                    if (Executor.MainHeldObject == itemToHolster)
                    {
                        Executor.Inventory.Add(itemToHolster);
                        Executor.MainHeldObject = null;
                        MakeObservation(Loc.S("command_processor.you_holster_the", ("item_to_holster", itemToHolster.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { itemToHolster });
                        Game1.SFX.Add(Game1.Holster);
                    }
                    else if (Executor.OffHeldObject == itemToHolster)
                    {
                        Executor.Inventory.Add(itemToHolster);
                        Executor.OffHeldObject = null;
                        MakeObservation(Loc.S("command_processor.you_holster_the", ("item_to_holster", itemToHolster.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { itemToHolster });
                        Game1.SFX.Add(Game1.Holster);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_are_not_holding_that_item"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.that_is_not_a_valid_item"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "ditch_inventory")
            {
                Executor.CooldownCycles += (int)(Math.Round(50 / Executor.Speed));

                EntityList<Object> Clothings = new EntityList<Object>();
                foreach (Object o in Executor.Clothing)
                {
                    if (o.Type != "undergarment" && o.Type != "brassiere")
                    {
                        Clothings.Add(o);
                    }
                }

                foreach (Object o in Clothings)
                {
                    Executor.Clothing.Remove(o);
                    (Executor.Room != null ? Executor.Room.Objects : Executor.Block.Objects).Add(o);
                    o.Room = Executor.Room;
                    o.Block = Executor.Block;

                    // Incur market debt if in a market
                    if (Executor.Structure != null && Executor.Structure.KeepsBook)
                    {
                        Executor.Structure.AddMarketDebt(Executor, (o.Value()));
                    }
                }

                var itemsToMove = new EntityList<Object>(Executor.Inventory);
                // what's in your hands goes too (not body parts used as weapons)
                foreach (var held in new[] { Executor.MainHeldObject, Executor.OffHeldObject })
                    if (held != null && !Executor.BodyParts.Contains(held) && !itemsToMove.Contains(held))
                    {
                        itemsToMove.Add(held);
                    }
                Executor.MainHeldObject = Executor.BodyParts.Contains(Executor.MainHeldObject) ? Executor.MainHeldObject : null;
                Executor.OffHeldObject = Executor.BodyParts.Contains(Executor.OffHeldObject) ? Executor.OffHeldObject : null;

                foreach (Object o in itemsToMove)
                {
                    Executor.Inventory.Remove(o);
                    (Executor.Room != null ? Executor.Room.Objects : Executor.Block.Objects).Add(o);
                    o.Room = Executor.Room;
                    o.Block = Executor.Block;

                    // Incur market debt if in a market
                    if (Executor.Structure != null && Executor.Structure.KeepsBook)
                    {
                        Executor.Structure.AddMarketDebt(Executor, (o.Value()));
                    }
                }

                foreach(Architect a in ArchitectsToUse)
                {
                    if(a != Executor)
                    {
                        a.Animate("shock");
                    }
                }

                MakeObservation(Loc.S("command_processor.you_drop_your_inventory"), Color.Orange, new EntityList<Entity>());
            }
            else if (CommandID == "take_item_from")
            {
                Executor.CooldownCycles += (int)Math.Round(5 / Executor.Speed);

                if (Subjects.Count > 1 && (Subjects[1].Metadata == "shadow fountain" || (Subjects[1] is Object && ((Object)Subjects[1]).Type == "shadow fountain")))
                {
                    // Shadow storage logic
                    if (Executor.Room == null)
                    {
                        bool StorageFound = false;

                        foreach (Object o in Executor.Block.Objects)
                        {
                            if (o.Type == "shadow fountain")
                            {
                                if (Executor.ShadowStorage.Contains((Object)Subjects[0]))
                                {
                                    // Multi-item check
                                    bool otherItemsExist = Executor.ShadowStorage.Count(obj => obj.Type == ((Object)Subjects[0]).Type && obj.Materials.SequenceEqual(((Object)Subjects[0]).Materials)) > 1;

                                    if (otherItemsExist)
                                    {
                                        Executor.SelectedContainer = o;
                                        Executor.TryTakeItemType = ((Object)Subjects[0]).Type;
                                        Executor.TryTakeMaterials.Clear();
                                        Executor.TryTakeMaterials.UnionWith(((Object)Subjects[0]).Materials);

                                        Game1.GameState = "trytake"; // Switch to selection state
                                    }
                                    else
                                    {
                                        // Proceed with normal item retrieval
                                        Game1.StowTakenItem(Executor, (Object)Subjects[0]);

                                        Executor.ShadowStorage.Remove((Object)Subjects[0]);

                                        MakeObservation(Loc.S("command_processor.you_retrieve_the_from_the_shadow", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                                        StorageFound = true;

                                        ((Object)Subjects[0]).PlaySound();

                                        // Add historical event for taking the item
                                        Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + Executor.Name + (" " + Loc.En("command_processor.took") + " ") + Subjects[0].Name + (" " + Loc.En("command_processor.from_shadow_storage_in") + " ") + Executor.Location.Name + ".", Executor.Location.Region, new EntityList<Entity>() { Executor, Subjects[0], Executor.Location }));

                                    }
                                }
                                else
                                {
                                    MakeObservation(Loc.S("command_processor.the_shadow_storage_does_not_contain"), Color.Green, new EntityList<Entity>());
                                }
                                break;
                            }
                        }

                        if (!StorageFound)
                        {
                            MakeObservation(Loc.S("command_processor.there_is_not_a_shadow_storage"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.there_is_not_a_shadow_storage"), Color.Green, new EntityList<Entity>());
                    }
                }
                else
                {
                    EntityList<Object> searchScope = Executor.Room != null ? Executor.Room.Objects : Executor.Block.Objects;
                    Object container = null;
                    Object itemToTake = null;

                    // Standard container item retrieval
                    foreach (Object obj in searchScope)
                    {
                        foreach (Object containedObj in obj.ContainedObjects)
                        {
                            if (containedObj.Type == ((Object)Subjects[0]).Type && containedObj.Materials.SequenceEqual(((Object)Subjects[0]).Materials))
                            {
                                container = obj;
                                itemToTake = containedObj;
                                break;
                            }
                        }
                        if (container != null && itemToTake != null)
                        {
                            break;
                        }
                    }

                    if (container == null || itemToTake == null)
                    {
                        MakeObservation(Loc.S("command_processor.you_cannot_take_that_for_some"), Color.Green, new EntityList<Entity>());
                    }
                    else
                    {
                        // Multi-item check
                        bool otherItemsExist = container.ContainedObjects.Count(obj => obj.Type == itemToTake.Type && obj.Materials.SequenceEqual(itemToTake.Materials)) > 1;

                        if (otherItemsExist)
                        {
                            Executor.SelectedContainer = container;
                            Executor.TryTakeItemType = itemToTake.Type;
                            Executor.TryTakeMaterials.Clear();
                            Executor.TryTakeMaterials.UnionWith(itemToTake.Materials);

                            Game1.GameState = "trytake"; // Switch to selection state
                        }
                        else
                        {
                            // Proceed with taking the item
                            Game1.StowTakenItem(Executor, itemToTake);

                            Executor.IDidSomethingBadSoScanForShockMines();

                            container.ContainedObjects.Remove(itemToTake);

                            MakeObservation(Loc.S("command_processor.you_remove_the_from_the", ("item_to_take", itemToTake.ReferredToNames[0]), ("container", container.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { itemToTake, container });

                            if (Game1.PossibleMagicalItems.Contains(((Object)Subjects[0]).Type)
                                        && ((Object)Subjects[0]).SpecialKnowledge != null
                                        && Game1.GameWorld.AllLegendarySpells.Contains(((Object)Subjects[0]).SpecialKnowledge))
                            {
                                MakeObservation(
                                    Loc.S("command_processor.this_legendary_artifact_contains_an_unprecedented"),
                                    Color.PaleVioletRed,
                                    new EntityList<Entity>()
                                );
                                MakeObservation(
                                    ((Object)Subjects[0]).SpecialKnowledge.Name,
                                    Color.PaleVioletRed,
                                    new EntityList<Entity>()
                                );
                                MakeObservation(
                                    Loc.LabelS(Game1.SkillSpellDescriptions[((Object)Subjects[0]).SpecialKnowledge.Name]),
                                    Color.PaleVioletRed,
                                    new EntityList<Entity>()
                                );

                            }

                            itemToTake.PlaySound();

                            if (Executor.Structure != null && Executor.Structure.KeepsBook)
                            {
                                Executor.Structure.AddMarketDebt(Executor, -(itemToTake.Value()));
                            }
                        }
                    }
                }
            }
            else if (CommandID == "place_item_in")
            {
                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));

                Object container = (Subjects[1] is Object subjectObject && subjectObject.IsContainer) ? subjectObject : null;
                bool isShadowStorage = Subjects[1].Metadata == "shadow fountain" || (Subjects[1] is Object && ((Object)(Subjects[1])).Type == "shadow fountain");

                if (isShadowStorage)
                {
                    foreach (Object o in Executor.Block.Objects)
                    {
                        if (o.Type == "shadow fountain")
                        {
                            container = o;
                            break;
                        }
                    }

                    if (container == null)
                    {
                        MakeObservation(Loc.S("command_processor.there_is_no_shadow_storage_nearby"), Color.Yellow, new EntityList<Entity>());
                    }
                }

                if (container == null)
                {
                    MakeObservation(Loc.S("command_processor.can_t_hold_anything", ("subjects", Subjects[1].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    Object itemToPlace = (Object)Subjects[0];

                    // Multi-item check
                    bool otherItemsExist = Executor.Inventory.Count(obj => obj.Type == itemToPlace.Type && obj.Materials.SequenceEqual(itemToPlace.Materials)) > 1;

                    if (otherItemsExist)
                    {
                        Executor.SelectedContainerForPlacing = container;
                        Executor.TryPlaceItemType = itemToPlace.Type;
                        Executor.TryPlaceMaterials.Clear();
                        Executor.TryPlaceMaterials.UnionWith(itemToPlace.Materials);

                        Game1.GameState = "tryplace"; // Switch to selection state
                    }
                    else
                    {
                        // Remove from inventory or hands
                        if (Executor.MainHeldObject == itemToPlace)
                        {
                            Executor.MainHeldObject = null;
                        }
                        else if (Executor.OffHeldObject == itemToPlace)
                        {
                            Executor.OffHeldObject = null;
                        }
                        else
                        {
                            Executor.Inventory.Remove(itemToPlace);
                        }

                        // Place into the container (shadow storage or normal)
                        if (isShadowStorage)
                        {
                            Executor.ShadowStorage.Add(itemToPlace);
                            MakeObservation(Loc.S("command_processor.you_place_the_into_the_shadow", ("item_to_place", itemToPlace.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { itemToPlace });
                        }
                        else
                        {
                            container.ContainedObjects.Add(itemToPlace);
                            MakeObservation(Loc.S("command_processor.you_place_the_into_the", ("item_to_place", itemToPlace.ReferredToNames[0]), ("container", container.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { itemToPlace, container });
                        }

                        itemToPlace.PlaySound();

                        if (Executor.Structure != null && Executor.Structure.KeepsBook)
                        {
                            Executor.Structure.AddMarketDebt(Executor, (itemToPlace.Value()));
                        }
                    }
                }
            }
            else if (CommandID == "claim_structure")
            {
                if (Executor.Structure == null)
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_be_in_a"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    bool canClaimStructure = true;

                    foreach (Architect a in Game1.LoadedArchitects)
                    {
                        // Check if the architect is alive
                        if (a.IsAlive && !Game1.GameWorld.GamePlayerAssociation.Associates.Contains(a) && a.HomeLocation == Executor.Location)
                        {
                            canClaimStructure = false;
                            break; // No need to check further if one condition fails
                        }
                    }

                    // Check surrounding districts for any architects
                    if (canClaimStructure && Executor.Location.Districts.Count > 1)
                    {
                        foreach (District district in Executor.Location.Districts)
                        {
                            // Skip the Executor's current district
                            if (district != Executor.District && district.DistrictArchitects.Count > 0)
                            {
                                canClaimStructure = false;
                                break; // No need to check further if one district fails
                            }
                        }
                    }

                    if (canClaimStructure)
                    {
                        // Logic for allowing structure claim
                        Game1.GameWorld.GamePlayerAssociation.Residences.Add(Executor.Structure);
                        MakeObservation(Loc.S("command_processor.is_now_a_residence_of_you", ("structure", Executor.Structure.Name), ("game_player_association", Game1.GameWorld.GamePlayerAssociation.Name)), Color.Green, new EntityList<Entity>());
                    }
                    else
                    {
                        // Logic for not allowing structure claim
                        MakeObservation(Loc.S("command_processor.you_cannot_control_this_structure_yet"), Color.Red, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "ascend")
            {
                if (Executor.TriedAscend == false)
                {
                    MakeObservation(Loc.S("command_processor.the_ascend_command_lets_you_access"), Color.Red, new EntityList<Entity>());
                    Executor.TriedAscend = true;
                }
                else
                {
                    if (Executor.Structure != null && Game1.GameWorld.GamePlayerAssociation.Residences.Contains(Executor.Structure))
                    {
                        Game1.GameState = "ascendant";
                        Game1.AscendantState = "main";
                        Game1.GameWorld.GameMode = "ascendant";

                        foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                        {
                            Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + a.Name + (" " + Loc.En("command_processor.sought_greater_control_in") + " ") + a.Location.Name + ".", Executor.Location.Region, new EntityList<Entity>() { a, a.Location }));
                        }

                        Executor.Location.Government = Game1.GameWorld.GamePlayerAssociation.ActiveParty;

                        Game1.GameWorld.GamePlayerAssociation.Residences.Add(Executor.Structure);

                        Game1.GameWorld.RevealNearbyTiles(Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorX, Game1.GameWorld.GamePlayerAssociation.ActiveParty.MapCursorZ, 24, false);

                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects[0].District.Unload();

                        foreach (Architect a in Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects)
                        {
                            // Break all prisms into fragments
                            var prismsToConvert = a.Inventory
                                .Where(item => item.Type == "prism" && item.Name == null && item.Materials[0] == Game1.GameWorld.Vitalium)
                                .ToList();

                            foreach (var prism in prismsToConvert)
                            {
                                a.Inventory.Remove(prism);
                                prism.Delete();

                                for (int i = 0; i < 50; i++)
                                {
                                    a.Inventory.Add(
                                        new Object(null, "fragment", new EntityList<Material> { Game1.GameWorld.Vitalium }, null)
                                    );
                                }
                            }
                        }


                        Game1.GameWorld.GamePlayerAssociation.Associates.AddRange(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects);
                        Game1.GameWorld.GamePlayerAssociation.Associates = Game1.GameWorld.GamePlayerAssociation.Associates.Distinct();

                        MakeObservation(Loc.S("command_processor.has_elevated_to_a_much_greater", ("game_player_association", Game1.GameWorld.GamePlayerAssociation.Name)), Color.OrangeRed, new EntityList<Entity>());

                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_do_not_control_the_structure"), Color.Red, new EntityList<Entity>());
                    }
                }

            }
            else if (CommandID == "wait")
            {
                string timeKey = Subjects[0].Metadata?.ToLowerInvariant();
                Dictionary<string, decimal> waitTimeLookup = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
{
    { Loc.En("command_processor.a_cycle"), 0.1m },
    { Loc.En("command_processor.one_cycle"), 0.1m },
    { Loc.En("command_processor.two_cycles"), 0.2m },
    { Loc.En("command_processor.three_cycles"), 0.3m },
    { Loc.En("command_processor.four_cycles"), 0.4m },
    { Loc.En("command_processor.five_cycles"), 0.5m },
    { Loc.En("command_processor.six_cycles"), 0.6m },
    { Loc.En("command_processor.seven_cycles"), 0.7m },
    { Loc.En("command_processor.eight_cycles"), 0.8m },
    { Loc.En("command_processor.nine_cycles"), 0.9m },
    { Loc.En("command_processor.a_second"), 1 },
    { Loc.En("command_processor.one_second"), 1 },
    { Loc.En("command_processor.two_seconds"), 2 },
    { Loc.En("command_processor.three_seconds"), 3 },
    { Loc.En("command_processor.four_seconds"), 4 },
    { Loc.En("command_processor.five_seconds"), 5 },
    { Loc.En("command_processor.six_seconds"), 6 },
    { Loc.En("command_processor.seven_seconds"), 7 },
    { Loc.En("command_processor.eight_seconds"), 8 },
    { Loc.En("command_processor.nine_seconds"), 9 },
    { Loc.En("command_processor.ten_seconds"), 10 },
    { Loc.En("command_processor.eleven_seconds"), 11 },
    { Loc.En("command_processor.twelve_seconds"), 12 },
    { Loc.En("command_processor.thirteen_seconds"), 13 },
    { Loc.En("command_processor.fourteen_seconds"), 14 },
    { Loc.En("command_processor.fifteen_seconds"), 15 },
    { Loc.En("command_processor.sixteen_seconds"), 16 },
    { Loc.En("command_processor.seventeen_seconds"), 17 },
    { Loc.En("command_processor.eighteen_seconds"), 18 },
    { Loc.En("command_processor.nineteen_seconds"), 19 },
    { Loc.En("command_processor.twenty_seconds"), 20 },
    { Loc.En("command_processor.twenty_one_seconds"), 21 },
    { Loc.En("command_processor.twenty_two_seconds"), 22 },
    { Loc.En("command_processor.twenty_three_seconds"), 23 },
    { Loc.En("command_processor.twenty_four_seconds"), 24 },
    { Loc.En("command_processor.twenty_five_seconds"), 25 },
    { Loc.En("command_processor.thirty_seconds"), 30 },
    { Loc.En("command_processor.thirty_five_seconds"), 35 },
    { Loc.En("command_processor.forty_seconds"), 40 },
    { Loc.En("command_processor.forty_five_seconds"), 45 },
    { Loc.En("command_processor.fifty_seconds"), 50 },
    { Loc.En("command_processor.fifty_five_seconds"), 55 },
    { Loc.En("command_processor.sixty_seconds"), 60 },
    { Loc.En("command_processor.a_minute"), 60 },
    { Loc.En("command_processor.one_minute"), 60 },
    { Loc.En("command_processor.two_minutes"), 120 },
    { Loc.En("command_processor.three_minutes"), 180 },
    { Loc.En("command_processor.four_minutes"), 240 },
    { Loc.En("command_processor.five_minutes"), 300 },
    { Loc.En("command_processor.six_minutes"), 360 },
    { Loc.En("command_processor.seven_minutes"), 420 },
    { Loc.En("command_processor.eight_minutes"), 480 },
    { Loc.En("command_processor.nine_minutes"), 540 },
    { Loc.En("command_processor.ten_minutes"), 600 },
    { Loc.En("command_processor.fifteen_minutes"), 900 },
    { Loc.En("command_processor.twenty_minutes"), 1200 },
    { Loc.En("command_processor.thirty_minutes"), 1800 },
    { Loc.En("command_processor.forty_five_minutes"), 2700 },
    { Loc.En("command_processor.one_hour"), 3600 },
    { Loc.En("command_processor.an_hour"), 3600 }
};

                if (timeKey != null && waitTimeLookup.TryGetValue(timeKey, out decimal value))
                {
                    bool isCycle = timeKey.Contains("cycle");
                    int cyclesToWait = (int)Math.Round(value * 10); // 10 cycles per second

                    Executor.CooldownCycles += cyclesToWait;

                    LocString observationMessage = (isCycle ? (cyclesToWait == 1 ? Loc.S("command_processor.you_wait_for_one_cycle") : Loc.S("command_processor.you_wait_for_cycles", ("cycles_to_wait", cyclesToWait))) : (value == 1 ? Loc.S("command_processor.you_wait_for_one_second") : Loc.S("command_processor.you_wait_for_seconds", ("value", string.Format("{0:0}", value)))));

                    MakeObservation(observationMessage, Color.Green, new EntityList<Entity>());
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.that_is_not_a_recognized_time"), Color.ForestGreen, new EntityList<Entity>());
                }
            }
            else if (CommandID == "wear_item" && (Subjects.Count() == 1 || Subjects[0].Metadata == "all"))
            {
                if (ExtraPlaces.RefuseWear(Executor, Subjects))
                {
                    return false; // the vine outfit is worn alone
                }
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                if (Subjects[0].Metadata == "all")
                {
                    var wearableItems = Executor.Inventory.Where(item => item.IsWearable);

                    if (wearableItems.Count > 0)
                    {
                        (wearableItems[0]).PlaySound();
                    }

                    if (Executor.MainHeldObject != null && Executor.MainHeldObject.IsWearable)
                    {
                        wearableItems.Add(Executor.MainHeldObject);
                        Executor.MainHeldObject = null;
                    }

                    if (Executor.OffHeldObject != null && Executor.OffHeldObject.IsWearable)
                    {
                        wearableItems.Add(Executor.OffHeldObject);
                        Executor.OffHeldObject = null;
                    }

                    foreach (var item in wearableItems)
                    {
                        if (item.Type == "undergarment" || item.Type == "brassiere")
                        {
                            // Drop the undergarment item
                            Executor.Inventory.Remove(item);

                            if (Executor.Room != null)
                            {
                                Executor.Room.Objects.Add(item);
                                item.Room = Executor.Room;
                                item.Block = Executor.Room.Structure.Block;
                                MakeObservation(Loc.S("command_processor.you_drop_the", ("item", item.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { item });
                            }
                            else
                            {
                                Executor.Block.Objects.Add(item);
                                item.Block = Executor.Block;
                                MakeObservation(Loc.S("command_processor.you_drop_the", ("item", item.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { item });
                            }

                            if (Executor.Structure != null && Executor.Structure.KeepsBook)
                            {
                                Executor.Structure.AddMarketDebt(Executor, (item.Value()));
                            }

                            // Add historical event for dropping the item
                            if (item.Name != null)
                            {
                                if (Executor.Structure == null)
                                {
                                    Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + item.Name + " in " + Executor.Location.Name + ".", Executor.Location.Region, new EntityList<Entity>() { Executor, item, Executor.Location }));
                                }
                                else
                                {
                                    Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + item.Name + " in " + Executor.Location.Name + (Loc.En("command_processor.at_the") + " ") + Executor.Structure.Type + " " + Executor.Structure.Name + ".", Executor.Location.Region, new EntityList<Entity>() { Executor, item, Executor.Location, Executor.Structure }));

                                    Executor.Structure.HistoricalObjects.Add(item);
                                }
                            }
                        }
                        else if (Executor.Clothing.Any(c => c.Type == item.Type) && item.Type != "amulet")
                        {
                            MakeObservation(Loc.S("command_processor.you_can_t_wear_more_than", ("type", item.Type)), Color.Yellow, new EntityList<Entity>());
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_put_on_the", ("item", item.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { item });

                            Executor.Clothing.Add(item);
                            Executor.Inventory.Remove(item);
                            Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));
                        }
                    }
                }
                else if (Subjects[0] is Object && (Executor.Inventory.Contains(((Object)Subjects[0])) || Executor.MainHeldObject == ((Object)Subjects[0]) || Executor.OffHeldObject == ((Object)Subjects[0])))
                {

                    Object item = ((Object)Subjects[0]);

                    // Take the item out of wherever it is carried, so it is never in two places at once.
                    void TakeFromCarried(Object o)
                    {
                        Executor.Inventory.Remove(o);
                        if (Executor.MainHeldObject == o)
                        {
                            Executor.MainHeldObject = null;
                        }
                        if (Executor.OffHeldObject == o)
                        {
                            Executor.OffHeldObject = null;
                        }
                    }

                    if (item.IsWearable)
                    {
                        if (Executor.Clothing.Any(c => c.Type == item.Type) && item.Type != "amulet")
                        {
                            var existing = Executor.Clothing.First(c => c.Type == item.Type);

                            // Swap out existing item
                            Executor.Clothing.Remove(existing);
                            Executor.Inventory.Add(existing);

                            TakeFromCarried(item);
                            Executor.Clothing.Add(item);

                            MakeObservation(Loc.S("command_processor.you_swap_out_the_for_the", ("existing", existing.ReferredToNames[0]), ("item", item.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { existing, item });
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_put_on_the_2", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });

                            if (Executor.Inventory.Contains(((Object)Subjects[0])))
                            {
                                Executor.Inventory.Remove((Object)Subjects[0]);
                            }
                            else if (Executor.OffHeldObject == ((Object)Subjects[0]))
                            {
                                Executor.OffHeldObject = null;
                            }
                            else
                            {
                                Executor.MainHeldObject = null;
                            }

                            ((Object)Subjects[0]).PlaySound();

                            Executor.Clothing.Add(((Object)Subjects[0]));
                        }
                    }
                    else
                    {
                        if (Executor.Clothing.Count() > 0)
                        {
                            MakeObservation(Loc.S("command_processor.you_hang_the_off_of_your", ("subjects", Subjects[0].ReferredToNames[0]), ("clothing", Executor.Clothing[Game1.GameWorld.rnd.Next(Executor.Clothing.Count())].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            TakeFromCarried(item);
                            Executor.Clothing.Add(item);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_aren_t_wearing_anything_to"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                }
                else if (Subjects[0] is Architect a)
                {
                    if (TownCritters.Wearable(a) && a.Block == Executor.Block && a.Room == Executor.Room)
                    {
                        MakeObservation(TownCritters.IsFelae(a) ? Loc.S("critters.you_deploy_the_felae") : Loc.S("command_processor.you_deploy_the_shiba_inu_it"), Color.Green, new EntityList<Entity>());
                        Executor.MeldedShibas.Add(a);
                        Fx.DiamondFx.CritterMeld(Executor, TownCritters.IsFelae(a));   // the ultimate imbuement of power (it isn't)

                        if (a.Room != null)
                        {
                            a.Room.Architects.Remove(a);
                        }
                        else
                        {
                            a.Block.Architects.Remove(a);
                        }

                        Game1.SFX.Add(Game1.Shatter);

                        a.Room = null;
                        a.Block = null;
                        Game1.LoadedArchitectsToRemove.Add(a);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_can_t_wear_that_it"), Color.Green, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_have_an_object"), Color.Green, new EntityList<Entity>());
                }
            }
            else if (CommandID == "pick_up_item" && Subjects.Count > 0 && Subjects.Last() is Object wardHeld && Quests.Wards.Holds(wardHeld, Executor.District, out _))
            {
                MakeObservation(Loc.S("command_processor.won_t_move_the_pylons_field", ("ward_held", Game1.Capitalize(wardHeld.ReferredToNames[0]))), Color.Orange, new EntityList<Entity>() { wardHeld });
            }
            else if (CommandID == "pick_up_void") // (PathVoid.Reroute: "pick up" / "take" aimed at a void)
            {
                MakeObservation(Loc.S("command_processor.your_hand_closes_on_nothing_a"), Color.Yellow, new EntityList<Entity>());
            }
            else if (CommandID == "pick_up_item" && (Subjects.Count() == 1 || (Subjects.Count() == 2 && Subjects[0].Metadata == "up") || Subjects[0].Metadata == "all"))
            {
                List<Entity> effectiveSubjects = (Subjects.Count == 2 && Subjects[0].Metadata == "up")
    ? Subjects.Skip(1).ToList()
    : Subjects;

                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));

                bool KeepAddingSounds = true;

                if (effectiveSubjects[0] is Object || effectiveSubjects[0].Metadata == "all")
                {
                    EntityList<Object> objectList = null;

                    if (Executor.Room != null)
                    {
                        objectList = LoadedArchitects[Game1.ArchitectIndex].Room.Objects;
                    }
                    else
                    {
                        objectList = LoadedArchitects[Game1.ArchitectIndex].Block.Objects;
                    }

                    if (effectiveSubjects[0].Metadata == "all")
                    {
                        // Summarized 'pick up all' logic
                        var objectsToPickUp = objectList.ToList();
                        int pickedUpCount = 0;
                        int tooHeavyCount = 0;

                        // We'll still record historical events, but skip the repeated pick-up messages
                        foreach (var obj in objectsToPickUp)
                        {
                            if (PathVoid.IsVoid(obj))
                            {
                                continue; // a void is never carried
                            }
                            if (obj.Weight > 6000)
                            {
                                tooHeavyCount++;
                                continue;
                            }

                            // Remove from room/block and add to inventory
                            objectList.Remove(obj);
                            LoadedArchitects[Game1.ArchitectIndex].Inventory.Add(obj);

                            // Remove references to the old location
                            if (obj.Room != null && obj.Room.Structure.HistoricalObjects.Contains(obj))
                            {
                                obj.Room.Structure.HistoricalObjects.Remove(obj);
                            }
                            obj.Block = null;
                            obj.Room = null;

                            // Historical event for each object
                            if (obj.Name != null)
                            {
                                Game1.GameWorld.HistoricalEvents.Add(new Event(
                                    Date + " " + Executor.Name + (" " + Loc.En("game1.acquired") + " ") + obj.Name + " in " + Executor.Location.Name + ".",
                                    Executor.Location.Region,
                                    new EntityList<Entity>() { Executor, obj, Executor.Location }
                                ));
                            }

                            ItemPickupPopup(Executor, obj);   // (also after "take ~ from ~": the chest popup was missing)

                            // Market debt adjustments
                            if (Executor.Structure != null && Executor.Structure.KeepsBook)
                            {
                                Executor.Structure.AddMarketDebt(Executor, -(obj.Value()));
                            }

                            // Cooldown
                            Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));
                            pickedUpCount++;
                        }

                        // Single summarized messages
                        if (pickedUpCount > 0)
                        {
                            MakeObservation(
                                Loc.S("command_processor.you_gather_up_item_and_add", ("picked_up_count", pickedUpCount), ("choice", (pickedUpCount > 1 ? "s" : "")), ("choice2", (pickedUpCount > 1 ? Loc.S("command_processor.them") : Loc.S("command_processor.it")))),
                                Color.Yellow,
                                new EntityList<Entity>()
                            );

                            Executor.Animate("pickup");
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.there_are_no_items_you_can"), Color.Yellow, new EntityList<Entity>());
                        }

                        if (tooHeavyCount > 0)
                        {
                            MakeObservation(
                                Loc.S("command_processor.item_too_heavy_to_pick_up", ("too_heavy_count", tooHeavyCount), ("choice", (tooHeavyCount > 1 ? "s" : "")), ("choice2", (tooHeavyCount > 1 ? Loc.S("command_processor.were") : Loc.S("command_processor.was")))),
                                Color.Yellow,
                                new EntityList<Entity>()
                            );
                        }
                    }
                    else if (objectList != null)
                    {
                        // Other objects that stack with it
                        bool otherObjectsExist = OriginalCommand != ClickShortcut && effectiveSubjects[0] is Object pickObj && objectList.Any(
                            obj => obj != pickObj && SameStack(obj, pickObj)
                        );

                        if (otherObjectsExist)
                        {
                            if (((Object)effectiveSubjects[0]).Weight > 6000)
                            {
                                MakeObservation(
                                    Loc.S("command_processor.the_is_too_heavy_to_pick", ("effective_subjects", effectiveSubjects[0].ReferredToNames[0])),
                                    Color.Yellow,
                                    new EntityList<Entity>() { effectiveSubjects[0] }
                                );


                                if (((Object)effectiveSubjects[0]).Weight < (7000 + (Executor.Strength * 1000)))
                                {
                                    Executor.CompanionMessage("haul", "");
                                }
                            }
                            else
                            {
                                Executor.TryPickUpItemType = ((Object)effectiveSubjects[0]).Type;
                                Executor.TryPickUpMaterials.Clear();

                                foreach (var material in ((Object)effectiveSubjects[0]).Materials)
                                {
                                    Executor.TryPickUpMaterials.Add(material);
                                }
                            }
                        }
                        else
                        {
                            if (objectList.Contains(effectiveSubjects[0]))
                            {

                                if (((Object)effectiveSubjects[0]).Weight > 6000)
                                {
                                    MakeObservation(
                                        Loc.S("command_processor.the_is_too_heavy_to_pick", ("effective_subjects", effectiveSubjects[0].ReferredToNames[0])),
                                        Color.Yellow,
                                        new EntityList<Entity>() { effectiveSubjects[0] }
                                    );

                                    if (((Object)effectiveSubjects[0]).Weight < (7000 + (Executor.Strength * 1000)))
                                    {
                                        Executor.CompanionMessage("haul", "");
                                    }
                                }
                                else
                                {
                                    // Proceed as normal
                                    MakeObservation(
                                        Loc.S("command_processor.you_pick_up_the_and_put", ("effective_subjects", effectiveSubjects[0].ReferredToNames[0])),
                                        Color.Yellow,
                                        new EntityList<Entity>() { effectiveSubjects[0] }
                                    );

                                    Executor.IDidSomethingBadSoScanForShockMines();


                                    Executor.Animate("pickup");

                                    objectList.Remove((Object)effectiveSubjects[0]);

                                    LoadedArchitects[Game1.ArchitectIndex].Inventory.Add((Object)effectiveSubjects[0]);

                                    if (KeepAddingSounds)
                                    {
                                        ((Object)effectiveSubjects[0]).PlaySound();
                                    }
                                    KeepAddingSounds = false;

                                    Game1.ItemPickupGuiLines.Clear();

                                    if (((Object)effectiveSubjects[0]).Room != null &&
                                        ((Object)effectiveSubjects[0]).Room.Structure.HistoricalObjects.Contains(((Object)effectiveSubjects[0])))
                                    {
                                        ((Object)effectiveSubjects[0]).Room.Structure.HistoricalObjects.Remove(((Object)effectiveSubjects[0]));
                                    }

                                    ((Object)effectiveSubjects[0]).Block = null;
                                    ((Object)effectiveSubjects[0]).Room = null;

                                    if (Game1.PossibleMagicalItems.Contains(((Object)effectiveSubjects[0]).Type)
                                        && ((Object)effectiveSubjects[0]).SpecialKnowledge != null
                                        && Game1.GameWorld.AllLegendarySpells.Contains(((Object)effectiveSubjects[0]).SpecialKnowledge))
                                    {
                                        MakeObservation(
                                            Loc.S("command_processor.this_legendary_artifact_contains_an_unprecedented"),
                                            Color.PaleVioletRed,
                                            new EntityList<Entity>()
                                        );
                                        MakeObservation(
                                            ((Object)effectiveSubjects[0]).SpecialKnowledge.Name,
                                            Color.PaleVioletRed,
                                            new EntityList<Entity>()
                                        );
                                        MakeObservation(
                                            Loc.LabelS(Game1.SkillSpellDescriptions[((Object)effectiveSubjects[0]).SpecialKnowledge.Name]),
                                            Color.PaleVioletRed,
                                            new EntityList<Entity>()
                                        );

                                    }

                                    if (((Object)effectiveSubjects[0]).Name != null)
                                    {
                                        Game1.GameWorld.HistoricalEvents.Add(new Event(
                                            Date + " " + Executor.Name + (" " + Loc.En("game1.acquired") + " ") + ((Object)effectiveSubjects[0]).Name + " in " + Executor.Location.Name + ".",
                                            Executor.Location.Region,
                                            new EntityList<Entity>() { Executor, effectiveSubjects[0], Executor.Location }
                                        ));
                                    }

                                    if (((Object)effectiveSubjects[0]).Imbuements.Count() > 0 ||
                                        ((Object)effectiveSubjects[0]).IsWeapon || ((Object)effectiveSubjects[0]).AmuletGift != "")
                                    {
                                        if (Game1.LocalUi(Executor))
                                        {
                                            Game1.IsInGui = true; // (the item popup: the acting player's screen only)
                                        }

                                        if (((Object)effectiveSubjects[0]).Name != null)
                                        {
                                            Game1.ItemPickupGuiLines.Add(
                                                Game1.Capitalize(((Object)effectiveSubjects[0]).Name) + ", " +
                                                Game1.Capitalize(((Object)effectiveSubjects[0]).Materials[0].Name) + " " +
                                                Game1.Capitalize(((Object)effectiveSubjects[0]).Type)
                                            );
                                        }
                                        else
                                        {
                                            Game1.ItemPickupGuiLines.Add(
                                                Game1.Capitalize(((Object)effectiveSubjects[0]).Materials[0].Name) + " " +
                                                Game1.Capitalize(((Object)effectiveSubjects[0]).Type)
                                            );
                                        }

                                        if (((Object)effectiveSubjects[0]).Materials[0].Type == "metal")
                                        {
                                            { }   // (tip removed)
                                        }

                                        if (((Object)effectiveSubjects[0]).Imbuements.Count() == 0)
                                        {
                                            Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_object_has_no_imbuements"));
                                        }
                                        else
                                        {
                                            List<string> ImbuementDescriptions = new List<string>();
                                            Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_object_has_some_intriguing_properties"));
                                            foreach (Imbuement i in ((Object)effectiveSubjects[0]).Imbuements)
                                            {
                                                Game1.ItemPickupGuiLines.Add(i.GetDescription());
                                            }
                                        }

                                        if (((Object)effectiveSubjects[0]).AmuletGift != "")
                                        {
                                            Game1.ItemPickupGuiLines.Add(Loc.En("command_processor.this_amulet_provides_a_divine_power"));
                                            Game1.ItemPickupGuiLines.Add(((Object)effectiveSubjects[0]).Description);
                                        }


                                        Game1.ShowItemCard(Executor);
                                        Executor.TryComment("ontreasure", 25);
                                    }

                                    if (Executor.Structure != null && Executor.Structure.KeepsBook)
                                    {
                                        Executor.Structure.AddMarketDebt(Executor, -(((Object)(effectiveSubjects[0])).Value()));
                                    }

                                    if (((Object)(effectiveSubjects[0])).Imbuements.Count > 0)
                                    {
                                        Executor.CompanionMessage("imbuements", "");
                                    }
                                    else if (((Object)(effectiveSubjects[0])).CompositionContent != null ||
         (Game1.LoadedHooks.Contains(effectiveSubjects[0]) && effectiveSubjects[0].HookedObjective.RequiredInteraction == "read") ||
            ((Object)(effectiveSubjects[0])).Type == "skill scroll" ||
            ((Object)(effectiveSubjects[0])).Type == "map" ||
         ((Object)(effectiveSubjects[0])).LetterContent != null ||
         (((Object)(effectiveSubjects[0])).Type == "book" && effectiveSubjects[0].Name != null && effectiveSubjects[0].Name.StartsWith("Chapter")))
                                    {
                                        Executor.CompanionMessage("reading", "");
                                    }

                                    else if (((Object)(effectiveSubjects[0])).IsWearable)
                                    {
                                        Executor.CompanionMessage("wear", "");
                                    }
                                    else if (((Object)(effectiveSubjects[0])).Type == Loc.En("pirates.invocation_crystal"))
                                    {
                                        Executor.CompanionMessage("invocationcrystal", "");
                                    }
                                    else if (((Object)(effectiveSubjects[0])).IsConsumable && ((Object)(effectiveSubjects[0])).Type != "fragment")
                                    {
                                        Executor.CompanionMessage("consume", "");
                                    }
                                }
                            }
                            else
                            {
                                // Proceed as normal
                                MakeObservation(
                                    Loc.S("command_processor.that_object_is_too_far_away"),
                                    Color.Yellow,
                                    new EntityList<Entity>() { effectiveSubjects[0] }
                                );
                            }
                        }

                        if (effectiveSubjects[0] is Object o && o.Type == "fragment" && o.Materials[0].Name == "vitalium")
                        {
                            int fragmentCount = Executor.Inventory.Count(item => item is Object obj && obj.Type == "fragment" &&
                                                                                 obj.Materials.Any(m => m.Name == "vitalium"));

                            if (fragmentCount >= 100 && !(Executor.Structure != null && Executor.Structure.Type == "market"))
                            {
                                { }   // (tip removed)
                            }
                        }
                        else if (effectiveSubjects[0] is Object O && Game1.Tools.Contains(O.Type))
                        {
                            Executor.CompanionMessage("harvest", "");
                        }
                    }
                    else if (LoadedArchitects[Game1.ArchitectIndex].OffHeldObject == effectiveSubjects[0])
                    {
                        MakeObservation(
                            Loc.S("command_processor.you_stash_the", ("effective_subjects", effectiveSubjects[0].ReferredToNames[0])),
                            Color.Yellow,
                            new EntityList<Entity>() { effectiveSubjects[0] }
                        );
                        LoadedArchitects[Game1.ArchitectIndex].OffHeldObject = null;
                        LoadedArchitects[Game1.ArchitectIndex].Inventory.Add((Object)effectiveSubjects[0]);
                        ((Object)effectiveSubjects[0]).PlaySound();
                    }
                    else if (LoadedArchitects[Game1.ArchitectIndex].MainHeldObject == effectiveSubjects[0])
                    {
                        MakeObservation(
                            Loc.S("command_processor.you_stash_the", ("effective_subjects", effectiveSubjects[0].ReferredToNames[0])),
                            Color.Yellow,
                            new EntityList<Entity>() { effectiveSubjects[0] }
                        );
                        LoadedArchitects[Game1.ArchitectIndex].MainHeldObject = null;
                        LoadedArchitects[Game1.ArchitectIndex].Inventory.Add((Object)effectiveSubjects[0]);
                        ((Object)effectiveSubjects[0]).PlaySound();
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_couldn_t_find_anything_like"), Color.Yellow, new EntityList<Entity>() { });
                    }
                }
                else if (effectiveSubjects[0] is Architect a && TownCritters.Wearable(a))
                {
                    MakeObservation(Loc.S("command_processor.perhaps_you_can_wear_the_creature"), Color.Yellow, new EntityList<Entity>() { });
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_cannot_pick_up_that"), Color.Yellow, new EntityList<Entity>() { });
                }
            }
            else if (CommandID == UnusedItems.Command || (CommandID == "drop_item" && (Subjects.Count() == 1 || Subjects[0].Metadata == "all")))
            {
                Executor.CooldownCycles += 1;
                bool Found = true;

                // Test if the subject is 'all' to drop all items
                if (CommandID == UnusedItems.Command || Subjects[0].Metadata == "all")
                {
                    Executor.Animate("drop");
                    var itemsToDrop = CommandID == UnusedItems.Command ? UnusedItems.Of(Executor) : Executor.Inventory.ToList(); // Create a list of items to drop
                    int countToDrop = itemsToDrop.Count;
                    bool Market = false;

                    if (countToDrop > 0)
                    {
                        // We'll play sound only once for the entire batch
                        itemsToDrop[0].PlaySound();

                        // Remove them all from inventory and place in current room/block
                        foreach (var itemToDrop in itemsToDrop)
                        {
                            Executor.Inventory.Remove(itemToDrop);

                            EntityList<Object> objectList = Executor.Room != null
                                ? Executor.Room.Objects
                                : Executor.Block.Objects;

                            if (Executor.Room != null)
                            {
                                Executor.Room.Objects.Add(itemToDrop);
                                itemToDrop.Room = Executor.Room;
                                itemToDrop.Block = Executor.Room.Structure.Block;
                            }
                            else
                            {
                                Executor.Block.Objects.Add(itemToDrop);
                                itemToDrop.Block = Executor.Block;
                                itemToDrop.Room = null;   // (a stale room kept a dropped trap from ever springing until the district reloaded)
                            }
                            if (Traps.IsTrap(itemToDrop))
                            {
                                // laid like a rope trap: whoever is here sees it go down; anyone who comes later walks into it
                                itemToDrop.AwareArchitects = new EntityList<Architect>(Executor.Room != null ? Executor.Room.Architects : Executor.Block.Architects);
                            }

                            // Market debt for each item
                            if (Executor.Structure != null && Executor.Structure.KeepsBook)
                            {
                                Executor.Structure.AddMarketDebt(Executor, (itemToDrop.Value()));
                                Market = true;
                            }

                            // Historical event for each item
                            if (itemToDrop.Name != null)
                            {
                                if (Executor.Structure == null)
                                {
                                    Game1.GameWorld.HistoricalEvents.Add(new Event(
                                        Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + itemToDrop.Name + " in " + Executor.Location.Name + ".",
                                        Executor.Location.Region,
                                        new EntityList<Entity>() { Executor, itemToDrop, Executor.Location }
                                    ));
                                }
                                else
                                {
                                    Game1.GameWorld.HistoricalEvents.Add(new Event(
                                        Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + itemToDrop.Name + " in " + Executor.Location.Name +
                                        (Loc.En("command_processor.at_the") + " ") + Executor.Structure.Type + " " + Executor.Structure.Name + ".",
                                        Executor.Location.Region,
                                        new EntityList<Entity>() { Executor, itemToDrop, Executor.Location, Executor.Structure }
                                    ));

                                    Executor.Structure.HistoricalObjects.Add(itemToDrop);
                                }
                            }

                            // Cooldown for each drop
                            Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));
                        }

                        // Single summarized message
                        MakeObservation(
                            Loc.S("command_processor.you_drop_all_item_from_your", ("to_words", Humanizer.NumberToWordsExtension.ToWords(countToDrop)), ("choice", (countToDrop > 1 ? "s" : ""))),
                            Color.Yellow,
                            new EntityList<Entity>()
                        );
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.your_inventory_is_empty"), Color.Yellow, new EntityList<Entity>() { });
                    }

                    if (Market)
                    {
                        Executor.TryComment("exchange", 20);
                    }
                }
                else if (Executor.CarryingEntity is Architect carriedArch && carriedArch == Subjects[0])
                {
                    // 'drop' on a carried person used to fall through to the (Object) cast below and crash
                    Executor.Animate("drop");
                    PlaceCarriedArchitect(Executor, carriedArch);
                    MakeObservation(Loc.S("command_processor.you_carefully_place_down", ("carried_architect", carriedArch.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { carriedArch });
                }
                else if (!(Subjects[0] is Object))
                {
                    Found = false;
                }
                else if (Executor.CarryingEntity is Object carriedItem && carriedItem == Subjects[0])
                {
                    Executor.Animate("drop");

                    if (Executor.Room != null)
                    {
                        Executor.Room.Objects.Add(carriedItem);
                        carriedItem.Room = Executor.Room;
                        carriedItem.Block = Executor.Room.Structure.Block;
                        MakeObservation(
                            Loc.S("command_processor.you_drop_the_2", ("carried_item", carriedItem.ReferredToNames[0])),
                            Color.Yellow,
                            new EntityList<Entity>() { carriedItem }
                        );
                        carriedItem.PlaySound();
                    }
                    else
                    {
                        Executor.Block.Objects.Add(carriedItem);
                        carriedItem.Block = Executor.Block;
                        MakeObservation(
                            Loc.S("command_processor.you_drop_the_2", ("carried_item", carriedItem.ReferredToNames[0])),
                            Color.Yellow,
                            new EntityList<Entity>() { carriedItem }
                        );
                        carriedItem.PlaySound();
                    }

                    if (Executor.Structure != null && Executor.Structure.KeepsBook)
                    {
                        Executor.Structure.AddMarketDebt(Executor, (carriedItem.Value()));


                        Executor.TryComment("exchange", 20);
                    }

                    // Add historical event for dropping the hauled item
                    if (carriedItem.Name != null)
                    {
                        if (Executor.Structure == null)
                        {
                            Game1.GameWorld.HistoricalEvents.Add(new Event(
                                Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + carriedItem.Name + " in " + Executor.Location.Name + ".",
                                Executor.Location.Region,
                                new EntityList<Entity>() { Executor, carriedItem, Executor.Location }
                            ));
                        }
                        else
                        {
                            Game1.GameWorld.HistoricalEvents.Add(new Event(
                                Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + carriedItem.Name + " in " + Executor.Location.Name +
                                (Loc.En("command_processor.at_the") + " ") + Executor.Structure.Type + " " + Executor.Structure.Name + ".",
                                Executor.Location.Region,
                                new EntityList<Entity>() { Executor, carriedItem, Executor.Location, Executor.Structure }
                            ));

                            Executor.Structure.HistoricalObjects.Add(carriedItem);
                        }
                    }

                    // Clear the carried entity
                    Executor.CarryingEntity = null;
                }
                else
                {
                    Object itemToDrop = ((Object)Subjects[0]);

                    if (itemToDrop == Executor.MainHeldObject)
                    {
                        Executor.MainHeldObject = null;
                    }
                    else if (itemToDrop == Executor.OffHeldObject)
                    {
                        Executor.OffHeldObject = null;
                    }
                    else if (Executor.Inventory.Contains(itemToDrop))
                    {
                        // other items that stack with it (same type and materials; not by name - see pick_up_item)
                        bool otherObjectsExist = OriginalCommand != ClickShortcut && Executor.Inventory.Any(
                            obj => obj != itemToDrop && SameStack(obj, itemToDrop)
                        );

                        if (otherObjectsExist)
                        {
                            // Set up the TryDrop logic for duplicates
                            Executor.TryDropItemType = itemToDrop.Type;
                            Executor.TryDropMaterials.Clear();

                            foreach (var material in itemToDrop.Materials)
                            {
                                Executor.TryDropMaterials.Add(material);
                            }

                            // Optionally switch game state for duplicate handling
                            Game1.GameState = "trydrop";

                            return true; // Exit early to avoid completing the drop action
                        }
                        else
                        {
                            Executor.Inventory.Remove(itemToDrop);
                            Executor.Animate("drop");
                        }
                    }
                    else
                    {
                        Found = false;
                    }

                    if (Found)
                    {
                        EntityList<Object> objectList = Executor.Room != null
                            ? Executor.Room.Objects
                            : Executor.Block.Objects;

                        if (Executor.Room != null)
                        {
                            Executor.Room.Objects.Add(itemToDrop);
                            itemToDrop.Room = Executor.Room;
                            itemToDrop.Block = Executor.Room.Structure.Block;
                            MakeObservation(
                                Loc.S("command_processor.you_drop_the_3", ("item_to_drop", itemToDrop.ReferredToNames[0])),
                                Color.Yellow,
                                new EntityList<Entity>() { itemToDrop }
                            );
                            itemToDrop.PlaySound();
                        }
                        else
                        {
                            Executor.Block.Objects.Add(itemToDrop);
                            itemToDrop.Block = Executor.Block;
                            MakeObservation(
                                Loc.S("command_processor.you_drop_the_3", ("item_to_drop", itemToDrop.ReferredToNames[0])),
                                Color.Yellow,
                                new EntityList<Entity>() { itemToDrop }
                            );
                            itemToDrop.PlaySound();
                        }

                        if (Executor.Structure != null && Executor.Structure.KeepsBook)
                        {
                            Executor.Structure.AddMarketDebt(Executor, (itemToDrop.Value()));
                            Executor.TryComment("exchange", 20);
                        }

                        // Add historical event for dropping the item
                        if (itemToDrop.Name != null)
                        {
                            if (Executor.Structure == null)
                            {
                                Game1.GameWorld.HistoricalEvents.Add(new Event(
                                    Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + itemToDrop.Name + " in " + Executor.Location.Name + ".",
                                    Executor.Location.Region,
                                    new EntityList<Entity>() { Executor, itemToDrop, Executor.Location }
                                ));
                            }
                            else
                            {
                                Game1.GameWorld.HistoricalEvents.Add(new Event(
                                    Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + itemToDrop.Name + " in " + Executor.Location.Name +
                                    (Loc.En("command_processor.at_the") + " ") + Executor.Structure.Type + " " + Executor.Structure.Name + ".",
                                    Executor.Location.Region,
                                    new EntityList<Entity>() { Executor, itemToDrop, Executor.Location, Executor.Structure }
                                ));

                                Executor.Structure.HistoricalObjects.Add(itemToDrop);
                            }
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_don_t_have_that"), Color.Yellow, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "drop_haul")
            {
                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));

                // Check if Executor is carrying anything
                if (Executor.CarryingEntity == null)
                {
                    MakeObservation(Loc.S("command_processor.you_are_not_carrying_anything_right"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    // Handle the carried entity
                    if (Executor.CarryingEntity is Object carriedObject)
                    {
                        // Drop the carried object in the appropriate location
                        if (Executor.Room != null)
                        {
                            Executor.Room.Objects.Add(carriedObject);
                            carriedObject.Room = Executor.Room;
                            carriedObject.Block = Executor.Room.Structure.Block;
                            MakeObservation(Loc.S("command_processor.you_drop_the_4", ("carried_object", carriedObject.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { carriedObject });
                            carriedObject.PlaySound();
                        }
                        else
                        {
                            Executor.Block.Objects.Add(carriedObject);
                            carriedObject.Block = Executor.Block;
                            MakeObservation(Loc.S("command_processor.you_drop_the_4", ("carried_object", carriedObject.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { carriedObject });
                            carriedObject.PlaySound();
                        }

                        if (Executor.Structure != null && Executor.Structure.KeepsBook)
                        {
                            Executor.Structure.AddMarketDebt(Executor, (carriedObject.Value()));
                        }

                        // Add historical event for dropping the object
                        if (carriedObject.Name != null)
                        {
                            if (Executor.Structure == null)
                            {
                                Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + carriedObject.Name + " in " + Executor.Location.Name + ".", Executor.Location.Region, new EntityList<Entity>() { Executor, carriedObject, Executor.Location }));
                            }
                            else
                            {
                                Game1.GameWorld.HistoricalEvents.Add(new Event(Date + " " + Executor.Name + (" " + Loc.En("command_processor.dropped") + " ") + carriedObject.Name + " in " + Executor.Location.Name + (Loc.En("command_processor.at_the") + " ") + Executor.Structure.Type + " " + Executor.Structure.Name + ".", Executor.Location.Region, new EntityList<Entity>() { Executor, carriedObject, Executor.Location, Executor.Structure }));

                                Executor.Structure.HistoricalObjects.Add(carriedObject);
                            }
                        }
                    }
                    else if (Executor.CarryingEntity is Architect carriedArchitect)
                    {
                        // Drop the carried architect
                        PlaceCarriedArchitect(Executor, carriedArchitect);
                        MakeObservation(Loc.S("command_processor.you_carefully_place_down", ("carried_architect", carriedArchitect.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { carriedArchitect });
                    }

                    // Clear the carried entity
                    Executor.CarryingEntity = null;
                }
            }
            else if (CommandID == "remove_worn_item")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));
                if (Subjects[0] is Object && Executor.Clothing.Contains(((Object)Subjects[0])))
                {
                    MakeObservation(Loc.S("command_processor.you_take_off_the", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });

                    // Remove the item from the Clothing list
                    Executor.Clothing.Remove((Object)Subjects[0]);

                    ((Object)Subjects[0]).PlaySound();

                    // Add the item back to the Executor's inventory
                    Executor.Inventory.Add((Object)Subjects[0]);
                }
                else if (Subjects[0] is Architect)
                {
                    if (TownCritters.Wearable((Architect)Subjects[0]) && Executor.MeldedShibas.Contains(Subjects[0]))
                    {
                        MakeObservation(TownCritters.IsFelae((Architect)Subjects[0]) ? Loc.S("critters.you_remove_the_felae") : Loc.S("command_processor.you_remove_the_shiba_inu_from"), Color.Green, new EntityList<Entity>());
                        Executor.MeldedShibas.Remove(((Architect)Subjects[0]));

                        Game1.SFX.Add(Game1.Revive);

                        ((Architect)Subjects[0]).Room = Executor.Room;
                        ((Architect)Subjects[0]).Block = Executor.Block;

                        if (Executor.Room != null)
                        {
                            Executor.Room.Architects.Add((Architect)Subjects[0]);
                        }
                        else
                        {
                            Executor.Block.Architects.Add((Architect)Subjects[0]);
                        }
                    }
                    else if (Executor.MeldedShibas.Contains(Subjects[0]))
                    {
                        MakeObservation(Loc.S("command_processor.you_can_t_take_that_off"), Color.Green, new EntityList<Entity>());
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.what_like_what_are_you_trying"), Color.Green, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_aren_t_wearing_an_object"), Color.Green, new EntityList<Entity>());
                }
            }
            else if (CommandID == "examine")
            {
                if (Executor.BlindCycles > 0)
                {
                    MakeObservation(Executor.BlindMessage(), Color.Magenta, new EntityList<Entity>());
                }
                else
                {

                    if (Subjects[0] is Architect a)
                    {
                        a = a.ArchitectILookLike;

                        MakeObservation(Loc.S("command_processor.race", ("name", a.ReferredToNames[0]), ("race", a.Race.Name), ("choice", (EnemyAI.PatherName(a) is string pt ? ", " + pt : ""))), Color.White, new EntityList<Entity> { a });
                        Quests.QuestRuntime.Interacted(Executor, a, "examine");   // a hook: looking at them is enough to start it
                        MakeObservation(a.Race.Description, Color.LimeGreen, new EntityList<Entity>());
                        MakeObservation(a.CheckEnergyLevel(), Color.Magenta, new EntityList<Entity>());
                        MakeObservation(a.DescribeArchitectInventory(), Color.Orange, new EntityList<Entity>());
                        foreach (var line in PathLore.ArchaixLines(Executor, a)) MakeObservation(line, PathLore.LoreGold, new EntityList<Entity> { a });   // Path of Lore: The Archaix

                        var specialRaces = new HashSet<string>
                        {
                            "shade", "shadeheart", "isofractal", "icosidodecahedron", "photonexus", "hypernexus"
                        };

                        if (Game1.GameWorld.HumanoidRaces.Contains(a.Race) ||
                            specialRaces.Contains(a.Race.Name) ||
                            Game1.GameWorld.ColossalTypes.Contains(a.Race))
                        {
                            MakeObservation(Loc.S("command_processor.press_f2_or_fn_f2_for"), Color.Cyan, new EntityList<Entity>());
                            Game1.StoredPortrait = a;
                        }
                        else
                        {
                            Game1.StoredPortrait = null;
                        }
                    }

                    else if (Subjects[0] is Object)
                    {
                        var examiner = LoadedArchitects[Game1.ArchitectIndex];
                        // someone nearby wearing or holding it (you can look, not take)
                        Architect wearer = (examiner.Room != null ? examiner.Room.Architects : examiner.Block.Architects)
                            .Select(x => x.ArchitectILookLike ?? x)
                            .FirstOrDefault(x => x != examiner && (x.MainHeldObject == Subjects[0] || x.OffHeldObject == Subjects[0] || x.Clothing.Contains(Subjects[0])));

                        if ((examiner.Room != null && examiner.Room.Objects.Contains(Subjects[0])) || examiner.Block.Objects.Contains(Subjects[0]) || (examiner.MainHeldObject == Subjects[0] || examiner.OffHeldObject == Subjects[0] || examiner.Inventory.Contains(Subjects[0])) || examiner.Clothing.Contains(Subjects[0]) || wearer != null)
                        {
                            MakeObservation(Subjects[0].ReferredToNames[0], Color.White, new EntityList<Entity>() { Subjects[0] });
                            if (wearer != null)
                            {
                                MakeObservation((wearer.MainHeldObject == Subjects[0] || wearer.OffHeldObject == Subjects[0] ? (Loc.En("command_processor.held_by_2") + " ") : (Loc.En("command_processor.worn_by_2") + " ")) + wearer.ReferredToNames[0] + ".", Color.White, new EntityList<Entity>() { wearer });
                            }
                            MakeObservation(((Object)Subjects[0]).Description, Color.White, new EntityList<Entity>());
                            // its history (Object.Provenance): who made it, whose it was, where it's been
                            if (((Object)Subjects[0]).Provenance is List<string> past && past.Count > 0)
                            {
                                foreach (var line in past) MakeObservation(line, Color.Tan, new EntityList<Entity>());
                            }
                            if (PathForge.BlessLine((Object)Subjects[0]) is string blessed)
                            {
                                MakeObservation(blessed, PathForge.ForgeColor, new EntityList<Entity>());
                            }
                            if (PathForge.Tempered((Object)Subjects[0]))
                            {
                                MakeObservation(Loc.S("command_processor.freshly_tempered_it_bites_harder_for"), PathForge.ForgeColor, new EntityList<Entity>());
                            }

                            string Materials = (Loc.En("command_processor.materials") + " ");
                            List<string> materialNames = ((Object)Subjects[0]).Materials.Select(m => m.Name).ToList();

                            if (materialNames.Count() > 1)
                            {
                                // Insert "and" before the last element
                                materialNames[^1] = "and " + materialNames[^1];

                                // Join all elements with a comma, except the last one which already has "and"
                                Materials += String.Join(", ", materialNames);
                            }
                            else if (materialNames.Count() == 1)
                            {
                                // If there's only one material, just add it
                                Materials += materialNames[0];
                            }

                            // Replace "/m" with the formatted material list
                            Materials = Materials.Replace("/m", Game1.FormatMaterialList(((Object)Subjects[0]).Materials));

                            MakeObservation(Materials, Color.White, (((Object)Subjects[0]).Materials.Cast<Entity>()));

                            foreach (Imbuement i in ((Object)Subjects[0]).Imbuements)
                            {
                                MakeObservation(i.GetDescription(), Color.Magenta, new EntityList<Entity>());
                            }

                            if (((Object)Subjects[0]).IsWeapon)
                            {
                                MakeObservation(Loc.S("command_processor.inflicts_damage", ("damage_type", ((Object)Subjects[0]).DamageType)), Color.White, new EntityList<Entity>());
                            }

                            if (((Object)Subjects[0]).Type == "skill scroll" && ((Object)Subjects[0]).SpecialKnowledge != null)
                            {
                                MakeObservation(Loc.S("command_processor.contains_knowledge_of", ("special_knowledge", ((Object)Subjects[0]).SpecialKnowledge.Name)), Color.Lime, new EntityList<Entity>() { ((Object)Subjects[0]).SpecialKnowledge });
                            }


                            if (((Object)Subjects[0]).IsWeapon || ((Object)Subjects[0]).IsWearable || ((Object)Subjects[0]).Type == "bar")
                            {
                                MakeObservation(Loc.S("command_processor.primary_material_toughness", ("toughness", ((Object)Subjects[0]).Materials[0].Toughness)), Color.White, new EntityList<Entity>());
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_couldn_t_find_anything_like_2"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else if (Subjects[0] is Structure && LoadedArchitects[Game1.ArchitectIndex].Room == null && LoadedArchitects[Game1.ArchitectIndex].Block.Structures.Contains(Subjects[0]))
                    {
                        MakeObservation(((Structure)Subjects[0]).GetStructureDescription(), Color.White, new EntityList<Entity>() { ((Structure)Subjects[0]) });
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_couldn_t_find_anything_like_2"), Color.Yellow, new EntityList<Entity>());
                    }

                    if (Game1.LoadedFinalPointers.Contains(Subjects[0]))
                    {
                        MakeObservation((Subjects[0].IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Text ?? Subjects[0].IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Data), Subjects[0].IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Color, Subjects[0].IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Entities);
                        GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(new TextStorage(Subjects[0].IAmAFinalPointerThatFollowsAfterThisObjective.FinalIntrigue, Color.Magenta, new EntityList<Entity>()));


                        foreach (Party p in GameWorld.GamePlayerAssociation.Parties)
                            p.ActiveObjectives.Remove(Subjects[0].IAmAFinalPointerThatFollowsAfterThisObjective);

                        Game1.LoadedFinalPointers.Remove(Subjects[0]);

                    }

                    if (Game1.LoadedHooks.Contains(Subjects[0]) && (Subjects[0]).HookedObjective != null && (Subjects[0]).HookedObjective.RequiredInteraction == "examine")
                    {
                        MakeObservation(Loc.S("command_processor.more_interestingly_however", ("pointer_message", (Subjects[0]).HookedObjective.PointerMessage.Text ?? (Subjects[0]).HookedObjective.PointerMessage.Data)), (Subjects[0]).HookedObjective.PointerMessage.Color, (Subjects[0]).HookedObjective.PointerMessage.Entities);

                        TextStorage t = new TextStorage((Subjects[0]).HookedObjective.PointerIntrigue, Color.White, new EntityList<Entity>());

                        t.AttachedQuest = (Subjects[0]).HookedObjective.ParentQuest;

                        Executor.TrySendCompMessageForObjective((Subjects[0]).HookedObjective.ActualTask);


                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                        {
                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.ActiveObjectives.Add((Subjects[0]).HookedObjective);
                        }

                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(t);
                        MakeObservation(Loc.S("command_processor.intrigue_updated_map_updated"), Color.Magenta, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "give_item")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                if (!(Subjects[0] is Object))
                {
                    MakeObservation(Loc.S("command_processor.you_can_t_give_something_that"), Color.Yellow, new EntityList<Entity>());
                    return (false);
                }
                else if ((!(Subjects[1] is Object)) && (!(Subjects[1] is Architect)))
                {
                    MakeObservation(Loc.S("command_processor.you_can_t_give_to_something"), Color.Yellow, new EntityList<Entity>());
                    return (false);
                }
                else if (!(Executor.Inventory.Contains(Subjects[0])) && !(Executor.OffHeldObject == Subjects[0]) && !(Executor.MainHeldObject == Subjects[0]))
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_have_that_in"), Color.Yellow, new EntityList<Entity>());
                    return (false);
                }
                else if (Executor.MainHeldObject == Subjects[0])
                {
                    Executor.MainHeldObject = null;
                }
                else if (Executor.OffHeldObject == Subjects[0])
                {
                    Executor.OffHeldObject = null;
                }
                else if (Executor.Inventory.Contains(Subjects[0]))
                {
                    Executor.Inventory.Remove((Object)(Subjects[0]));
                }

                Object GivenObject = ((Object)(Subjects[0]));

                // if we didnt return it means we found a givingobject and something to give it to

                if (Subjects[1] is Architect aaa)
                {
                    if(aaa.TargetArchitect != null && aaa.CombatCycles > 0)
                    {
                        MakeObservation(Loc.S("command_processor.is_slightly_preoccupied_at_the_moment", ("executor", Executor.Name)), Color.OrangeRed, new EntityList<Entity>() { Executor });
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.here_take_this", ("executor", Executor.Name)), Color.White, new EntityList<Entity>() { Executor });
                        MakeObservation(Loc.S("command_processor.you_give_the_to", ("subjects", Subjects[0].ReferredToNames[0]), ("subjects2", Subjects[1].ReferredToNames[0])), Color.LightBlue, new EntityList<Entity>() { Subjects[1], GivenObject });

                        ((Object)Subjects[0]).PlaySound();
                        Quests.QuestRuntime.Interacted(Executor, aaa, "give");   // a quest to return it knows who handed it over

                        if (CanUnderstandEachOther(Subjects[1], Executor))
                        {
                            MakeObservation(Loc.S("command_processor.thank_you_i_appreciate_this", ("subjects", Subjects[1].ReferredToNames[0])), Color.Pink, new EntityList<Entity>() { Subjects[1] });
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.happy_shibesque_noises_2", ("subjects", Subjects[1].ReferredToNames[0])), Color.Pink, new EntityList<Entity>() { Subjects[1] });
                        }

                        if (((Object)Subjects[0]).Value() > 500)
                        {
                            ((Architect)Subjects[1]).ChangeOpinion(Executor, 5, "pleased");
                        }
                        else if (((Object)Subjects[0]).Value() > 2000)
                        {
                            ((Architect)Subjects[1]).ChangeOpinion(Executor, 10, "verypleased");
                        }

                        ((Architect)Subjects[1]).Inventory.Add(GivenObject);
                    }
                }
                else
                {
                    //subject 1 is an object

                    if (((Object)Subjects[1]).Type == "altar")
                    {
                        if (Timeline.ClockOf(Executor) > (Executor.LastDivinationCycle+(864000)))   // timed abilities run on the user's own clock (Timeline)
                        {
                            Executor.LastDivinationCycle = Timeline.ClockOf(Executor);
                            Executor.ShrineUsesLeft = 3;
                        }
                        // a quest offering here (Quests/PlaceObjectives.cs): the god always hears it
                        bool questOffering = Quests.QuestRuntime.WantsOffering(Executor, (Object)Subjects[1]);
                        if (questOffering && Executor.ShrineUsesLeft <= 0)
                        {
                            Executor.ShrineUsesLeft = 1;
                        }

                        if (Executor.ShrineUsesLeft > 0)
                        {
                            Executor.ShrineUsesLeft--;

                            ((Object)Subjects[0]).PlaySound();
                            MakeObservation(Loc.S("command_processor.you_place_your_on_the_it", ("subjects", Subjects[0].ReferredToNames[0]), ("subjects2", Subjects[1].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0], Subjects[1] });

                            int Quality = 0;

                            if (((Object)Subjects[0]).Materials.Any(obj => obj.Type == "gemstone"))
                            {
                                Quality = 10;
                            }
                            else if (((Object)Subjects[0]).Materials.Any(obj => obj.Type == "metal"))
                            {
                                Quality = 8;
                            }
                            else if (((Object)Subjects[0]).Materials.Any(obj => obj.Type == "glass"))
                            {
                                Quality = 6;
                            }
                            else if (((Object)Subjects[0]).Materials.Any(obj => obj.Type == "stone"))
                            {
                                Quality = 5;
                            }
                            else if (((Object)Subjects[0]).Materials.Any(obj => obj.Type == "cloth"))
                            {
                                Quality = 4;
                            }
                            else if (((Object)Subjects[0]).Materials.Any(obj => obj.Type == "wood"))
                            {
                                Quality = 2;
                            }

                            int Outcome = (Quality * 2) + Game1.GameWorld.rnd.Next(-4, 5);

                            Outcome = Math.Max(0, Math.Min(Outcome, 22));
                            if (questOffering && Quality >= 8)
                            {
                                Outcome = 19; // metal or gems, offered for a quest: it becomes divine
                            }



                            //outcome will be from 0-22, depending on quality
                            string OutcomeString = (new List<string>() { "reject", "reject", "reject", "reject", "reject", "coffee", "tea", "divineprotection", "double", "lightninggrenade", "icedtea", "icedcoffee", "spatialgrenade", "double", "divinemight", "double", "divinemight", "learnspell", "double", "convertmaterialtodivine", "divineartifact", "divineartifact", "divineweapon" })[Outcome];

                            Deity PrayingDeity;
                            if (Executor.Structure != null && Executor.Structure.Type == "shrine" && Executor.Structure.PrayingDeity != null)
                            {
                                PrayingDeity = Executor.Structure.PrayingDeity;
                            }
                            else if (Game1.GameWorld.rnd.Next(1, 3) == 1)
                            {
                                PrayingDeity = Game1.GameWorld.LightDeity;
                            }
                            else
                            {
                                PrayingDeity = Game1.GameWorld.DarkDeity;
                            }

                            Game1.SFX.Add(Game1.Expel);

                            switch (OutcomeString)
                            {
                                case "reject":
                                    {
                                        MakeObservation(Loc.S("command_processor.and_absolutely_nothing_happens"), Color.Red, new EntityList<Entity>());
                                        break;
                                    }
                                case "coffee":
                                    {
                                        MakeObservation(Loc.S("command_processor.has_conjured_for_you_a_cup", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        Object o = new Object(null, "small cup", new EntityList<Material>() { LoadedArchitects[Game1.ArchitectIndex].Location.HomeCivilization.CulturalStone }, PrayingDeity);
                                        o.ContainedObjects.Add(new Object(null, "drink", new EntityList<Material> { GameWorld.Coffee }, PrayingDeity));
                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(o);
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(o);
                                        }
                                        break;
                                    }
                                case "tea":
                                    {
                                        MakeObservation(Loc.S("command_processor.has_conjured_for_you_a_cup_2", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        Object o = new Object(null, "small cup", new EntityList<Material>() { LoadedArchitects[Game1.ArchitectIndex].Location.HomeCivilization.CulturalStone }, PrayingDeity);
                                        o.ContainedObjects.Add(new Object(null, "drink", new EntityList<Material> { GameWorld.Tea }, PrayingDeity));
                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(o);
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(o);
                                        }
                                        break;
                                    }
                                case "divineprotection":
                                    {
                                        // Code for the 'divineprotection' case
                                        MakeObservation(Loc.S("command_processor.offers_you_a_barrier_between_the", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });
                                        Executor.DivineProtection += 5;
                                        break;
                                    }
                                case "double":
                                    {
                                        MakeObservation(
                                            Loc.S("command_processor.has_blessed_your_offering_and_doubled", ("praying_deity", PrayingDeity.Name)),
                                            Color.Goldenrod,
                                            new EntityList<Entity>() { PrayingDeity }
                                        );

                                        Object firstClone = Game1.Clone(GivenObject);
                                        Object secondClone = Game1.Clone(GivenObject);

                                        Executor.Room.Objects.Add(firstClone);
                                        Executor.Room.Objects.Add(secondClone);

                                        break;
                                    }

                                case "lightninggrenade":
                                    {
                                        MakeObservation(Loc.S("command_processor.has_gifted_you_a_strange_sphere", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });
                                        Executor.Room.Objects.Add(new Object(null, "lightning grenade", new EntityList<Material>() { GameWorld.Glass }, PrayingDeity));
                                        Executor.CompanionMessage("grenade", "");
                                        break;
                                    }
                                case "spatialgrenade":
                                    {
                                        MakeObservation(Loc.S("command_processor.has_gifted_you_a_strange_sphere_2", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });
                                        Executor.Room.Objects.Add(new Object(null, "spatial grenade", new EntityList<Material>() { GameWorld.Glass }, PrayingDeity));
                                        Executor.CompanionMessage("grenade", "");
                                        break;
                                    }
                                case "icedcoffee":
                                    {
                                        MakeObservation(Loc.S("command_processor.has_conjured_for_you_a_cup_3", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        Object o = new Object(null, "small cup", new EntityList<Material>() { LoadedArchitects[Game1.ArchitectIndex].Location.HomeCivilization.CulturalStone }, PrayingDeity);
                                        o.ContainedObjects.Add(new Object(null, "drink", new EntityList<Material> { GameWorld.Coffee }, PrayingDeity));
                                        o.ContainedObjects.Add(new Object(null, "cube", new EntityList<Material> { GameWorld.Ices[Game1.GameWorld.rnd.Next(GameWorld.Ices.Count())] }, PrayingDeity));
                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(o);
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(o);
                                        }
                                        break;
                                    }
                                case "icedtea":
                                    {
                                        MakeObservation(Loc.S("command_processor.has_conjured_for_you_a_cup_4", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        Object o = new Object(null, "small cup", new EntityList<Material>() { LoadedArchitects[Game1.ArchitectIndex].Location.HomeCivilization.CulturalStone }, PrayingDeity);
                                        o.ContainedObjects.Add(new Object(null, "drink", new EntityList<Material> { GameWorld.Tea }, PrayingDeity));
                                        o.ContainedObjects.Add(new Object(null, "cube", new EntityList<Material> { GameWorld.Ices[Game1.GameWorld.rnd.Next(GameWorld.Ices.Count())] }, PrayingDeity));
                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(o);
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(o);
                                        }
                                        break;
                                    }
                                case "divinemight":
                                    {
                                        // Code for the 'divinemight' case
                                        MakeObservation(Loc.S("command_processor.offers_you_a_burst_of_power", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });
                                        Executor.DivineMight += 12;
                                        break;
                                    }
                                case "learnspell":
                                    {
                                        // Code for the 'learnspell' case
                                        MakeObservation(Loc.S("command_processor.attempts_to_infuse_magic_into_your", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });
                                        if (Game1.GameWorld.rnd.Next(1, 3) == 1 || GameWorld.DiscoveredSpells.Count() == 0)
                                        {
                                            var randomSpell = GameWorld.DiscoveredSpells[Game1.GameWorld.rnd.Next(GameWorld.DiscoveredSpells.Count())];
                                            if (!LoadedArchitects[Game1.ArchitectIndex].SpellsKnown.Contains(randomSpell))
                                            {
                                                MakeObservation(Loc.S("command_processor.you_feel_a_tremendous_pain_followed"), Color.Goldenrod, new EntityList<Entity>());
                                                LoadedArchitects[Game1.ArchitectIndex].SpellsKnown.Add(randomSpell);
                                            }
                                            else
                                            {
                                                MakeObservation(Loc.S("command_processor.you_feel_a_tremendous_pain_followed_2"), Color.Goldenrod, new EntityList<Entity>());
                                            }
                                        }
                                        else
                                        {
                                            MakeObservation(Loc.S("command_processor.you_feel_a_tremendous_pain_followed_2"), Color.Goldenrod, new EntityList<Entity>());
                                        }
                                        break;
                                    }
                                case "convertmaterialtodivine":
                                    {
                                        GivenObject.Materials.Clear();
                                        MakeObservation(Loc.S("command_processor.alters_your_object_into_a_brilliant", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        if (PrayingDeity == GameWorld.LightDeity)
                                        {
                                            GivenObject.Materials.Add(GameWorld.Prismite);
                                        }
                                        else
                                        {
                                            GivenObject.Materials.Add(GameWorld.Shadesteel);
                                        }

                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(GivenObject);
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(GivenObject);
                                        }
                                        Quests.QuestRuntime.Offered(Executor, GivenObject);
                                        break;
                                    }
                                case "divineweapon":
                                    {
                                        // Code for the 'divineweapon' case

                                        Material WeaponMaterial;

                                        MakeObservation(Loc.S("command_processor.reshapes_your_object_into_an_incredible", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        if (PrayingDeity == GameWorld.LightDeity)
                                        {
                                            WeaponMaterial = GameWorld.Prismite;
                                        }
                                        else
                                        {
                                            WeaponMaterial = GameWorld.Shadesteel;
                                        }

                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(Game1.GameWorld.GenerateRandomWeapon(WeaponMaterial, "rare"));
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(Game1.GameWorld.GenerateRandomWeapon(WeaponMaterial, "rare"));
                                        }

                                        break;
                                    }
                                case "divineartifact":
                                    {
                                        // Code for the 'divineweapon' case

                                        Material artifactMaterial;

                                        MakeObservation(Loc.S("command_processor.reshapes_your_object_into_an_indescribable", ("praying_deity", PrayingDeity.Name)), Color.Goldenrod, new EntityList<Entity>() { PrayingDeity });

                                        if (PrayingDeity == GameWorld.LightDeity)
                                        {
                                            artifactMaterial = GameWorld.Prismite;
                                        }
                                        else
                                        {
                                            artifactMaterial = GameWorld.Shadesteel;
                                        }

                                        Object o = Game1.GameWorld.MagicalSuperLoot(6);

                                        o.Materials.Clear();

                                        o.Materials.Add(artifactMaterial);

                                        if (Executor.Room != null)
                                        {
                                            Executor.Room.Objects.Add(o);
                                        }
                                        else
                                        {
                                            Executor.Block.Objects.Add(o);
                                        }

                                        break;
                                    }

                                default:
                                    {
                                        // Code for any other case that is not specifically handled
                                        break;
                                    }
                            }

                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_fail_to_divinate_perhaps_you"), Color.Yellow, new EntityList<Entity>() { });
                        }

                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_place_your_on_the_and", ("subjects", Subjects[0].ReferredToNames[0]), ("subjects2", Subjects[1].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0], Subjects[1] });
                        Executor.Inventory.Add((Object)(Subjects[0]));
                    }
                }
            }
            else if (CommandID == "throw_item")
            {
                if (Subjects[0] is Object o)
                {
                    Object ThrowingObject = null;

                    // Check if the item is in the inventory
                    if (Executor.Inventory.Contains((Object)Subjects[0]))
                    {
                        // Wield the item first
                        if (Executor.MainHeldObject == null)
                        {
                            Executor.MainHeldObject = (Object)Subjects[0];
                            MakeObservation(Loc.S("command_processor.you_take_out_the_item_with"), Color.Yellow, new EntityList<Entity>());
                        }
                        else if (Executor.OffHeldObject == null)
                        {
                            Executor.OffHeldObject = (Object)Subjects[0];
                            MakeObservation(Loc.S("command_processor.you_take_out_the_item_with_2"), Color.Yellow, new EntityList<Entity>());
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.your_hands_are_full"), Color.Yellow, new EntityList<Entity>());
                            return false;
                        }

                        Executor.Inventory.Remove((Object)Subjects[0]);
                        Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));
                    }

                    if (Executor.MainHeldObject == Subjects[0])
                    {
                        ThrowingObject = Executor.MainHeldObject;
                        Executor.MainHeldObject = null;
                    }
                    else if (Executor.OffHeldObject == Subjects[0])
                    {
                        ThrowingObject = Executor.OffHeldObject;
                        Executor.OffHeldObject = null;
                    }

                    if (ThrowingObject == null)
                    {
                        if (Executor.OffHeldObject == null && Executor.MainHeldObject == null)
                        {
                            Game1.Announcements.Add(new TextStorage(Loc.S("command_processor.your_hands_are_empty_you_must"), Color.Yellow, new EntityList<Entity>() { }));
                        }
                        else
                        {
                            Game1.Announcements.Add(new TextStorage(Loc.S("command_processor.you_do_not_have_an_object"), Color.Yellow, new EntityList<Entity>() { }));
                        }
                    }
                    else
                    {
                        Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                        MakeObservation(Loc.S("command_processor.you_fling_your_at_nothing_expectedly", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        Game1.SFX.Add(Game1.Duck);
                        Executor.Inventory.Remove(ThrowingObject);

                        if (Executor.Room == null)
                        {
                            Executor.Block.Objects.Add(ThrowingObject);
                        }
                        else
                        {
                            Executor.Room.Objects.Add(ThrowingObject);
                        }
                    }

                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_throw_objects"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "craft")
            {
                var objectsToSearch = Executor.Room?.Objects ?? Executor.Block?.Objects;
                var forgeNearby = objectsToSearch?.FirstOrDefault(obj => obj.Type == "forge") != null;
                if (forgeNearby)
                {
                    Executor.Crafting = true;
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_be_near_a"), Color.Orange, new EntityList<Entity>());
                }

            }
            else if (CommandID == "throw_item_at")
            {
                Object ThrowingObject = null;

                // Check if the target is valid
                if (!(Subjects[1] is Architect || Subjects[1] is Object))
                {
                    MakeObservation(Loc.S("command_processor.you_can_t_throw_at_that"), Color.Yellow, new EntityList<Entity>());
                    return false;
                }

                if (Executor.OffHeldObject == Subjects[0])
                {
                    ThrowingObject = Executor.OffHeldObject;
                    Executor.OffHeldObject = null;
                }
                else if (Executor.MainHeldObject == Subjects[0])
                {
                    ThrowingObject = Executor.MainHeldObject;
                    Executor.MainHeldObject = null;
                }
                else
                {
                    // Wield the item if it is not already in hand
                    if (Executor.Inventory.Contains(Subjects[0]))
                    {
                        if (Executor.OffHeldObject == null)
                        {
                            Executor.OffHeldObject = (Object)Subjects[0];
                            ThrowingObject = Executor.OffHeldObject;
                            Executor.Inventory.Remove((Object)Subjects[0]);
                            MakeObservation(Loc.S("command_processor.you_wield_the_in_your_left", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.Wield);
                        }
                        else if (Executor.MainHeldObject == null)
                        {
                            Executor.MainHeldObject = (Object)Subjects[0];
                            ThrowingObject = Executor.MainHeldObject;
                            Executor.Inventory.Remove((Object)Subjects[0]);
                            MakeObservation(Loc.S("command_processor.you_wield_the_in_your_right", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.Wield);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_need_to_have_an_open", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                            return false;
                        }
                        // Apply cooldown for wielding
                        Executor.CooldownCycles += Math.Max(1, (int)Math.Round((15 - Executor.Dexterity) / Executor.Speed));   // (dexterity over 15 made it negative)
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_specified_object_is_not_in"), Color.Yellow, new EntityList<Entity>());
                        return false;
                    }
                }

                // Apply cooldown for throwing
                Executor.CooldownCycles += Math.Max(1, (int)Math.Round((12 - Executor.Dexterity) / Executor.Speed));   // (dexterity over 12 made it negative)

                MakeObservation(Loc.S("command_processor.you_throw_the", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                Game1.SFX.Add(Game1.Duck);
                Executor.Animate("pierce");   // the rig swings with whatever is in hand

                // Handle the logic for throwing at an architect or object
                if (Subjects[1] is Architect targetArchitect)
                {
                    Object targetBodyPart = targetArchitect.BodyParts[Game1.GameWorld.rnd.Next(targetArchitect.BodyParts.Count())];
                    ((Object)Subjects[0]).AirborneTarget = targetBodyPart;
                    MakeObservation(Loc.S("command_processor.you_aim_at_the_s", ("target_architect", targetArchitect.Name), ("type", targetBodyPart.Type)), Color.Yellow, new EntityList<Entity>());
                }
                else if (Subjects[1] is Object targetObject)
                {
                    ((Object)Subjects[0]).AirborneTarget = targetObject;
                    MakeObservation(Loc.S("command_processor.you_aim_at_the", ("target_object", targetObject.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                }

                ((Object)Subjects[0]).AirborneCyclesToHitTarget = Math.Max(1, Game1.GameWorld.rnd.Next(12, 20) - Executor.Dexterity) * (((Object)Subjects[0]).Type.Contains("grenade") ? 10 : 1);
                ((Object)Subjects[0]).Thrower = Executor;
                ((Object)Subjects[0]).AirbornePower = Executor.Dexterity + Executor.GetDistance(Subjects[0]) + 3;

                Executor.ChangeXP("throwing", Game1.GameWorld.rnd.Next(1, 4));

                // Remove the throwing object from the hand it was thrown
                if (ThrowingObject != null)
                {
                    if (Executor.OffHeldObject == ThrowingObject)
                    {
                        Executor.OffHeldObject = null;
                    }
                    else if (Executor.MainHeldObject == ThrowingObject)
                    {
                        Executor.MainHeldObject = null;
                    }
                }

                if (Executor.Structure != null)
                {
                    Executor.Room.Objects.Add((Object)Subjects[0]);
                }
                else
                {
                    Executor.Block.Objects.Add((Object)Subjects[0]);
                }
            }
            else if (CommandID.StartsWith("cast_spell_at"))
            {
                int numSubjects = int.Parse(CommandID.Last().ToString());  // Get the final number
                Entity Spell = Subjects[0];

                if (Executor.SpellsKnown.Contains(Spell) ||
                    (Executor.OffHeldObject != null && Executor.OffHeldObject.SpecialKnowledge == Spell) ||
                    (Executor.MainHeldObject != null && Executor.MainHeldObject.SpecialKnowledge == Spell))
                {
                    EntityList<Entity> Targets = new EntityList<Entity>();

                    var targetSubjects = Subjects.Skip(1).Take(numSubjects);  // Skip the spell itself, take the next N as targets

                    foreach (Entity e in targetSubjects)
                    {
                        // Add spells that can be casted at literally anything to the list below
                        if ((e is Object || e is Architect) || Spell.Metadata == "expunge" || ((e is Object || e is Structure || e is Architect) && Spell.Metadata == "liquify"))
                        {
                            Targets.Add(e);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.cannot_be_casted_at", ("metadata", Spell.Metadata), ("name", e.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                        }
                    }

                    if (Targets.Count() != 0)
                    {
                        for (int i = 0; i < Executor.SpellcastingPower; i++)
                        {
                            List<TextStorage> text = Executor.CastSpell(Spell.Metadata, Targets);

                            foreach (TextStorage t in text)
                            {
                                Executor.AnnounceToParty((t.Text ?? t.Data), t.Color, t.Entities);
                            }
                        }
                    }
                    else
                    {
                        Executor.AnnounceToParty(Loc.S("command_processor.most_spells_can_only_target_architects"), Color.Yellow, new EntityList<Entity>());
                    }

                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_or_wield"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "cast_spell")
            {
                MakeObservation(Loc.S("command_processor.you_fail_to_concentrate_you_will"), Color.Yellow, new EntityList<Entity>());
            }
            else if (CommandID == "consume")
            {
                bool FoundObject = false;



                // potions (Potion.cs): not healing, so they skip the three-healing-items limit
                if (Subjects.Count > 0 && Subjects[0] is Object drunkPotion && Potion.Is(drunkPotion))
                {
                    if (Executor.OffHeldObject == drunkPotion)
                    {
                        Executor.OffHeldObject = null;
                    }
                    else if (Executor.MainHeldObject == drunkPotion)
                    {
                        Executor.MainHeldObject = null;
                    }
                    else if (!Executor.Inventory.Remove(drunkPotion))
                    {
                        drunkPotion = null;
                    }
                    if (drunkPotion != null)
                    {
                        Potion.Drink(Executor, drunkPotion);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_don_t_have_anything_like"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else if (Executor.HealStrikes == 3)
                {
                    Executor.AnnounceToParty(Loc.S("command_processor.you_cannot_use_another_healing_item"), Color.Red, new EntityList<Entity>());
                }
                else
                {
                    if (Executor.OffHeldObject == (Subjects[0]))
                    {
                        FoundObject = true;
                        Executor.OffHeldObject = null;
                    }
                    else if (Executor.MainHeldObject == (Subjects[0]))
                    {
                        FoundObject = true;
                        Executor.MainHeldObject = null;
                    }
                    else if (Executor.Inventory.Contains(Subjects[0]))
                    {
                        FoundObject = true;
                        Executor.Inventory.Remove((Object)Subjects[0]);
                    }

                    if (FoundObject)
                    {
                        Object EatingObject = ((Object)Subjects[0]);

                        // Check if the object is a container
                        if (EatingObject.IsContainer)
                        {
                            if (EatingObject.ContainedObjects.Count() > 0)
                            {
                                // Consume each contained object
                                foreach (var containedObject in EatingObject.ContainedObjects)
                                {
                                    ConsumeObject(containedObject, Executor);
                                }
                            }
                            else
                            {
                                // Consume the container itself if empty
                                ConsumeObject(EatingObject, Executor);
                            }
                        }
                        else
                        {
                            // Normal consume logic for non-container objects
                            ConsumeObject(EatingObject, Executor);
                        }

                        Executor.HealStrikes++;

                        // the warnings are for the party only (an enemy's second potion said it to you)
                        if (!Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                        {
                        }
                        else if (Executor.HealStrikes == 3)
                        {
                            Executor.AnnounceToParty(Loc.S("command_processor.your_body_is_sick_of_healing"), Color.Red, new EntityList<Entity>());
                        }
                        else if (Executor.HealStrikes == 2)
                        {
                            Executor.AnnounceToParty(Loc.S("command_processor.healing_sickness_warning"), Color.Orange, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_don_t_have_anything_like"), Color.Yellow, new EntityList<Entity>());
                    }

                }


                // Helper method to handle the consumption logic
                void ConsumeObject(Object EatingObject, Architect Executor)
                {
                    Executor.CooldownCycles += (int)Math.Round(10 * Executor.Speed);

                    // Healing mid-fight has a real cost
                    bool midFight = Executor.CombatCycles > 0;
                    decimal energyBefore = Executor.Energy;
                    var painBefore = Executor.Pain; decimal bleedBefore = Executor.Bleeding;
                    if (midFight && (EatingObject.Type == "salve" || EatingObject.Type == "bandage" || EatingObject.Type == "vial"))
                    {
                        var hand = Executor.MainInteractionAppendage;
                        hand?.UpdateExposure(20 - Executor.Dexterity);
                        if (hand?.Type != null)
                        {
                            Executor.FindBodyPart(hand.Type.Replace("hand", "arm"))?.UpdateExposure(12 - Executor.Dexterity);
                        }
                        Executor.FindBodyPart("torso")?.UpdateExposure(8);
                    }

                    Executor.TryComment("consume", 75);

                    Game1.SFX.Add(Game1.Apply);

                    Executor.Animate("consume");

                    if (EatingObject.Type == "salve")
                    {
                        if (Executor.CombatCycles > 0)
                        {
                            MakeObservation(Loc.S("command_processor.you_swiftly_apply_the_salve_the"), Color.Yellow, new EntityList<Entity>());
                            Executor.DestabilizedCycles += 120;
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_carefully_apply_the_salve_the"), Color.Yellow, new EntityList<Entity>());
                        }

                        Executor.Pain = Math.Max(0, Executor.Pain - 35);
                        Executor.Bleeding = Math.Max(0, Executor.Bleeding - 2);
                        Executor.Energy += 5;

                    }
                    else if (EatingObject.Type == "bandage")
                    {
                        if (Executor.CombatCycles > 0)
                        {
                            MakeObservation(Loc.S("command_processor.you_swiftly_apply_the_bandage_your"), Color.Yellow, new EntityList<Entity>());
                            Executor.DestabilizedCycles += 120;
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_carefully_apply_the_bandage_your"), Color.Yellow, new EntityList<Entity>());
                        }

                        Executor.Pain = Math.Max(0, Executor.Pain - 5);
                        Executor.Bleeding = (int)Math.Round(Math.Max(0, Executor.Bleeding * 0.3m));
                    }
                    else if (EatingObject.Type == "vial")
                    {
                        int EnergyConstant = 50;

                        if (Executor.CombatCycles > 0)
                        {
                            MakeObservation(Loc.S("command_processor.you_swiftly_drink_the_vial_you"), Color.Yellow, new EntityList<Entity>());
                            Executor.DestabilizedCycles += 120;
                            EnergyConstant = 30;
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_drink_the_vial_you_feel"), Color.Yellow, new EntityList<Entity>());
                        }


                        Executor.Pain = Math.Max(0, Executor.Pain - 5);
                        Executor.Energy += Math.Max(0, EnergyConstant + Game1.GameWorld.rnd.Next(-10, 11));
                        Executor.DaysSinceLiquid = 0;
                    }
                    else if (EatingObject.Type == "portion" || EatingObject.Type == "drink" || EatingObject.Type == "cube")
                    {
                        MakeObservation(Loc.S("command_processor.you_consume_the_and_recover_some", ("materials", EatingObject.Materials[0].Name), ("type", EatingObject.Type)), Color.Yellow, new EntityList<Entity>());

                        if (EatingObject.Materials[0].Name == "coffee" || EatingObject.Materials[0].Name == "tea")
                        {
                            Executor.DaysSinceCoffeeOrTea = 0;
                            Executor.DaysSinceLiquid = 0;
                        }

                        Executor.Energy += 5;
                    }
                    else if (EatingObject.Type == "fragment")
                    {
                        MakeObservation(Loc.S("command_processor.you_eat_the_fragment_you_feel"), Color.Yellow, new EntityList<Entity>());
                        Executor.Energy += 5;
                        Executor.DaysSinceFood = 0;
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_consume_the_you_don_t", ("eating_object", EatingObject.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                        Executor.Energy /= 2;
                        Executor.DaysSinceFood = 0;
                    }
                    // Path of Lore, The Luminarch
                    if ((EatingObject.Type == "salve" || EatingObject.Type == "bandage" || EatingObject.Type == "vial") && PathLore.HealMult(Executor) is decimal hm && hm != 1m)
                    {
                        if (Executor.Pain < painBefore)
                        {
                            Executor.Pain = Math.Max(0, painBefore - (painBefore - Executor.Pain) * (double)hm);
                        }
                        if (Executor.Bleeding < bleedBefore)
                        {
                            Executor.Bleeding = Math.Max(0, bleedBefore - Math.Round((bleedBefore - Executor.Bleeding) * hm));
                        }
                        if (Executor.Energy > energyBefore)
                        {
                            Executor.Energy = Math.Min(Executor.MaxEnergy, energyBefore + (Executor.Energy - energyBefore) * hm);
                        }
                    }
                    if (midFight && Executor.Energy > energyBefore && Executor.HealStrikes > 0)

                    {
                        // second item in this fight: 60% as effective; third: 30%
                        decimal keep = Executor.HealStrikes == 1 ? 0.6m : 0.3m;
                        Executor.Energy = energyBefore + Math.Round((Executor.Energy - energyBefore) * keep);
                    }
                }
            }
            else if (CommandID == "recall_information")
            {
                if (Subjects[0].Metadata == "spells")
                {
                    MakeObservation(Loc.S("command_processor.spells_known"), Color.LightBlue, new EntityList<Entity>());

                    if (Executor.SpellsKnown.Count() == 0)
                    {
                        MakeObservation(Loc.S("command_processor.you_know_no_spells"), Color.Yellow, new EntityList<Entity>());
                    }
                    else
                    {
                        foreach (Entity s in Executor.SpellsKnown)
                        {
                            MakeObservation(s.Metadata, Color.Aqua, new EntityList<Entity>() { new Entity(s.Metadata) });
                            MakeObservation(Loc.LabelS(Game1.SkillSpellDescriptions[s.Metadata]), Color.LightCyan, new EntityList<Entity>() { new Entity(s.Metadata) });
                        }
                    }
                }
                else if (Subjects[0].Metadata == "skills")
                {
                    MakeObservation(Loc.S("command_processor.skills_known"), Color.LightBlue, new EntityList<Entity>());

                    if (Executor.SkillsKnown.Count() == 0)
                    {
                        MakeObservation(Loc.S("command_processor.you_know_no_skills"), Color.Yellow, new EntityList<Entity>());
                    }
                    else
                    {
                        foreach (Entity s in Executor.SkillsKnown)
                        {
                            MakeObservation(s.Metadata, Color.Aqua, new EntityList<Entity>() { new Entity(s.Metadata) });
                            MakeObservation(Loc.LabelS(Game1.SkillSpellDescriptions[s.Metadata]), Color.LightCyan, new EntityList<Entity>() { new Entity(s.Metadata) });
                        }
                    }
                }
                else if (Subjects[0].Metadata == "invocations")
                {
                    MakeObservation(Loc.S("command_processor.invocations_invoked"), Color.LightBlue, new EntityList<Entity>());

                    if (Executor.SkillsKnown.Count() == 0)
                    {
                        MakeObservation(Loc.S("command_processor.you_have_not_encountered_any_invocations"), Color.Yellow, new EntityList<Entity>());
                    }
                    else
                    {
                        foreach (string s in Executor.Invocations)
                        {
                            MakeObservation(s, Color.LightPink, new EntityList<Entity>() { });
                            MakeObservation(Loc.LabelS(Game1.GiftDescriptions[s]), Color.LightPink, new EntityList<Entity>() { });
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.use_this_command_to_list_either"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "reposition")
            {
                MakeObservation(Loc.S("command_processor.you_reposition_all_of_your_limbs"), Color.MediumPurple, new EntityList<Entity>());

                Executor.Animate("reposition");

                Executor.CooldownCycles += (int)Math.Round(3 * Executor.Speed);

                foreach (Object o in Executor.BodyParts)
                {
                    var textStorage = o.UpdateExposure(-(15 + Executor.Dexterity));
                    if (textStorage != null)
                    {
                        MakeObservation((textStorage.Text ?? textStorage.Data), textStorage.Color, textStorage.Entities);
                    }
                }
            }
            else if (CommandID == "retract")
            {
                Executor.CooldownCycles += (int)Math.Round(3 * Executor.Speed);

                Object bodyPart = null;

                if (Executor.BodyParts.Contains(Subjects[0]))
                {
                    bodyPart = (Object)Subjects[0];
                }
                else
                {
                    bodyPart = Executor.FindBodyPart(Subjects[0].Metadata);
                }

                if (bodyPart != null)
                {
                    var textStorage = bodyPart.UpdateExposure(-100);
                    if (textStorage != null)
                    {
                        MakeObservation((textStorage.Text ?? textStorage.Data), textStorage.Color, textStorage.Entities);
                    }

                    MakeObservation(Loc.S("command_processor.you_reposition_your", ("metadata", Subjects[0].Metadata)), Color.MediumPurple, new EntityList<Entity>() { Subjects[0] });

                    Executor.Animate("retract");
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_have_one_of"), Color.MediumPurple, new EntityList<Entity>());
                }
            }
            else if (CommandID == "persuade")
            {
                // say what you want of them; the minigame on your screen decides it (Persuasion.cs)
                Executor.CooldownCycles += (int)Math.Round(20 / Executor.Speed);
                if (Subjects[0] is Architect who && ArchitectsToUse.Contains(who) && who != Executor)
                {
                    if (!CanUnderstandEachOther(who, Executor))
                    {
                        MakeObservation(Loc.S("command_processor.cannot_understand_you", ("who", who.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { who });
                    }
                    else if (Persuasion.Begin(Executor, who) is string whyNot)
                    {
                        MakeObservation(whyNot, Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.they_re_not_close_enough_to"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "raze")
            {
                // set the room alight (Fire.cs)
                if (Executor.Room == null)
                {
                    MakeObservation(Loc.S("command_processor.raze_what_go_inside_the_building"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    Fire.Light(Executor, Executor.Room);
                }
            }
            else if (CommandID == "tie_up")
            {
                // a beaten person, tied and led on a rope (Captives.cs)
                Executor.CooldownCycles += (int)Math.Round(30 / Executor.Speed);
                if (Subjects[0] is Architect cap && ArchitectsToUse.Contains(cap) && Captives.CanTie(Executor, cap, out string whyNot))
                {
                    Captives.Tie(Executor, cap);
                    MakeObservation(Loc.S("command_processor.you_tie_s_wrists_and_take", ("cap", cap.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { cap });
                }
                else
                {
                    LocString why = (Subjects[0] is Architect c2 ? (Captives.CanTie(Executor, c2, out var w2) ? Loc.S("command_processor.they_re_not_close_enough") : w2) : Loc.S("command_processor.you_can_only_tie_up_a"));
                    MakeObservation(why, Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "let_go")
            {
                if (Subjects[0] is Architect led && led.DraggedBy == Executor)
                {
                    Captives.LetGo(led);
                    MakeObservation(Loc.S("command_processor.you_let_go_of_the_rope", ("led", Game1.Capitalize(led.ReferredToNames[0]))), Color.Orange, new EntityList<Entity>() { led });
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_aren_t_leading_them"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "free")
            {
                if (Subjects[0] is Architect a && ArchitectsToUse.Contains(a))
                {
                    if (a.Bound)
                    {
                        MakeObservation(Loc.S("command_processor.you_free_from_their_bondage", ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>());
                        Quests.QuestRuntime.Interacted(Executor, a, "free");   // a quest to free them knows who did it
                        a.DraggedBy = null;                                    // no rope any more

                        // Create a list of possible responses
                        List<string> possibleResponses = new List<string>
                        {
                            a.ReferredToNames[0] + (Loc.En("command_processor.thank_you_i_m") + " ") + a.Name + Loc.En("command_processor.i_m_not_sure_how_i"),
                            a.ReferredToNames[0] + (Loc.En("command_processor.i_can_t_believe_i_m") + " ") + a.Name + Loc.En("command_processor.how_can_i_ever_repay_you"),
                            a.ReferredToNames[0] + (Loc.En("command_processor.finally_freedom_i_am_called") + " ") + a.Name + Loc.En("command_processor.you_have_my_eternal_gratitude")
                        };

                        // Choose a random response

                        int index = Game1.GameWorld.rnd.Next(possibleResponses.Count());



                        a.KnownArchitects.Add(Executor);
                        Executor.KnownArchitects.Add(a);


                        a.Bound = false;
                        a.CyclesLeftInTask = 0;
                        a.Task = "";

                        if(CanUnderstandEachOther(a, Executor))
                        {
                            MakeObservation(possibleResponses[index], Color.Green, new EntityList<Entity>());
                            a.ChangeOpinion(Executor, 70, "verypleased");
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.happy_shibesque_noises_3", ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { a });
                            a.ChangeOpinion(Executor, 20, "verypleased");
                        }

                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.there_is_nothing_to_free_from", ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "read_object")
            {
                // Check for the specified object in both hands and inventory
                Object objectToRead = null;
                if (Executor.MainHeldObject != null && Executor.MainHeldObject == Subjects[0])
                {
                    objectToRead = Executor.MainHeldObject;
                }
                else if (Executor.OffHeldObject != null && Executor.OffHeldObject == Subjects[0])
                {
                    objectToRead = Executor.OffHeldObject;
                }
                else if (Executor.Inventory.Any(item => item == Subjects[0]))
                {
                    objectToRead = Executor.Inventory.First(item => item == Subjects[0]);
                }

                // playtest 11-29
                if (objectToRead is MultiObject boundRead)
                {
                    var parts = boundRead.ReadableParts().ToList();
                    if (parts.Count > 0)
                    {
                        foreach (var part in parts)
                        {
                            // the part reads as if carried for the moment (read_object checks hands / inventory)
                            Executor.Inventory.Add(part);
                            try { RunCommandInner(Executor, "read_object", new List<Entity> { part }, LoadedArchitects, GameWorld, r, OriginalCommand); }
                            finally { Executor.Inventory.Remove(part); }
                        }
                        return true;
                    }
                }

                // a found note can start a quest, and a quest document read counts
                if (objectToRead != null)
                {
                    Quests.QuestRuntime.Interacted(Executor, objectToRead, "read");
                }
                // a page turning (local only: no world random numbers)
                if (objectToRead != null && Game1.GameWorld.GamePlayerAssociation?.ActiveParty?.Architects.Contains(Executor) == true)
                {
                    try { ((Environment.TickCount & 1) == 0 ? Game1.BookFlip1 : Game1.BookFlip2)?.Play(volume: 0.6f * (Game1.SoundVolume / 100f), pitch: 0.0f, pan: 0.0f); } catch { }
                }
                if (objectToRead != null && objectToRead.Type == "map")
                {
                    Executor.Animate("read");
                    Location target = null;
                    if (objectToRead.MapToLocationID != 0 && GameWorld.EntityLedger.TryGetValue(objectToRead.MapToLocationID, out Entity te))
                    {
                        target = te as Location;
                    }

                    if (target == null || !GameWorld.AllLocations.Contains(target))
                    {
                        MakeObservation(Loc.S("command_processor.you_unfold_it_has_nothing_on", ("object_to_read", objectToRead.ReferredToNames[0])), Color.SkyBlue, new EntityList<Entity>() { objectToRead });
                    }
                    else
                    {
                        Location here = Executor.Location;
                        bool alreadyHere = here == target;
                        LocString where = (alreadyHere ? Loc.S("command_processor.you_are_already_there") : (here == null ? Loc.S("command_processor.it_lies_somewhere_out_in_the") : Loc.S("command_processor.it_lies_to_the_of_about", ("get_direction_from_delta", GetDirectionFromDelta(target.X - here.X, target.Z - here.Z)), ("here", here.Name), ("max", Math.Max(Math.Abs(target.X - here.X), Math.Abs(target.Z - here.Z))))));
                        LocString mapUpdated = (alreadyHere ? "" : Loc.S("command_processor.map_updated"));
                        MakeObservation(Loc.S("command_processor.you_unfold_and_see_a_map", ("object_to_read", objectToRead.ReferredToNames[0]), ("target", target.Name), ("type", target.Type), ("where", where), ("map_updated", mapUpdated)), Color.SkyBlue, new EntityList<Entity>() { objectToRead, target });
                        if (Pirates.IsTreasureMap(objectToRead))
                        {
                            MakeObservation(Pirates.TreasureLine(), Color.Gold, new EntityList<Entity>() { objectToRead }); // where to dig
                        }

                        if (!alreadyHere && GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                        {
                            target.Region.Explored = true;
                            target.Region.DeepExplored = true;
                            target.Explored = true;
                            if (!GameWorld.GamePlayerAssociation.ActiveParty.CurrentlyMarkedRegions.Contains(target.Region))
                            {
                                GameWorld.GamePlayerAssociation.ActiveParty.CurrentlyMarkedRegions.Add(target.Region);
                            }
                        }
                    }
                    Executor.CooldownCycles += (int)Math.Round(20 / Executor.Speed);
                }
                else if (objectToRead != null)
                {
                    if (Game1.LoadedHooks.Contains(objectToRead) && objectToRead.HookedObjective.RequiredInteraction == "read")
                    {
                        Executor.Animate("read");

                        MakeObservation((objectToRead.HookedObjective.PointerMessage.Text ?? objectToRead.HookedObjective.PointerMessage.Data), objectToRead.HookedObjective.PointerMessage.Color, objectToRead.HookedObjective.PointerMessage.Entities);

                        TextStorage t = new TextStorage(objectToRead.HookedObjective.PointerIntrigue, Color.White, new EntityList<Entity>());
                        t.AttachedQuest = objectToRead.HookedObjective.ParentQuest;
                        Game1.GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(t);
                        MakeObservation(Loc.S("command_processor.intrigue_updated_map_updated"), Color.Magenta, new EntityList<Entity>());

                        Executor.TrySendCompMessageForObjective(objectToRead.HookedObjective.ActualTask);

                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                        {
                            Game1.GameWorld.GamePlayerAssociation.ActiveParty.ActiveObjectives.Add(objectToRead.HookedObjective);
                        }

                    }
                    else if (Game1.LoadedFinalPointers.Contains(objectToRead) && objectToRead.HookedObjective.RequiredInteractionForLast == "read")
                    {
                        Executor.Animate("read");

                        MakeObservation((objectToRead.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Text ?? objectToRead.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Data), objectToRead.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Color, objectToRead.IAmAFinalPointerThatFollowsAfterThisObjective.FinalMessage.Entities);
                        GameWorld.GamePlayerAssociation.ActiveParty.Intrigue.Add(new TextStorage(objectToRead.IAmAFinalPointerThatFollowsAfterThisObjective.FinalIntrigue, Color.Magenta, new EntityList<Entity>()));
                        
                        foreach (Party p in Game1.GameWorld.GamePlayerAssociation.Parties)
                            p.ActiveObjectives.Remove(objectToRead.IAmAFinalPointerThatFollowsAfterThisObjective);

                        Game1.LoadedFinalPointers.Remove(objectToRead);
                    }
                    else if (objectToRead.Name != null && ChapterReadText.ContainsKey(objectToRead.Name))
                    {
                        Executor.Animate("read");

                        bool toggleColor = true; // Flag to alternate colors
                        foreach (string paragraph in ChapterReadText[objectToRead.Name])
                        {
                            Color currentColor = toggleColor ? new Color(0, 255, 0) : new Color(0, 200, 125);
                            MakeObservation(paragraph.Trim(), currentColor, new EntityList<Entity>() { objectToRead });

                            // Toggle the color for the next iteration
                            toggleColor = !toggleColor;
                        }
                    }

                    else if (objectToRead.CompositionContent != null)
                    {
                        // Object has composition content
                        MakeObservation(Loc.S("command_processor.you_read", ("object_to_read", objectToRead.ReferredToNames[0]), ("get_complete_work_description", objectToRead.CompositionContent.GetCompleteWorkDescription())), Color.Honeydew, new EntityList<Entity>() { objectToRead });

                        Executor.Animate("read");

                        int contentLength = objectToRead.CompositionContent.Sections.Count();
                        Executor.CooldownCycles += (int)(Math.Round((125 * contentLength) / Executor.Speed));

                        if (objectToRead.SpecialKnowledge != null)
                        {
                            if (GameWorld.AllSpells.Contains(objectToRead.SpecialKnowledge))
                            {
                                MakeObservation(Loc.S("command_processor.you_learned_the_spell_you_can", ("metadata", objectToRead.SpecialKnowledge.Metadata)), Color.LightBlue, new EntityList<Entity>() { objectToRead.SpecialKnowledge });
                                MakeObservation(Loc.LabelS(Game1.SkillSpellDescriptions[objectToRead.SpecialKnowledge.Metadata]), Color.LightBlue, new EntityList<Entity>());
                                if (!Executor.SpellsKnown.Contains(objectToRead.SpecialKnowledge))
                                {
                                    Executor.SpellsKnown.Add(objectToRead.SpecialKnowledge);
                                }
                            }
                            else if (GameWorld.AllSkills.Contains(objectToRead.SpecialKnowledge) && !Executor.SkillsKnown.Contains(objectToRead.SpecialKnowledge) && Executor.StudiedSkillThisLocation && !Game1.CombatSimActive /* the combat arena lets you learn every skill in a row */)
                            {
                                MakeObservation(Loc.S("command_processor.your_mind_is_still_settling_from", ("metadata", objectToRead.SpecialKnowledge.Metadata)), Color.OrangeRed, new EntityList<Entity>() { objectToRead.SpecialKnowledge });
                            }
                            else if (GameWorld.AllSkills.Contains(objectToRead.SpecialKnowledge))
                            {
                                if (!Executor.SkillsKnown.Contains(objectToRead.SpecialKnowledge))
                                {
                                    Executor.StudiedSkillThisLocation = true;
                                }
                                MakeObservation(Loc.S("command_processor.you_learned_the_skill_you_can", ("metadata", objectToRead.SpecialKnowledge.Metadata)), Color.LightBlue, new EntityList<Entity>() { objectToRead.SpecialKnowledge });
                                MakeObservation(Loc.LabelS(Game1.SkillSpellDescriptions[objectToRead.SpecialKnowledge.Metadata]), Color.LightBlue, new EntityList<Entity>());

                                if (!Executor.SkillsKnown.Contains(objectToRead.SpecialKnowledge))
                                {
                                    Executor.SkillsKnown.Add(objectToRead.SpecialKnowledge);
                                }

                                // Check and warn if learning skills past 3
                                if (Executor.SkillsKnown.Count() >= 3)
                                {
                                    MakeObservation(Loc.S("command_processor.learning_additional_skills_past_3_will"), Color.OrangeRed, new EntityList<Entity>());
                                }

                                // Discard old skills if more than 3
                                while (Executor.SkillsKnown.Count() > 3)
                                {
                                    MakeObservation(Loc.S("command_processor.your_mind_is_too_unfocused_for", ("skills_known", Executor.SkillsKnown[0])), Color.OrangeRed, new EntityList<Entity>() { Executor.SkillsKnown[0] });
                                    Executor.SkillsKnown.RemoveAt(0);
                                }
                            }
                        }
                    }
                    else
                    {
                        if (objectToRead.SpecialKnowledge != null && !Executor.SkillsKnown.Contains(objectToRead.SpecialKnowledge) && Executor.StudiedSkillThisLocation && !Game1.CombatSimActive /* the combat arena lets you learn every skill in a row */)
                        {
                            MakeObservation(Loc.S("command_processor.you_unroll_the_but_your_mind", ("object_to_read", objectToRead.ReferredToNames[0]), ("metadata", objectToRead.SpecialKnowledge.Metadata)), Color.OrangeRed, new EntityList<Entity>() { objectToRead });
                        }
                        else if (objectToRead.SpecialKnowledge != null)
                        {
                            if (!Executor.SkillsKnown.Contains(objectToRead.SpecialKnowledge))
                            {
                                Executor.StudiedSkillThisLocation = true;
                            }
                            MakeObservation(Loc.S("command_processor.you_read_the_it_contains_detailed", ("object_to_read", objectToRead.ReferredToNames[0]), ("metadata", objectToRead.SpecialKnowledge.Metadata)), Color.SkyBlue, new EntityList<Entity>() { objectToRead });
                            MakeObservation(Loc.LabelS(Game1.SkillSpellDescriptions[objectToRead.SpecialKnowledge.Metadata]), Color.SkyBlue, new EntityList<Entity>() { objectToRead });
                            if (!Executor.SkillsKnown.Contains(objectToRead.SpecialKnowledge))
                            {
                                Executor.SkillsKnown.Add(objectToRead.SpecialKnowledge);
                            }

                            // Check and warn if learning skills past 3
                            if (Executor.SkillsKnown.Count() >= 3)
                            {
                                MakeObservation(Loc.S("command_processor.learning_additional_skills_past_3_will"), Color.OrangeRed, new EntityList<Entity>());
                            }

                            // Discard old skills if more than 3
                            while (Executor.SkillsKnown.Count() > 3)
                            {
                                MakeObservation(Loc.S("command_processor.your_mind_is_too_unfocused_for", ("skills_known", Executor.SkillsKnown[0].Name)), Color.OrangeRed, new EntityList<Entity>() { Executor.SkillsKnown[0] });
                                Executor.SkillsKnown.RemoveAt(0);
                            }

                            Executor.Animate("read");

                        }
                        else
                        {
                            if (objectToRead.LetterContent != null)
                            {
                                MakeObservation(Loc.S("command_processor.you_read_the_letter", ("letter_content", objectToRead.LetterContent.Text.Data)), Color.Cyan, objectToRead.LetterContent.Text.Entities);
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_look_over_the_but_it", ("object_to_read", objectToRead.ReferredToNames[0])), Color.LightBlue, new EntityList<Entity>() { objectToRead });
                            }
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_have_in_your", ("subjects", Subjects[0].ReferredToNames[0])), Color.Red, new EntityList<Entity>() { Subjects[0] });
                }
            }
            else if (CommandID == "perform_composition")
            {
                if (Subjects[0] is Composition compositionToPerform)
                {
                    LocString action = (compositionToPerform.Type == "song" ? Loc.S("command_processor.sing") : Loc.S("command_processor.recite"));
                    MakeObservation(Loc.S("command_processor.you", ("action", action), ("composition_to_perform", compositionToPerform.Name), ("get_complete_work_description", compositionToPerform.GetCompleteWorkDescription())), Color.LightBlue, new EntityList<Entity>() { Subjects[0] });

                    // Determine the list of architects based on the location of the Executor
                    var architects = Executor.Room == null ? Executor.Block.Architects : Executor.Room.Architects;

                    // Randomly select a subset of architects to react, between 1 and 6
                    int numReactions = Math.Min(Game1.GameWorld.rnd.Next(1, 7), architects.Count());
                    EntityList<Architect> reactingArchitects = architects.ShuffleNew().Take(numReactions);


                    // React to performance in the vicinity
                    foreach (var architect in reactingArchitects)
                    {
                        if (architect != Executor && Game1.GameWorld.HumanoidRaces.Contains(architect.Race))
                        {
                            int randomModifier = Game1.GameWorld.rnd.Next(-2, 3);  // Random number from -2 to 2
                            int score = Executor.Charisma + randomModifier;
                            score = Math.Clamp(score, 0, 9); // Ensure score is within 0-9

                            // determine the based on the score
                            LocString reaction;


                            string emotion = "";

                            switch (score)
                            {
                                case 0:
                                    reaction = Loc.S("command_processor.go_find_a_merchant_peddler");
                                    emotion = "anger";
                                    break;
                                case 1:
                                    reaction = Loc.S("command_processor.i_ve_heard_better_from_my");
                                    emotion = "dismayed";
                                    break;
                                case 2:
                                    reaction = Loc.S("command_processor.keep_practicing_far_away_from_here");
                                    emotion = "dismayed";
                                    break;
                                case 3:
                                    reaction = Loc.S("command_processor.hmm_i_guess_everyone_starts_somewhere");
                                    emotion = "dismayed";
                                    break;
                                case 4:
                                    reaction = Loc.S("command_processor.not_the_worst_i_ve_endured");
                                    emotion = "responsebase";
                                    break;
                                case 5:
                                    reaction = Loc.S("command_processor.average_but_you_could_improve");
                                    emotion = "pleased";
                                    break;
                                case 6:
                                    reaction = Loc.S("command_processor.quite_decent_i_must_say");
                                    emotion = "pleased";
                                    break;
                                case 7:
                                    reaction = Loc.S("command_processor.that_was_actually_quite_engaging");
                                    emotion = "pleased";
                                    break;
                                case 8:
                                    reaction = Loc.S("command_processor.impressive_performance_truly");
                                    emotion = "verypleased";
                                    break;
                                case 9:
                                    reaction = Loc.S("command_processor.astonishing_you_ve_truly_mastered_your");
                                    emotion = "verypleased";
                                    break;
                                default:
                                    reaction = Loc.S("command_processor.how_indescribable_i_m_unsure_how");
                                    emotion = "verypleased";
                                    break;
                            }

                            // Display the reaction
                            MakeObservation(Loc.Cat(architect.ReferredToNames[0], ": ", reaction), Color.Magenta, new EntityList<Entity>() { architect });
                            architect.Animate(emotion);
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_do_not_remember_a_composition", ("subjects", Subjects[0].Name)), Color.Red, new EntityList<Entity>() { Subjects[0] });
                }
            }
            else if (CommandID == "write_composition")
            {
                // Decide on type based on the subject provided
                string type = Subjects[0].Metadata.ToLower();
                if (type == "book")
                {
                    // Find a writable object for books
                    Object writableObject = Executor.MainHeldObject != null && Executor.MainHeldObject.IsWritable && Executor.MainHeldObject.CompositionContent == null
                                                ? Executor.MainHeldObject
                                                : Executor.Inventory.FirstOrDefault(item => item.IsWritable && item.CompositionContent == null);

                    if (writableObject == null)
                    {
                        MakeObservation(Loc.S("command_processor.you_have_nothing_suitable_for_writing"), Color.Red, new EntityList<Entity>());
                    }
                    else
                    {
                        // Create a new Composition without a specific domain
                        Composition newComposition = new Composition(type, Executor, Executor);
                        writableObject.CompositionContent = newComposition;
                        writableObject.Name = newComposition.Name; // Assign the generated book name to the object

                        // Log historical event
                        Game1.GameWorld.HistoricalEvents.Add(new Event(Loc.En("command_processor.authored_a_book_titled_in", ("date", Date), ("executor", Executor.Name), ("newComposition", newComposition.Name), ("location", Executor.Location.Name)), Executor.Location.Region, new EntityList<Entity>() { Executor, newComposition, Executor.Location }));

                        // Provide detailed feedback to the user
                        MakeObservation(Loc.S("command_processor.you_write_a_book_titled_on", ("new_composition", newComposition.Name), ("get_complete_work_description", newComposition.GetCompleteWorkDescription()), ("writable_object", writableObject.Name)), Color.Blue, new EntityList<Entity>() { newComposition, writableObject });
                    }
                }
                else if (type == "poem" || type == "song")
                {
                    // Create a new Composition in memory for poems or songs
                    Composition newComposition = new Composition(type, Executor, Executor);
                    Executor.CultureBank.Add(newComposition);

                    // Log historical event
                    Game1.GameWorld.HistoricalEvents.Add(new Event(Loc.En("command_processor.composed_a_titled_in", ("date", Date), ("executor", Executor.Name), ("type", type), ("newComposition", newComposition.Name), ("location", Executor.Location.Name)), Executor.Location.Region, new EntityList<Entity>() { Executor, newComposition }));

                    // Provide detailed feedback to the user
                    MakeObservation(Loc.S("command_processor.you_compose_a_titled_it_is", ("type", type), ("new_composition", newComposition.Name), ("get_complete_work_description", newComposition.GetCompleteWorkDescription())), Color.LightBlue, new EntityList<Entity>() { newComposition });
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_write_poems_books"), Color.Blue, new EntityList<Entity>());
                }
            }
            else if (CommandID == "write_about_topic")
            {
                string type = Subjects[0].Metadata; // This should be either "book", "poem", or "song"

                if (type == "book")
                {
                    Object writableObject = Executor.MainHeldObject != null && Executor.MainHeldObject.IsWritable && Executor.MainHeldObject.CompositionContent == null
                                ? Executor.MainHeldObject
                                : Executor.OffHeldObject != null && Executor.OffHeldObject.IsWritable && Executor.OffHeldObject.CompositionContent == null
                                    ? Executor.OffHeldObject
                                    : Executor.Inventory.FirstOrDefault(item => item.IsWritable && item.CompositionContent == null);

                    if (writableObject == null)
                    {
                        MakeObservation(Loc.S("command_processor.you_have_nothing_suitable_for_writing"), Color.Red, new EntityList<Entity>());
                    }
                    else
                    {
                        // Create a new Composition with a specific domain
                        Composition newComposition = new Composition(type, Executor, Subjects[1]);
                        writableObject.CompositionContent = newComposition;
                        writableObject.Name = newComposition.Name; // Assign the generated book name to the object

                        // Log historical event
                        Game1.GameWorld.HistoricalEvents.Add(new Event(Loc.En("command_processor.authored_a_book_titled_about_in", ("date", Date), ("executor", Executor.Name), ("newComposition", newComposition.Name), ("subjects", Subjects[1].ReferredToNames[0]), ("location", Executor.Location.Name)), Executor.Location.Region, new EntityList<Entity>() { Executor, newComposition, Subjects[1], Executor.Location }));

                        // Provide detailed feedback to the user
                        MakeObservation(Loc.S("command_processor.you_write_a_book_titled_about", ("new_composition", newComposition.Name), ("subjects", Subjects[1].ReferredToNames[0]), ("get_complete_work_description", newComposition.GetCompleteWorkDescription()), ("writable_object", writableObject.Name)), Color.LightBlue, new EntityList<Entity>() { newComposition, Subjects[1], writableObject });
                    }
                }
                else if (type == "poem" || type == "song")
                {
                    // Create a new Composition in memory for poems or songs
                    Composition newComposition = new Composition(type, Executor, Subjects[1]);
                    Executor.CultureBank.Add(newComposition);

                    // Log historical event
                    Game1.GameWorld.HistoricalEvents.Add(new Event(Loc.En("command_processor.composed_a_titled_about_in", ("date", Date), ("executor", Executor.Name), ("type", type), ("newComposition", newComposition.Name), ("subjects", Subjects[1].ReferredToNames[0]), ("location", Executor.Location.Name)), Executor.Location.Region, new EntityList<Entity>() { Executor, newComposition, Subjects[1], Executor.Location }));

                    // Provide detailed feedback to the user
                    MakeObservation(Loc.S("command_processor.you_compose_a_titled_about_it", ("type", type), ("new_composition", newComposition.Name), ("subjects", Subjects[1].ReferredToNames[0]), ("get_complete_work_description", newComposition.GetCompleteWorkDescription())), Color.LightBlue, new EntityList<Entity>() { newComposition, Subjects[1] });
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_write_poems_books"), Color.Blue, new EntityList<Entity>());
                }
            }
            else if (CommandID.StartsWith("write ~ about "))
            {
                MakeObservation(Loc.S("command_processor.you_can_t_write_about_that"), Color.Red, new EntityList<Entity>());
            }
            else if (CommandID == "sneak")
            {
                MakeObservation(Loc.S("command_processor.you_start_moving_slower_and_less"), Color.Orange, new EntityList<Entity>());
                Executor.MovementMode = "sneaking";
                Executor.Animate("sneak");
            }
            else if (CommandID == "walk")
            {
                MakeObservation(Loc.S("command_processor.you_start_moving_regularly"), Color.Orange, new EntityList<Entity>());
                Executor.MovementMode = "walking";
                // a rigged character takes a couple of strides
                if (Rig.RigPlayer.IsRigged(Executor))
                {
                    Rig.RigPlayer.Walk(Executor);
                }
                else
                {
                    Executor.Animate("walk");
                }

            }
            else if (CommandID == "sprint")
            {
                MakeObservation(Loc.S("command_processor.you_start_moving_quickly_consuming_more"), Color.Orange, new EntityList<Entity>());
                Executor.MovementMode = "sprinting";
                Executor.Animate("sprint");
            }
            else if (CommandID == "assemble_trap")
            {
                Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));
                if (Subjects[0] is Object o)
                {
                    if (o.Materials[0].Type == "fiber")
                    {
                        bool Found = false;

                        if (Executor.MainHeldObject == o)
                        {
                            Executor.MainHeldObject = null;
                            Found = true;
                        }
                        else if (Executor.OffHeldObject == o)
                        {
                            Executor.OffHeldObject = null;
                            Found = true;
                        }
                        else if (Executor.Inventory.Contains(o))
                        {
                            Executor.Inventory.Remove(o);
                            Found = true;
                        }

                        if (Found)
                        {
                            EntityList<Object> ObjList = Executor.Room != null ? Executor.Room.ObjectsToAdd : Executor.Block.ObjectsToAdd;
                            EntityList<Architect> ArchList = Executor.Room != null ? Executor.Room.Architects : Executor.Block.Architects;

                            Object Trap = new Object(null, "rope trap", new EntityList<Material>() { o.Materials[0] }, Executor);
                            Trap.Block = Executor.Block;
                            if (Executor.Room != null)
                            {
                                Trap.Room = Executor.Room;
                            }

                            Trap.AwareArchitects = new EntityList<Architect>(ArchList);

                            ObjList.Add(Trap);
                            MakeObservation(Loc.S("command_processor.you_rig_up_a_trap_it"), Color.Orange, new EntityList<Entity>());

                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_need_to_have_fiber_to"), Color.Orange, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_need_to_use_fiber_to"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_need_fiber_to_set_a"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "repair_vessel" || (CommandID == "repair" && Pirates.OnBoat(Executor) && !Subjects.Any(s => s is Object)))
            {
                Pirates.Repair(Executor);   // the party's vessel: a whole hull, 200 cycles (Pirates.cs)
            }
            else if (CommandID == "repair")
            {
                Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));

                if (Subjects[0] is Object o && Subjects[1] is Object O && !o.IsBodyPart && !O.IsBodyPart)
                {
                    if (Executor.Inventory.Contains(o) && (Executor.MainHeldObject == O || Executor.OffHeldObject == O || Executor.Inventory.Contains(O)))
                    {
                        if (!o.CanRestoreIntegrity)
                        {
                            MakeObservation(Loc.S("command_processor.holds_a_bound_soul_it_can", ("name", o.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        }
                        else if (o.Integrity >= 100)
                        {
                            MakeObservation(Loc.S("command_processor.is_already_fully_repaired", ("name", o.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        }
                        else if (O.Materials[0] == o.Materials[0])
                        {
                            bool Found = false;

                            if (Executor.MainHeldObject == O)
                            {
                                Executor.MainHeldObject = null;
                                Found = true;
                            }
                            else if (Executor.OffHeldObject == O)
                            {
                                Executor.OffHeldObject = null;
                                Found = true;
                            }
                            else if (Executor.Inventory.Contains(O))
                            {
                                Executor.Inventory.Remove(O);
                                Found = true;
                            }

                            if (Found)
                            {
                                o.Integrity = 100;
                                MakeObservation(Loc.S("command_processor.has_been_repaired", ("name", o.ReferredToNames[0])), Color.Green, new EntityList<Entity>());
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.the_objects_must_share_core_materials"), Color.Orange, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_must_have_both_objects_in"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_repair_non_body"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "hide")
            {
                Entity HidingEntity = Subjects[0];
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                Executor.HideValue = 0;
                LocString announcement;

                if (HidingEntity is Structure s && Executor.Structure == null && Executor.Block.Structures.Contains(s))
                {
                    Executor.Animate("hide");
                    Executor.HideValue += 40;
                    announcement = (Executor.HideValue >= 40 ? Loc.S("command_processor.this_hiding_spot_is_adequate") : Loc.S("command_processor.this_hiding_spot_is_not_great"));
                }
                else if (HidingEntity is Object o && ((Executor.Room != null && Executor.Room.Objects.Contains(o)) || (Executor.Room == null && Executor.Block.Objects.Contains(o))))
                {
                    Executor.Animate("hide");
                    Executor.HideValue += (int)Math.Round((decimal)(o.Weight / 100));
                    announcement = (Executor.HideValue > 20 ? Loc.S("command_processor.the_object_is_an_okay_hiding") : Loc.S("command_processor.the_object_offers_minimal_cover"));
                }
                else if (HidingEntity is Architect a && a != Executor && (a.Block == Executor.Block && a.Room == Executor.Room))
                {
                    Executor.Animate("hide");
                    int sizeDifference = Game1.SizeDifference(a.Race.Size, Executor.Race.Size);

                    if (sizeDifference > 0)
                    {
                        Executor.HideValue += 20 * sizeDifference;
                        MakeObservation(Loc.S("command_processor.you_hide_behind", ("name", a.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        announcement = (Executor.HideValue >= 40 ? Loc.S("command_processor.this_architect_provides_some_concealment") : Loc.S("command_processor.this_architect_is_not_great_to"));
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_try_to_hide_behind_but", ("name", a.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        announcement = Loc.S("command_processor.your_attempt_to_hide_is_ineffective");
                    }
                }
                else
                {
                    announcement = Loc.S("command_processor.you_cannot_hide_behind_that_or");
                }

                // Announcement based on the HideValue
                if (Executor.HideValue >= 50)
                {
                    announcement += Loc.S("command_processor.you_feel_completely_hidden");
                }
                else if (Executor.HideValue >= 30)
                {
                    announcement += Loc.S("command_processor.you_are_somewhat_hidden_but_remain");
                }
                else
                {
                    announcement += Loc.S("command_processor.you_remain_highly_visible");
                }

                MakeObservation(announcement, Color.LimeGreen, new EntityList<Entity>());
            }
            else if (CommandID == "bury_something")
            {
                if (Executor.Room == null)
                {
                    if (Subjects[0] is Architect a && a.Block == Executor.Block)
                    {
                        if ((a.IsAlive == false || a.UnconsciousCycles > 0) && a.Block == Executor.Block)
                        {
                            a.IsAlive = false;
                            Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));

                            MakeObservation(Loc.S("command_processor.you_bury", ("name", a.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());

                            a.Block.Architects.Remove(a);
                            a.Block.BuriedArchitects.Add(a);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.they_would_probably_notice"), Color.Orange, new EntityList<Entity>());
                        }
                    }
                    else if (Subjects[0] is Object o && o.Block == Executor.Block)
                    {
                        MakeObservation(Loc.S("command_processor.you_bury", ("name", o.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));
                        o.Block.BuriedObjects.Add(o);
                        o.Block.Objects.Remove(o);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_can_only_bury_an_object"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_be_outside"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "dig")
            {
                if (Executor.Room == null)
                {
                    if (Executor.Block.BuriedArchitects.Count > 0 || Executor.Block.BuriedObjects.Count > 0)
                    {
                        // Return all buried architects to the surface
                        foreach (Architect buriedArchitect in Executor.Block.BuriedArchitects)
                        {
                            Executor.Block.Architects.Add(buriedArchitect);
                            Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));
                            MakeObservation(Loc.S("command_processor.you_dig_up", ("buried_architect", buriedArchitect.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        }
                        Executor.Block.BuriedArchitects.Clear();

                        // Return all buried objects to the surface
                        foreach (Object buriedObject in Executor.Block.BuriedObjects)
                        {
                            Executor.Block.Objects.Add(buriedObject);
                            Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));
                            MakeObservation(Loc.S("command_processor.you_dig_up_2", ("buried_object", buriedObject.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                        }
                        Executor.Block.BuriedObjects.Clear();
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.there_is_nothing_buried_here_to"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_need_to_be_outside_to"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "get_down" || (CommandID == "climb" && Subjects[0].Metadata == "down"))
            {
                if (Executor.OnTopOfStructure != null)
                {
                    Executor.CooldownCycles += (int)(Math.Round(40 / Executor.Speed));
                    MakeObservation(Loc.S("command_processor.you_climb_down_from", ("on_top_of_structure", Executor.OnTopOfStructure.Name)), Color.Green, new EntityList<Entity>());
                    Executor.OnTopOfStructure = null;
                    Executor.YLevelInFeet = 0;
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_are_not_on_top_of"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "climb")
            {
                if (Subjects[0] is Structure s)
                {
                    if (Executor.Room != null)
                    {
                        if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                        {
                            Executor.AnnounceToParty(Loc.S("command_processor.you_need_to_be_outside"), Color.Orange, new EntityList<Entity>());
                        }
                    }
                    else if (s.Block == Executor.Block)
                    {
                        Executor.CooldownCycles += (int)(Math.Round(40 / Executor.Speed));
                        
                        if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                        {
                            Executor.AnnounceToParty(Loc.S("command_processor.you_climb_atop", ("name", s.Name)), Color.Green, new EntityList<Entity>());
                        }

                        Executor.OnTopOfStructure = s;
                        Executor.YLevelInFeet += 30;
                    }
                    else
                    {
                        Executor.AnnounceToParty(Loc.S("command_processor.there_is_not_a_structure_like"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    Executor.AnnounceToParty(Loc.S("command_processor.you_can_only_climb_structures"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "carve")
            {
                Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));

                Entity Image = Subjects[0];

                if (Subjects[1] is Object Obj)
                {
                    bool isInSameBlockOrRoomOrInventory =
                        Obj.Block == Executor.Block ||
                        Obj.Room == Executor.Room ||
                        Executor.Inventory.Contains(Obj);

                    if (isInSameBlockOrRoomOrInventory)
                    {
                        MakeObservation(Loc.S("command_processor.you_carve_a_symbol_of_into", ("image", Image.ReferredToNames[0]), ("obj", Obj.ReferredToNames[0])), Color.Green, new EntityList<Entity>());
                        Obj.CarvedSymbols.Add(Image.ID < 0 ? new Entity(Image.Metadata ?? Image.ReferredToNames[0]) : Image);   // a helper from the screen's list is temporary
                        Obj.UpdateCarvedSymbols();

                        Game1.SFX.Add(Game1.Parry);
                        Game1.SFX.Add(Game1.Parry);
                        Game1.SFX.Add(Game1.Parry);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_object_must_be_in_the"), Color.Red, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_carve_symbols_into"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "sculpt")
            {
                Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));

                Entity Image = Subjects[0];

                if (Subjects[1] is Object Obj)
                {
                    bool isInSameBlockOrRoomOrInventory =
                        Obj.Block == Executor.Block ||
                        Obj.Room == Executor.Room;

                    if (isInSameBlockOrRoomOrInventory)
                    {
                        MakeObservation(Loc.S("command_processor.you_carve_into_a_statue_of", ("obj", Obj.ReferredToNames[0]), ("image", Image.ReferredToNames[0])), Color.Green, new EntityList<Entity>());

                        Obj.Type = "statue";
                        Obj.CarvedSymbols.Add(Image.ID < 0 ? new Entity(Image.Metadata ?? Image.ReferredToNames[0]) : Image);   // a helper from the screen's list is temporary
                        Obj.UpdateCarvedSymbols();
                        Game1.SFX.Add(Game1.Parry);
                        Game1.SFX.Add(Game1.Parry);
                        Game1.SFX.Add(Game1.Parry);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_object_must_be_in_the_2"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_carve_an_object"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "reinforce")
            {
                // Helper function to get the opposing direction of a door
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

                Executor.CooldownCycles += (int)(Math.Round(100 / Executor.Speed));

                if (Subjects.Count >= 1 && Subjects[0] is Entity entityToReinforce)
                {
                    // Identify the reinforcement material
                    Object reinforcementMaterial = null;

                    // Check if the Executor is carrying a material
                    if (Executor.CarryingEntity is Object carriedObject && carriedObject.Weight > 3000)
                    {
                        reinforcementMaterial = carriedObject;
                    }
                    // Check if the material is in the Executor's hands
                    else if (Executor.MainHeldObject is Object mainHeld && mainHeld.Weight > 3000)
                    {
                        reinforcementMaterial = mainHeld;
                    }
                    else if (Executor.OffHeldObject is Object offHeld && offHeld.Weight > 3000)
                    {
                        reinforcementMaterial = offHeld;
                    }
                    // Check if the material is in the inventory
                    else
                    {
                        reinforcementMaterial = Executor.Inventory.FirstOrDefault(obj => obj.Weight > 3000);
                    }

                    // Check if the material is in the current room or block
                    if (reinforcementMaterial == null && Executor.Room != null)
                    {
                        reinforcementMaterial = Executor.Room.Objects.FirstOrDefault(obj => obj.Weight > 3000);
                    }
                    else if (reinforcementMaterial == null && Executor.Block != null)
                    {
                        reinforcementMaterial = Executor.Block.Objects.FirstOrDefault(obj => obj.Weight > 3000);
                    }

                    if (reinforcementMaterial == null)
                    {
                        MakeObservation(Loc.S("command_processor.you_don_t_have_or_see", ("entity_to_reinforce", entityToReinforce.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                    }
                    else
                    {
                        // Check if the entity to reinforce is valid
                        bool canReinforce = false;

                        // Reinforce a structure
                        if (entityToReinforce is Structure structure)
                        {
                            if ((Executor.Structure == null && Executor.Block.Structures.Contains(structure)) ||
                                (Executor.Structure == structure && Executor.Room == structure.Rooms[0]))
                            {
                                canReinforce = true;
                                structure.Reinforced = true;
                                MakeObservation(Loc.S("command_processor.you_reinforce_the_structure_door"), Color.Green, new EntityList<Entity>() { structure });

                                // Reinforce the first exit door in the structure's primary room
                                var exitDoor = structure.Rooms[0].Objects.FirstOrDefault(obj => obj.Type == "exit door");
                                if (exitDoor != null)
                                {
                                    exitDoor.Reinforced = true;
                                }
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_need_to_be_near_or"), Color.Orange, new EntityList<Entity>());
                            }
                        }

                        // Reinforce a door
                        else if (entityToReinforce is Door door)
                        {
                            if (Executor.Room != null && Executor.Room.Objects.Contains(door))
                            {
                                canReinforce = true;
                                door.Reinforced = true;
                                MakeObservation(Loc.S("command_processor.you_reinforce_the_door_making_it"), Color.Green, new EntityList<Entity>() { door });

                                // Find and reinforce the opposing door in the destination room
                                string opposingDirection = GetOpposingDirection(door.Direction);
                                var opposingDoor = door.DestinationRoom?.Objects
                                    .OfType<Door>()
                                    .FirstOrDefault(d => d.Direction == opposingDirection && d.DestinationRoom == Executor.Room);

                                if (opposingDoor != null)
                                {
                                    opposingDoor.Reinforced = true;
                                }
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_need_to_be_in_the"), Color.Orange, new EntityList<Entity>());
                            }
                        }

                        // Reinforce an exit door
                        else if (entityToReinforce is Object obj && obj.Type == "exit door")
                        {
                            if (Executor.Room != null && Executor.Room.Objects.Contains(obj))
                            {
                                canReinforce = true;
                                obj.Reinforced = true;
                                MakeObservation(Loc.S("command_processor.you_reinforce_the_exit_door_increasing"), Color.Green, new EntityList<Entity>() { obj });

                                // Reinforce the structure containing the exit door
                                if (Executor.Structure != null)
                                {
                                    Executor.Structure.Reinforced = true;
                                }
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_need_to_be_in_the_2"), Color.Orange, new EntityList<Entity>());
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_can_only_reinforce_structures_doors"), Color.Orange, new EntityList<Entity>());
                        }

                        if (canReinforce)
                        {
                            // If reinforcement material is from carrying or inventory, remove it
                            if (reinforcementMaterial == Executor.CarryingEntity)
                            {
                                if (Executor.Room != null)
                                {
                                    Executor.Room.ObjectsToAdd.Add(reinforcementMaterial);
                                }
                                else
                                {
                                    Executor.Block.ObjectsToAdd.Add(reinforcementMaterial);
                                }

                                Executor.CarryingEntity = null;
                            }
                            else if (reinforcementMaterial == Executor.MainHeldObject)
                            {
                                Executor.MainHeldObject = null;
                            }
                            else if (reinforcementMaterial == Executor.OffHeldObject)
                            {
                                Executor.OffHeldObject = null;
                            }
                            else if (Executor.Inventory.Contains(reinforcementMaterial))
                            {
                                Executor.Inventory.Remove(reinforcementMaterial);
                            }

                            // If material is already in the room/block, no need to move it
                            if (!(Executor.Room != null && Executor.Room.Objects.Contains(reinforcementMaterial)) &&
                                !(Executor.Block != null && Executor.Block.Objects.Contains(reinforcementMaterial)))
                            {
                                if (Executor.Room != null)
                                {
                                    Executor.Room.Objects.Add(reinforcementMaterial);
                                }
                                else
                                {
                                    Executor.Block.Objects.Add(reinforcementMaterial);
                                }
                            }
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_need_a_valid_entity_and"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "ignite")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                if (Subjects[0] is Object o)
                {
                    bool isInSameBlockOrRoomOrInventory =
                        o.Block == Executor.Block ||
                        o.Room == Executor.Room ||
                        Executor.Inventory.Contains(o);

                    if (isInSameBlockOrRoomOrInventory)
                    {
                        MakeObservation(Loc.S("command_processor.you_manifest_some_energy_to_strike"), Color.Green, new EntityList<Entity>());
                        o.FireSeconds += 3;
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_object_must_be_nearby_to"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.it_would_be_unfeasible_to_ignite"), Color.Orange, new EntityList<Entity>());
                }
            }
            else if (CommandID == "brew")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));

                // Check if the first subject is either coffee or tea
                if (Subjects[0].Metadata != "coffee" && Subjects[0].Metadata != "tea")
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_brew_coffee_or"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    // Check if the second subject is an object the player has
                    Object ingredient = null;
                    if (Executor.MainHeldObject == Subjects[1])
                    {
                        ingredient = Executor.MainHeldObject;
                    }
                    else if (Executor.OffHeldObject == Subjects[1])
                    {
                        ingredient = Executor.OffHeldObject;
                    }
                    else if (Executor.Inventory.Contains(Subjects[1]))
                    {
                        ingredient = (Object)Subjects[1];
                    }

                    // Check if the ingredient is either coffee or tea based on Materials
                    if (ingredient != null && ingredient.Materials[0].Name == Subjects[0].Metadata)
                    {
                        // Check if the third subject is a container
                        if (Subjects[2] is Object container && container.IsContainer)
                        {
                            // Remove the ingredient from wherever it was held
                            if (Executor.MainHeldObject == ingredient)
                            {
                                Executor.MainHeldObject = null;  // Remove from main hand
                            }
                            else if (Executor.OffHeldObject == ingredient)
                            {
                                Executor.OffHeldObject = null;  // Remove from off hand
                            }
                            else if (Executor.Inventory.Contains(ingredient))
                            {
                                Executor.Inventory.Remove(ingredient);  // Remove from inventory
                            }

                            // Create the brewed drink object inside the container
                            Object brewedDrink = new Object(null, "drink", new EntityList<Material> { GameWorld.Coffee }, Executor);
                            if (Subjects[0].Metadata == "tea")
                            {
                                brewedDrink.Materials[0] = GameWorld.Tea;  // Change to tea if that's what we're brewing
                            }

                            container.ContainedObjects.Add(brewedDrink);


                            Game1.SFX.Add(Game1.Brewing);
                            MakeObservation(Loc.S("command_processor.you_brew_and_pour_it_into", ("metadata", Subjects[0].Metadata), ("type", container.Type)), Color.Green, new EntityList<Entity>() { brewedDrink, container });
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_need_a_container_to_brew"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_need_the_right_ingredients_to", ("metadata", Subjects[0].Metadata)), Color.Yellow, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "hug")
            {
                Executor.CooldownCycles += (int)(Math.Round(30 / Executor.Speed));

                if (Subjects[0] is Architect Interactee)
                {
                    // Check if they are in the same room or block
                    if (Executor.Room == Interactee.Room || Executor.Block == Interactee.Block)
                    {
                        if(Interactee.CombatCycles > 0)
                        {
                            MakeObservation(Loc.S("command_processor.you_try_to_embrace_but_seems", ("interactee", Interactee.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Interactee });
                        }
                        else if (Interactee == Executor)
                        {
                            MakeObservation(Loc.S("command_processor.prideful_little_bastard"), Color.Orange, new EntityList<Entity>() { Interactee });
                        }
                        else
                        {
                            if (Interactee.GetOpinion(Executor.ArchitectILookLike) > 20)
                            {
                                Interactee.ChangeOpinion(Executor, 3, "pleased");
                                MakeObservation(Loc.S("command_processor.you_hug_they_seem_to_appreciate", ("interactee", Interactee.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Interactee });
                            }
                            else
                            {
                                Interactee.ChangeOpinion(Executor, -1, "dismayed");
                                MakeObservation(Loc.S("command_processor.you_hug_they_look_confused", ("interactee", Interactee.ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { Interactee });
                            }
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_are_too_far_away_to", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_hug_the_it_does_not", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                }
            }
            else if (CommandID == "shapeshift")
            {
                if(Executor.Invocations.Contains("transformation"))
                {
                    if (ArchitectsToUse.Contains(Subjects[0]))
                    {
                        MakeObservation(Loc.S("command_processor.you_quietly_transmorph_into", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                        Executor.ArchitectILookLike = (Architect)(Subjects[0]);

                        Executor.Animate("shapeshift");

                        Executor.ImportantThisLoad = true;
                        ((Architect)(Subjects[0])).ImportantThisLoad = true;
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.thats_either_not_an_architect_or"), Color.Yellow, new EntityList<Entity>());

                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "tickle")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                if (Subjects[0] is Architect Interactee)
                {
                    if(Interactee == Executor)
                    {
                        MakeObservation(Loc.S("command_processor.you_tickle_yourself_it_just_isn"), Color.Orange, new EntityList<Entity>() { Interactee });
                    }
                    else if (Interactee.CombatCycles > 0)
                    {
                        MakeObservation(Loc.S("command_processor.this_is_a_strange_combat_technique"), Color.Orange, new EntityList<Entity>() { Interactee });
                        Executor.DestabilizedCycles += 10;
                        Interactee.DestabilizedCycles += 10;
                    }
                    else
                    {
                        // Check if they are in the same room or block
                        if (Executor.Room == Interactee.Room || Executor.Block == Interactee.Block)
                        {
                            if (Executor.Sex != Interactee.Sex)
                            {
                                if (Interactee.GetOpinion(Executor.ArchitectILookLike) > 15)
                                {
                                    Interactee.ChangeOpinion(Executor, 2, "pleased");
                                    MakeObservation(Loc.S("command_processor.you_tickle_they_giggle_and_seem", ("interactee", Interactee.Name)), Color.Green, new EntityList<Entity>() { Interactee });
                                }
                                else
                                {
                                    Interactee.ChangeOpinion(Executor.ArchitectILookLike, -3, "dismayed");
                                    MakeObservation(Loc.S("command_processor.you_tickle_they_seem_uncomfortable_and", ("interactee", Interactee.Name)), Color.Orange, new EntityList<Entity>() { Interactee });
                                }
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_tickle_they_look_at_you", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_are_too_far_away_to_2", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_tickle_the_it_does_not", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                }
            }
            else if (CommandID == "hold_hand")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                if(Executor.MainHeldObject != null && Executor.OffHeldObject != null)
                {
                    MakeObservation(Loc.S("command_processor.your_interacting_appendages_are_too_full"), Color.Green, new EntityList<Entity>() { });
                }
                else if (Subjects[0] is Architect Interactee)
                {
                    if(Executor == Interactee)
                    {
                        MakeObservation(Loc.S("command_processor.you_hold_your_hands_in_front"), Color.Green, new EntityList<Entity>() { Interactee });
                    }
                    
                    // Check if they are in the same room or block
                    else if (Executor.Room == Interactee.Room || Executor.Block == Interactee.Block)
                    {
                        if(Interactee.CombatCycles > 0)
                        {
                            MakeObservation(Loc.S("command_processor.seems_a_bit_preoccupied", ("interactee", Interactee.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Interactee });

                        }
                        else if (Executor.Sex != Interactee.Sex)
                        {
                            if (Interactee.GetOpinion(Executor.ArchitectILookLike) > 30)
                            {
                                Interactee.ChangeOpinion(Executor, 5, "pleased");
                                MakeObservation(Loc.S("command_processor.you_hold_hands_with_they_warmly", ("interactee", Interactee.Name)), Color.Green, new EntityList<Entity>() { Interactee });
                            }
                            else
                            {
                                Interactee.ChangeOpinion(Executor, -5, "dismayed");
                                MakeObservation(Loc.S("command_processor.you_hold_hands_with_they_look", ("interactee", Interactee.Name)), Color.Orange, new EntityList<Entity>() { Interactee });
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_hold_hands_with_they_don", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_are_too_far_away_to_3", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_try_to_hold_the_hand", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                }
            }
            else if (CommandID == "shove")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                // Check if the target is an Architect
                if (Subjects[0] is Architect Interactee)
                {
                    if(Interactee == Executor)
                    {
                        MakeObservation(Loc.S("command_processor.you_cannot_do_this_until_you"), Color.Yellow, new EntityList<Entity>() { });
                    }
                    else
                    {
                        // Check if they are in the same room or block
                        if ((Executor.Room == Interactee.Room || Executor.Block == Interactee.Block) && Executor.GetDistance(Interactee) <= 1)
                        {
                            // playtest 11-29
                            Executor.Energy -= 4;
                            int shoveChance = Math.Clamp(55 + 8 * (Executor.Strength - Interactee.Strength), 20, 90);
                            Interactee.ChangeOpinion(Executor, -30, "shock");
                            if (Game1.GameWorld.rnd.Next(100) < shoveChance)
                            {
                                MakeObservation(Loc.S("command_processor.you_shove_forcefully", ("interactee", Interactee.Name)), Color.Orange, new EntityList<Entity>() { Interactee });
                                Executor.ModifyDistance(Interactee, Executor.Strength >= 6 ? 3 : 2);
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.shove_holds_ground", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                            }
                            
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_are_too_far_away_to_4", ("interactee", Interactee.Name)), Color.Yellow, new EntityList<Entity>() { Interactee });
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_t_shove_the", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                }
            }
            else if (CommandID == "carry")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));

                // Check if the Executor has free hands
                if (Executor.MainHeldObject != null || Executor.OffHeldObject != null)
                {
                    MakeObservation(Loc.S("command_processor.your_hands_are_full_you_need"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    // Check if the subject is close enough to the Executor
                    Entity subject = Subjects[0];
                    if (Executor.GetDistance(subject) > 2)
                    {
                        MakeObservation(Loc.S("command_processor.you_are_too_far_away_to_5", ("subject", subject.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());
                    }
                    else if (Subjects[0] == Executor)
                    {
                        MakeObservation(Loc.S("command_processor.you_can_t_carry_yourself"), Color.Yellow, new EntityList<Entity>());
                    }
                    else
                    {
                        // Check if the object is already in the Executor's inventory or hands
                        if (Executor.Inventory.Contains(subject) || subject == Executor.MainHeldObject || subject == Executor.OffHeldObject)
                        {
                            MakeObservation(Loc.S("command_processor.that_is_already_in_your_inventory"), Color.Yellow, new EntityList<Entity>());
                        }
                        else
                        {
                            // If the subject is an object, check weight capacity
                            if (subject is Object obj)
                            {
                                double maxCarryWeight = 7000 + (Executor.Strength * 1000);
                                if (obj.Weight > maxCarryWeight)
                                {
                                    MakeObservation(Loc.S("command_processor.the_is_too_heavy_for_you", ("obj", obj.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                                }
                                else
                                {
                                    Executor.IDidSomethingBadSoScanForShockMines();
                                    // Remove the object from its current location (room or block)
                                    if (Executor.Room != null)
                                    {
                                        Executor.Room.ObjectsToRemove.Add(obj);
                                    }
                                    else
                                    {
                                        Executor.Block.ObjectsToRemove.Add(obj);
                                    }

                                    // Carry the object
                                    Executor.CarryingEntity = obj;

                                    // Incur market debt if in a market
                                    if (Executor.Structure != null && Executor.Structure.KeepsBook)
                                    {
                                        Executor.Structure.AddMarketDebt(Executor, -(obj.Value()));
                                    }

                                    MakeObservation(Loc.S("command_processor.you_pick_up_and_carry_the", ("obj", obj.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { obj });
                                }
                            }
                            // If the subject is an Architect, check size difference
                            else if (subject is Architect targetArchitect)
                            {
                                int sizeDifference = Game1.SizeDifference(targetArchitect.Race.Size, Executor.Race.Size);
                                if (sizeDifference > 1)
                                {
                                    MakeObservation(Loc.S("command_processor.is_too_large_for_you_to", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                                }
                                else if (targetArchitect.IsAlive && targetArchitect.UnconsciousCycles == 0)
                                {
                                    MakeObservation(Loc.S("command_processor.resists_whatever_the_hell_they_think", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Orange, new EntityList<Entity>());
                                    targetArchitect.ChangeOpinion(Executor, -15, "shock");
                                }
                                else
                                {
                                    // Remove the architect from its current location
                                    if (targetArchitect.Room != null)
                                    {
                                        targetArchitect.Room.ArchitectsToRemove.Add(targetArchitect);
                                    }
                                    else
                                    {
                                        targetArchitect.Block.ArchitectsToRemove.Add(targetArchitect);
                                    }

                                    // Carry the architect
                                    Executor.CarryingEntity = targetArchitect;
                                    MakeObservation(Loc.S("command_processor.you_pick_up_and_carry", ("target_architect", targetArchitect.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { targetArchitect });
                                }
                            }
                        }
                    }
                }
            }
            else if (CommandID == "disarm_traps")
            {
                Executor.CooldownCycles += (int)(Math.Round(50 / Executor.Speed)); // Adjust the X to a reasonable value like 50

                // Get the relevant object list and architect list
                EntityList<Object> ObjList = Executor.Room != null ? Executor.Room.Objects : Executor.Block.Objects;
                EntityList<Object> ObjectsToRemove = Executor.Room != null ? Executor.Room.ObjectsToRemove : Executor.Block.ObjectsToRemove;
                EntityList<Object> ObjectsToAdd = Executor.Room != null ? Executor.Room.ObjectsToAdd : Executor.Block.ObjectsToAdd;

                // every kind of trap here (Traps.cs); a rope trap gives its rope back
                int disarmed = Traps.DisarmAll(Executor, ObjList, ObjectsToRemove, ObjectsToAdd);
                Object trapToDisarm = null;
                if (disarmed > 0)
                {
                    MakeObservation((disarmed == 1 ? Loc.S("command_processor.you_carefully_disarm_a_trap") : Loc.S("command_processor.you_carefully_disarm_traps", ("disarmed", disarmed))), Color.Green, new EntityList<Entity>());
                }
                else if (trapToDisarm != null)
                {
                    // Queue the trap for removal
                    ObjectsToRemove.Add(trapToDisarm);

                    // Create the new object (rope) to be added later
                    Object newRope = new Object(null, "bunch", new EntityList<Material>() { trapToDisarm.Materials[0] }, Executor);

                    if (Executor.Room != null)
                    {
                        newRope.Room = Executor.Room;
                        newRope.Block = Executor.Room.Structure.Block;
                    }
                    else
                    {
                        newRope.Block = Executor.Block;
                    }

                    // Queue the new rope for addition
                    ObjectsToAdd.Add(newRope);

                    // Observation about successful disarming
                    MakeObservation(Loc.S("command_processor.you_carefully_disarm_a_trap_and"), Color.Green, new EntityList<Entity>() { newRope });
                }
                else
                {
                    // Observation about no traps present
                    MakeObservation(Loc.S("command_processor.there_are_no_traps_to_disarm"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "knock")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));

                EntityList<Architect> responseArchitects = new EntityList<Architect>();
                bool validKnock = false;

                // Determine if the player is knocking on a structure, door, or exit door
                if (Subjects[0] is Structure structure && Executor.Block.Structures.Contains(structure) && Executor.Room == null)
                {
                    // Knocking on a structure
                    responseArchitects = structure.Rooms[0].Architects;
                    validKnock = true;
                }
                else if (Subjects[0] is Door door && Executor.Room != null && Executor.Room.Objects.Contains(door))
                {
                    // Knocking on a door (not an exit door)
                    responseArchitects = door.DestinationRoom.Architects;
                    validKnock = true;
                }
                else if (Subjects[0] is Object obj && obj.Type == "exit door" && Executor.Room != null && Executor.Room == Executor.Structure.Rooms[0])
                {
                    // Knocking on an exit door
                    responseArchitects = Executor.Room.Structure.Block.Architects;
                    validKnock = true;
                }

                // Ensure the knock is valid
                if (!validKnock)
                {
                    MakeObservation(Loc.S("command_processor.you_knock_expectedly_there_is_no"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    Structure targetStructure = (Subjects[0] is Structure) ? (Structure)Subjects[0] : Executor.Structure;
                    bool isNonResponsiveStructure = false;

                    if (targetStructure != null)
                    {
                        string structureType = targetStructure.Type.ToLower();
                        isNonResponsiveStructure = structureType == "bastion" || structureType == "commune" || structureType == "core" ||
                                                    structureType == "fort" || structureType == "fortress" || structureType == "heart" ||
                                                    structureType == "keep" || structureType == "monastery" || structureType == "monument" ||
                                                    structureType == "hoard" || structureType == "outpost" || structureType == "sanctum" ||
                                                    structureType == "scaffold" || structureType == "scum" || structureType == "spire" ||
                                                    structureType == "stronghold";
                    }

                    if (isNonResponsiveStructure)
                    {
                        MakeObservation(Loc.S("command_processor.your_knock_echoes_with_no_response"), Color.Gray, new EntityList<Entity>());
                    }
                    else if (responseArchitects.Count() > 0)
                    {
                        int responseIndex = Game1.GameWorld.rnd.Next(9); // Adjusted range to include all cases

                        switch (responseIndex)
                        {
                            case 0:
                                MakeObservation(Loc.S("command_processor.you_hear_a_voice_come_in"), Color.Green, new EntityList<Entity>());
                                break;
                            case 1:
                                MakeObservation(Loc.S("command_processor.you_hear_a_voice_no_we"), Color.Green, new EntityList<Entity>());
                                break;
                            case 2:
                                MakeObservation(Loc.S("command_processor.there_is_some_rustling_behind_the"), Color.Yellow, new EntityList<Entity>());
                                break;
                            case 3:
                                MakeObservation(Loc.S("command_processor.the_door_creaks_open_slightly_but"), Color.Gray, new EntityList<Entity>());
                                break;
                            case 4:
                                MakeObservation(Loc.S("command_processor.a_muffled_voice_responds_who_s"), Color.Green, new EntityList<Entity>());
                                break;
                            case 5:
                                MakeObservation(Loc.S("command_processor.you_hear_an_irritated_voice_say"), Color.Orange, new EntityList<Entity>());
                                break;
                            case 6:
                                MakeObservation(Loc.S("command_processor.a_voice_from_inside_calls_just"), Color.Green, new EntityList<Entity>());
                                break;
                            case 7:
                                MakeObservation(Loc.S("command_processor.you_hear_footsteps_approaching_then_silence"), Color.Yellow, new EntityList<Entity>());
                                break;
                            case 8:
                                MakeObservation(Loc.S("command_processor.a_voice_yells_not_now_come"), Color.OrangeRed, new EntityList<Entity>());
                                break;
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.your_knock_goes_unanswered"), Color.Gray, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "stretch")
            {
                Executor.CooldownCycles += (int)(Math.Round(50 / Executor.Speed));
                Executor.DestabilizedCycles = 0;

                MakeObservation(Loc.S("command_processor.stretches_stabilizing_themselves", ("executor", Executor.Name)), Color.Green, new EntityList<Entity>());
            }
            else if (CommandID == "polish")
            {
                Executor.CooldownCycles += (int)(Math.Round(50 / Executor.Speed));

                if (Subjects[0] is Object objToPolish)
                {
                    objToPolish.Polished = true;
                    MakeObservation(Loc.S("command_processor.you_carefully_polish_the_making_it", ("obj_to_polish", objToPolish.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { objToPolish });
                    Game1.SFX.Add(Game1.Clean);
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_polish_objects"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "clean")
            {
                Executor.CooldownCycles += (int)(Math.Round(50 / Executor.Speed));

                if (Subjects[0] is Object objToClean)
                {
                    objToClean.Cleaned = true;
                    Game1.SFX.Add(Game1.Clean);
                    MakeObservation(Loc.S("command_processor.you_clean_the_making_it_spotless", ("obj_to_clean", objToClean.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { objToClean });
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_can_only_clean_objects"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "bind")
            {
                Executor.CooldownCycles += (int)(Math.Round(50 / Executor.Speed));

                // Bind the two objects the player picked
                Object firstObject = Subjects != null && Subjects.Count > 0 ? Subjects[0] as Object : null;
                Object secondObject = Subjects != null && Subjects.Count > 1 ? Subjects[1] as Object : null;

                if (firstObject == null)
                {
                    firstObject = Executor.MainHeldObject ?? Executor.OffHeldObject ?? Executor.Inventory.FirstOrDefault();
                }

                if (secondObject == null || secondObject == firstObject)
                {
                    secondObject = new[] { Executor.MainHeldObject, Executor.OffHeldObject }.FirstOrDefault(o => o != null && o != firstObject)
                        ?? Executor.Inventory.FirstOrDefault(obj => obj != firstObject);
                }

                // Only bind things the binder is actually carrying.
                bool Carried(Object o) => o != null && (o == Executor.MainHeldObject || o == Executor.OffHeldObject || Executor.Inventory.Contains(o));
                if (!Carried(firstObject) || !Carried(secondObject) || firstObject == secondObject)
                {
                    firstObject = null;
                    secondObject = null;
                }

                if (firstObject != null && secondObject != null)
                {
                    // Remove the objects from the player's main hand, offhand, or inventory
                    if (Executor.MainHeldObject == firstObject)
                    {
                        Executor.MainHeldObject = null;
                    }
                    else if (Executor.OffHeldObject == firstObject)
                    {
                        Executor.OffHeldObject = null;
                    }
                    else
                    {
                        Executor.Inventory.Remove(firstObject);
                    }

                    if (Executor.MainHeldObject == secondObject)
                    {
                        Executor.MainHeldObject = null;
                    }
                    else if (Executor.OffHeldObject == secondObject)
                    {
                        Executor.OffHeldObject = null;
                    }
                    else
                    {
                        Executor.Inventory.Remove(secondObject);
                    }

                    // Create the MultiObject from the two objects
                    EntityList<Object> boundObjects = new EntityList<Object> { firstObject, secondObject };
                    MultiObject combinedObject = new MultiObject(Executor, boundObjects);

                    // Add the new MultiObject to the player's inventory
                    Executor.Inventory.Add(combinedObject);

                    // Provide feedback to the player
                    MakeObservation(Loc.S("command_processor.you_bind_and_together_into_a", ("first_object", firstObject.ReferredToNames[0]), ("second_object", secondObject.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { combinedObject });
                }
                else
                {
                    // Inform the player that they need two objects to bind
                    MakeObservation(Loc.S("command_processor.you_need_two_different_objects_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "tame_creature")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                if (Subjects[0] is Architect && ((((Architect)(Subjects[0])).Room == Executor.Room) && (((Architect)(Subjects[0])).Block == Executor.Block)))
                {
                    MakeObservation(Loc.S("command_processor.wild_one_join_the_ranks_of", ("executor", Executor.Name)), Color.Green, new EntityList<Entity>() { Executor });
                    Game1.SFX.Add(Game1.TalkSounds[Executor.VoiceType]);
                    Executor.Animate("tamecreaturecast");

                    if (!GameWorld.HumanoidRaces.Contains(((Architect)Subjects[0]).Race) && !GameWorld.ExtraRaces.Contains(((Architect)Subjects[0]).Race) && !GameWorld.ConstructRaces.Contains(((Architect)Subjects[0]).Race) && !GameWorld.ColossalTypes.Contains(((Architect)Subjects[0]).Race))
                    {
                        int ExistingAnimals = 0;
                        bool tamerInParty = GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor);
                        foreach (Architect A in tamerInParty ? GameWorld.GamePlayerAssociation.ActiveParty.Architects : new EntityList<Architect>(Game1.LoadedArchitects.Where(x => x != null && x.IsAlive && x.SummonerId == Executor.ID)))
                        {
                            if (!GameWorld.HumanoidRaces.Contains(A.Race) && !GameWorld.ExtraRaces.Contains(A.Race))
                            {
                                ExistingAnimals++;
                            }
                        }


                        if (Subjects[0] is Architect a && a.Race.Name == "debtshiba")
                        {
                            Executor.AnnounceToParty(Loc.S("command_processor.one_does_not_simply_tame_a"), Color.Red, new EntityList<Entity>());
                            Executor.AnnounceToParty(Loc.S("command_processor.you_know_not_the_power_you"), Color.Red, new EntityList<Entity>());

                            a.Animate("anger");
                        }
                        else if (Executor.PathOfLifeLevel >= 6 && ExistingAnimals < Executor.PathOfLifeLevel)
                        {
                            MakeObservation(Loc.S("command_processor.happy_shibesque_noises_2", ("subjects", ((Architect)Subjects[0]).ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            Game1.SFX.Add(Game1.Augment);

                            Executor.TryComment("uselife", 95);
                            // the tamer's side
                            if (tamerInParty)
                            {
                                GameWorld.GamePlayerAssociation.ActiveParty.Architects.Add(((Architect)Subjects[0]));
                                MultiplayerGame.Adopt((Architect)Subjects[0], Executor);
                            }
                            else
                            {
                                EnemyAI.JoinSide(Executor, (Architect)Subjects[0]);
                            }

                            ((Architect)Subjects[0]).SetOpinion(Executor, 0, "none");

                            ((Architect)Subjects[0]).Animate("tamecreaturehitPOSITIVE");
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.sad_shibesque_noises", ("subjects", ((Architect)Subjects[0]).Name)), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                            Game1.SFX.Add(Game1.Augment);

                            ((Architect)Subjects[0]).Animate("tamecreaturehitNEGATIVE");
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.thinks_to_self_something_is_wrong", ("subjects", ((Architect)Subjects[0]).ReferredToNames[0])), Color.Orange, new EntityList<Entity>() { Subjects[0] });

                        ((Architect)Subjects[0]).Animate("inquiry");

                        ((Architect)Subjects[0]).ChangeOpinion(Executor, -20, "shock");
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_couldn_t_find_anything_like_2"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "starstrike")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 12 - Executor.PathOfStarsLevel);

                Executor.RuinInvisibility();

                if (Subjects[0] is Architect targetArchitect && (targetArchitect.Room == Executor.Room && targetArchitect.Block == Executor.Block))
                {
                    MakeObservation(Loc.S("command_processor.you_flick_your_wrist"), Color.Green, new EntityList<Entity>());
                    int StarCount = 0;

                    if (Executor.PathOfStarsLevel >= 6)
                    {
                        StarCount = Game1.GameWorld.rnd.Next(2, 4);
                        MakeObservation(Loc.S("command_processor.stars_fly_from_your_hands"), Color.Goldenrod, new EntityList<Entity>());
                        Game1.SFX.Add(Game1.StarStrike);
                        Executor.Animate("starstrikecast");
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.but_nothing_happens"), Color.Yellow, new EntityList<Entity>());
                    }

                    Executor.TryComment("usestars", 10);

                    for (int i = 0; i < StarCount; i++)
                    {
                        Object o = new Object(null, "star", new EntityList<Material>() { GameWorld.Energy }, Executor);
                        o.Thrower = Executor;
                        o.AirborneTarget = Subjects[0];

                        if (targetArchitect.Room != null)
                        {
                            targetArchitect.Room.Objects.Add(o);
                        }
                        else
                        {
                            targetArchitect.Block.Objects.Add(o);
                        }
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_couldn_t_find_an_architect"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "flamestrike")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 15 - Executor.PathOfHeatLevel);
                Executor.RuinInvisibility();

                if (Subjects[0] is Architect targetArchitect && ArchitectsToUse.Contains(Subjects[0]))
                {
                    MakeObservation(Loc.S("command_processor.you_wave"), Color.Green, new EntityList<Entity>());

                    if (Executor.PathOfHeatLevel >= 2)
                    {
                        MakeObservation(Loc.S("command_processor.a_large_flame_emnates_from_your"), Color.Goldenrod, new EntityList<Entity>());
                        Game1.SFX.Add(Game1.FlameStrike);
                        Object o = new Object(null, "wave", new EntityList<Material>() { GameWorld.Flame }, Executor);
                        o.AirborneTarget = Subjects[0];
                        o.AirborneCyclesToHitTarget = 15;

                        Executor.Animate("flamestrikecast");
                        Executor.TryComment("useheat", 20);
                        o.Thrower = Executor;
                        (targetArchitect.Room != null ? targetArchitect.Room.Objects : targetArchitect.Block.Objects).Add(o);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.but_nothing_happens"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_couldn_t_find_an_architect"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "heat_object")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= 10 - Executor.PathOfHeatLevel;

                if (Executor.PathOfHeatLevel >= 4)
                {
                    var targetObject = Subjects[0];

                    if (Executor.OffHeldObject == targetObject || Executor.MainHeldObject == targetObject)
                    {
                        MakeObservation(Loc.S("command_processor.you_focus"), Color.Green, new EntityList<Entity>());
                        ((Object)targetObject).HeatInCelsius += 50;
                        Game1.SFX.Add(Game1.FlameStrike);
                        MakeObservation(Loc.S("command_processor.the_in_your_hand_heats_up", ("target_object", targetObject.ReferredToNames[0])), Color.Goldenrod, new EntityList<Entity>() { targetObject });

                        Executor.Animate("heatobjectcast");
                        Executor.TryComment("useheat", 50);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.but_you_re_not_holding_the"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.but_your_control_over_heat_is"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "starsmite")
            {
                Executor.RuinInvisibility();

                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 25 - Executor.PathOfStarsLevel);

                Executor.TryComment("usestars", 10);

                if (Subjects[0] is Architect targetArchitect && (targetArchitect.Room == Executor.Room && targetArchitect.Block == Executor.Block))
                {
                    MakeObservation(Loc.S("command_processor.you_point_and_wave"), Color.Green, new EntityList<Entity>());

                    if (Executor.PathOfStarsLevel >= 8 && PathVoid.TryEat(targetArchitect, "ability", "starsmite", Executor, null))
                    {
                        Game1.SFX.Add(Game1.StarSmite);   // (swallowed by their void: PathVoid announces it)
                    }
                    else if (Executor.PathOfStarsLevel >= 8)
                    {
                        MakeObservation(Loc.S("command_processor.a_swirling_vortex_appears_and_a", ("subjects", Subjects[0].ReferredToNames[0])), Color.Goldenrod, new EntityList<Entity>() { Subjects[0] });
                        Game1.SFX.Add(Game1.StarSmite);

                        Executor.Animate("starsmitecast");
                        targetArchitect.Animate("starsmitehit");

                        // three random body parts (it used to hit every body part at once: 15-20 hits in one cast)
                        var smitten = targetArchitect.BodyParts.Where(bp => bp != null && bp.Integrity > 0).OrderBy(bp => bp.ID).ToList();
                        for (int hit = 0; hit < 3 && smitten.Count > 0; hit++)
                        {
                            var bp = smitten[Game1.GameWorld.rnd.Next(smitten.Count)];
                            smitten.Remove(bp);
                            bp.Integrity -= Game1.GameWorld.rnd.Next(10, 15 + Executor.PathOfStarsLevel);
                        }
                        targetArchitect.Bleeding += Game1.GameWorld.rnd.Next(2, 2 + Executor.PathOfStarsLevel);
                        targetArchitect.Energy -= Game1.GameWorld.rnd.Next(4, 8 + Executor.PathOfStarsLevel);

                        targetArchitect.ChangeOpinion(Executor, -1900, "shock");
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.but_nothing_happens"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else if (Subjects[0] is Object targetObject && (targetObject.Room == Executor.Room && targetObject.Block == Executor.Block))
                {
                    MakeObservation(Loc.S("command_processor.you_point_and_focus_your_cosmic"), Color.Green, new EntityList<Entity>());

                    if (Executor.PathOfStarsLevel >= 8)
                    {
                        MakeObservation(Loc.S("command_processor.a_swirling_vortex_appears_and_a_2"), Color.Goldenrod, new EntityList<Entity>() { Subjects[0] });
                        Game1.SFX.Add(Game1.StarSmite);

                        targetObject.Integrity -= 3 * Game1.GameWorld.rnd.Next(10, 15 + Executor.PathOfStarsLevel);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.but_nothing_happens"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_couldn_t_find_a_valid"), Color.Yellow, new EntityList<Entity>());
                }
            }
            // path rework P3 (PathCommon.cs): each gates by level and spends through PathCosts.Spend
            else if (CommandID == "mark_time")
            {
                if (PathTime.Mark(Executor))
                {
                    Executor.TryComment("usetime", 50);
                }
            }
            else if (CommandID == "rewind")
            {
                if (PathTime.Rewind(Executor))
                {
                    Executor.TryComment("usetime", 75);
                }
            }
            else if (CommandID == "stall")
            {
                if (PathTime.Stall(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("usetime", 50);
                }
            }
            else if (CommandID == "stop_time")
            {
                if (PathTime.Stop(Executor))
                {
                    Executor.TryComment("usetime", 75);
                }
            }
            else if (CommandID == "thunderstrike")
            {
                if (PathStorms.Thunderstrike(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("usestorms", 30);
                }
            }
            else if (CommandID == "channel_storm")
            {
                if (PathStorms.Channel(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("usestorms", 30);
                }
            }
            else if (CommandID == "stormform")
            {
                if (PathStorms.Stormform(Executor))
                {
                    Executor.TryComment("usestorms", 50);
                }
            }
            else if (CommandID == "soulburn")
            {
                if (PathSoul.Soulburn(Executor))
                {
                    Executor.TryComment("usesoul", 50);
                }
            }
            else if (CommandID == "phylactery")
            {
                if (PathSoul.Bind(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("usesoul", 75);
                }
            }
            // path rework P2 (PathEthereality.cs)
            else if (CommandID == "phase")
            {
                if (PathEthereality.Phase(Executor))
                {
                    Executor.TryComment("useethereality", 30);
                }
            }
            else if (CommandID == "veil")
            {
                if (PathEthereality.Veil(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("useethereality", 50);
                }
            }
            else if (CommandID == "accept_veil")
            {
                PathEthereality.AnswerVeil(Executor, true);
            }
            else if (CommandID == "decline_veil")
            {
                PathEthereality.AnswerVeil(Executor, false);
            }
            else if (CommandID == "unveil")
            {
                if (PathEthereality.Unveil(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("useethereality", 30);
                }
            }
            else if (CommandID == "crossing")
            {
                if (PathEthereality.Crossing(Executor))
                {
                    Executor.TryComment("useethereality", 50);
                }
            }
            // path rework P5 (PathVoid.cs)
            else if (CommandID == "open_void")
            {
                if (PathVoid.Open(Executor))
                {
                    Executor.TryComment("usevoid", 50);
                }
            }
            else if (CommandID == "put_in_void")
            {
                if (PathVoid.Put(Executor, Subjects))
                {
                    Executor.TryComment("usevoid", 10);
                }
            }
            else if (CommandID == "take_from_void")
            {
                if (PathVoid.Take(Executor, Subjects))
                {
                    Executor.TryComment("usevoid", 10);
                }
            }
            else if (CommandID == "eject")
            {
                if (PathVoid.Eject(Executor, Subjects))
                {
                    Executor.TryComment("usevoid", 30);
                }
            }
            else if (CommandID == "devour")
            {
                if (PathVoid.Devour(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("usevoid", 75);
                }
            }
            else if (CommandID == "disgorge")
            {
                if (PathVoid.Disgorge(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("usevoid", 30);
                }
            }
            else if (CommandID == "enter_void")
            {
                if (PathVoid.EnterVoid(Executor))
                {
                    Executor.TryComment("usevoid", 30);
                }
            }
            // path rework P4 (PathIllusions.cs): Illusions, Soul LVL 6 project
            else if (CommandID == "mirror")
            {
                if (PathIllusions.Mirror(Executor))
                {
                    Executor.TryComment("useillusions", 50);
                }
            }
            else if (CommandID == "phantasm")
            {
                if (PathIllusions.Phantasm(Executor))
                {
                    Executor.TryComment("useillusions", 50);
                }
            }
            else if (CommandID == "project_soul")
            {
                if (PathIllusions.Project(Executor))
                {
                    Executor.TryComment("usesoul", 75);
                }
            }
            else if (CommandID == "return_to_body")
            {
                PathIllusions.Return(Executor);
            }
            // path rework P6 (PathForge.cs, ReforgeScreen.cs)
            else if (CommandID == "temper")
            {
                if (PathForge.Temper(Executor, Subjects.FirstOrDefault()))
                {
                    Executor.TryComment("useforge", 50);
                }
            }
            else if (CommandID == "reforge")
            {
                if (PathForge.Reforge(Executor))
                {
                    Executor.TryComment("useforge", 30);
                }
            }
            else if (CommandID == "conjure_spark")
            {
                Executor.Sparks.RemoveMissing();   // sparks left in a district that unloaded are gone
                Executor.CooldownCycles += (int)(Math.Round(5 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 5 - Executor.PathOfLightLevel);
                if (Executor.PathOfLightLevel >= 1)
                {
                    MakeObservation(Loc.S("command_processor.you_hold_your_hand_out_collecting"), Color.Green, new EntityList<Entity>());
                    MakeObservation(Loc.S("command_processor.a_radiant_spark_appears"), Color.Green, new EntityList<Entity>());

                    Executor.Animate("conjuresparkcast");

                    Object Spark = new Object(null, "spark", new EntityList<Material>() { GameWorld.Energy }, Executor);
                    Executor.Sparks.Add(Spark);

                    if (Executor.Room != null)
                    {
                        Executor.Room.Objects.Add(Spark);
                        Game1.SFX.Add(Game1.ConjureSpark);
                        Spark.Room = Executor.Room;
                    }
                    else
                    {
                        Executor.Block.Objects.Add(Spark);
                        Game1.SFX.Add(Game1.ConjureSpark);
                        Spark.Block = Executor.Block;
                    }

                    if (Executor.Sparks.Count() > Executor.PathOfLightLevel)
                    {
                        if (Executor.Sparks[0].Room != null)
                        {
                            Executor.Sparks[0].Room.Objects.Remove(Executor.Sparks[0]);
                            Executor.Sparks.RemoveAt(0);
                        }
                        else if (Executor.Sparks[0].Block != null)
                        {
                            Executor.Sparks[0].Block.Objects.Remove(Executor.Sparks[0]);
                            Executor.Sparks.RemoveAt(0);
                        }
                        else
                        {
                            foreach(Architect a in Game1.LoadedArchitects)
                            {
                                if(a.MainHeldObject == Executor.Sparks[0])
                                {
                                    a.MainHeldObject = null;
                                }
                                else if (a.OffHeldObject == Executor.Sparks[0])
                                {
                                    a.OffHeldObject = null;
                                }
                                else if (a.Inventory.Contains(Executor.Sparks[0]))
                                {
                                    a.Inventory.Remove(Executor.Sparks[0]);

                                }
                                else if (a.ShadowStorage.Contains(Executor.Sparks[0]))
                                {
                                    a.ShadowStorage.Remove(Executor.Sparks[0]);
                                }
                            }
                        }

                        MakeObservation(Loc.S("command_processor.you_feel_a_loss_of_connection"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "evoke_strike")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfLightLevel);   // (was the Stars level: a Light ability)
                Object FoundSpark = null;
                Executor.RuinInvisibility();

                if (Executor.PathOfLightLevel >= 4)
                {
                    Executor.Animate("evoke");

                    foreach (Object o in Executor.Sparks)
                    {
                        if ((Executor.Room != null && o.Room == Executor.Room) || (Executor.Block != null && o.Block == Executor.Block && o.Room == null))
                        {
                            FoundSpark = o;
                            break;
                        }
                    }

                    if (FoundSpark != null)
                    {
                        EntityList<Object> objectsInArea = FoundSpark.Room != null ? FoundSpark.Room.Objects : FoundSpark.Block.Objects;
                        EntityList<Architect> architectsInArea = FoundSpark.Room != null ? FoundSpark.Room.Architects : FoundSpark.Block.Architects;

                        MakeObservation(Loc.S("command_processor.you_evoke_your_spark"), Color.White, new EntityList<Entity>());
                        Game1.SFX.Add(Game1.EvokeSpark);

                        if (Subjects[0] is Architect voidTarget && architectsInArea.Contains(voidTarget) && PathVoid.TryEat(voidTarget, "ability", "evoke_strike", Executor, null))
                        {
                            // swallowed by their void (PathVoid announces it); the spark is spent all the same
                        }
                        else if (Subjects[0] is Architect architectTarget && architectsInArea.Contains(architectTarget))
                        {
                            Object BP = architectTarget.BodyParts[Game1.GameWorld.rnd.Next(architectTarget.BodyParts.Count())];
                            // a Light ability
                            BP.Integrity -= Game1.GameWorld.rnd.Next(10, Math.Max(11, Executor.PathOfLightLevel * 4));   // (x5 before playtest 11-29)
                            architectTarget.Bleeding += Game1.GameWorld.rnd.Next(4, 5 + Executor.PathOfLightLevel);
                            architectTarget.Pain += Game1.GameWorld.rnd.Next(5, 6 + Executor.PathOfLightLevel);
                            architectTarget.ChangeOpinion(Executor, -100, "shock");
                            MakeObservation(Loc.S("command_processor.a_heavenly_beam_pierces_through_leaving", ("bp", BP.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { BP });
                            Executor.TryComment("uselight", 30);
                        }
                        else if (Subjects[0] is Object objectTarget && objectsInArea.Contains(objectTarget))
                        {
                            objectTarget.Integrity -= Game1.GameWorld.rnd.Next(10, Math.Max(11, Executor.PathOfLightLevel * 5));
                            MakeObservation(Loc.S("command_processor.a_heavenly_beam_pierces_through_leaving_2", ("object_target", objectTarget.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { objectTarget });
                            Executor.TryComment("uselight", 30);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.the_beam_fails_to_target_properly"), Color.Yellow, new EntityList<Entity>());
                        }

                        Executor.Sparks.Remove(FoundSpark);
                        objectsInArea.Remove(FoundSpark);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_couldn_t_find_one_of"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "evoke_blindness")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfLightLevel);   // (was the Stars level: a Light ability)
                Object FoundSpark = null;

                if (Executor.PathOfLightLevel >= 2)
                {
                    Executor.Animate("evoke");

                    foreach (Object o in Executor.Sparks)
                    {
                        if ((Executor.Room != null && o.Room == Executor.Room) || (Executor.Block != null && o.Block == Executor.Block && o.Room == null))
                        {
                            FoundSpark = o;
                            break;
                        }
                    }

                    if (FoundSpark != null)
                    {
                        EntityList<Architect> architectsInArea = FoundSpark.Room != null ? FoundSpark.Room.Architects : FoundSpark.Block.Architects;
                        bool foundArchitects = false;

                        MakeObservation(Loc.S("command_processor.you_evoke_your_spark"), Color.White, new EntityList<Entity>());
                        Game1.SFX.Add(Game1.EvokeSpark);

                        foreach (Architect architect in architectsInArea)
                        {
                            if (PathHostile(Executor, architect))
                            {
                                architect.InflictBlind(100, Loc.En("command_processor.s_radiant_spark", ("executor", Executor.ReferredToNames[0])));
                                architect.ChangeOpinion(Executor, -60, "shock");
                                MakeObservation(Loc.S("command_processor.is_blinded_by_the_radiance", ("architect", architect.ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { architect });
                                foundArchitects = true;
                            }
                        }

                        if (!foundArchitects)
                        {
                            MakeObservation(Loc.S("command_processor.no_one_is_blinded"), Color.Yellow, new EntityList<Entity>());
                        }
                        else
                        {
                            Executor.TryComment("uselight", 30);
                        }

                        Executor.Sparks.Remove(FoundSpark);
                        FoundSpark.Room?.Objects.Remove(FoundSpark);
                        FoundSpark.Block?.Objects.Remove(FoundSpark);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_couldn_t_find_one_of"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "evoke_healing")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Object FoundSpark = null;

                if (Executor.PathOfLightLevel >= 6)
                {
                    Executor.Animate("evoke");

                    foreach (Object o in Executor.Sparks)
                    {
                        if ((Executor.Room != null && o.Room == Executor.Room) || (Executor.Block != null && o.Block == Executor.Block && o.Room == null))
                        {
                            FoundSpark = o;
                            break;
                        }
                    }

                    if (FoundSpark != null)
                    {
                        EntityList<Architect> architectsInArea = FoundSpark.Room != null ? FoundSpark.Room.Architects : FoundSpark.Block.Architects;
                        bool foundArchitects = false;

                        Executor.TryComment("uselight", 30);

                        MakeObservation(Loc.S("command_processor.you_evoke_your_spark"), Color.White, new EntityList<Entity>());
                        Game1.SFX.Add(Game1.EvokeSpark);
                        foreach (Architect architect in architectsInArea)
                        {
                            if (EnemyAI.SameSide(Executor, architect))
                            {
                                if (architect.CombatCycles == 0)
                                {
                                    architect.Energy += 10 + Executor.PathOfLightLevel*2;
                                    MakeObservation(Loc.S("command_processor.is_enveloped_in_brilliance_and_healed", ("architect", architect.Name)), Color.Magenta, new EntityList<Entity>() { architect });
                                }
                                else
                                {
                                    MakeObservation(Loc.S("command_processor.is_too_distracted_for_brilliance", ("architect", architect.Name)), Color.Yellow, new EntityList<Entity>() { architect });
                                }
                                foundArchitects = true;
                            }
                        }

                        if (!foundArchitects)
                        {
                            MakeObservation(Loc.S("command_processor.there_is_no_one_to_heal"), Color.Yellow, new EntityList<Entity>());
                        }

                        Executor.Sparks.Remove(FoundSpark);


                        FoundSpark.Room?.Objects.Remove(FoundSpark);
                        FoundSpark.Block?.Objects.Remove(FoundSpark);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_couldn_t_find_one_of"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "evoke_nexus")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= 30 - Executor.PathOfLightLevel;
                Object FoundSpark = null;

                if (Executor.PathOfLightLevel >= 8) // Assuming the ability requires a certain level to use
                {
                    Executor.Animate("evoke");
                    // Check for spark in the same room or block
                    foreach (Object o in Executor.Sparks)
                    {
                        if ((Executor.Room != null && o.Room == Executor.Room) || (Executor.Block != null && o.Block == Executor.Block && o.Room == null))
                        {
                            FoundSpark = o;
                            break;
                        }
                    }

                    if (FoundSpark != null)
                    {
                        Architect a = new Architect("", Game1.Sexes[Game1.GameWorld.rnd.Next(Game1.Sexes.Count())], Game1.GameWorld.GetRace("photonexus"), 0, "prismancer", new EntityList<Object>(), Executor.Location, Executor.District, Executor.Block, "", 1, true);
                        a.Name = Game1.GameWorld.GenerateUniqueArchitectName(a);
                        EnemyAI.JoinSide(Executor, a);   // the party, or an enemy evoker's fight
                        Game1.LoadedArchitects.Add(a);

                        a.Transient = true;
                        a.PopulateSelf(false);
                        a.TransientDrain = Math.Max(0.05m, a.MaxEnergy / 80m);    // about 8 s, whatever its energy

                        MakeObservation(Loc.S("command_processor.you_evoke_your_spark"), Color.White, new EntityList<Entity>());
                        Game1.SFX.Add(Game1.EvokeSpark);
                        MakeObservation(Loc.S("command_processor.a_photonexus_appears"), Color.Cyan, new EntityList<Entity>());

                        Executor.TryComment("uselight", 30);

                        if (Executor.Room != null)
                        {
                            Executor.Room.Architects.Add(a);
                        }
                        else if (Executor.Block != null)
                        {
                            Executor.Block.Architects.Add(a);
                        }

                        // Consume the spark
                        Executor.Sparks.Remove(FoundSpark);
                        if (FoundSpark.Room != null)
                        {
                            FoundSpark.Room.Objects.Remove(FoundSpark);
                        }
                        else if (FoundSpark.Block != null)
                        {
                            FoundSpark.Block.Objects.Remove(FoundSpark);
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_couldn_t_find_one_of"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "inflame")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= 15 - Executor.PathOfHeatLevel;


                if (Executor.PathOfHeatLevel >= 8)
                {
                    Executor.FireSeconds += 2500;   // (fire burns 5x faster since the rework: the same blaze)
                    Executor.Animate("inflame");
                    MakeObservation(Loc.S("command_processor.your_flame_burns_brighter"), Color.Red, new EntityList<Entity>());
                    Executor.TryComment("useheat", 30);
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_have_control_over"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "unflame")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= 15 - Executor.PathOfHeatLevel;
                if (Executor.PathOfHeatLevel >= 8)
                {
                    Executor.FireSeconds = 0;
                    Fx.DiamondFx.OnAnimate(Executor, "unflame");
                    MakeObservation(Loc.S("command_processor.you_stop_blazing"), Color.Red, new EntityList<Entity>());
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_have_control_over"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "augment_creature")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 25 - Executor.PathOfLifeLevel);

                if (Subjects[0] is Architect && ArchitectsToUse.Contains(Subjects[0]))
                {
                    if (!GameWorld.HumanoidRaces.Contains(((Architect)Subjects[0]).Race) && !GameWorld.ExtraRaces.Contains(((Architect)Subjects[0]).Race) && EnemyAI.SameSide(Executor, (Architect)Subjects[0]))
                    {
                        if (Executor.PathOfLifeLevel >= 8)
                        {
                            MakeObservation(Loc.S("command_processor.you_gesture"), Color.Magenta, new EntityList<Entity>());

                            Executor.Animate("augmentcast");

                            if (((Architect)Subjects[0]).HasBeenAugmented == true)
                            {
                                MakeObservation(Loc.S("command_processor.already_has_an_augmentation", ("subjects", Subjects[0].ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { Subjects[0] });
                            }
                            else
                            {
                                int Shibe = Game1.GameWorld.rnd.Next(3);

                                if (Shibe == 0)
                                {
                                    MakeObservation(Loc.S("command_processor.is_enveloped_in_a_brilliant_light", ("subjects", Subjects[0].ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { Subjects[0] });
                                    ((Architect)Subjects[0]).Strength += 2;
                                    Game1.SFX.Add(Game1.Augment);
                                }
                                else if (Shibe == 1)
                                {
                                    MakeObservation(Loc.S("command_processor.is_enveloped_in_a_brilliant_light_2", ("subjects", Subjects[0].ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { Subjects[0] });
                                    ((Architect)Subjects[0]).Agility += 2;
                                    Game1.SFX.Add(Game1.Augment);
                                }
                                else if (Shibe == 2)
                                {
                                    MakeObservation(Loc.S("command_processor.is_enveloped_in_a_brilliant_light_3", ("subjects", Subjects[0].ReferredToNames[0])), Color.Magenta, new EntityList<Entity>() { Subjects[0] });
                                    ((Architect)Subjects[0]).MaxEnergyMod += 30;
                                    ((Architect)Subjects[0]).Energy = ((Architect)Subjects[0]).MaxEnergy;
                                    Game1.SFX.Add(Game1.Augment);
                                }

                                ((Architect)Subjects[0]).Animate("augmenthit");

                                Executor.TryComment("uselife", 50);

                                ((Architect)Subjects[0]).HasBeenAugmented = true;
                            }
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_aren_t_powerful_enough_to"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.how_generous_but_you_can_t"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_couldn_t_find_anything_augmentable"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "raise_dead")
            {
                if (Executor.PathOfDeathLevel < 2)
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Yellow, new EntityList<Entity>());
                }
                else
                {
                    Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                    Executor.Energy -= Math.Max(0, 30 - Executor.PathOfDeathLevel);
                    MakeObservation(Loc.S("command_processor.you_conjure_a_spark_of_dark", ("subjects", Subjects[0].ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { Subjects[0] });

                    Executor.Animate("raisedeadcast");

                    if (Subjects[0] is Architect architect)
                    {
                        architect.RaiseFromTheDead(Executor, Subjects[0].ReferredToNames[0], Executor.PathOfDeathLevel, 2);

                        if (architect.IsAlive)
                        {
                            if (!GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Executor))
                            {
                                EnemyAI.JoinSide(Executor, architect); // an enemy's thrall fights for them
                            }
                            else if (!GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(architect))
                            {
                                GameWorld.GamePlayerAssociation.ActiveParty.Architects.Add(architect);
                                MultiplayerGame.Adopt(architect, Executor);   // the raiser's player
                                PartyFollow.JoinFollowing(architect);
                                architect.Animate("raisedeadhit");
                            }
                        }
                        Executor.TryComment("usedeath", 40);
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.but_nothing_happens"), Color.Purple, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "dismember_corpse")
            {
                if (Subjects[0] is Architect architect && architect.IsAlive == false && ArchitectsToUse.Contains(Subjects[0]))
                {
                    MakeObservation(Loc.S("command_processor.you_dismember_the_corpse"), Color.DarkMagenta, new EntityList<Entity>());

                    var addToList = Executor.Room != null ? (ICollection<Object>)Executor.Room.Objects : Executor.Block.Objects;

                    // Drop body parts
                    foreach (Object o in architect.BodyParts)
                        addToList.Add(o);
                    architect.BodyParts.Clear();

                    // Drop clothing
                    foreach (Object o in architect.Clothing)
                        addToList.Add(o);
                    architect.Clothing.Clear();

                    // Drop inventory
                    foreach (Object o in architect.Inventory)
                        addToList.Add(o);
                    architect.Inventory.Clear();

                    // Drop held items
                    if (architect.MainHeldObject != null)
                    {
                        addToList.Add(architect.MainHeldObject);
                        architect.MainHeldObject = null;
                    }
                    if (architect.OffHeldObject != null)
                    {
                        addToList.Add(architect.OffHeldObject);
                        architect.OffHeldObject = null;
                    }

                    // Remove architect
                    if (Executor.Room != null)
                    {
                        Executor.Room.Architects.Remove(architect);
                    }
                    else
                    {
                        Executor.Block.Architects.Remove(architect);
                    }

                    Game1.LoadedArchitectsToRemove.Add(architect);
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_must_target_a_nearby_dead"), Color.DarkMagenta, new EntityList<Entity>());
                }
            }
            else if (CommandID == "fire_spectral_bolt")
            {
                Executor.CooldownCycles += (int)(Math.Round(15 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 15 - Executor.PathOfDeathLevel);
                Executor.RuinInvisibility();


                if (Executor.PathOfDeathLevel >= 4 || (Executor.UndeadCreator != null && Executor.UndeadCreator.PathOfDeathLevel >= 8))
                {
                    if (Subjects[0] is Architect)
                    {
                        Object o = new Object(null, "bolt", new EntityList<Material>() { GameWorld.Spectre }, false, false, null, Executor, 0, false, Executor.Block, Executor.Structure, Executor.Room, false);
                        o.AirborneTarget = Subjects[0];
                        o.AirborneCyclesToHitTarget = 8;
                        o.Owner = Executor;
                        o.Thrower = Executor;

                        if (Executor.Room != null)
                        {
                            Executor.Room.Objects.Add(o);
                        }
                        else
                        {
                            Executor.Block.Objects.Add(o);
                        }

                        Game1.SFX.Add(Game1.SpectralBolt);
                        MakeObservation(Loc.S("command_processor.you_fire_a_spectral_bolt_at", ("subjects", Subjects[0].ReferredToNames[0])), Color.Cyan, new EntityList<Entity>() { Subjects[0] });

                        Executor.Animate("spectralboltcast");

                        if (Executor.PathOfDeathLevel >= 4)
                        {
                            Executor.TryComment("usedeath", 10);
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.the_spirit_you_pulled_from_knows", ("dark_deity", GameWorld.DarkDeity.Name)), Color.Yellow, new EntityList<Entity>() { GameWorld.DarkDeity });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "increase_weight")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            MakeObservation(Loc.S("command_processor.increases_in_weight", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            ((Object)Subjects[0]).Weight *= 2; // Adjust the weight increase as necessary
                            ((Object)Subjects[0]).RealityAugmented = true;
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "increase_temperature")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            MakeObservation(Loc.S("command_processor.heats_up", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            ((Object)Subjects[0]).HeatInCelsius += 50; // Adjust the temperature increase as needed
                            ((Object)Subjects[0]).RealityAugmented = true;
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "increase_aerodynamics")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            MakeObservation(Loc.S("command_processor.becomes_more_aerodynamic", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            ((Object)Subjects[0]).ProjectileAerodynamic = true;
                            ((Object)Subjects[0]).RealityAugmented = true;
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "increase_integrity")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).CanRestoreIntegrity)
                        {
                            MakeObservation(Loc.S("command_processor.holds_a_bound_soul_reality_won", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                        else if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            // Increase integrity but ensure it does not exceed 100
                            ((Object)Subjects[0]).Integrity = ((Object)Subjects[0]).Integrity + 20; // Assuming each use increases integrity
                            ((Object)Subjects[0]).RealityAugmented = true;
                            Game1.SFX.Add(Game1.Immortalize);

                            MakeObservation(Loc.S("command_processor.becomes_more_structurally_sound", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augumented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "fortify_everything")
            {
                // Path of Reality's ninth ability
                if (Executor.PathOfRealityLevel >= 2)
                {
                    var things = new List<Object>(Executor.BodyParts);
                    things.AddRange(Executor.Clothing);
                    var fresh = things.Where(o => o != null && !o.RealityAugmented && o.CanRestoreIntegrity).Distinct().ToList();

                    Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));
                    if (fresh.Count == 0)
                    {
                        MakeObservation(Loc.S("command_processor.everything_on_you_has_already_been"), Color.Yellow, new EntityList<Entity>());
                    }
                    else
                    {
                        Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel) * 2;
                        Executor.Animate("realityshitcast");
                        Executor.TryComment("usereality", 75);
                        foreach (var o in fresh) { o.Integrity += 20; o.RealityAugmented = true; }
                        Game1.SFX.Add(Game1.Immortalize);
                        MakeObservation(Loc.S("command_processor.reality_firms_around_you_thing_on", ("fresh_count", fresh.Count), ("choice", (fresh.Count == 1 ? "" : "s")), ("choice2", (fresh.Count == 1 ? "s" : ""))), Color.Green, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "decrease_weight")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            ((Object)Subjects[0]).Weight /= 2; // Halve the weight
                            ((Object)Subjects[0]).RealityAugmented = true;
                            MakeObservation(Loc.S("command_processor.decreases_in_weight", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "decrease_temperature")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            ((Object)Subjects[0]).HeatInCelsius -= 50; // Decrease the temperature by a balanced amount
                            ((Object)Subjects[0]).RealityAugmented = true;
                            MakeObservation(Loc.S("command_processor.cools_down", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "decrease_aerodynamics")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            ((Object)Subjects[0]).ProjectileAerodynamic = false; // Reverse the aerodynamic property
                            ((Object)Subjects[0]).RealityAugmented = true;
                            MakeObservation(Loc.S("command_processor.becomes_less_aerodynamic", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "decrease_integrity")
            {
                Executor.CooldownCycles += (int)(Math.Round(10 / Executor.Speed));
                Executor.Energy -= Math.Max(0, 10 - Executor.PathOfRealityLevel);

                if (Executor.PathOfRealityLevel >= 2)
                {
                    Executor.Animate("realityshitcast");

                    if (Subjects[0] is Object)
                    {
                        if (!((Object)Subjects[0]).RealityAugmented)
                        {
                            Executor.TryComment("usereality", 75);
                            ((Object)Subjects[0]).Integrity = Math.Max(0, ((Object)Subjects[0]).Integrity - 20); // Decrease integrity, ensuring it doesn't go below 0
                            ((Object)Subjects[0]).RealityAugmented = true;
                            MakeObservation(Loc.S("command_processor.becomes_less_structurally_sound", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                            Game1.SFX.Add(Game1.Immortalize);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.has_already_been_reality_augmented", ("subjects", Subjects[0].ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.isn_t_an_object", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "liquify")
            {
                Executor.CooldownCycles += (int)(Math.Round(20 / Executor.Speed));
                Executor.Energy -= 15 - Executor.PathOfRealityLevel;

                if (Executor.PathOfRealityLevel >= 4)
                {
                    if ((Subjects[0] is Object || Subjects[0] is Structure) && !(Subjects[0] is Object { IsBodyPart: true }))
                    {
                        Executor.TryComment("usereality", 80);

                        MakeObservation(Loc.S("command_processor.liquifies_and_slowly_seeps_into_the", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });
                        Game1.SFX.Add(Game1.WaterBolt);
                        Executor.Animate("liquifycast");

                        if (Subjects[0] is Structure)
                        {
                            foreach (Room R in ((Structure)Subjects[0]).Rooms)
                            {
                                foreach (Object o in R.Objects)
                                {
                                    o.Block = ((Structure)Subjects[0]).Block;
                                    o.Room = null;
                                    ((Structure)Subjects[0]).Block.Objects.Add(o);
                                }
                                foreach (Architect a in R.Architects)
                                {
                                    a.Block = ((Structure)Subjects[0]).Block;
                                    a.Room = null;
                                    ((Structure)Subjects[0]).Block.Architects.Add(a);
                                }
                            }
                            ((Structure)Subjects[0]).Block.Structures.Remove((Structure)Subjects[0]);

                            ((Structure)Subjects[0]).AddMarketDebt(Executor, -100000);
                        }
                        else
                        {
                            bool Success = false;

                            foreach (Architect a in LoadedArchitects)
                            {
                                if (a.Inventory.Contains((Object)Subjects[0]))
                                {
                                    Success = true;

                                    a.Inventory.Remove((Object)Subjects[0]);
                                }
                                else if (a.Clothing.Contains((Object)Subjects[0]))
                                {
                                    Success = true;
                                    a.Clothing.Remove((Object)Subjects[0]);
                                }
                                else if (a.OffHeldObject == (Object)Subjects[0])
                                {
                                    Success = true;
                                    a.OffHeldObject = null;
                                }
                                else if (a.MainHeldObject == (Object)Subjects[0])
                                {
                                    Success = true;
                                    a.MainHeldObject = null;
                                }
                            }

                            if (!Success)
                            {
                                // on the ground, or inside a container someone nearby has or that stands here
                                var liquified = (Object)Subjects[0];
                                var ground = liquified.Room != null ? liquified.Room.Objects : liquified.Block?.Objects;
                                if (ground != null && ground.Contains(liquified))
                                {
                                    ground.Remove(liquified);
                                }
                                else
                                {
                                    var here = Executor.Room != null ? Executor.Room.Objects : Executor.Block?.Objects;
                                    var holder = (here ?? new EntityList<Object>()).Concat(LoadedArchitects.SelectMany(a => a.Inventory))
                                        .FirstOrDefault(c => c != null && c.ContainedObjects != null && c.ContainedObjects.Contains(liquified));
                                    holder?.ContainedObjects.Remove(liquified);
                                }
                            }
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.is_not_a_suitable_target_for", ("subjects", Subjects[0].ReferredToNames[0])), Color.Red, new EntityList<Entity>() { Subjects[0] });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "split")
            {
                Executor.CooldownCycles += (int)(Math.Round(30 / Executor.Speed));
                Executor.Energy -= 25 - Executor.PathOfRealityLevel;

                int currentYear = (int)(Game1.GameWorld.Cycle / 290304000);
                int currentMonth = ((int)(Game1.GameWorld.Cycle / 24192000) % 12) + 1;
                int currentDay = ((int)(Game1.GameWorld.Cycle / 864000) % 30) + 1;
                string currentDate = $"{currentYear:D4}-{currentMonth:D2}-{currentDay:D2}";

                if (Executor.PathOfRealityLevel >= 6)
                {
                    if (Executor.SplitDates == null)
                    {
                        Executor.SplitDates = new List<string>();
                    }

                    if (PathDaily.Ready(Executor, "split"))   // once a day
                    {
                        if (Subjects[0] is Object currentObject)
                        {
                            MakeObservation(Loc.S("command_processor.you_manifest_spatial_particles"), Color.Purple, new EntityList<Entity>());
                            Executor.Animate("splitcast");

                            // Create clone of the current object
                            Object Clone = new Object
                            {
                                Type = currentObject.Type,
                                Materials = new EntityList<Material>(currentObject.Materials),
                                Description = currentObject.Description,
                                IsContainer = currentObject.IsContainer,
                                ContainedObjects = new EntityList<Object>(currentObject.ContainedObjects),
                                IfTrueUseInIfFalseUseOn = currentObject.IfTrueUseInIfFalseUseOn,
                                YLevelInFeet = currentObject.YLevelInFeet,
                                YVelocity = currentObject.YVelocity,
                                Weight = currentObject.Weight,
                                WeaponMaximumRange = currentObject.WeaponMaximumRange,
                                Block = currentObject.Block,
                                Room = currentObject.Room,
                                HeatInCelsius = currentObject.HeatInCelsius,
                                IsConsumable = currentObject.IsConsumable,
                                IsWearable = currentObject.IsWearable,
                                Rarity = currentObject.Rarity,
                                IsBodyPart = currentObject.IsBodyPart,
                                MajorArteryIsSevered = currentObject.MajorArteryIsSevered,
                                AirborneTarget = currentObject.AirborneTarget,
                                AirbornePower = currentObject.AirbornePower,
                                AirborneCyclesToHitTarget = currentObject.AirborneCyclesToHitTarget,
                                Creator = currentObject.Creator,
                                FireSeconds = currentObject.FireSeconds,
                                WetCycles = currentObject.WetCycles,
                                DestabilizedCycles = currentObject.DestabilizedCycles,
                                FractalCycles = currentObject.FractalCycles,
                                RematerializeLocation = currentObject.RematerializeLocation,
                                PlantCycles = currentObject.PlantCycles,
                                CoverageValues = new List<(string, int)>(currentObject.CoverageValues),
                                Coverage = currentObject.Coverage,
                                CoverageName = currentObject.CoverageName,
                                IsWeapon = currentObject.IsWeapon,
                                DamageType = currentObject.DamageType,
                                ProjectileAerodynamic = currentObject.ProjectileAerodynamic,
                                Strength = currentObject.Strength,
                                Dissipating = currentObject.Dissipating,
                                Integrity = currentObject.Integrity,
                                IsWritable = currentObject.IsWritable,
                                SpecialKnowledge = currentObject.SpecialKnowledge,
                                IsGeneralGood = currentObject.IsGeneralGood,
                                // Assume deep cloning specifics here as necessary
                            };

                            // Place the clone in the same environment as the original
                            if (currentObject.Room != null)
                            {
                                currentObject.Room.Objects.Add(Clone);
                            }
                            else if (currentObject.Block != null)
                            {
                                currentObject.Block.Objects.Add(Clone);
                            }
                            else
                            {
                                Executor.Block.Objects.Add(Clone);
                            }

                            MakeObservation(Loc.S("command_processor.splits_into_two", ("subjects", Subjects[0].ReferredToNames[0])), Color.Green, new EntityList<Entity>() { Subjects[0] });

                            Game1.SFX.Add(Game1.Shatter);

                            // Add the current date to the split dates list
                            Executor.SplitDates.Add(currentDate); PathDaily.Mark(Executor, "split");
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.is_not_an_object_and_cannot", ("subjects", Subjects[0].ReferredToNames[0])), Color.Red, new EntityList<Entity>() { Subjects[0] });
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_can_only_split_an_object"), Color.Red, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "blip")
            {
                Executor.CooldownCycles += (int)(Math.Round(40 / Executor.Speed));
                Executor.Energy -= 20 - Executor.PathOfRealityLevel;

                if (Executor.PathOfRealityLevel >= 8)
                {
                    MakeObservation(Loc.S("command_processor.you_tear_a_rift_in_reality"), Color.Purple, new EntityList<Entity>());

                    Executor.Animate("blipcast");

                    if (Subjects[0] == Executor.RealityBlipFocus)
                    {
                        Executor.RealityFocusTries += 1; // Increment focus count
                    }
                    else
                    {
                        Executor.RealityBlipFocus = Subjects[0];
                        Executor.RealityFocusTries = 1; // Reset focus count
                    }

                    if (Subjects[0] is Architect AA)
                    {
                        if (AA.Race.Name == "debtshiba")
                        {
                            MakeObservation(Loc.S("command_processor.but_one_does_not_simply_blip"), Color.Red, new EntityList<Entity>());
                        }
                        else
                        {

                            switch (Executor.RealityFocusTries)
                            {
                                case 1:
                                    MakeObservation(Loc.S("command_processor.and_focus_your_reality_bending_energy", ("subjects", Subjects[0].Name)), Color.Purple, new EntityList<Entity>() { Subjects[0] });
                                    AA.Animate("blipL1");
                                    break;
                                case 2:
                                    MakeObservation(Loc.S("command_processor.you_feel_a_stronger_connection_to", ("subjects", Subjects[0].Name)), Color.Purple, new EntityList<Entity>() { Subjects[0] });
                                    AA.Animate("blipL2");
                                    break;
                                case 3 when GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(AA):
                                    AA.Animate("blipL3");
                                    AA.Energy = -1000;   // a blipped party member dies (the death check runs next tick)
                                    AA.DeathCause = Loc.En("command_processor.was_blipped_from_reality");
                                    Executor.RealityBlipFocus = null;
                                    AA.AnnounceToParty(Loc.S("command_processor.is_blipped_from_reality", ("aa", AA.ReferredToNames[0])), Color.Purple, new EntityList<Entity>() { AA });
                                    Game1.SFX.Add(Game1.Expel);
                                    break;
                                case 3:
                                    AA.Animate("blipL3");
                                    foreach (Architect A in Game1.GameWorld.AllHistoricalArchitects)
                                    {
                                        var indicesToRemove = new List<int>();

                                        for (int i = 0; i < A.ArchitectsForOpinions.Count; i++)
                                        {
                                            if (A.ArchitectsForOpinions[i] == AA)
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
                                    if (Game1.GameWorld.Colossals.Contains(AA))
                                    {
                                        Game1.GameWorld.Colossals.Remove(AA);
                                    }
                                    if (Game1.LoadedArchitects.Contains(AA))
                                    {
                                        Game1.LoadedArchitectsToRemove.Add(AA);
                                    }
                                    foreach (Location l in Game1.GameWorld.AllLocations)
                                    {
                                        if (l.Government == AA)
                                        {
                                            l.Government = null;
                                        }
                                    }
                                    if (AA.Room != null)
                                    {
                                        AA.Room.Architects.Remove(AA);
                                        AA.DropInventory(true);
                                    }
                                    else if (AA.Block != null)
                                    {
                                        AA.Block.Architects.Remove(AA);
                                        AA.DropInventory(true);
                                    }
                                    AA.IsAlive = false;
                                    AA.Location = null;
                                    AA.District = null;

                                    Executor.Focus = 0; // Reset after successful expunge
                                    Executor.RealityBlipFocus = null;
                                    MakeObservation(Loc.S("command_processor.and_blip_from_reality", ("subjects", Subjects[0].Name)), Color.Purple, new EntityList<Entity>() { Subjects[0] });
                                    Game1.SFX.Add(Game1.Expel);
                                    break;
                            }
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.this_power_only_works_on_architects"), Color.Orange, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_don_t_know_how_to"), Color.Red, new EntityList<Entity>());
                }
            }
            else if (CommandID == "toggle_console")
            {
                if ((Executor.Room != null ? Executor.Room.Objects : Executor.Block.Objects).Contains(Subjects[0]))
                {
                    if (Subjects[0] is Object o && o.Type == "console")
                    {
                        if (!Quests.Devices.Attempt(Executor, o))
                        {
                        } // (a quest device: still being worked, locked, or broken)
                        else if (o.ConsoleOn) // It is currently ON, so TURN OFF
                        {
                            if (o.StoredInvocation != null)
                            {
                                MakeObservation(Loc.S("command_processor.you_lose_the_gift_of", ("stored_invocation", o.StoredInvocation)), Color.LightBlue, new EntityList<Entity>());
                                Executor.Invocations.Remove(o.StoredInvocation);
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_power_off_the_device"), Color.Gray, new EntityList<Entity>());
                            }

                            o.LastToggler = Executor;
                            o.ConsoleOn = false;
                        }
                        else // It is currently OFF, so TURN ON
                        {
                            if (o.StoredInvocation != null)
                            {
                                MakeObservation(Loc.S("command_processor.you_gain_the_gift_of", ("stored_invocation", o.StoredInvocation)), Color.LightBlue, new EntityList<Entity>());
                                Executor.Invocations.Add(o.StoredInvocation);
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_power_on_the_device"), Color.Green, new EntityList<Entity>());
                            }
                            o.LastToggler = Executor;
                            o.ConsoleOn = true;
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.that_is_not_a_console"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.that_object_is_not_nearby"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == FactionJoin.Seal)
            {
                FactionJoin.TakeSeal(Executor);
            }
            else if (CommandID == "buy_vessel")
            {
                Pirates.Buy(Executor, Subjects.Count > 0 ? Subjects[0] as Object : null);   // a pirate cove's Ship Catalog (Pirates.cs)
            }
            else if (CommandID == "disembark")
            {
                Pirates.Disembark(Executor);   // off the party's vessel onto the next dry block (Pirates.cs)
            }
            else if (CommandID == "board_vessel")
            {
                Pirates.Board(Executor);   // onto the party's vessel from beside it (Pirates.cs)
            }
            else if (CommandID == "fire_cannon")
            {
                bool? aimed = OriginalCommand != null && OriginalCommand.EndsWith(CannonGame.HitTag) ? true
                            : OriginalCommand != null && OriginalCommand.EndsWith(CannonGame.MissTag) ? false : (bool?)null;
                Pirates.Fire(Executor, Subjects.Count > 0 ? Subjects[0] as Architect : null, true, aimed);   // aboard a boat (Pirates.cs; aimed by CannonGame)
            }
            else if (CommandID == "invoke_crystal")
            {
                if (Subjects[0] is Object o && o.Type == Loc.En("pirates.invocation_crystal"))
                {
                    bool Has = false;
                    // If the object is in the inventory, remove it
                    if (Executor.Inventory.Contains(o))
                    {
                        Executor.Inventory.Remove(o);
                        Has = true;
                    }

                    // If it's in either hand, set that hand's object to null
                    if (Executor.MainHeldObject == o)
                    {
                        Executor.MainHeldObject = null;
                        Has = true;
                    }
                    else if (Executor.OffHeldObject == o)
                    {
                        Executor.OffHeldObject = null;
                        Has = true;
                    }


                    if (Has)
                    {
                        MakeObservation(Loc.S("command_processor.you_invoke_the_crystal"), Color.OrangeRed, new EntityList<Entity>());

                        var gifts = new List<string>
                        {
                            "wind", "alacrity", "shadows", "lightning", "mindreaving",
                            "telepathy", "siphoning", "detection", "slashing", "transformation",
                            "blight", "abjuration", "swiftness"
                        };

                        // Filter out invocations the player already has
                        var availableGifts = gifts.Except(Executor.Invocations).ToList();

                        if (availableGifts.Count > 0)
                        {
                            string Gift = availableGifts[Game1.GameWorld.rnd.Next(availableGifts.Count)];

                            Fx.DiamondFx.OnAnimate(Executor, "crystal");
                            MakeObservation(Loc.S("command_processor.and_acquire_the_gift_of", ("gift", Game1.Capitalize(Gift))), Color.OrangeRed, new EntityList<Entity>());
                            MakeObservation(Loc.LabelS(Game1.GiftDescriptions[Gift]), Color.OrangeRed, new EntityList<Entity>());

                            Executor.Invocations.Add(Gift);
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.but_you_already_have_every_invocation"), Color.OrangeRed, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_need_to_have_that_object_2"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.you_cannot_invoke_that"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "toggle_flight")
            {
                if (Executor.Invocations.Contains("wind"))
                {
                    Executor.InFlight = !Executor.InFlight; // Toggle the state
                    Executor.Animate("flightboost");

                    if (Executor.InFlight)
                    {
                        Executor.CooldownCycles += (int)Math.Round(10 / Executor.Speed);

                        Fx.DiamondFx.OnAnimate(Executor, "takeflight");
                        MakeObservation(Loc.S("command_processor.you_take_flight_your_y_level", ("ylevel_in_feet", Executor.YLevelInFeet)), Color.Pink, new EntityList<Entity>());
                    }
                    else
                    {
                        Executor.CooldownCycles += (int)Math.Round(10 / Executor.Speed);

                        MakeObservation(Loc.S("command_processor.you_are_no_longer_flying_your", ("ylevel_in_feet", Executor.YLevelInFeet)), Color.Yellow, new EntityList<Entity>());
                    }
                }

                else
                {
                    MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "curse")
            {
                if (Executor.Invocations.Contains("blight"))
                {
                    MakeObservation(Loc.S("command_processor.you_shout_a_word"), Color.Gray, new EntityList<Entity>() { });
                    Executor.Animate("cursecast");

                    if (Subjects[0] is Architect a && ArchitectsToUse.Contains(a) && a.RecievedCurse == false)
                    {
                        int Shibe = Game1.GameWorld.rnd.Next(3);

                        if (Shibe == 0)
                        {
                            MakeObservation(Loc.S("command_processor.feels_horribly_weak", ("name", a.ReferredToNames[0])), Color.Gray, new EntityList<Entity>() { a });
                            a.Strength -= 1;
                        }
                        else if (Shibe == 1)
                        {
                            MakeObservation(Loc.S("command_processor.feels_horribly_frail", ("name", a.ReferredToNames[0])), Color.Gray, new EntityList<Entity>() { a });
                            a.Endurance -= 1;
                        }
                        else if (Shibe == 2)
                        {
                            MakeObservation(Loc.S("command_processor.feels_horribly_slow", ("name", a.ReferredToNames[0])), Color.Gray, new EntityList<Entity>() { a });
                            a.Agility -= 1;
                        }

                        a.Animate("cursehit");

                        a.RecievedCurse = true;
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_need_to_curse_an_architect"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {

                    MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());

                }
            }
            else if (CommandID == "degravitate")
            {
                if(Executor.Invocations.Contains("swiftness"))
                {
                    if (Subjects[0] is Architect a && ArchitectsToUse.Contains(a) && a.RecievedDexBonus == false)
                    {
                        Executor.Animate("degravitatecast");
                        a.Animate("degravitatehit");
                        a.RecievedDexBonus = true;
                        a.Dexterity += 1;
                        MakeObservation(Loc.S("command_processor.feels_peculiarly_lighter", ("name", a.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { a });
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_need_to_target_a_nearby"), Color.Yellow, new EntityList<Entity>());

                    }
                }
                else
                {

                    MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());

                }
            }
            else if (CommandID == "peer")
            {
                if (Executor.BlindCycles > 0)
                {
                    MakeObservation(Executor.BlindMessage(), Color.Magenta, new EntityList<Entity>());
                }
                else
                {
                    if (Executor.Invocations.Contains("detection"))
                    {
                        EntityList<Architect> ArchitectsSeen = new EntityList<Architect>();
                        EntityList<Object> ObjectsSeen = new EntityList<Object>();


                        bool Works = true;

                        if (Subjects[0] is Door d && ObjectsToUse.Contains(d))
                        {
                            ArchitectsSeen.AddRange(d.DestinationRoom.Architects);
                            ObjectsSeen.AddRange(d.DestinationRoom.Objects);
                        }
                        else if (Subjects[0] is Object o && ObjectsToUse.Contains(o) && o.Type == "exit door" && Executor.Structure != null)
                        {
                            ArchitectsSeen.AddRange(Executor.Structure.Block.Architects);
                            ObjectsSeen.AddRange(Executor.Structure.Block.Objects);
                        }
                        else if (Subjects[0] is Structure s && Executor.Block.Structures.Contains(s) && Executor.Structure == null)
                        {
                            ArchitectsSeen.AddRange(s.Rooms[0].Architects);
                            ObjectsSeen.AddRange(s.Rooms[0].Objects);
                        }
                        else
                        {
                            Works = false;
                        }


                        if (Works)
                        {
                            Executor.Animate("peercast");

                            List<string> Arch = new List<string>();
                            List<string> Obj = new List<string>();

                            MakeObservation(Loc.S("command_processor.architects_seen", ("choice", (ArchitectsSeen.Count > 0 ? "" : Loc.S("command_processor.none")))), Color.Orange, new EntityList<Entity>());
                            foreach (Architect a in ArchitectsSeen)
                            {
                                Arch.Add(a.ReferredToNames[0]);
                            }
                            MakeObservation(Game1.FormatAndList(Arch), Color.Yellow, new EntityList<Entity>());


                            MakeObservation(Loc.S("command_processor.unique_objects_seen", ("choice", (ObjectsSeen.Count > 0 ? "" : Loc.S("command_processor.none")))), Color.Orange, new EntityList<Entity>());
                            foreach (Object o in ObjectsSeen)
                            {
                                if (!Obj.Contains(o.ReferredToNames[0]))
                                {
                                    Obj.Add(o.ReferredToNames[0]);
                                }
                            }
                            MakeObservation(Game1.FormatAndList(Obj), Color.Yellow, new EntityList<Entity>());
                        }
                        else
                        {
                            MakeObservation(Loc.S("command_processor.you_cannot_peer_through_that"), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());
                    }
                }
            }
            else if (CommandID == "flight_boost")
            {
                if (Executor.Invocations.Contains("wind"))
                {
                    if (Executor.InFlight)
                    {
                        MakeObservation(Loc.S("command_processor.you_boost_airborne"), Color.Pink, new EntityList<Entity>());
                        Executor.YLevelInFeet += 50;
                        Executor.CooldownCycles += (int)Math.Round(25 / Executor.Speed);

                        Executor.Animate("flightboost");
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_need_to_be_flying_to"), Color.Yellow, new EntityList<Entity>());
                    }
                }

                else
                {
                    MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "mindreave")
            {
                if (Subjects[0] is Architect a && ArchitectsToUse.Contains(a))
                {
                    if (Executor.Invocations.Contains("mindreaving"))
                    {
                        if (Executor.NextMindreavingCycle <= Timeline.ClockOf(Executor))
                        {
                            Executor.Animate("mindreavecast");
                            MakeObservation(Loc.S("command_processor.you_tear_a_rift_in_the", ("name", a.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>());

                            a.Task = "";
                            a.TargetArchitect = null;
                            a.CyclesLeftInTask = 0;
                            a.DestabilizedCycles = 45;
                            a.UnconsciousCycles = 30;

                            a.Animate("mindreavehit");

                            Executor.NextMindreavingCycle = Timeline.ClockOf(Executor) + 864000;
                        }
                        else
                        {
                            double remainingCycles = Executor.NextMindreavingCycle - Timeline.ClockOf(Executor);
                            double remainingSeconds = remainingCycles / 10; // Assuming 10 cycles per second

                            LocString timeMessage;
                            if (remainingSeconds >= 3600)
                            {
                                timeMessage = Loc.S("command_processor.hours", ("round", Math.Round(remainingSeconds / 3600, 1)));
                            }
                            else
                            {
                                timeMessage = Loc.S("command_processor.minutes", ("round", Math.Round(remainingSeconds / 60)));
                            }

                            MakeObservation(Loc.S("command_processor.you_cannot_mindreave_for_another", ("time_message", timeMessage)), Color.Yellow, new EntityList<Entity>());
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_do_not_have_that_power"), Color.Yellow, new EntityList<Entity>());
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.that_architect_is_not_nearby"), Color.Yellow, new EntityList<Entity>());
                }
            }
            else if (CommandID == "use_skill")
            {
                if (Executor.SkillsKnown.Contains(Subjects[0]))
                {
                    if (!Executor.UsedSkills.Contains(Subjects[0]))
                    {
                        Executor.CooldownCycles += (int)Math.Round(2 / Executor.Speed);

                        Executor.TryComment("skilluse", 80);

                        // body slam, leg sweep, dropkick: the move plays when the attack lands, not now
                        if (!Game1.FollowUpSkills.Contains(Subjects[0].Metadata))
                        {
                            Executor.Animate(Subjects[0].Metadata.Replace(" ", ""));
                        }

                        if (Subjects[0].Metadata == "deflect")
                        {
                            EntityList<Object> Objects = Executor.Room != null ? Executor.Room.Objects : Executor.Block.Objects;

                            bool Success = false;

                            MakeObservation(Loc.S("command_processor.you_enter_a_trance"), Color.LightCyan, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);


                            foreach (Object o in Objects)
                            {
                                if (o.AirborneTarget == Executor)
                                {
                                    Architect InitialThrower = o.Thrower;
                                    Architect InitialTarget = Executor;

                                    MakeObservation(Loc.S("command_processor.you_deflect_the_back_to", ("name", o.ReferredToNames[0]), ("thrower", o.Thrower.Name)), Color.LightCyan, new EntityList<Entity>() { o, o.Thrower });
                                    Game1.SFX.Add(Game1.Parry);

                                    o.Thrower = InitialTarget;
                                    o.AirborneTarget = InitialThrower;
                                    o.AirborneCyclesToHitTarget += 10;
                                    Success = true;
                                    break;
                                }
                            }

                            if (!Success)
                            {
                                MakeObservation(Loc.S("command_processor.there_is_nothing_to_deflect"), Color.Yellow, new EntityList<Entity>());
                            }
                            else
                            {
                                Executor.UsedSkills.Add(Subjects[0]);
                            }
                        }
                        else if (Subjects[0].Metadata == "dropkick")
                        {
                            if (Executor.CyclesSinceJump <= 30)
                            {
                                MakeObservation(Loc.S("command_processor.you_prepare_to_dropkick_quickly_make"), Color.Yellow, new EntityList<Entity>());
                                Game1.SFX.Add(Game1.TurnPage);
                                Executor.DropKickReady = true;
                                Executor.UsedSkills.Add(Subjects[0]);
                            }
                            else
                            {
                                MakeObservation(Loc.S("command_processor.you_need_to_have_jumped_in"), Color.Yellow, new EntityList<Entity>());
                            }
                        }
                        else if (Subjects[0].Metadata == Loc.En("fight_log.double_strike"))
                        {
                            MakeObservation(Loc.S("command_processor.you_prepare_to_double_strike"), Color.LightCyan, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.DoubleStrikeReady = true;
                        }
                        else if (Subjects[0].Metadata == Loc.En("fight_log.quick_strike"))
                        {
                            MakeObservation(Loc.S("command_processor.you_prepare_to_quick_strike"), Color.LightCyan, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.QuickStrikeReady = true;
                        }
                        else if (Subjects[0].Metadata == Loc.En("fight_log.severing_strike"))
                        {
                            MakeObservation(Loc.S("command_processor.you_prepare_to_sever_your_foe"), Color.LightCyan, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.SeveringStrikeReady = true;
                        }
                        else if (Subjects[0].Metadata == "backflip")
                        {
                            MakeObservation(Loc.S("command_processor.you_backflip_through_the_air"), Color.LightCyan, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.Duck);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.ReactionBoostCycles += 60;
                        }
                        else if (Subjects[0].Metadata == "escape")
                        {
                            if (Executor.Room == null)
                            {
                                // Outside, teleport to an adjacent block.
                                var directionOffsets = new List<(int dx, int dz)>
                                {
                                    (0, -1),   // north
                                    (1, -1),   // northeast
                                    (1, 0),    // east
                                    (1, 1),    // southeast
                                    (0, 1),    // south
                                    (-1, 1),   // southwest
                                    (-1, 0),   // west
                                    (-1, -1)   // northwest
                                };


                                bool Success = false;
                                int attempts = 0;

                                while (!Success && attempts < directionOffsets.Count())
                                {
                                    var randomOffset = directionOffsets[Game1.GameWorld.rnd.Next(directionOffsets.Count())];
                                    int newX = Executor.Block.X + randomOffset.dx;
                                    int newZ = Executor.Block.Z + randomOffset.dz;

                                    // Ensure the new position is within the bounds of the 7x7 grid
                                    if (newX >= 0 && newX < 7 && newZ >= 0 && newZ < 7)
                                    {
                                        Executor.Block.Architects.Remove(Executor);
                                        Executor.Block = Executor.District.DistrictMap[newX + newZ * 7];
                                        Executor.Block.Architects.Add(Executor);
                                        Success = true;
                                        Executor.UsedSkills.Add(Subjects[0]);
                                        MakeObservation(Loc.S("command_processor.you_travel_to_an_adjacent_block"), Color.Green, new EntityList<Entity>());
                                        Game1.SFX.Add(Game1.FS0);
                                        Game1.SFX.Add(Game1.FS1);
                                        Game1.SFX.Add(Game1.FS2);
                                    }

                                    attempts++;
                                }

                                if (!Success)
                                {
                                    MakeObservation(Loc.S("command_processor.you_couldn_t_find_a_valid_2"), Color.Yellow, new EntityList<Entity>());
                                }
                            }
                            else
                            {
                                // Inside, teleport through an adjacent door.
                                bool Success = false;
                                EntityList<Object> doors = Executor.Room.Objects.Where(o => o.Type == "door");

                                if (doors.Count() > 0)
                                {

                                    Object randomDoor = doors[Game1.GameWorld.rnd.Next(doors.Count())];
                                    if (randomDoor is Door door)
                                    {
                                        Executor.Room.Architects.Remove(Executor);
                                        Executor.Room = door.DestinationRoom;
                                        Executor.Room.Architects.Add(Executor);
                                        Success = true;
                                        Executor.UsedSkills.Add(Subjects[0]);
                                        MakeObservation(Loc.S("command_processor.you_dash_through_a_door_instantaneously"), Color.Green, new EntityList<Entity>());
                                        Game1.SFX.Add(Game1.FS0);
                                        Game1.SFX.Add(Game1.FS1);
                                        Game1.SFX.Add(Game1.FS2);
                                    }
                                }

                                if (!Success)
                                {
                                    // Use an exit door
                                    if (Executor.Structure != null && (Executor.Room == Executor.Structure.Rooms[0] || (Executor.Location.Layout == "archway" && Executor.Room == Executor.Structure.Rooms.Last())))
                                    {
                                        Executor.Room.Architects.Remove(Executor);
                                        Executor.Room = null;
                                        Executor.Block.Architects.Add(Executor);
                                        Executor.UsedSkills.Add(Subjects[0]);
                                        MakeObservation(Loc.S("command_processor.you_dash_out_the_exit_door"), Color.Green, new EntityList<Entity>());
                                        Game1.SFX.Add(Game1.FS0);
                                        Game1.SFX.Add(Game1.FS1);
                                        Game1.SFX.Add(Game1.FS2);
                                    }
                                    else
                                    {
                                        MakeObservation(Loc.S("command_processor.there_is_not_a_door_to"), Color.Yellow, new EntityList<Entity>());
                                    }
                                }
                            }
                        }
                        else if (Subjects[0].Metadata == "finale")
                        {
                            MakeObservation(Loc.S("command_processor.you_prepare_a_final_blow"), Color.Green, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.FinaleReady = true;
                        }
                        else if (Subjects[0].Metadata == "dash")
                        {
                            // Dash (planning doc)
                            Architect dt = Executor.TargetArchitect != null && Executor.TargetArchitect.IsAlive && ArchitectsToUse.Contains(Executor.TargetArchitect) ? Executor.TargetArchitect
                                : ArchitectsToUse.Where(x => x != null && x != Executor && x.IsAlive && (x.TargetArchitect == Executor || x.GetOpinion(Executor.ArchitectILookLike ?? Executor) < -50))
                                                 .OrderBy(x => Executor.GetDistance(x)).ThenBy(x => x.ID).FirstOrDefault();
                            if (dt == null)
                            {
                                MakeObservation(Loc.S("command_processor.there_is_no_one_to_dash_at"), Color.Yellow, new EntityList<Entity>());
                            }
                            else
                            {
                                int dd = Executor.GetDistance(dt);
                                if (dd > 0)
                                {
                                    Executor.ModifyDistance(dt, -dd);
                                }
                                dt.DestabilizedCycles = Math.Max(dt.DestabilizedCycles, 5);
                                Executor.Animate("sprint");
                                Executor.StepSound(2);
                                Executor.UsedSkills.Add(Subjects[0]);
                                MakeObservation(Loc.S("command_processor.you_dash_at_and_knock_them", ("target", dt.ReferredToNames[0])), Color.Green, new EntityList<Entity>() { dt });
                            }
                        }
                        else if (Subjects[0].Metadata == "concentration")
                        {
                            MakeObservation(Loc.S("command_processor.you_concentrate_gaining_more_focus"), Color.Green, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.ExtraFocusTicks = 300;
                        }
                        else if (Subjects[0].Metadata == "body slam")
                        {
                            MakeObservation(Loc.S("command_processor.you_prepare_to_body_slam"), Color.Green, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.BodySlamReady = true;
                        }
                        else if (Subjects[0].Metadata == "leg sweep")
                        {
                            MakeObservation(Loc.S("command_processor.you_prepare_to_leg_sweep"), Color.Green, new EntityList<Entity>());
                            Game1.SFX.Add(Game1.TurnPage);
                            Executor.UsedSkills.Add(Subjects[0]);
                            Executor.LegSweepReady = true;
                        }
                    }
                    else
                    {
                        MakeObservation(Loc.S("command_processor.you_ve_already_used_that_skill", ("executor", Executor.Name)), Color.Yellow, new EntityList<Entity>() { Executor });
                    }
                }
                else
                {
                    MakeObservation(Loc.S("command_processor.that_either_isn_t_a_skill"), Color.OrangeRed, new EntityList<Entity>());
                }
            }
            else
            {
                LocString observationMessage = Loc.S("command_processor.is_not_sure_what_you_mean", ("executor", Executor.Name));

                MakeObservation(observationMessage, Color.Goldenrod, new EntityList<Entity>());

                return false;
            }


            Game1.RefreshRecentlyMentioned();


            return (true);
        }

        public static Dictionary<string, string[]> personalityDenials = new Dictionary<string, string[]>
{
    { "generic", new[] { Loc.En("command_processor.p_and_i_wouldn_t_mesh"), Loc.En("command_processor.p_and_i_just_wouldn_t"), Loc.En("command_processor.i_don_t_see_it_working") } },
    { "tactician", new[] { Loc.En("command_processor.p_and_i_would_both_try"), Loc.En("command_processor.p_and_i_would_end_up"), Loc.En("command_processor.p_and_i_would_clash_over") } },
    { "arrogant", new[] { Loc.En("command_processor.p_already_brings_enough_ego"), Loc.En("command_processor.p_and_i_are_both_too"), Loc.En("command_processor.p_and_i_wouldn_t_stop") } },
    { "sovereign", new[] { Loc.En("command_processor.p_and_i_would_clash_for"), Loc.En("command_processor.p_and_i_both_want_the"), Loc.En("command_processor.p_and_i_can_t_both") } },
    { "soldier", new[] { Loc.En("command_processor.p_and_i_would_argue_about"), Loc.En("command_processor.p_and_i_both_try_to"), Loc.En("command_processor.p_and_i_wouldn_t_follow") } },
    { "caretaker", new[] { Loc.En("command_processor.p_and_i_would_both_try_2"), Loc.En("command_processor.p_and_i_would_step_on"), Loc.En("command_processor.p_and_i_would_get_in") } },
    { "immature", new[] { Loc.En("command_processor.p_and_i_would_probably_get"), Loc.En("command_processor.p_and_i_might_push_things"), Loc.En("command_processor.p_and_i_would_keep_things") } },
    { "delusional", new[] { Loc.En("command_processor.p_and_i_would_both_be"), Loc.En("command_processor.p_and_i_would_blur_the"), Loc.En("command_processor.p_and_i_would_completely_lose") } },
    { "laid-back", new[] { Loc.En("command_processor.p_and_i_would_never_get"), Loc.En("command_processor.p_and_i_would_relax_ourselves"), Loc.En("command_processor.p_and_i_would_keep_putting") } },
    { "optimist", new[] { Loc.En("command_processor.p_and_i_would_hype_each"), Loc.En("command_processor.p_and_i_would_both_be_2"), Loc.En("command_processor.p_and_i_might_ignore_the") } },
    { "cynic", new[] { Loc.En("command_processor.p_and_i_would_just_drag"), Loc.En("command_processor.p_and_i_would_make_everything"), Loc.En("command_processor.p_and_i_wouldn_t_help") } },
    { "cunning", new[] { Loc.En("command_processor.p_and_i_would_constantly_try"), Loc.En("command_processor.p_and_i_would_be_too"), Loc.En("command_processor.p_and_i_would_never_trust") } },
    { "hothead", new[] { Loc.En("command_processor.p_and_i_would_argue_nonstop"), Loc.En("command_processor.p_and_i_would_start_a"), Loc.En("command_processor.p_and_i_would_explode_over") } },
    { "survivalist", new[] { Loc.En("command_processor.p_and_i_would_both_try_3"), Loc.En("command_processor.p_and_i_would_hoard_supplies"), Loc.En("command_processor.p_and_i_wouldn_t_rely") } },
    { "analytic", new[] { Loc.En("command_processor.p_and_i_would_get_stuck"), Loc.En("command_processor.p_and_i_would_debate_every"), Loc.En("command_processor.p_and_i_would_stall_out") } },
    { "idealist", new[] { Loc.En("command_processor.p_and_i_would_argue_over"), Loc.En("command_processor.p_and_i_would_chase_different"), Loc.En("command_processor.p_and_i_would_never_agree") } },
    { "dreamer", new[] { Loc.En("command_processor.p_and_i_would_get_lost"), Loc.En("command_processor.p_and_i_would_drift_away"), Loc.En("command_processor.p_and_i_would_dream_instead") } },
    { "hedonist", new[] { Loc.En("command_processor.p_and_i_would_party_instead"), Loc.En("command_processor.p_and_i_would_chase_thrills"), Loc.En("command_processor.p_and_i_would_forget_the") } },
    { "competitor", new[] { Loc.En("command_processor.p_and_i_would_try_to"), Loc.En("command_processor.p_and_i_would_compete_instead"), Loc.En("command_processor.p_and_i_would_both_demand") } },
    { "melancholic", new[] { Loc.En("command_processor.p_and_i_would_spiral_into"), Loc.En("command_processor.p_and_i_would_bring_each"), Loc.En("command_processor.p_and_i_would_never_lift") } },
    { "collector", new[] { Loc.En("command_processor.p_and_i_would_fight_over"), Loc.En("command_processor.p_and_i_would_both_hoard"), Loc.En("command_processor.p_and_i_wouldn_t_want") } }
};


        public static string GetDirectionFromAngle(double angle)
        {
            if (angle >= 337.5 || angle < 22.5)
            {
                return "east";
            }
            else if (angle >= 22.5 && angle < 67.5)
            {
                return "northeast";
            }
            else if (angle >= 67.5 && angle < 112.5)
            {
                return "north";
            }
            else if (angle >= 112.5 && angle < 157.5)
            {
                return "northwest";
            }
            else if (angle >= 157.5 && angle < 202.5)
            {
                return "west";
            }
            else if (angle >= 202.5 && angle < 247.5)
            {
                return "southwest";
            }
            else if (angle >= 247.5 && angle < 292.5)
            {
                return "south";
            }
            else if (angle >= 292.5 && angle < 337.5)
            {
                return "southeast";
            }
            else
            {
                return "unknown";
            }
        }
        public static string GenerateHealthReport(Architect architect)
        {
            var healthReport = new StringBuilder();

            // Select a random body part from the architect
            var parts = architect.BodyParts.Where(p => p != null).ToList();
            if (parts.Count == 0)
            {
                return (" " + Loc.En("command_processor.i_don_t_seem_to_have"));
            }
            var randomBodyPart = parts[Game1.GameWorld.rnd.Next(parts.Count)];

            // Determine the condition of the selected body part
            string condition;
            if (randomBodyPart.Integrity > 80)
            {
                condition = "excellent";
            }
            else if (randomBodyPart.Integrity > 60)
            {
                condition = "good";
            }
            else if (randomBodyPart.Integrity > 40)
            {
                condition = "fair";
            }
            else if (randomBodyPart.Integrity > 20)
            {
                condition = "poor";
            }
            else
            {
                condition = "critical";
            }

            healthReport.Append((" " + Loc.En("command_processor.my_is_in_condition", ("type", randomBodyPart.Type), ("condition", condition))));

            // Calculate energy percentage
            int energyPercentage = (int)Math.Round(((double)architect.Energy / architect.MaxEnergy) * 100);

            // Determine the energy condition
            string energyCondition;
            if (energyPercentage > 80)
            {
                energyCondition = Loc.En("command_processor.full_of_energy");
            }
            else if (energyPercentage > 60)
            {
                energyCondition = "energetic";
            }
            else if (energyPercentage > 40)
            {
                energyCondition = "okay";
            }
            else if (energyPercentage > 20)
            {
                energyCondition = "tired";
            }
            else
            {
                energyCondition = "exhausted";
            }

            healthReport.Append($" I am {energyCondition}.");

            return healthReport.ToString();
        }





        public static string GenerateMadeUpHealthReport(Architect architect)
        {
            var healthReport = new StringBuilder();

            // Randomly select a body part from the architect
            var madeUpParts = architect.BodyParts.Where(p => p != null).ToList();
            if (madeUpParts.Count == 0)
            {
                return (" " + Loc.En("command_processor.never_better"));
            }
            var randomBodyPart = madeUpParts[Game1.GameWorld.rnd.Next(madeUpParts.Count)];

            // Generate a random integrity value with a bias towards higher numbers
            int biasedRandomInt(int min, int max)
            {
                return Game1.GameWorld.rnd.Next(min, max) * Game1.GameWorld.rnd.Next(min, max) / max;
            }
            int randomIntegrity = biasedRandomInt(40, 100);

            string condition;
            if (randomIntegrity > 80)
            {
                condition = "excellent";
            }
            else if (randomIntegrity > 60)
            {
                condition = "good";
            }
            else if (randomIntegrity > 40)
            {
                condition = "fair";
            }
            else if (randomIntegrity > 20)
            {
                condition = "poor";
            }
            else
            {
                condition = "critical";
            }

            healthReport.Append((" " + Loc.En("command_processor.my_is_in_condition", ("type", randomBodyPart.Type), ("condition", condition))));

            // Generate a random energy value with a bias towards higher numbers
            int randomEnergy = biasedRandomInt(40, 100);
            int energyPercentage = (int)Math.Round(((double)randomEnergy / 100) * 100);

            string energyCondition;
            if (energyPercentage > 80)
            {
                energyCondition = Loc.En("command_processor.full_of_energy");
            }
            else if (energyPercentage > 60)
            {
                energyCondition = "energetic";
            }
            else if (energyPercentage > 40)
            {
                energyCondition = "okay";
            }
            else if (energyPercentage > 20)
            {
                energyCondition = "tired";
            }
            else
            {
                energyCondition = "exhausted";
            }

            healthReport.Append($" I am {energyCondition}.");

            return healthReport.ToString();
        }


        public static string GetDirectionFromDelta(double deltaX, double deltaZ)
        {
            double angle = Math.Atan2(deltaZ, deltaX) * (180 / Math.PI);
            if (angle < 0)
            {
                angle += 360;
            }

            if (angle >= 337.5 || angle < 22.5)
            {
                return "east";
            }
            else if (angle >= 22.5 && angle < 67.5)
            {
                return "southeast";
            }
            else if (angle >= 67.5 && angle < 112.5)
            {
                return "south";
            }
            else if (angle >= 112.5 && angle < 157.5)
            {
                return "southwest";
            }
            else if (angle >= 157.5 && angle < 202.5)
            {
                return "west";
            }
            else if (angle >= 202.5 && angle < 247.5)
            {
                return "northwest";
            }
            else if (angle >= 247.5 && angle < 292.5)
            {
                return "north";
            }
            else if (angle >= 292.5 && angle < 337.5)
            {
                return "northeast";
            }
            else
            {
                return "unknown";
            }
        }

        public static string GetRandomDirection()
        {
            string[] directions = { "north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest" };
            return directions[Game1.GameWorld.rnd.Next(directions.Length)];
        }

        public static Location GetRandomLocation()
        {
            ;
            var randomLocation = Game1.GameWorld.AllLocations[Game1.GameWorld.rnd.Next(Game1.GameWorld.AllLocations.Count())];
            return randomLocation;
        }

        public static District GetRandomDistrict(Location location)
        {
            var randomDistrict = location.Districts[Game1.GameWorld.rnd.Next(location.Districts.Count())];
            return randomDistrict;
        }

        public static Structure GetRandomStructure(Location location)
        {
            var randomStructure = location.AllStructures[Game1.GameWorld.rnd.Next(location.AllStructures.Count())];
            return randomStructure;
        }

        // talk between two others the party can't understand reads as one line, not their words
        public static void SendMessage(string MessageID, Architect Sender, Architect Receiver, EntityList<Entity> Subjects, World GameWorld)
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            bool overheard = party != null && Sender != null && Receiver != null && Sender != Receiver
                && !party.Contains(Sender) && !party.Contains(Receiver)
                && !party.Any(m => m != null && m.IsAlive && CanUnderstandEachOther(Sender, m));
            if (!overheard)
            {
                SendMessageInner(MessageID, Sender, Receiver, Subjects, GameWorld);
                return;
            }
            int before = Game1.Announcements.Count;
            SendMessageInner(MessageID, Sender, Receiver, Subjects, GameWorld);
            if (Game1.Announcements.Count > before)
            {
                Game1.Announcements.RemoveRange(before, Game1.Announcements.Count - before);
                Game1.MakeObservation(Loc.S("command_processor.communicating_not_understood", ("a", Game1.Capitalize(Sender.ReferredToNames[0])), ("b", Receiver.ReferredToNames[0])), Color.Gray, new EntityList<Entity>() { Sender, Receiver });
            }
        }

        static void SendMessageInner(string MessageID, Architect Sender, Architect Receiver, EntityList<Entity> Subjects, World GameWorld)
        {
            Message DecidedMessage = null;
            string PotentialAnimation = "";

            // a resting party member isn't bothered by passers-by
            var restParty = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (Receiver != null && Sender != null && Receiver.HealTryCycles > 0 && restParty != null && restParty.Contains(Receiver)
                && !restParty.Contains(Sender) && MessageID != "surrender" && MessageID != "demand_surrender")
            {
                return;
            }

            // the dead don't answer
            if (Receiver == null || !Receiver.IsAlive)
            {
                if (Receiver != null && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender))
                {
                    Sender.AnnounceToParty(Loc.S("command_processor.is_dead_there_is_no_answer", ("receiver", Game1.Capitalize(Receiver.ReferredToNames[0]))), Color.Gray, new EntityList<Entity>() { Receiver });
                }
                return;
            }

            bool surrenderGesture = MessageID == "surrender" && !CanUnderstandEachOther(Receiver, Sender) && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Receiver);
            if (!CanUnderstandEachOther(Receiver, Sender) && !surrenderGesture)
            {
                if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender))
                {
                    Sender.AnnounceToParty(Loc.S("command_processor.cannot_understand_you_2", ("receiver", Receiver.ReferredToNames[0])), Color.Yellow, new EntityList<Entity>() { Receiver });
                }
            }
            // any talk with someone who needs help starts their quest
            else if (Sender != Receiver && Quests.QuestRuntime.Interacted(Sender, Receiver, MessageID))
            {
            }
            else if (MessageID is FactionJoin.Join or FactionJoin.Leave)
            {
            }
            else if (MessageID == "ask_for_work")
            {
                if (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender))
                {
                    Sender.AnnounceToParty(Loc.S("drift.talk.no_work_here", ("who", Receiver.Name.Split(' ')[0])), Color.Gray, new EntityList<Entity>() { Receiver });
                }
            }
            else
            {
                if (Sender == Receiver)
                {
                    switch (Sender.SelfMessageTracker)
                    {
                        case 0:
                            Sender.AnnounceToParty(Loc.S("command_processor.you_re_talking_to_yourself_again"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 1:
                            Sender.AnnounceToParty(Loc.S("command_processor.how_is_this_helpful_in_any"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 2:
                            Sender.AnnounceToParty(Loc.S("command_processor.this_isn_t_therapy"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 3:
                            Sender.AnnounceToParty(Loc.S("command_processor.this_is_an_echo_chamber"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 4:
                            Sender.AnnounceToParty(Loc.S("command_processor.things_that_only_you_want_to"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 5:
                            Sender.AnnounceToParty(Loc.S("command_processor.sights_that_only_you_want_to"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 6:
                            Sender.AnnounceToParty(Loc.S("command_processor.never_even_looking_to_the_truth"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        case 7:
                            Sender.AnnounceToParty(Loc.S("command_processor.you_need_help"), Color.Red, new EntityList<Entity>() { Receiver });
                            break;
                        default:
                            return;
                    }

                    Sender.SelfMessageTracker = (Sender.SelfMessageTracker + 1) % 8;
                }

                else
                {

                    if (MessageID == "ask_name")
                    {
                        PotentialAnimation = "inquiry";

                        DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.what_is_your_name"), //content
                                Loc.S("command_processor.my_name_is", ("receiver", Receiver.Name)), //truthful response
                                Loc.S("command_processor.there_are_some_who_call_me", ("falsified_name", Receiver.FalsifiedName)), //made up response
                                Loc.S("command_processor.i_m_not_sure_i_remember"), //unknowing response
                                Loc.S("command_processor.isn_t_the_content_of_my"), //derailing response
                                Loc.S("command_processor.it_s_not_as_pretty_as") //flattering response
                            );

                        DecidedMessage.ResponseEntitiesForOne.Add(Receiver);
                    }
                    else if (MessageID == "ask_directions")
                    {
                        CompanionDirector.Discover(Sender, "asked_directions");   // (the companion's directions nudge is done)
                        if (Subjects[0] is Architect architect)
                        {
                            LocString mapUpdated = "";

                            if (Game1.LoadedArchitects.Contains(architect))
                            {
                                if (architect.Room != null && architect.Structure != null && architect.Structure.Block != null)
                                {
                                    // Architect is in a known room/structure
                                    if (architect.District == Sender.District)
                                    {
                                        mapUpdated = Loc.S("command_processor.marked_on_district_map");
                                    }
                                    double deltaX = architect.Structure.Block.X - Sender.Block.X;
                                    double deltaZ = architect.Structure.Block.Z - Sender.Block.Z;
                                    LocString direction = GetDirectionFromDelta(deltaX, deltaZ);

                                    DecidedMessage = new Message
                                    (
                                        Sender, Receiver, Subjects, "question", MessageID,
                                        Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                        !architect.IsAlive ? Loc.S("command_processor.they_re_dead_body_in", ("pronoun", architect.Pronoun), ("structure", architect.Structure.Called()))
                                        : deltaX == 0 && deltaZ == 0 ? Loc.S("command_processor.yes_they_re_in_right_here", ("structure", architect.Structure.Called()), ("pronoun", Game1.Capitalize(architect.Pronoun)))   // (same block: it used to say "east")
                                        : Loc.S("command_processor.yes_they_re_in_to_the", ("choice", (architect.Structure.Type.Contains("house") ? Loc.S("command_processor.a_house") : (LocString)architect.Structure.Called())), ("direction", direction), ("map_updated", mapUpdated), ("pronoun", Game1.Capitalize(architect.Pronoun))), // truthful/compliant
                                        Loc.S("command_processor.yes_they_re_in_called", ("structure", GetRandomStructure(Sender.Location).Called())), // denial
                                        Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing
                                        Loc.S("command_processor.they_aren_t_very_nice_you"), // derailing
                                        Loc.S("command_processor.why_see_them_when_you_could") // flattering
                                    );
                                    PotentialAnimation = "inquiry";

                                    DecidedMessage.StoredKnownArchs.Add(architect);
                                    DecidedMessage.ResponseEntitiesForOne.Add(architect.Structure);
                                }
                                else if (architect.Block != null)
                                {
                                    // Architect is in a known block (fallback)
                                    double deltaX = architect.Block.X - Sender.Block.X;
                                    double deltaZ = architect.Block.Z - Sender.Block.Z;
                                    LocString direction = GetDirectionFromDelta(deltaX, deltaZ);

                                    if (Sender.Location != architect.Block.District.Location)
                                    {
                                        mapUpdated = Loc.S("command_processor.map_updated");
                                    }

                                    DecidedMessage = new Message
                                    (
                                        Sender, Receiver, Subjects, "question", MessageID,
                                        Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                        !architect.IsAlive ? Loc.S("command_processor.they_re_dead_body_near", ("pronoun", architect.Pronoun), ("direction", deltaX == 0 && deltaZ == 0 ? Loc.S("command_processor.right_here") : (LocString)direction))
                                        : deltaX == 0 && deltaZ == 0 && Sender.District == architect.District ? Loc.S("command_processor.they_re_right_here", ("pronoun", Game1.Capitalize(architect.Pronoun)))   // (same block: it used to say "east")
                                        : Loc.S("command_processor.yes_you_need_to_travel_looks", ("direction", direction), ("map_updated", mapUpdated), ("pronoun", architect.Pronoun)), // truthful/compliant
                                        Loc.S("command_processor.yes_you_need_to_travel", ("get_random_direction", GetRandomDirection())), // denial
                                        Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing
                                        Loc.S("command_processor.they_aren_t_very_nice_you"), // derailing
                                        Loc.S("command_processor.why_see_them_when_you_could") // flattering
                                    );

                                    if (Sender.Location != architect.Block.District.Location)
                                    {
                                        DecidedMessage.StoredRevealLocations.Add(architect.Block.District.Location);
                                    }

                                    DecidedMessage.StoredKnownArchs.Add(architect);
                                }
                            }

                            else if (architect.District != null &&
                                     Sender.Location.Districts.Contains(architect.District))
                            {
                                // They're in a nearby district
                                LocString nearbyDistrictName = architect.District.Name;

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.they_are_in_the_nearby_district", ("nearby_district_name", nearbyDistrictName)),
                                    Loc.S("command_processor.yes_you_need_to_travel", ("get_random_direction", GetRandomDirection())),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.they_aren_t_very_nice_you"),
                                    Loc.S("command_processor.why_see_them_when_you_could")
                                );

                                DecidedMessage.ResponseEntitiesForOne.Add(architect.District);
                            }
                            else if (architect.Location != null)
                            {

                                Location l = GetRandomLocation();
                                if (Sender.Location != architect.Location)
                                {
                                    mapUpdated = Loc.S("command_processor.map_updated");
                                }
                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.last_i_heard_they_were_at", ("location", architect.Location.Name), ("map_updated", mapUpdated)),
                                    Loc.S("command_processor.i_believe_they_re_at", ("name", l.Name)),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.they_aren_t_very_nice_you"),
                                    Loc.S("command_processor.why_see_them_when_you_could")
                                );
                                // Known but remote
                                if (Sender.Location != architect.Location)
                                {
                                    DecidedMessage.StoredRevealLocations.Add(architect.Location);
                                }

                                DecidedMessage.ResponseEntitiesForOne.Add(architect.Location);   // so it's a recent subject right after
                                DecidedMessage.ResponseEntitiesForTwo.Add(l);
                            }
                            else
                            {
                                // Unknown
                                Location l = GetRandomLocation();

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.wherever_they_are_it_is_lost"),
                                    Loc.S("command_processor.i_believe_they_re_at", ("name", l.Name)),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.they_aren_t_very_nice_you"),
                                    Loc.S("command_processor.why_see_them_when_you_could")
                                );

                                DecidedMessage.ResponseEntitiesForTwo.Add(l);
                            }
                        }

                        else if (Subjects[0] is Object obj)
                        {
                            bool foundInLocation = false;

                            foreach (var district in Sender.Location.Districts)
                            {
                                foreach (var block in district.DistrictMap)
                                {
                                    // Check block-level objects
                                    if (block.Objects.Contains(obj) || block.Objects.Any(o => o.ContainedObjects.Contains(obj)))
                                    {
                                        foundInLocation = true;

                                        Structure s = GetRandomStructure(Sender.Location);

                                        DecidedMessage = new Message
                                        (
                                            Sender, Receiver, Subjects, "question", MessageID,
                                            Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                            Loc.S("command_processor.i_saw_it_outside_in_the", ("district", district.Name)),
                                            Loc.S("command_processor.i_saw_it_in", ("name", s.Name)),
                                            Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                            Loc.S("command_processor.i_don_t_care"),
                                            Loc.S("command_processor.you_are_already_beautiful_without_it")
                                        );

                                        DecidedMessage.ResponseEntitiesForTwo.Add(s);
                                        DecidedMessage.ResponseEntitiesForOne.Add(district);

                                        break;
                                    }

                                    // Check inside structures and rooms
                                    foreach (var structure in block.Structures)
                                    {
                                        if (structure.Rooms.Any(room =>
                                            room.Objects.Contains(obj) ||
                                            room.Objects.Any(o => o.ContainedObjects.Contains(obj))))
                                        {
                                            foundInLocation = true;

                                            Structure s = GetRandomStructure(Sender.Location);

                                            DecidedMessage = new Message
                                            (
                                                Sender, Receiver, Subjects, "question", MessageID,
                                                Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                                Loc.S("command_processor.i_saw_it_in_called", ("structure", structure.Called())),
                                                Loc.S("command_processor.i_saw_it_in_called", ("structure", s.Called())),
                                                Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                                Loc.S("command_processor.i_don_t_care"),
                                                Loc.S("command_processor.you_are_already_beautiful_without_it")
                                            );
                                            DecidedMessage.ResponseEntitiesForOne.Add(structure);
                                            DecidedMessage.ResponseEntitiesForTwo.Add(s);

                                            break;
                                        }
                                    }



                                    if (foundInLocation)
                                    {
                                        break;
                                    }
                                }
                                if (foundInLocation)
                                {
                                    break;
                                }
                            }


                            //Check consoles

                            if (obj.Type == "console" && obj.ConsoleDropLocation != null)
                            {
                                foundInLocation = true;


                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.it_fell_from_the_sky_at", ("console_drop_location", obj.ConsoleDropLocation.Name), ("districts", obj.ConsoleDropLocation.Districts[0].Name)),
                                    Loc.S("command_processor.it_has_not_yet_fallen_from"),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.i_don_t_care"),
                                    Loc.S("command_processor.you_are_already_beautiful_without_it")
                                );


                                if (Sender.Location != obj.ConsoleDropLocation)
                                {
                                    // Store the location instead of revealing it directly
                                    DecidedMessage.StoredRevealLocations.Add(obj.ConsoleDropLocation);
                                }

                                DecidedMessage.ResponseEntitiesForOne.Add(obj.ConsoleDropLocation);
                                DecidedMessage.ResponseEntitiesForOne.Add(obj.ConsoleDropLocation.Districts[0]);
                            }



                            if (!foundInLocation)
                            {
                                foreach (var location in GameWorld.AllLocations)
                                {
                                    foreach (var district in location.Districts)
                                    {
                                        if (location.AllStructures.Any(s => s.HistoricalObjects.Contains(obj)))
                                        {
                                            var randomLocation = GameWorld.AllLocations[Game1.GameWorld.rnd.Next(GameWorld.AllLocations.Count())];
                                            var randomDistrict = randomLocation.Districts[Game1.GameWorld.rnd.Next(randomLocation.Districts.Count())];
                                            LocString mapUpdated = "";

                                            if (Sender.Location != location)
                                            {
                                                mapUpdated = Loc.S("command_processor.map_updated");
                                            }

                                            DecidedMessage = new Message
                                            (
                                                Sender, Receiver, Subjects, "question", MessageID,
                                                Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                                Loc.S("command_processor.i_believe_it_is_at_in", ("location", location.Name), ("district", district.Name), ("map_updated", mapUpdated)), // truthful/compliant response
                                                Loc.S("command_processor.i_belive_it_is_at_in", ("random_location", randomLocation.Name), ("random_district", randomDistrict.Name)), // made up/denial response
                                                Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                                Loc.S("command_processor.i_don_t_care"), // derailing response
                                                Loc.S("command_processor.you_are_already_beautiful_without_it") // flattering response
                                            );

                                            DecidedMessage.ResponseEntitiesForOne.Add(location);
                                            DecidedMessage.ResponseEntitiesForOne.Add(district);
                                            DecidedMessage.ResponseEntitiesForTwo.Add(randomLocation);
                                            DecidedMessage.ResponseEntitiesForTwo.Add(randomDistrict);

                                            if (Sender.Location != location)
                                            {
                                                // Store the location instead of revealing it directly
                                                DecidedMessage.StoredRevealLocations.Add(location);
                                            }

                                            break;
                                        }
                                    }
                                    if (foundInLocation)
                                    {
                                        break;
                                    }
                                }
                            }


                            if (!foundInLocation && DecidedMessage == null)
                            {
                                foreach (var a in Game1.GameWorld.AllHistoricalArchitects)
                                {
                                    if (a.MainHeldObject == obj || a.OffHeldObject == obj ||
                                        a.Clothing.Contains(obj) || a.Inventory.Contains(obj))
                                    {
                                        LocString archLoc = (a.Location != null ? a.Location.Name : Loc.S("command_processor.an_unknown_location"));
                                        LocString archName = string.IsNullOrEmpty(a.Name) ? a.ReferredToNames[0] : a.Name;
                                        LocString holderMapUpdated = (a.Location != null && Sender.Location != a.Location ? Loc.S("command_processor.map_updated") : "");

                                        DecidedMessage = new Message
                                        (
                                            Sender, Receiver, Subjects, "question", MessageID,
                                            Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                            Loc.S("command_processor.yes_it_is_with_in", ("arch_name", archName), ("arch_loc", archLoc), ("holder_map_updated", holderMapUpdated)),
                                            Loc.S("command_processor.i_believe_someone_in_might_have", ("arch_loc", archLoc)),
                                            Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                            Loc.S("command_processor.i_don_t_care"),
                                            Loc.S("command_processor.you_are_already_beautiful_without_it")
                                        );


                                        DecidedMessage.ResponseEntitiesForOne.Add(a);
                                        DecidedMessage.StoredKnownArchs.Add(a);

                                        if (a.Location != null)
                                        {
                                            DecidedMessage.ResponseEntitiesForOne.Add(a.Location);
                                            DecidedMessage.ResponseEntitiesForTwo.Add(a.Location);
                                            if (Sender.Location != a.Location)
                                            {
                                                DecidedMessage.StoredRevealLocations.Add(a.Location);
                                            }
                                        }

                                        break;
                                    }
                                }
                            }


                        }
                        else if (Subjects[0] is Structure structure)
                        {
                            if (structure.Rooms.Contains(Sender.Room))
                            {
                                Structure s = GetRandomStructure(Sender.Location);

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                    Loc.S("command_processor.we_are_already_here"), // truthful/compliant response
                                    Loc.S("command_processor.you_are_currently_inside", ("name", s.Name)), // made up/denial response
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                    Loc.S("command_processor.i_personally_can_t_stand_that"), // derailing response
                                    Loc.S("command_processor.it_would_be_such_a_nice") // flattering response
                                );

                                DecidedMessage.ResponseEntitiesForTwo.Add(s);
                            }
                            else if (structure.Block == Sender.Block)
                            {
                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                    Loc.S("command_processor.it_is_right_nearby"), // truthful/compliant response
                                    Loc.S("command_processor.it_is_to_the", ("get_random_direction", GetRandomDirection())), // made up/denial response
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                    Loc.S("command_processor.i_personally_can_t_stand_that"), // derailing response
                                    Loc.S("command_processor.it_would_be_such_a_nice") // flattering response
                                );
                            }
                            else if (structure.Block.District == Sender.Block.District)
                            {
                                // Calculate direction
                                double deltaX = structure.Block.X - Sender.Block.X;
                                double deltaZ = structure.Block.Z - Sender.Block.Z;
                                LocString direction = GetDirectionFromDelta(deltaX, deltaZ);

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                    Loc.S("command_processor.it_is_from_here", ("direction", direction)), // truthful/compliant response
                                    Loc.S("command_processor.it_is_from_here_2", ("get_random_direction", GetRandomDirection())), // made up/denial response
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                    Loc.S("command_processor.i_personally_can_t_stand_that"), // derailing response
                                    Loc.S("command_processor.it_would_be_such_a_nice") // flattering response
                                );
                            }
                            else
                            {
                                LocString mapUpdated = "";

                                if (Sender.Location != structure.Block.District.Location)
                                {
                                    mapUpdated = Loc.S("command_processor.map_updated");
                                }

                                Location l = GetRandomLocation();
                                District d = l.Districts[0];

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                    Loc.S("command_processor.it_is_in_in_the_district", ("location", structure.Block.District.Location.Name), ("district", structure.Block.District.Name), ("map_updated", mapUpdated)), // truthful/compliant response
                                    Loc.S("command_processor.it_is_in_in_the_district_2", ("name", l.Name), ("name2", d.Name)), // made up/denial response
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                    Loc.S("command_processor.i_personally_can_t_stand_that"), // derailing response
                                    Loc.S("command_processor.it_would_be_such_a_nice") // flattering response
                                );

                                DecidedMessage.ResponseEntitiesForOne.Add(structure.Block.District.Location);
                                DecidedMessage.ResponseEntitiesForOne.Add(structure.Block.District);

                                DecidedMessage.ResponseEntitiesForTwo.Add(l);
                                DecidedMessage.ResponseEntitiesForTwo.Add(d);

                                if (Sender.Location != structure.Block.District.Location)
                                {
                                    // Store the location instead of revealing it directly
                                    DecidedMessage.StoredRevealLocations.Add(structure.Block.District.Location);
                                }
                            }
                        }
                        else if (Subjects[0] is Location location)
                        {
                            // Calculate direction
                            double deltaX = location.Region.X - Sender.Location.Region.X;
                            double deltaZ = location.Region.Z - Sender.Location.Region.Z;
                            LocString direction = GetDirectionFromDelta(deltaX, deltaZ);
                            LocString mapUpdated = "";

                            if (Sender.Location != location)
                            {
                                mapUpdated = Loc.S("command_processor.map_updated");
                            }

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                Loc.S("command_processor.it_is_from_here_3", ("direction", direction), ("map_updated", mapUpdated)), // truthful/compliant response
                                Loc.S("command_processor.it_is_from_here_2", ("get_random_direction", GetRandomDirection())), // made up/denial response
                                Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                Loc.S("command_processor.do_you_not_like", ("location", Receiver.Location.Name)), // derailing response
                                Loc.S("command_processor.you_re_going_to_leave_me") // flattering response
                            );

                            DecidedMessage.ResponseEntitiesForFour.Add(Receiver.Location);

                            if (Sender.Location != location)
                            {
                                // Store the location instead of revealing it directly
                                DecidedMessage.StoredRevealLocations.Add(location);
                            }
                        }
                        else if (Subjects[0] is Civilization civilization)
                        {
                            var capitol = civilization.Capitol;
                            // Calculate direction
                            double deltaX = capitol.Region.X - Sender.Location.Region.X;
                            double deltaZ = capitol.Region.Z - Sender.Location.Region.Z;
                            LocString direction = GetDirectionFromDelta(deltaX, deltaZ);
                            LocString mapUpdated = "";

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                Loc.S("command_processor.their_capitol_is_from_here", ("direction", direction), ("map_updated", mapUpdated)), // truthful/compliant response
                                Loc.S("command_processor.their_capitol_is_from_here_2", ("get_random_direction", GetRandomDirection())), // made up/denial response
                                Loc.S("command_processor.try_finding_a_scholar_at_a"), // unknowing/confused response
                                Loc.S("command_processor.do_you_not_like_2", ("home_civilization", Receiver.Location.HomeCivilization.Name)), // derailing response
                                Loc.S("command_processor.you_re_going_to_leave_me") // flattering response
                            );

                            DecidedMessage.ResponseEntitiesForFour.Add(Receiver.Location);

                        }
                        else if (Subjects[0] is Group group)
                        {
                            Architect leader = group.Leader;
                            LocString mapUpdated = "";

                            if (Game1.LoadedArchitects.Contains(leader) && leader.Block != null)
                            {
                                // Calculate direction based on the leader's block
                                double deltaX = leader.Block.X - Sender.Block.X;
                                double deltaZ = leader.Block.Z - Sender.Block.Z;
                                LocString direction = GetDirectionFromDelta(deltaX, deltaZ);

                                if (Sender.Location != leader.Block.District.Location)
                                {
                                    mapUpdated = Loc.S("command_processor.map_updated");
                                }

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.yes_you_need_to_travel_2", ("direction", direction), ("map_updated", mapUpdated)),
                                    Loc.S("command_processor.yes_you_need_to_travel", ("get_random_direction", GetRandomDirection())),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.they_aren_t_that_important"),
                                    Loc.S("command_processor.we_could_be_a_group_you")
                                );

                                if (Sender.Location != leader.Block.District.Location)
                                {
                                    DecidedMessage.StoredRevealLocations.Add(leader.Block.District.Location);
                                }
                            }
                            else if (leader.Location != null)
                            {
                                Location locationName = leader.Location;

                                if (Sender.Location != leader.Location)
                                {
                                    mapUpdated = Loc.S("command_processor.map_updated");
                                }

                                Location l = GetRandomLocation();

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.last_i_heard_they_were_at_2", ("location_name", locationName.Name), ("map_updated", mapUpdated)),
                                    Loc.S("command_processor.they_are_at", ("name", l.Name)),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.they_aren_t_that_important"),
                                    Loc.S("command_processor.we_could_be_a_group_you")
                                );

                                if (Sender.Location != leader.Location)
                                {
                                    DecidedMessage.StoredRevealLocations.Add(leader.Location);
                                }

                                DecidedMessage.ResponseEntitiesForOne.Add(locationName);
                                DecidedMessage.ResponseEntitiesForTwo.Add(l);
                            }
                            else
                            {
                                Location l = GetRandomLocation();
                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])),
                                    Loc.S("command_processor.wherever_they_are_it_is_lost"),
                                    Loc.S("command_processor.they_are_at", ("name", l.Name)),
                                    Loc.S("command_processor.try_finding_a_scholar_at_a"),
                                    Loc.S("command_processor.they_aren_t_that_important"),
                                    Loc.S("command_processor.we_could_be_a_group_you")
                                );

                                DecidedMessage.ResponseEntitiesForTwo.Add(l);
                            }
                        }
                        if (DecidedMessage == null)
                        {
                            PotentialAnimation = "inquiry";

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.would_you_tell_me_where_i", ("subjects", Subjects[0].ReferredToNames[0])), // content
                                Loc.S("command_processor.sorry_i_don_t_know"), // truthful/compliant response
                                Loc.S("command_processor.sorry_i_don_t_know"), // made up/denial response
                                Loc.S("command_processor.sorry_i_don_t_know"), // unknowing/confused response
                                Loc.S("command_processor.sorry_i_don_t_know"), // derailing response
                                Loc.S("command_processor.sorry_i_don_t_know") // flattering response
                            );
                        }


                        if (DecidedMessage.IgnorantResponse == Loc.En("command_processor.try_finding_a_scholar_at_a"))
                        {
                            string unknowingResponse;

                            var truthProfessions = new HashSet<string>
{
    "scholar", "mage", "engineer", "entertainer", "artificer", "bard", "sage", "luminary",
    "warlock", "sorcerer", "necromancer", "spatiomancer", "perceptomancer", "conjumancer",
    "fractalmancer", "archmage", "magician", "archbard", "archsage", "archluminary", "archartificer", "scribe"
};

                            var populatedLibraries = Game1.GameWorld.AllLocations
                                .SelectMany(l => l.AllStructures)
                                .Where(s => s.Type == "library")
                                .Where(s =>
                                {
                                    var district = s.Block?.District;
                                    if (district == null)
                                    {
                                        return false;
                                    }

                                    // Only check rooms if in same district as sender
                                    if (district == Sender.Block.District)
                                    {
                                        return s.Rooms.Any(r =>
                                            r.Architects.Any(a => a.IsAlive && truthProfessions.Contains(a.Profession)));
                                    }

                                    // Otherwise, assume it's potentially populated
                                    return true;
                                })
                                .OrderBy(s =>
                                {
                                    if (s.Block.District == Sender.Block.District)
                                    {
                                        return 0;
                                    }
                                    if (s.Block.District.Location == Sender.Block.District.Location)
                                    {
                                        return 1;
                                    }
                                    return 2;
                                })
                                .ToList();



                            if (populatedLibraries.Any())
                            {
                                var closestLibrary = populatedLibraries.First();

                                if (closestLibrary.Block.District == Sender.Block.District)
                                {
                                    // Calculate direction to the library
                                    double deltaX = closestLibrary.Block.X - Sender.Block.X;
                                    double deltaZ = -(closestLibrary.Block.Z - Sender.Block.Z); // Invert Z-axis like elsewhere
                                    double angle = Math.Atan2(deltaZ, deltaX) * (180 / Math.PI);
                                    if (angle < 0)
                                    {
                                        angle += 360;
                                    }
                                    string direction = GetDirectionFromAngle(angle);

                                    var helpfulArchitect = closestLibrary.Rooms
                                        .SelectMany(r => r.Architects)
                                        .FirstOrDefault(a => a.IsAlive && truthProfessions.Contains(a.Profession));

                                    if (helpfulArchitect != null)
                                    {
                                        unknowingResponse = Loc.En("command_processor.try_finding_at_the_library_of", ("helpfulArchitect", helpfulArchitect.Name), ("closestLibrary", closestLibrary.Name), ("direction", direction), ("pronoun", helpfulArchitect.Pronoun), ("T", Game1.Capitalize(helpfulArchitect.Pronoun)));
                                        DecidedMessage.StoredKnownArchs.Add(helpfulArchitect);
                                        DecidedMessage.ResponseEntitiesForOne.Add(helpfulArchitect);
                                        DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary);
                                    }
                                    else
                                    {
                                        // Fallback message, unlikely to be reached
                                        unknowingResponse = Loc.En("command_processor.try_visiting_the_library_of_here", ("closestLibrary", closestLibrary.Name), ("direction", direction));
                                        DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary);
                                    }
                                }

                                else if (closestLibrary.Block.District.Location == Sender.Block.District.Location)
                                {
                                    unknowingResponse = Loc.En("command_processor.try_finding_the_library_in_the", ("closestLibrary", closestLibrary.Name), ("district", closestLibrary.Block.District.Name));
                                    DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary.Block.District);
                                    DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary);
                                }
                                else
                                {
                                    unknowingResponse = Loc.En("command_processor.try_finding_the_library_at_the", ("closestLibrary", closestLibrary.Name), ("district", closestLibrary.Block.District.Name), ("location", closestLibrary.Block.District.Location.Name));
                                    DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary.Block.District.Location);
                                    DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary.Block.District);
                                    DecidedMessage.ResponseEntitiesForOne.Add(closestLibrary);
                                }
                            }
                            else
                            {
                                unknowingResponse = Loc.En("command_processor.try_finding_a_scholar_at_a");
                            }


                            DecidedMessage.IgnorantResponse = unknowingResponse;
                        }

                    }


                    // Method to calculate direction from delta


                    else if (MessageID == "ask_generic_directions")
                    {
                        string thing = Subjects[0].ReferredToNames[0];
                        (Location nearestLocation, District nearestDistrict, Block nearestBlock, Room nearestRoom) = Sender.Block.FindNearestThing(thing);
                        PotentialAnimation = "inquiry";

                        if (nearestBlock != null)
                        {
                            //search up omega shiba inu
                            
                            if(thing == "stronghold" || thing == "monument" )
                            {
                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i_2", ("thing", thing)), // content
                                    Loc.S("command_processor.i_m_not_sure_i_know"), // truthful/compliant response
                                    Loc.S("command_processor.i_m_not_sure_i_know"), // made up/denial response
                                    Loc.S("command_processor.i_m_not_sure_i_know"), // unknowing/confused response
                                    Loc.S("command_processor.i_m_not_sure_i_know"), // derailing response
                                    Loc.S("command_processor.i_m_not_sure_i_know") // flattering response
                                );
                            }
                            else if (nearestDistrict == Sender.District)
                            {
                                // Calculate direction
                                double deltaX = nearestBlock.X - Sender.Block.X;
                                double deltaZ = -(nearestBlock.Z - Sender.Block.Z); // Invert Z-axis
                                double angle = Math.Atan2(deltaZ, deltaX) * (180 / Math.PI);
                                if (angle < 0)
                                {
                                    angle += 360;
                                }
                                LocString direction = GetDirectionFromAngle(angle);

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i_2", ("thing", thing)), // content
                                    Loc.S("command_processor.yes_you_need_to_travel_to", ("direction", direction), ("thing", thing)), // truthful/compliant response
                                    Loc.S("command_processor.yes_you_need_to_travel_to_2", ("get_random_direction", GetRandomDirection()), ("thing", thing)), // made up/denial response
                                    Loc.S("command_processor.no_i_don_t_know_unfortunately"), // unknowing/confused response
                                    Loc.S("command_processor.you_don_t_look_like_you", ("thing", thing)), // derailing response
                                    Loc.S("command_processor.you_don_t_need_a_as", ("thing", thing)) // flattering response
                                );
                            }
                            else if (nearestLocation == Sender.Location)
                            {
                                // It's in a different district but at this location
                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i_2", ("thing", thing)), // content
                                    Loc.S("command_processor.yes_you_need_to_go_to", ("nearest_district", nearestDistrict.Name), ("thing", thing)), // truthful/compliant response
                                    Loc.S("command_processor.yes_you_need_to_travel_to_2", ("get_random_direction", GetRandomDirection()), ("thing", thing)), // made up/denial response
                                    Loc.S("command_processor.no_i_don_t_know_unfortunately"), // unknowing/confused response
                                    Loc.S("command_processor.you_don_t_look_like_you", ("thing", thing)), // derailing response
                                    Loc.S("command_processor.you_don_t_need_a_as", ("thing", thing)) // flattering response
                                );

                                DecidedMessage.ResponseEntitiesForOne.Add(nearestDistrict);
                            }
                            else
                            {
                                // it's at a different location Calculate direction
                                double deltaX = nearestLocation.Region.X - Sender.Location.Region.X;
                                double deltaZ = (nearestLocation.Region.Z - Sender.Location.Region.Z); // Invert Z-axis
                                LocString direction = GetDirectionFromDelta(deltaX, deltaZ);
                                LocString mapUpdated = Loc.S("command_processor.map_updated");

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.would_you_tell_me_where_i_2", ("thing", thing)), // content
                                    Loc.S("command_processor.yes_you_need_to_travel_to_3", ("direction", direction), ("nearest_location", nearestLocation.Name), ("thing", thing), ("map_updated", mapUpdated)), // truthful/compliant response
                                    Loc.S("command_processor.yes_you_need_to_travel_to_2", ("get_random_direction", GetRandomDirection()), ("thing", thing)), // made up/denial response
                                    Loc.S("command_processor.no_i_don_t_know_unfortunately"), // unknowing/confused response
                                    Loc.S("command_processor.you_don_t_look_like_you_2", ("thing", thing)), // derailing response
                                    Loc.S("command_processor.you_don_t_need_a_as", ("thing", thing)) // flattering response
                                );

                                DecidedMessage.ResponseEntitiesForOne.Add(nearestLocation);
                                if (Sender.Location != nearestLocation)
                                {
                                    // Store the location instead of revealing it directly
                                    DecidedMessage.StoredRevealLocations.Add(nearestLocation);
                                }
                            }
                        }
                        else
                        {
                            Location l = GetRandomLocation();

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.would_you_tell_me_where_i_2", ("thing", thing)), // content
                                Loc.S("command_processor.that_knowledge_is_lost_to_time"), // truthful/compliant response
                                Loc.S("command_processor.i_saw_a_at_once", ("thing", thing), ("name", l.Name)), // made up/denial response
                                Loc.S("command_processor.no_i_don_t_know_unfortunately"), // unknowing/confused response
                                Loc.S("command_processor.you_don_t_look_like_you_2", ("thing", thing)), // derailing response
                                Loc.S("command_processor.you_don_t_need_a_as", ("thing", thing)) // flattering response
                            );

                            DecidedMessage.ResponseEntitiesForTwo.Add(l);
                        }
                    }
                    else if (MessageID == "ask_about_something")
                    {
                        string entityType = Subjects[0].GetType().Name;
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        PotentialAnimation = "inquiry";

                        var randomArchitect = GameWorld.AllHistoricalArchitects.GetRandomItem();
                        if (Subjects[0] is Architect Arch)
                        {
                            string genderName;
                            if (Arch.Age > 16)
                            {
                                genderName = Arch.Sex == "male" ? "man" : "woman";
                            }
                            else
                            {
                                genderName = Arch.Sex == "male" ? "boy" : "girl";
                            }

                            string locationName = Arch.HomeLocation != null ? Arch.HomeLocation.Name : Loc.En("command_processor.unknown_location");

                            truthfulResponse = Loc.S("command_processor.is_a_year_old_from_they", ("arch", Arch.Name), ("age", Arch.Age), ("gender_name", genderName), ("location_name", locationName), ("profession", Arch.Profession));

                            // Generate a made-up response
                            string randomGenderName = randomArchitect.Age > 16 ? (randomArchitect.Sex == "male" ? "man" : "woman") : (randomArchitect.Sex == "male" ? "boy" : "girl");
                            string randomLocationName = randomArchitect.Location != null ? randomArchitect.Location.Name : Loc.En("command_processor.unknown_location");
                            madeUpResponse = Loc.S("command_processor.is_a_year_old_from_working", ("random_architect", randomArchitect.Name), ("age", randomArchitect.Age), ("random_gender_name", randomGenderName), ("random_location_name", randomLocationName), ("profession", randomArchitect.Profession));
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.is_a", ("subjects", Subjects[0].ReferredToNames[0]), ("entity_type", entityType));

                            // Generate a made-up response
                            string randomGenderName = randomArchitect.Age > 16 ? (randomArchitect.Sex == "male" ? "man" : "woman") : (randomArchitect.Sex == "male" ? "boy" : "girl");
                            string randomLocationName = randomArchitect.Location != null ? randomArchitect.Location.Name : Loc.En("command_processor.unknown_location");
                            madeUpResponse = Loc.S("command_processor.is_a_year_old_from_working", ("random_architect", randomArchitect.Name), ("age", randomArchitect.Age), ("random_gender_name", randomGenderName), ("random_location_name", randomLocationName), ("profession", randomArchitect.Profession));
                        }


                        var lastEvent = GameWorld.HistoricalEvents.LastOrDefault(e =>
                               e.EventData.Contains(string.IsNullOrEmpty(Subjects[0].Name) ? Subjects[0].ReferredToNames[0] : Subjects[0].Name) && !e.EventData.Contains(Loc.En("location_transfer.arrived_in")));

                        string historicalEvent = "";

                        if (lastEvent != null)
                        {
                            string eventData = lastEvent.EventData;

                            // Find the year inside the parentheses (Month/Year)
                            int startParen = eventData.IndexOf('(');
                            int slash = eventData.IndexOf('/');
                            int endParen = eventData.IndexOf(')');

                            if (startParen != -1 && slash != -1 && endParen != -1 && slash < endParen)
                            {
                                string year = eventData.Substring(slash + 1, endParen - slash - 1).Trim();
                                string mainEvent = eventData.Substring(endParen + 1).Trim();
                                historicalEvent = $"In {year}, {mainEvent}";
                            }
                        }

                        truthfulResponse += " " + historicalEvent;
                        madeUpResponse += " " + historicalEvent;
                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.can_you_tell_me_about", ("subjects", Subjects[0].ReferredToNames[0])), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.i_m_not_sure_sorry"), //unknowing/confused response
                            Loc.S("command_processor.why_do_you_care_so_much"), //derailing response
                            Loc.S("command_processor.why_talk_about_when_we_could", ("subjects", Subjects[0].ReferredToNames[0])) //flattering response
                        );

                        DecidedMessage.ResponseEntitiesForOne.Add(Subjects[0]);
                        DecidedMessage.ResponseEntitiesForTwo.Add(randomArchitect);
                    }
                    else if (MessageID == "ask_ruler")
                    {
                        PotentialAnimation = "inquiry";

                        if (Sender.Location.Government != null)
                        {
                            Entity truthfulGovernment = Sender.Location.Government;
                            var filteredLocations = GameWorld.AllLocations
                                .Where(location => location.Government != null)
                                .ToList();

                            var randomLocation = filteredLocations[Game1.GameWorld.rnd.Next(filteredLocations.Count)];

                            Entity madeUpGovernment = randomLocation.Government;

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.who_rules_this_place"), //content
                                Loc.S("command_processor.is_our_government", ("truthful_government", truthfulGovernment.Name)), //truthful/compliant response
                                Loc.S("command_processor.is_our_government_2", ("made_up_government", madeUpGovernment.Name)), //made up/denial response
                                Loc.S("command_processor.i_m_not_sure_sorry"), //unknowing/confused response
                                Loc.S("command_processor.anarchy_is_truly_superior"), //derailing response
                                Loc.S("command_processor.i_m_not_sure_do_you") //flattering response
                            );

                            DecidedMessage.ResponseEntitiesForOne.Add(truthfulGovernment);
                            DecidedMessage.ResponseEntitiesForTwo.Add(madeUpGovernment);
                        }
                        else
                        {
                            // Lie with some other place's government (any place that has one).
                            var governedLocations = GameWorld.AllLocations.Where(location => location.Government != null).ToList();
                            Entity madeUpGovernment = governedLocations.Count > 0 ? governedLocations[Game1.GameWorld.rnd.Next(governedLocations.Count)].Government : null;

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.who_rules_this_place"), //content
                                Loc.S("command_processor.we_are_an_anarcho_syndicalist_commune"), //truthful/compliant response
                                (madeUpGovernment != null ? Loc.S("command_processor.is_our_government_2", ("made_up_government", madeUpGovernment.Name)) : Loc.S("command_processor.the_council_of_shibas_rules_here")), //made up/denial response
                                Loc.S("command_processor.i_m_not_sure_sorry"), //unknowing/confused response
                                Loc.S("command_processor.anarchy_is_truly_superior"), //derailing response
                                Loc.S("command_processor.i_m_not_sure_do_you") //flattering response
                            );

                            if (madeUpGovernment != null)
                            {
                                DecidedMessage.ResponseEntitiesForTwo.Add(madeUpGovernment);
                            }
                        }
                    }
                    else if (MessageID == "ask_trade")
                    {
                        (Location nearestLocation, District nearestDistrict, Block nearestBlock, Room nearestRoom) = Sender.Block.FindNearestThing("market");

                        PotentialAnimation = "inquiry";


                        if (nearestBlock != null && nearestLocation == Sender.Location)
                        {
                            // Calculate direction if in the same district
                            if (nearestDistrict == Sender.Block.District)
                            {
                                double deltaX = nearestBlock.X - Sender.Block.X;
                                double deltaZ = nearestBlock.Z - Sender.Block.Z;
                                string direction = GetDirectionFromDelta(deltaX, deltaZ);


                                LocString TruthfulResponsse = "";
                                if (Sender.Structure != null && Sender.Structure.Type == "market")
                                {
                                    TruthfulResponsse = Loc.S("command_processor.yes_but_we_are_just_here");
                                }
                                else
                                {
                                    TruthfulResponsse = Loc.S("command_processor.we_have_a_market_dedicated_to_2", ("direction", direction));
                                }

                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.i_d_like_to_trade"), //content
                                    TruthfulResponsse, //truthful/compliant response
                                    Loc.S("command_processor.we_don_t_do_trade_here"), //made up/denial response
                                    Loc.S("command_processor.what_is_trade"), //unknowing/confused response
                                    Loc.S("command_processor.i_prefer_communism"), //derailing response
                                    Loc.S("command_processor.you_look_valuable") //flattering response
                                );
                            }
                            else
                            {
                                DecidedMessage = new Message
                                (
                                    Sender, Receiver, Subjects, "question", MessageID,
                                    Loc.S("command_processor.i_d_like_to_trade"), //content
                                    Loc.S("command_processor.we_have_a_market_dedicated_to", ("nearest_district", nearestDistrict.Name)), //truthful/compliant response
                                    Loc.S("command_processor.we_don_t_do_trade_here"), //made up/denial response
                                    Loc.S("command_processor.what_is_trade"), //unknowing/confused response
                                    Loc.S("command_processor.i_prefer_communism"), //derailing response
                                    Loc.S("command_processor.you_look_valuable") //flattering response
                                );

                                DecidedMessage.ResponseEntitiesForTwo.Add(nearestDistrict);
                            }
                        }
                        else
                        {
                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.i_d_like_to_trade"), //content
                                Loc.S("command_processor.we_don_t_have_a_dedicated"), //truthful/compliant response
                                Loc.S("command_processor.we_don_t_do_trade_here"), //made up/denial response
                                Loc.S("command_processor.what_is_trade"), //unknowing/confused response
                                Loc.S("command_processor.i_prefer_communism"), //derailing response
                                Loc.S("command_processor.you_look_valuable") //flattering response
                            );
                        }
                    }
                    else if (MessageID == "ask_them_join")
                    {

                        PotentialAnimation = "inquiry";

                        // Collect all personalities from the Active Party (flattening all lists)
                        List<string> existingPersonalities = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects
                            .SelectMany(a => a.Personalities)
                            .ToList();

                        // Get the requested person's personalities (Receiver in this case)
                        List<string> newPersonalities = Receiver.Personalities;

                        // Find conflicting personalities
                        var conflictingPersonalities = existingPersonalities.Intersect(newPersonalities).ToList();

                        LocString denialResponse;

                        if (conflictingPersonalities.Any()) // Only use personality denial if it's the main issue
                        {
                            string chosenPersonality = conflictingPersonalities[Game1.GameWorld.rnd.Next(conflictingPersonalities.Count)];
                            string template = personalityDenials[chosenPersonality][Game1.GameWorld.rnd.Next(3)];

                            // Find who is the conflicting party member
                            var conflictingMember = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects
                                .FirstOrDefault(a => a.Personalities.Contains(chosenPersonality));

                            string replacementName = (conflictingMember != null && conflictingMember != Sender)
                                ? conflictingMember.Name // Refer to the actual conflicting member
                                : "you"; // Default to "you" if it's the asker

                            denialResponse = template.Replace("^p", replacementName);
                        }
                        else
                        {
                            denialResponse = Loc.S("command_processor.sorry_i_belong_here");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "request", MessageID,
                            Loc.S("command_processor.join_me_on_my_quest"), // Content
                            Loc.S("command_processor.i_would_be_honored_i_accept"), // Truthful/Compliant Response
                            denialResponse, // Updated Denial Response
                            Loc.S("command_processor.what_where"), // Unknowing/Confused Response
                            Loc.S("command_processor.if_one_could_even_call_it"), // Derailing Response
                            Loc.S("command_processor.if_it_means_i_spend_more") // Flattering Response
                        );
                    }
                    else if (MessageID == "ask_to_join")
                    {
                        PotentialAnimation = "inquiry";

                        // Collect all personalities from the Active Party (flattening all lists)
                        List<string> existingPersonalities = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects
                            .SelectMany(a => a.Personalities)
                            .ToList();

                        // Get the requested person's personalities (Sender in this case)
                        List<string> newPersonalities = Sender.Personalities;

                        // Find conflicting personalities
                        var conflictingPersonalities = existingPersonalities.Intersect(newPersonalities).ToList();

                        LocString denialResponse;

                        if (conflictingPersonalities.Any()) // Only use personality denial if it's the main issue
                        {
                            string chosenPersonality = conflictingPersonalities[Game1.GameWorld.rnd.Next(conflictingPersonalities.Count)];
                            string template = personalityDenials[chosenPersonality][Game1.GameWorld.rnd.Next(3)];

                            // Find who is the conflicting party member
                            var conflictingMember = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects
                                .FirstOrDefault(a => a.Personalities.Contains(chosenPersonality));

                            string replacementName = (conflictingMember != null && conflictingMember != Sender)
                                ? conflictingMember.Name // Refer to the actual conflicting member
                                : "you"; // Default to "you" if it's the asker

                            denialResponse = template.Replace("^p", replacementName);
                        }
                        else
                        {
                            denialResponse = Loc.S("command_processor.sorry_we_aren_t_looking_for");
                        }

                        LocString response = ((Receiver.Group != null) ? Loc.S("command_processor.yes_welcome_to", ("group", Receiver.Group.Name)) : Loc.S("command_processor.yes_welcome_to_my_new_group"));

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.may_i_join_your_group"), // Content
                            response, // Truthful/Compliant Response
                            denialResponse, // Updated Denial Response
                            Loc.S("command_processor.what_what_group"), // Unknowing/Confused Response
                            Loc.S("command_processor.can_i_join_your_group"), // Derailing Response
                            Loc.S("command_processor.if_it_means_you_spend_more") // Flattering Response
                        );

                        if (Receiver.Group != null)
                        {
                            DecidedMessage.ResponseEntitiesForOne.Add(Receiver.Group);
                        }
                    }
                    else if (MessageID == "ask_current_structure")
                    {
                        PotentialAnimation = "inquiry";

                        Structure currentStructure = Receiver.Structure;
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        string historicalEvent = "";

                        // Generate a made-up response
                        var randomEvent = GameWorld.HistoricalEvents.Count > 0 ? GameWorld.HistoricalEvents[Game1.GameWorld.rnd.Next(GameWorld.HistoricalEvents.Count())].EventData : "";

                        if (currentStructure != null)
                        {
                            // Get the last historical event related to the current structure
                            var lastEvent = string.IsNullOrEmpty(currentStructure.Name) ? null : GameWorld.HistoricalEvents.LastOrDefault(e => e.EventData != null && e.EventData.Contains(currentStructure.Name));
                            if (lastEvent != null)
                            {
                                historicalEvent = $" {lastEvent.EventData}";
                            }

                            truthfulResponse = Loc.S("command_processor.you_are_in", ("current_structure", currentStructure.Name), ("historical_event", historicalEvent));

                            madeUpResponse = Loc.S("command_processor.you_are_in_2", ("current_structure", currentStructure.Name), ("random_event", randomEvent));
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.we_are_outside");
                            madeUpResponse = Loc.S("command_processor.the_structure_of_reality_which_binds");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.can_you_tell_me_about_this"), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.i_don_t_know_what_this"), //unknowing/confused response
                            Loc.S("command_processor.why_do_you_want_to_know"), //derailing response
                            Loc.S("command_processor.wherever_we_are_it_suits_you") //flattering response
                        );

                        if (currentStructure != null)
                        {
                            DecidedMessage.ResponseEntitiesForOne.Add(currentStructure);
                            DecidedMessage.ResponseEntitiesForTwo.Add(currentStructure);
                        }
                    }
                    else if (MessageID == "ask_location")
                    {
                        PotentialAnimation = "inquiry";

                        Location location = Receiver.Location;
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        string historicalEvent = "";

                        var randomLocation = GameWorld.AllLocations[Game1.GameWorld.rnd.Next(GameWorld.AllLocations.Count())];
                        var randomEvent = GameWorld.HistoricalEvents[Game1.GameWorld.rnd.Next(GameWorld.HistoricalEvents.Count())];

                        if (location != null)
                        {
                            // Get the last historical event related to the current structure
                            var lastEvent = GameWorld.HistoricalEvents.LastOrDefault(e => e.EventData.Contains(location.Name) && !e.EventData.Contains(Loc.En("location_transfer.arrived_in")));
                            if (lastEvent != null)
                            {
                                historicalEvent = $" {lastEvent.EventData}";
                            }

                            truthfulResponse = Loc.S("command_processor.you_are_at", ("location", location.Name), ("historical_event", historicalEvent));

                            madeUpResponse = Loc.S("command_processor.you_are_in_3", ("random_location", randomLocation.Name), ("event_data", randomEvent.EventData));
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.are_we_even_in_reality");
                            madeUpResponse = Loc.S("command_processor.our_location_is_irrelevant_to_reality");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.can_you_tell_me_about_this_2"), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.i_don_t_know_what_this_2"), //unknowing/confused response
                            Loc.S("command_processor.why_do_you_care"), //derailing response
                            Loc.S("command_processor.wherever_we_are_it_suits_you") //flattering response
                        );

                        if (location != null)
                        {
                            DecidedMessage.ResponseEntitiesForOne.Add(location);
                            DecidedMessage.ResponseEntitiesForTwo.Add(randomLocation);
                        }
                    }
                    else if (MessageID == "ask_group")
                    {
                        PotentialAnimation = "inquiry";

                        // their group, and the faction it answers to (if any)
                        LocString Say(Group g, Faction f) => g == null && f == null ? Loc.S("command_processor.group_none")
                            : f == null ? Loc.S("command_processor.group_only", ("group", g.Name))
                            : g == null ? Loc.S("command_processor.group_faction_only", ("faction", f.Name))
                            : Loc.S("command_processor.group_and_faction", ("group", g.Name), ("faction", f.Name));

                        var realFaction = FactionLife.FactionOf(Receiver);
                        var groups = GameWorld.Groups.Where(g => g != null && g != Receiver.Group && !string.IsNullOrEmpty(g.Name)).ToList();
                        var fakeGroup = groups.Count > 0 ? groups[Game1.GameWorld.rnd.Next(groups.Count)] : null;
                        var factions = GameWorld.AllFactions.Where(f => f != null && !f.Dissolved && f != realFaction).ToList();
                        var fakeFaction = factions.Count > 0 && Game1.GameWorld.rnd.Next(2) == 0 ? factions[Game1.GameWorld.rnd.Next(factions.Count)] : null;

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.what_group_are_you_in"), //content
                            Say(Receiver.Group, realFaction), //truthful/compliant response
                            Say(fakeGroup, fakeFaction), //made up/denial response
                            Loc.S("command_processor.i_m_not_sure_sorry"), //unknowing/confused response
                            Loc.S("command_processor.group_derail"), //derailing response
                            Loc.S("command_processor.group_flatter") //flattering response
                        );
                        if (Receiver.Group != null)
                        {
                            DecidedMessage.ResponseEntitiesForOne.Add(Receiver.Group);
                        }
                        if (fakeGroup != null)
                        {
                            DecidedMessage.ResponseEntitiesForTwo.Add(fakeGroup);
                        }
                    }
                    else if (MessageID == "ask_profession")
                    {
                        PotentialAnimation = "inquiry";

                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";

                        truthfulResponse = Loc.S("command_processor.i_am_a", ("profession", Receiver.Profession));

                        // Generate a made-up response
                        var randomArchitect = GameWorld.AllHistoricalArchitects.GetRandomItem();
                        madeUpResponse = Loc.S("command_processor.i_am_a", ("profession", randomArchitect.Profession));

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.what_is_your_profession"), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.what_is_a_profession"), //unknowing/confused response
                            Loc.S("command_processor.i_believe_that_to_be_irrelevant"), //derailing response
                            Loc.S("command_processor.it_s_not_as_interesting_as") //flattering response
                        );

                    }
                    else if (MessageID == "ask_traveling")
                    {
                        PotentialAnimation = "inquiry";

                        string truthfulResponse = "";
                        LocString madeUpResponse = Loc.S("command_processor.i_m_going_nowhere_in_particular");

                        truthfulResponse = Receiver.MigrationReason;

                        if (String.IsNullOrEmpty(truthfulResponse))
                        {
                            truthfulResponse = Loc.En("command_processor.i_m_not_headed_anywhere_far");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.where_are_you_traveling_to"), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.what_do_you_mean"), //unknowing/confused response
                            Loc.S("command_processor.life_is_like_a_road_we"), //derailing response
                            Loc.S("command_processor.nowhere_can_i_travel_with_you") //flattering response
                        );


                        foreach (Location l in Game1.GameWorld.AllLocations)
                        {
                            if (truthfulResponse.Contains(l.Name))
                            {
                                DecidedMessage.ResponseEntitiesForOne.Add(l);
                            }
                        }
                    }
                    else if (MessageID == "greet")
                    {
                        PotentialAnimation = "generalresponse";

                        string[] greetings = { "Hello", Loc.En("command_processor.hail"), Loc.En("command_processor.greetings"), Loc.En("command_processor.salutations"), "Hey", Loc.En("command_processor.good_day") };
                        string randomGreeting = greetings[Game1.GameWorld.rnd.Next(greetings.Length)];

                        LocString greetingContent = Sender.KnownArchitects.Contains(Receiver) ?
                                                 $"{randomGreeting}, {Receiver.Name}." :
                                                 $"{randomGreeting}, {Receiver.Profession}.";

                        // a compliant reply greets back, mirroring the greeting it was given
                        string senderAddress = Receiver.KnownArchitects.Contains(Sender) ? Sender.Name : Sender.Profession;
                        string[] replies =
                        {
                            Loc.En("command_processor.to_you_as_well", ("randomGreeting", randomGreeting), ("senderAddress", senderAddress)),
                            Loc.En("command_processor.well_met", ("randomGreeting", randomGreeting), ("senderAddress", senderAddress)),
                            Loc.En("command_processor.and_to_you", ("randomGreeting", randomGreeting.ToLower()), ("senderAddress", senderAddress)),
                            Loc.En("command_processor.it_is_good_to_see_you", ("randomGreeting", randomGreeting), ("senderAddress", senderAddress))
                        };
                        LocString truthfulResponse = replies[Game1.GameWorld.rnd.Next(replies.Length)];
                        LocString denialResponse = Loc.S("command_processor.do_not_speak_to_me", ("profession", Sender.Profession));
                        LocString confusedResponse = Loc.S("command_processor.um_do_i_know_you", ("greetings", greetings[Game1.GameWorld.rnd.Next(greetings.Length)]));
                        LocString derailingResponse = Loc.S("command_processor.spare_me_the_formalities");
                        LocString flatteringResponse = Loc.S("command_processor.ah_your_presence_brightens_my_day", ("choice", (Receiver.KnownArchitects.Contains(Sender) ? Sender.Name : Sender.Profession)));

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "request", MessageID,
                            greetingContent, // content
                            truthfulResponse, // truthful/compliant response
                            denialResponse, // made up/denial response
                            confusedResponse, // unknowing/confused response
                            derailingResponse, // derailing response
                            flatteringResponse // flattering response
                        );
                    }

                    else if (MessageID == "farewell")
                    {
                        PotentialAnimation = "generalresponse";

                        string[] farewells = { Loc.En("command_processor.goodbye"), Loc.En("command_processor.farewell"), Loc.En("command_processor.see_you"), Loc.En("command_processor.take_care"), Loc.En("command_processor.adieu"), Loc.En("command_processor.until_next_time") };
                        string randomFarewell = farewells[Game1.GameWorld.rnd.Next(farewells.Length)];

                        LocString farewellContent = Sender.KnownArchitects.Contains(Receiver) ?
                                                 $"{randomFarewell}, {Receiver.Name}." :
                                                 $"{randomFarewell}, {Receiver.Profession}.";

                        LocString truthfulResponse = randomFarewell + ", " +
                                                  (Receiver.KnownArchitects.Contains(Sender) ? Sender.Name : Sender.Profession) + ".";
                        LocString denialResponse = Loc.S("command_processor.oh", ("farewells", farewells[Game1.GameWorld.rnd.Next(farewells.Length)]), ("choice", (Receiver.KnownArchitects.Contains(Sender) ? Sender.Name : Sender.Profession)));
                        LocString confusedResponse = Loc.S("command_processor.i_guess_this_is_goodbye");
                        LocString derailingResponse = Loc.S("command_processor.finally_some_peace_and_quiet");
                        LocString flatteringResponse = Loc.S("command_processor.i_miss_you_already", ("choice", (Receiver.KnownArchitects.Contains(Sender) ? Sender.Name : Sender.Profession)));

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            farewellContent, // content
                            truthfulResponse, // truthful/compliant response
                            denialResponse, // made up/denial response
                            confusedResponse, // unknowing/confused response
                            derailingResponse, // derailing response
                            flatteringResponse // flattering response
                        );
                    }

                    else if (MessageID == "thank")
                    {
                        PotentialAnimation = "generalresponse";

                        string[] thanks = { Loc.En("command_processor.thank_you"), Loc.En("command_processor.i_am_grateful"), Loc.En("command_processor.many_thanks"), Loc.En("command_processor.i_appreciate_it"), Loc.En("command_processor.you_have_my_gratitude") };
                        string randomThank = thanks[Game1.GameWorld.rnd.Next(thanks.Length)];

                        LocString thankContent = Sender.KnownArchitects.Contains(Receiver) ?
                                              $"{randomThank}, {Receiver.Name}." :
                                              $"{randomThank}, {Receiver.Profession}.";

                        LocString truthfulResponse = Loc.S("command_processor.you_are_most_welcome");
                        LocString denialResponse = Loc.S("command_processor.it_was_nothing_really");
                        LocString confusedResponse = Loc.S("command_processor.why_are_you_thanking_me");
                        LocString derailingResponse = Loc.S("command_processor.enough_of_the_formalities");
                        LocString flatteringResponse = Loc.S("command_processor.your_gratitude_is_greatly_appreciated");

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            thankContent, // content
                            truthfulResponse, // truthful/compliant response
                            denialResponse, // made up/denial response
                            confusedResponse, // unknowing/confused response
                            derailingResponse, // derailing response
                            flatteringResponse // flattering response
                        );
                    }
                    else if (MessageID == "apologize")
                    {
                        PotentialAnimation = "generalresponse";

                        string[] apologies = { Loc.En("command_processor.i_am_sorry"), Loc.En("command_processor.i_sincerely_apologize"), Loc.En("command_processor.sincerest_apologies"), Loc.En("command_processor.my_apologies"), Loc.En("command_processor.i_apologize") };
                        string randomApology = apologies[Game1.GameWorld.rnd.Next(apologies.Length)];

                        LocString apologyContent = Sender.KnownArchitects.Contains(Receiver) ?
                                                $"{randomApology}, {Receiver.Name}." :
                                                $"{randomApology}, {Receiver.Profession}.";

                        LocString truthfulResponse = Loc.S("command_processor.it_is_alright_i_forgive_you");
                        LocString denialResponse = Loc.S("command_processor.there_is_nothing_to_forgive");
                        LocString confusedResponse = Loc.S("command_processor.why_are_you_apologizing");
                        LocString derailingResponse = Loc.S("command_processor.about_time");
                        LocString flatteringResponse = Loc.S("command_processor.oh_don_t_worry_about_it");

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "request", MessageID,
                            apologyContent, // content
                            truthfulResponse, // truthful/compliant response
                            denialResponse, // made up/denial response
                            confusedResponse, // unknowing/confused response
                            derailingResponse, // derailing response
                            flatteringResponse // flattering response
                        );
                    }

                    else if (MessageID == "ask_health")
                    {
                        PotentialAnimation = "inquiry";

                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";

                        if (Receiver is Architect architect)
                        {
                            truthfulResponse = GenerateHealthReport(architect);
                            madeUpResponse = GenerateMadeUpHealthReport(architect);
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.i_cannot_assess_your_health");
                            madeUpResponse = Loc.S("command_processor.i_cannot_assess_your_health");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.how_are_you_feeling"), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.i_m_not_sure_how_to"), //unknowing/confused response
                            Loc.S("command_processor.health_is_a_state_of_mind"), //derailing response
                            Loc.S("command_processor.fine_i_m_fine") //flattering response
                        );
                    }
                    else if (MessageID == "ask_news")
                    {
                        PotentialAnimation = "inquiry";
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        LocString flatteringResponse = Loc.S("command_processor.you_arrived_here");

                        // Get the latest 5
                        List<Event> latestEvents = GameWorld.HistoricalEvents
                            .Where(e => e.Region?.Location != null && e.Region.Location == Sender.Location && e.Significant)
                            .TakeLast(5)
                            .ToList();

                        if (latestEvents.Count() > 0)
                        {
                            Event randomEvent = latestEvents[Game1.GameWorld.rnd.Next(latestEvents.Count)];
                            Event randomMadeUpEvent = null;

                            truthfulResponse = Loc.S("command_processor.recently", ("event_data", randomEvent.EventData));

                            // First, search for significant events at a random location
                            var randomLocation = GameWorld.AllLocations[Game1.GameWorld.rnd.Next(GameWorld.AllLocations.Count)];
                            var randomLocationEvents = GameWorld.HistoricalEvents
                                .Where(e => e.Region?.Location != null && e.Region.Location == randomLocation && e.Significant)
                                .TakeLast(5)
                                .ToList();

                            // If no significant events found, search again without significance filter
                            if (randomLocationEvents.Count == 0)
                            {
                                randomLocationEvents = GameWorld.HistoricalEvents
                                    .Where(e => e.Region?.Location != null && e.Region.Location == randomLocation)
                                    .TakeLast(5)
                                    .ToList();
                            }

                            // Generate the made-up response based on found events or fallback
                            if (randomLocationEvents.Count > 0)
                            {
                                randomMadeUpEvent = randomLocationEvents[Game1.GameWorld.rnd.Next(randomLocationEvents.Count)];
                                madeUpResponse = Loc.S("command_processor.recently", ("event_data", randomMadeUpEvent.EventData));
                            }
                            else
                            {
                                madeUpResponse = Loc.S("command_processor.nothing_too_interesting_has_happened_here");
                            }




                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.what_s_the_latest_news_here"), //content
                                truthfulResponse, //truthful/compliant response
                                madeUpResponse, //made up/denial response
                                Loc.S("command_processor.i_m_not_sure_sorry"), //unknowing/confused response
                                Loc.S("command_processor.the_future_is_more_important_than"), //derailing response
                                flatteringResponse //flattering response
                            );
                            if (randomEvent != null)
                            {
                                randomEvent.Entities.RemoveMissing();
                                DecidedMessage.ResponseEntitiesForOne.AddRange(randomEvent.Entities);
                            }
                            if (randomMadeUpEvent != null)
                            {
                                randomMadeUpEvent.Entities.RemoveMissing();
                                DecidedMessage.ResponseEntitiesForTwo.AddRange(randomMadeUpEvent.Entities);
                            }
                        }

                        else
                        {
                            truthfulResponse = Loc.S("command_processor.nothing_too_interesting_has_happened_here");
                            madeUpResponse = Loc.S("command_processor.nothing_too_interesting_has_happened_here");

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.what_s_the_latest_news_here"), //content
                                truthfulResponse, //truthful/compliant response
                                madeUpResponse, //made up/denial response
                                Loc.S("command_processor.i_m_not_sure_sorry"), //unknowing/confused response
                                Loc.S("command_processor.the_future_is_more_important_than"), //derailing response
                                flatteringResponse //flattering response
                            );
                        }

                    }

                    else if (MessageID == "challenge")
                    {
                        PotentialAnimation = "request";
                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "request", MessageID,
                            Loc.S("command_processor.i_challenge_you_to_a_duel"), //content
                            Loc.S("command_processor.i_accept_your_challenge"), //truthful/compliant response
                            Loc.S("command_processor.i_am_not_interested_at_this"), //made up/denial response
                            Loc.S("command_processor.why_would_we_need_to_fight"), //unknowing/confused response
                            Loc.S("command_processor.fighting_solves_nothing"), //derailing response
                            Loc.S("command_processor.i_don_t_think_i_can") //flattering response
                        );
                    }

                    else if (MessageID == "ask_story")
                    {
                        PotentialAnimation = "inquiry";
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        string receiverName = Receiver.Name;

                        // Nameless people have no story of their own (an empty name would match every event).
                        var truthfulEvents = string.IsNullOrWhiteSpace(receiverName) ? new List<Event>() : GameWorld.HistoricalEvents
                            .Where(e => e.EventData != null && e.EventData.Contains(receiverName))
                            .TakeLast(5)
                            .ToList();

                        var truthfulLines = new List<string>();
                        var truthfulEntities = new EntityList<Entity>();

                        foreach (var ev in truthfulEvents)
                        {
                            int endIndex = ev.EventData.IndexOf(") ") + 2;
                            string processedEvent = ev.EventData.Substring(endIndex).Replace(receiverName, "I");
                            int yearStart = ev.EventData.IndexOf("/") + 1;
                            int yearEnd = ev.EventData.IndexOf(")", yearStart);
                            string year = ev.EventData.Substring(yearStart, yearEnd - yearStart);

                            truthfulLines.Add($"In {year}, {processedEvent}");
                            ev.Entities.RemoveMissing();
                            truthfulEntities.AddRange(ev.Entities);
                        }

                        if (truthfulLines.Count > 0)
                        {
                            truthfulResponse = string.Join(" ", truthfulLines);
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.nothing_too_important_happened_to_me");
                        }

                        // Only borrow stories from people who have a name.
                        var namedArchitects = GameWorld.AllHistoricalArchitects.Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
                        var randomArchitect = namedArchitects.Count > 0 ? namedArchitects[Game1.GameWorld.rnd.Next(namedArchitects.Count)] : null;

                        var madeUpEvents = randomArchitect == null ? new List<Event>() : GameWorld.HistoricalEvents
                            .Where(e => e.EventData != null && e.EventData.Contains(randomArchitect.Name))
                            .TakeLast(5)
                            .ToList();

                        var madeUpLines = new List<string>();
                        var madeUpEntities = new EntityList<Entity>();

                        foreach (var ev in madeUpEvents)
                        {
                            int endIndex = ev.EventData.IndexOf(") ") + 2;
                            string processedEvent = ev.EventData.Substring(endIndex).Replace(randomArchitect.Name, "I");
                            int yearStart = ev.EventData.IndexOf("/") + 1;
                            int yearEnd = ev.EventData.IndexOf(")", yearStart);
                            string year = ev.EventData.Substring(yearStart, yearEnd - yearStart);

                            madeUpLines.Add($"In {year}, {processedEvent}");
                            ev.Entities.RemoveMissing();
                            madeUpEntities.AddRange(ev.Entities);
                        }

                        if (madeUpLines.Count > 0)
                        {
                            madeUpResponse = string.Join(" ", madeUpLines);
                        }
                        else
                        {
                            madeUpResponse = Loc.S("command_processor.nothing_too_important_happened_to_me");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.tell_me_your_story"), // content
                            truthfulResponse,      // truthful/compliant response
                            madeUpResponse,        // made up/denial response
                            Loc.S("command_processor.i_m_not_sure_what_to"), // unknowing/confused response
                            Loc.S("command_processor.stories_are_for_another_time"), // derailing response
                            Loc.S("command_processor.i_d_bet_it_s_not") // flattering response
                        );

                        DecidedMessage.ResponseEntitiesForOne = truthfulEntities; // truthful entities
                        DecidedMessage.ResponseEntitiesForTwo = madeUpEntities;   // lie entities
                    }

                    else if (MessageID == "ask_history")
                    {
                        PotentialAnimation = "inquiry";
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        string subjectName = Subjects[0].Name;

                        // Nameless things have no recorded history (an empty name would match every event).
                        var truthfulEvents = string.IsNullOrWhiteSpace(subjectName) ? new List<Event>() : GameWorld.HistoricalEvents
                            .Where(e => e.EventData != null && e.EventData.Contains(subjectName))
                            .TakeLast(5)
                            .ToList();

                        var truthfulLines = new List<string>();
                        var truthfulEntities = new EntityList<Entity>();

                        foreach (var ev in truthfulEvents)
                        {
                            int endIndex = ev.EventData.IndexOf(") ") + 2;
                            string processedEvent = ev.EventData.Substring(endIndex);
                            int yearStart = ev.EventData.IndexOf("/") + 1;
                            int yearEnd = ev.EventData.IndexOf(")", yearStart);
                            string year = ev.EventData.Substring(yearStart, yearEnd - yearStart);

                            truthfulLines.Add($"In {year}, {processedEvent}");
                            ev.Entities.RemoveMissing();
                            truthfulEntities.AddRange(ev.Entities);
                        }

                        if (truthfulLines.Count > 0)
                        {
                            truthfulResponse = string.Join(" ", truthfulLines);
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.nothing_too_important_happened_here");
                        }

                        var randomLocation = GameWorld.AllLocations[Game1.GameWorld.rnd.Next(GameWorld.AllLocations.Count())];

                        var madeUpEvents = GameWorld.HistoricalEvents
                            .Where(e => e.EventData.Contains(randomLocation.Name))
                            .TakeLast(5)
                            .ToList();

                        var madeUpLines = new List<string>();
                        var madeUpEntities = new EntityList<Entity>();

                        foreach (var ev in madeUpEvents)
                        {
                            int endIndex = ev.EventData.IndexOf(") ") + 2;
                            string processedEvent = ev.EventData.Substring(endIndex);
                            int yearStart = ev.EventData.IndexOf("/") + 1;
                            int yearEnd = ev.EventData.IndexOf(")", yearStart);
                            string year = ev.EventData.Substring(yearStart, yearEnd - yearStart);

                            madeUpLines.Add($"In {year}, {processedEvent}");
                            ev.Entities.RemoveMissing();
                            madeUpEntities.AddRange(ev.Entities);
                        }

                        if (madeUpLines.Count > 0)
                        {
                            madeUpResponse = string.Join(" ", madeUpLines);
                        }
                        else
                        {
                            madeUpResponse = Loc.S("command_processor.nothing_too_important_happened_here");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.can_you_tell_me_about_the"), // content
                            truthfulResponse,     // truthful/compliant response
                            madeUpResponse,       // made up/denial response
                            Loc.S("command_processor.i_m_not_sure_what_to"), // unknowing/confused response
                            Loc.S("command_processor.history_is_best_left_in_the"), // derailing response
                            Loc.S("command_processor.you_arrived") // flattering response
                        );

                        DecidedMessage.ResponseEntitiesForOne = truthfulEntities; // truthful entities
                        DecidedMessage.ResponseEntitiesForTwo = madeUpEntities;   // lie entities
                    }

                    else if (MessageID == "ask_opinion")
                    {
                        PotentialAnimation = "inquiry";
                        string GetOpinionDescription(int opinion)
                        {
                            if (opinion > 75)
                            {
                                return Loc.En("command_processor.think_very_fondly_of");
                            }
                            else if (opinion > 50)
                            {
                                return Loc.En("command_processor.have_a_positive_view_of");
                            }
                            else if (opinion > 25)
                            {
                                return "like";
                            }
                            else if (opinion > 0)
                            {
                                return Loc.En("command_processor.have_a_slightly_positive_opinion_of");
                            }
                            else if (opinion == 0)
                            {
                                return Loc.En("command_processor.feel_neutral_about");
                            }
                            else if (opinion > -25)
                            {
                                return Loc.En("command_processor.dont_really_understand");
                            }
                            else if (opinion > -50)
                            {
                                return "dislike";
                            }
                            else if (opinion > -75)
                            {
                                return Loc.En("command_processor.have_a_negative_view_of");
                            }
                            else
                            {
                                return Loc.En("command_processor.absolutely_detest");
                            }
                        }

                        int opinion;
                        if (Subjects[0] is Architect subjectArchitect)
                        {
                            opinion = Receiver.GetOpinion(subjectArchitect.ArchitectILookLike);
                        }
                        else
                        {
                            opinion = Game1.GameWorld.rnd.Next(-100, 101);
                        }

                        string opinionDescription = GetOpinionDescription(opinion);
                        LocString truthfulResponse = $"I {opinionDescription} {Subjects[0].ReferredToNames[0]}.";
                        LocString madeUpResponse = $"I {GetOpinionDescription(Game1.GameWorld.rnd.Next(-100, 101))} {Subjects[0].ReferredToNames[0]}.";

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.what_do_you_think_of", ("subjects", Subjects[0].ReferredToNames[0])), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.i_m_not_sure_what_to_2"), //unknowing/confused response
                            Loc.S("command_processor.why_do_you_care_about_my"), //derailing response
                            Loc.S("command_processor.i_don_t_know_but_you") //flattering response
                        );

                        DecidedMessage.ResponseEntitiesForOne.Add(Subjects[0]);
                        DecidedMessage.ResponseEntitiesForTwo.Add(Subjects[0]);
                    }
                    else if (MessageID == "ask_interests")
                    {
                        PotentialAnimation = "inquiry";
                        LocString truthfulResponse = "";
                        LocString madeUpResponse = "";
                        LocString derailingResponse = "";

                        // Determine the receiver's highest proficiency
                        if (Receiver.Proficiencies.Count() > 0)
                        {
                            var highestProficiency = Receiver.Proficiencies.OrderByDescending(xp => xp.Item2).First();
                            truthfulResponse = Loc.S("command_processor.i_am_very_interested_in", ("item1", highestProficiency.Item1));
                        }
                        else
                        {
                            truthfulResponse = Loc.S("command_processor.i_am_thinking_about_taking_up");
                        }

                        // Generate a made-up response
                        var randomProficiency = Receiver.Proficiencies.Count() > 0 ? Receiver.Proficiencies[Game1.GameWorld.rnd.Next(Receiver.Proficiencies.Count())] : ("alchemy", Game1.GameWorld.rnd.Next(1, 101));
                        madeUpResponse = Loc.S("command_processor.i_am_very_interested_in", ("item1", randomProficiency.Item1));

                        // Determine the sender's lowest proficiency
                        if (Sender.Proficiencies.Count() > 0)
                        {
                            var lowestProficiency = Sender.Proficiencies.OrderBy(xp => xp.Item2).First();
                            derailingResponse = Loc.S("command_processor.i_can_t_help_but_notice", ("item1", lowestProficiency.Item1));
                        }
                        else
                        {
                            derailingResponse = Loc.S("command_processor.i_can_t_help_but_notice_2");
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.what_are_you_interested_in"), //content
                            truthfulResponse, //truthful/compliant response
                            madeUpResponse, //made up/denial response
                            Loc.S("command_processor.i_m_not_really_sure_yet"), //unknowing/confused response
                            derailingResponse, //derailing response
                            Loc.S("command_processor.you_2") //flattering response
                        );
                    }
                    else if (MessageID == "ask_family")
                    {
                        PotentialAnimation = "inquiry";
                        List<(string, Architect)> Family = new();

                        if (Receiver.Mother != null)
                        {
                            Family.Add(("mother", Receiver.Mother));
                        }
                        if (Receiver.Father != null)
                        {
                            Family.Add(("father", Receiver.Father));
                        }
                        if (Receiver.PaternalGrandMother != null)
                        {
                            Family.Add((Loc.En("command_processor.paternal_grandmother"), Receiver.PaternalGrandMother));
                        }
                        if (Receiver.PaternalGrandFather != null)
                        {
                            Family.Add((Loc.En("command_processor.paternal_grandfather"), Receiver.PaternalGrandFather));
                        }
                        if (Receiver.MaternalGrandMother != null)
                        {
                            Family.Add((Loc.En("command_processor.maternal_grandmother"), Receiver.MaternalGrandMother));
                        }
                        if (Receiver.MaternalGrandFather != null)
                        {
                            Family.Add((Loc.En("command_processor.maternal_grandfather"), Receiver.MaternalGrandFather));
                        }

                        foreach (var sibling in Receiver.Siblings)
                        {
                            if (sibling != null)
                            {
                                string relation = sibling.Sex == "male" ? "brother" : sibling.Sex == "female" ? "sister" : "sibling";
                                Family.Add((relation, sibling));
                            }
                        }

                        LocString truthful = Loc.S("command_processor.i_m_honestly_not_sure");
                        if (Family.Any())
                        {
                            var randomFamily = Family[GameWorld.rnd.Next(Family.Count)];
                            bool alive = randomFamily.Item2.IsAlive;
                            string status = alive ? "have" : "had";
                            truthful = Loc.S("command_processor.i_a_named", ("status", status), ("item1", randomFamily.Item1), ("item2", randomFamily.Item2.Name));
                        }

                        DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.do_you_have_any_family"), // updated question
                                truthful, // dynamic truthful response
                                Loc.S("command_processor.oh_they_re_around_somewhere"), // made up/denial response
                                Loc.S("command_processor.what_is_a_family"), // unknowing/confused response
                                Loc.S("command_processor.we_are_all_family_if_you"), // derailing response
                                Loc.S("command_processor.you_are_my_family") // flattering response
                            );
                    }

                    else if (MessageID == "offer_assistance")
                    {
                        PotentialAnimation = "request";

                        List<string> DeathLocationTypes = new List<string>
    {
        "keep",
        "fortress",
        "monument",
        "sanctum",
        "cove",
        "commune",
        "stronghold",
        "outpost",
        "core",
        "tower",
        "spire"
    };

                        LocString truthfulResponse = "";
                        LocString madeUpResponse = Loc.S("command_processor.nothing_is_wrong");


                        if (Receiver.HookedObjective != null && Receiver.HookedObjective.RequiredInteraction == "offerassistance")
                        {
                            truthfulResponse = Receiver.HookedObjective.PointerMessage.Data;

                            DecidedMessage = new Message
                               (
                                   Sender, Receiver, Subjects, "question", MessageID,
                                   Loc.S("command_processor.how_may_i_be_of_assistance"), // content
                                   truthfulResponse, // truthful/compliant response
                                   truthfulResponse, // made up/denial response
                                   truthfulResponse, // unknowing/confused response
                                   truthfulResponse, // derailing response
                                   truthfulResponse // flattering response
                               );

                            DecidedMessage.ResponseEntitiesForOne.AddRange(Receiver.HookedObjective.PointerMessage.Entities);
                            DecidedMessage.ResponseEntitiesForTwo.AddRange(Receiver.HookedObjective.PointerMessage.Entities);
                            DecidedMessage.ResponseEntitiesForThree.AddRange(Receiver.HookedObjective.PointerMessage.Entities);
                            DecidedMessage.ResponseEntitiesForFour.AddRange(Receiver.HookedObjective.PointerMessage.Entities);
                            DecidedMessage.ResponseEntitiesForFive.AddRange(Receiver.HookedObjective.PointerMessage.Entities);

                            DecidedMessage.IgnoreHeader = true;

                            if (Receiver.TerminalTalk && Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender))
                            {
                                Receiver.DieOnResponse = true; // kill the person next tick
                            }
                        }
                        else
                        {

                            // Find the nearest location with a TruePopulation > 0 and a type in DeathLocationTypes
                            var nearestLocation = GameWorld.AllLocations
                                .Where(loc => loc.TruePopulation() > 0 && DeathLocationTypes.Contains(loc.Type))
                                .OrderBy(loc =>
                                {
                                    double deltaX = loc.Region.X - Sender.Location.Region.X;
                                    double deltaZ = loc.Region.Z - Sender.Location.Region.Z;
                                    return Math.Sqrt(deltaX * deltaX + deltaZ * deltaZ);
                                })
                                .FirstOrDefault();

                            EntityList<Location> StoredReveal = new EntityList<Location>();





                            if (nearestLocation != null)
                            {
                                truthfulResponse = Loc.S("command_processor.i_am_worried_about_a_you", ("nearest_location", nearestLocation.Name), ("type", nearestLocation.Type));

                                // Store the location instead of revealing it directly
                                StoredReveal.Add(nearestLocation);
                            }
                            else
                            {
                                truthfulResponse = Loc.S("command_processor.nothing_is_wrong");
                            }


                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "question", MessageID,
                                Loc.S("command_processor.how_may_i_be_of_assistance"), // content
                                truthfulResponse, // truthful/compliant response
                                madeUpResponse, // made up/denial response
                                Loc.S("command_processor.i_m_not_really_sure"), // unknowing/confused response
                                Loc.S("command_processor.by_leaving_my_presence"), // derailing response
                                Loc.S("command_processor.your_concern_is_appreciated") // flattering response
                            );

                            DecidedMessage.StoredRevealLocations.AddRange(StoredReveal);



                            if (nearestLocation != null)
                            {
                                DecidedMessage.ResponseEntitiesForOne.Add(nearestLocation);
                            }
                        }

                    }

                    else if (MessageID == "ask_advice")
                    {
                        PotentialAnimation = "request";

                        List<string> adviceList = new List<string>
                    {
                        Loc.En("command_processor.follow_your_heart"),
                        Loc.En("command_processor.there_are_upsides_and_downsides_to"),
                        Loc.En("command_processor.only_time_will_tell"),
                        Loc.En("command_processor.if_you_really_think_x_is"),
                        Loc.En("command_processor.it_s_a_journey_not_a"),
                        Loc.En("command_processor.the_x_lies_within_you"),
                        Loc.En("command_processor.what_is_to_be_will_be"),
                        Loc.En("command_processor.the_best_path_is_the_one"),
                        Loc.En("command_processor.all_things_will_be_balanced_in"),
                        Loc.En("command_processor.no_matter_what_we_will_find"),
                        Loc.En("command_processor.x_is_part_of_a_grander"),
                        Loc.En("command_processor.x_wants_to_change_but_it"),
                        Loc.En("command_processor.the_unknown_holds_a_great_potential"),
                        Loc.En("command_processor.whatever_you_do_do_not_follow"),
                        Loc.En("command_processor.every_step_forward_is_a_step"),
                        Loc.En("command_processor.maybe_the_real_x_were_the"),
                        Loc.En("command_processor.the_answers_will_come_when_you"),
                        Loc.En("command_processor.life_s_greatest_secrets_are_revealed"),
                        Loc.En("command_processor.trust_in_the_flow_of_reality"),
                        Loc.En("command_processor.each_moment_is_a_piece_of"),
                        Loc.En("command_processor.the_path_may_reveal_itself_if"),
                        Loc.En("command_processor.if_you_wish_to_know_the"),
                        Loc.En("command_processor.all_things_happen_for_a_reason"),
                        Loc.En("command_processor.search_your_heart_or_search_your"),
                        Loc.En("command_processor.let_the_tides_of_fate_carry"),
                        Loc.En("command_processor.in_stillness_the_truth_becomes_clear"),
                        Loc.En("command_processor.the_soul_s_journey_is_never"),
                        Loc.En("command_processor.x_is_at_the_end_of"),
                        Loc.En("command_processor.x_may_be_found_in_the"),
                        Loc.En("command_processor.the_shadows_make_more_noticeable_the")
                    };

                        string subjectName = Subjects[0].Name != null ? Subjects[0].Name : Subjects[0].ReferredToNames[0];

                        string PickRandomAdvice()
                        {
                            int index = Game1.GameWorld.rnd.Next(adviceList.Count());
                            string advice = adviceList[index].Replace("X", subjectName);
                            adviceList.RemoveAt(index);
                            return advice;
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            Loc.S("command_processor.i_m_not_sure_about", ("subjects", Subjects[0].ReferredToNames[0])), //content
                            PickRandomAdvice(), //truthful/compliant response
                            PickRandomAdvice(), //made up/denial response
                            PickRandomAdvice(), //unknowing/confused response
                            PickRandomAdvice(), //derailing response
                            PickRandomAdvice()  //flattering response
                        );
                    }

                    else if (MessageID == "inform_quest")
                    {
                        PotentialAnimation = "request";
                        if (GameWorld.Calamity.Count > 0)
                        {
                            Subjects.Add(GameWorld.Calamity[0]);

                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "request", MessageID,
                                Loc.S("command_processor.i_am_on_a_quest_to", ("split", (GameWorld.Calamity[0].Name).Split(' ')[0])), //content
                                Loc.S("command_processor.i_wish_you_the_best_of"), //truthful/compliant response
                                Loc.S("command_processor.hah_we_will_see"), //made up/denial response
                                Loc.S("command_processor.who_is_that"), //unknowing/confused response
                                Loc.S("command_processor.is_already_dead", ("pronoun", GameWorld.Calamity[0].Pronoun)), //derailing response
                                Loc.S("command_processor.i_used_to_be_an_adventurer") //flattering response

                            );
                        }
                        else
                        {
                            DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "request", MessageID,
                                Loc.S("command_processor.i_am_not_sure_where_to"), //content
                                Loc.S("command_processor.i_wish_you_the_best_of"), //truthful/compliant response
                                Loc.S("command_processor.we_shall_see"), //made up/denial response
                                Loc.S("command_processor.we_are_the_answer"), //unknowing/confused response
                                Loc.S("command_processor.how_do_you_want_me_to"), //derailing response
                                Loc.S("command_processor.i_used_to_be_an_adventurer") //flattering response

                            );
                        }
                    }
                    else if (MessageID == "tell_story_about")
                    {
                        PotentialAnimation = "generalresponse";
                        string subjectName = Subjects[0].Name != null ? Subjects[0].Name : Subjects[0].ReferredToNames[0];
                        string introduction = "";

                        if (Subjects[0] is Architect architect)
                        {
                            if (architect.HomeLocation != null && architect.Profession != null)
                            {
                                introduction = Loc.En("command_processor.was_a_from", ("architect", architect.Name), ("profession", architect.Profession), ("homeLocation", architect.HomeLocation.Name));
                            }
                            else if (architect.Profession != null)
                            {
                                introduction = $"{architect.Name} was a {architect.Profession}.";
                            }
                            else if (architect.HomeLocation != null)
                            {
                                introduction = Loc.En("command_processor.was_from", ("architect", architect.Name), ("homeLocation", architect.HomeLocation.Name));
                            }
                            else
                            {
                                introduction = $"{architect.Name} was a {architect.Race.Name}.";
                            }
                        }
                        else if (Subjects[0] is Object gameObject)
                        {
                            string materials = Game1.FormatMaterialList(gameObject.Materials);
                            introduction = $"{gameObject.ReferredToNames[0]} was a {materials} {gameObject.Type}.";
                        }
                        else
                        {
                            introduction = $"{Subjects[0].Name} was a {Subjects[0].GetType().Name}.";
                        }

                        var matchingEvents = GameWorld.HistoricalEvents
                            .Where(e => e.EventData.Contains(subjectName))
                            .ToList();

                        // Sort events by date or leave as-is if already ordered chronologically

                        // Set a random cap between 20 and 30
                        int maxEventCap = Game1.GameWorld.rnd.Next(20, 31);

                        var eventLines = new List<string>();
                        var associatedEntities = new EntityList<Entity>();

                        int addedCount = 0;

                        foreach (var ev in matchingEvents)
                        {
                            // Randomly skip events with a ~50% chance, unless we've hit the cap
                            if (Game1.GameWorld.rnd.NextDouble() < 0.5)
                            {
                                continue;
                            }

                            int endIndex = ev.EventData.IndexOf(") ") + 2;
                            string processedEvent = ev.EventData.Substring(endIndex);
                            int yearStart = ev.EventData.IndexOf("/") + 1;
                            int yearEnd = ev.EventData.IndexOf(")", yearStart);
                            string year = ev.EventData.Substring(yearStart, yearEnd - yearStart);

                            eventLines.Add($"In {year}, {processedEvent}");
                            ev.Entities.RemoveMissing();
                            associatedEntities.AddRange(ev.Entities);
                            addedCount++;

                            if (addedCount >= maxEventCap)
                            {
                                break;
                            }
                        }


                        LocString content;
                        if (eventLines.Count > 0)
                        {
                            content = introduction + " " + string.Join(" ", eventLines);
                        }
                        else
                        {
                            content = Loc.S("command_processor.there_isn_t_much_else_to", ("introduction", introduction));
                        }

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "question", MessageID,
                            content, // content
                            Loc.S("command_processor.that_was_a_nice_story"),  // truthful/compliant response
                            Loc.S("command_processor.i_didn_t_really_enjoy_that"), // made up/denial response
                            Loc.S("command_processor.i_m_not_sure_i_understand"), // unknowing/confused response
                            Loc.S("command_processor.enough_about_that_let_s_talk"), // derailing response
                            Loc.S("command_processor.woah_now_tell_me_your_story") // flattering response
                        );

                        DecidedMessage.ResponseEntitiesForOne = associatedEntities; // set truthful associated entities
                    }

                    else if (MessageID == "compliment")
                    {
                        PotentialAnimation = "request";
                        List<string> compliments = new List<string>
                    {
                        Loc.En("command_processor.your_skillset_is_rather_impressive"),
                        Loc.En("command_processor.you_have_quite_the_dedication"),
                        Loc.En("command_processor.you_are_rather_brilliant"),
                        Loc.En("command_processor.your_kindness_is_inspiring_to_us"),
                        Loc.En("command_processor.your_enthusiasm_is_contagious"),
                        Loc.En("command_processor.your_creativity_is_a_beautiful_thing")
                    };

                        var complimentableClothing = Receiver.Clothing
                        .Where(o => o.Type != "brassiere" && o.Type != "undergarment")
                        .ToList();

                        if (complimentableClothing.Count > 0)
                        {
                            var item = complimentableClothing[Game1.GameWorld.rnd.Next(complimentableClothing.Count)];
                            compliments.Add("Your " + item.Type + (" " + Loc.En("command_processor.looks_very_nice")));
                        }

                        LocString randomCompliment = compliments[Game1.GameWorld.rnd.Next(compliments.Count())];

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "request", MessageID,
                            randomCompliment, //content
                            Loc.S("command_processor.i_appreciate_that"), //truthful/compliant response
                            Loc.S("command_processor.spare_me_the_flattery"), //made up/denial response
                            Loc.S("command_processor.i_m_not_sure_how_to_2"), //unknowing/confused response
                            Loc.S("command_processor.flattery_is_like_the_wind"), //derailing response
                            Loc.S("command_processor.your_words_mean_everything_to_me") //flattering response
                        );
                    }
                    else if (MessageID == "insult")
                    {
                        PotentialAnimation = "request";
                        List<string> insults = new List<string>
                    {
                        Loc.En("command_processor.your_incompetence_is_astounding"),
                        Loc.En("command_processor.you_are_a_disgrace"),
                        Loc.En("command_processor.you_have_zero_redeeming_qualities"),
                        Loc.En("command_processor.your_skills_are_laughable"),
                        Loc.En("command_processor.you_are_an_embarrassment"),
                        Loc.En("command_processor.your_existence_is_a_burden"),
                        Loc.En("command_processor.you_are_utterly_useless"),
                        Loc.En("command_processor.you_lack_any_talent"),
                        Loc.En("command_processor.you_are_a_complete_failure")
                    };

                        LocString randomInsult = insults[Game1.GameWorld.rnd.Next(insults.Count())];

                        DecidedMessage = new Message
                        (
                            Sender, Receiver, Subjects, "request", MessageID,
                            Loc.Cat(randomInsult, "."), //content
                            Loc.S("command_processor.how_could_you_say_such_a"), //truthful/compliant response
                            Loc.S("command_processor.your_words_mean_nothing_to_me"), //made up/denial response
                            Loc.S("command_processor.why_would_you_say_that"), //unknowing/confused response
                            Loc.S("command_processor.no", ("random_insult", randomInsult)), //derailing response
                            Loc.S("command_processor.i_wish_you_were_as_right") //flattering response
                        );
                    }

                    else if (MessageID == "surrender")
                    {
                        PotentialAnimation = "request";
                        DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "request", MessageID,
                                (surrenderGesture ? Loc.S("command_processor.looks_penitent") : Loc.S("command_processor.wait_i_surrender")), //content
                                Loc.S("command_processor.stay_put_and_do_what_i"), //truthful/compliant response
                                Loc.S("command_processor.i_do_not_accept"), //made up/denial response
                                Loc.S("command_processor.what_why"), //unknowing/confused response
                                Loc.S("command_processor.i_surrender_too"), //derailing response
                                Loc.S("command_processor.you_d_better_surrender_to_this") //flattering response

                            );
                    }
                    else if (MessageID == "demand_surrender")
                    {
                        PotentialAnimation = "request";
                        DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "request", MessageID,
                                Loc.S("command_processor.surrender_now"), //content
                                Loc.S("command_processor.i_yield"), //truthful/compliant response
                                Loc.S("command_processor.over_my_dead_body"), //made up/denial response
                                Loc.S("command_processor.surround_what"), //unknowing/confused response
                                Loc.S("command_processor.you_first"), //derailing response
                                Loc.S("command_processor.ok_i_didn_t_want_to") //flattering response

                            );
                    }
                    else if (MessageID == "demand_item")
                    {
                        PotentialAnimation = "request";
                        DecidedMessage = new Message
                            (
                                Sender, Receiver, Subjects, "request", MessageID,
                                Loc.S("command_processor.drop_your_and_i_may_consider", ("subjects", Subjects[0].ReferredToNames[0])), //content
                                Loc.S("command_processor.okay_i_ll_do_it"), //truthful/compliant response
                                Loc.S("command_processor.over_my_dead_body"), //made up/denial response
                                Loc.S("command_processor.what_i_don_t_have_that"), //unknowing/confused response
                                Loc.S("command_processor.you_first"), //derailing response
                                Loc.S("command_processor.fine_only_for_you") //flattering response

                            );
                    }
                    else
                    {
                        throw new Exception(Loc.En("command_processor.you_should_not_be_here"));
                    }


                    if (DecidedMessage != null)
                    {
                        bool hasTelepathy = Sender.Invocations.Contains("telepathy");

                        static int Clamp(int value, int min, int max)
                        {
                            if (value < min)
                            {
                                return min;
                            }
                            if (value > max)
                            {
                                return max;
                            }
                            return value;
                        }

                        if (hasTelepathy && (Sender.Block != Receiver.Block || Sender.Room != Receiver.Room))
                        {
                            Color c = (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender) ||
                                       Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Receiver)) ?
                                       new Color(0, 255, 255) : new Color(0, 75, 75);

                            Sender.AnnounceToParty(Sender.ReferredToNames[0] + ": " + DecidedMessage.MessageContent, c, new EntityList<Entity> { Sender }.Union(DecidedMessage.Subjects));
                            Sender.CooldownCycles += (int)Math.Round(30 / Sender.Speed);

                            bool PlaySound = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender) ||
                                             (Sender.Room == null && Sender.Block.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))) ||
                                             (Sender.Room != null && Sender.Room.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t)));

                            bool Darken = !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender) &&
                                          !Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Receiver);

                            bool messageSeenBefore = Receiver.ResponseDatabase.Any(KvP => KvP.Key == DecidedMessage.MessageContent);

                            if (messageSeenBefore && !(Receiver.ArchitectsIWillTellTruthTo.Contains(Sender) ||
                                                       Sender.ArchitectsWhoSurrenderedToMe.Contains(Receiver) ||
                                                       DecidedMessage.MessageContent.StartsWith("Would you tell me where I can find")))
                            {
                                Receiver.AnnounceToParty(Receiver.ReferredToNames[0] + ": " + Receiver.ResponseDatabase[DecidedMessage.MessageContent].Item1,
                                    new Color(0, 255, 0) * (Darken ? 0.3f : 1.0f),
                                    new EntityList<Entity> { Receiver }.Union(Receiver.ResponseDatabase[DecidedMessage.MessageContent].Item2));
                            }
                            else
                            {
                                bool bothAreSapient = (Game1.GameWorld.HumanoidRaces.Contains(Sender.Race) || Game1.GameWorld.ExtraRaces.Contains(Sender.Race)) &&
                                                      (Game1.GameWorld.HumanoidRaces.Contains(Receiver.Race) || Game1.GameWorld.ExtraRaces.Contains(Receiver.Race));

                                bool canReceiveMessage = bothAreSapient || Receiver.PathOfLifeLevel >= 4 || Sender.PathOfLifeLevel >= 4;

                                if ((Receiver.CombatCycles > 0 && !(DecidedMessage.MessageID == "surrender" || DecidedMessage.MessageID == "demand_surrender")) ||
                                    !canReceiveMessage || Receiver.Bound)
                                {
                                    Sender.AnnounceToParty(Loc.S("command_processor.does_not_reply", ("receiver", Receiver.ReferredToNames[0])),  //SENDER SPECIFICALLY replies so you hear it.
                                        Color.Yellow * (Darken ? 0.3f : 1.0f),
                                        new EntityList<Entity> { Receiver });
                                }
                                else
                                {
                                    int baseChanceToTruth = 60 + Sender.Charisma * 3;
                                    int baseChanceToMakeUp = 20;
                                    int baseChanceToClaimIgnorance = 10;
                                    int baseChanceToDerail = 5;
                                    int baseChanceToFlatter = 5;

                                    if (Game1.ProbablyWillTellTruth.Contains(Receiver.Profession))
                                    {
                                        baseChanceToTruth += 15;
                                        baseChanceToMakeUp -= 5;
                                        baseChanceToClaimIgnorance -= 5;
                                    }

                                    if (Receiver.ArchitectsIWillTellTruthTo.Contains(Sender) ||
                                        Sender.ArchitectsWhoSurrenderedToMe.Contains(Receiver) ||
                                        Tutorial.Active)
                                    {
                                        baseChanceToTruth = 100;
                                        baseChanceToMakeUp = 0;
                                        baseChanceToClaimIgnorance = 0;
                                        baseChanceToDerail = 0;
                                        baseChanceToFlatter = 0;
                                    }
                                    else if (DecidedMessage.MessageContent.StartsWith("Would you tell me where I can find") &&
                                             DecidedMessage.MessageID != "ask_generic_directions")
                                    {
                                        var truthProfessions = new HashSet<string>
                {
                    "scholar", "mage", "engineer", "entertainer", "artificer", "bard", "sage", "luminary",
                    "warlock", "sorcerer", "necromancer", "spatiomancer", "perceptomancer", "conjumancer",
                    "fractalmancer", "archmage", "magician", "archbard", "archsage", "archluminary", "archartificer", "scribe"
                };

                                        bool ThingIsNearby =
                                            (DecidedMessage.Subjects[0] is Architect a && a.Location == DecidedMessage.Receiver.Location) ||
                                            (DecidedMessage.Subjects[0] is Object o &&
                                                DecidedMessage.Receiver.Location.AllStructures.Any(s =>
                                                    s.HistoricalObjects.Contains(o) ||
                                                    s.Rooms.Any(r => r.Objects.Contains(o))
                                                )
                                            ) ||
                                            (DecidedMessage.Subjects[0] is Structure s &&
                                                DecidedMessage.Receiver.Location.AllStructures.Contains(s)
                                            );



                                        if (truthProfessions.Contains(Receiver.Profession) || ThingIsNearby)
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
                                    else if (DecidedMessage.MessageID == "challenge" && Receiver.Level == 1)
                                    {
                                        baseChanceToTruth = 0;
                                        baseChanceToMakeUp = 100;
                                        baseChanceToClaimIgnorance = 0;
                                        baseChanceToDerail = 0;
                                        baseChanceToFlatter = 0;
                                    }
                                    else
                                    {
                                        int senderOpinion = Receiver.GetOpinion(Sender.ArchitectILookLike);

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

                                        int focus = Receiver.Focus;
                                        int charisma = Receiver.Charisma;

                                        baseChanceToDerail -= (7 - focus) * 2;
                                        baseChanceToFlatter += charisma;

                                        baseChanceToTruth = Clamp(baseChanceToTruth, 0, 100);
                                        baseChanceToMakeUp = Clamp(baseChanceToMakeUp, 0, 100);
                                        baseChanceToClaimIgnorance = Clamp(baseChanceToClaimIgnorance, 0, 100);
                                        baseChanceToDerail = Clamp(baseChanceToDerail, 0, 100);
                                        baseChanceToFlatter = Clamp(baseChanceToFlatter, 0, 100);

                                        // Normalize
                                        int total = baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance + baseChanceToDerail + baseChanceToFlatter;
                                        if (total > 0)
                                        {
                                            float scale = 100f / total;
                                            baseChanceToTruth = (int)(baseChanceToTruth * scale);
                                            baseChanceToMakeUp = (int)(baseChanceToMakeUp * scale);
                                            baseChanceToClaimIgnorance = (int)(baseChanceToClaimIgnorance * scale);
                                            baseChanceToDerail = (int)(baseChanceToDerail * scale);
                                            baseChanceToFlatter = 100 - (baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance + baseChanceToDerail);
                                        }
                                    }

                                    int randomNumber = Game1.GameWorld.rnd.Next(1, 101);
                                    LocString response;
                                    string responseType;
                                    EntityList<Entity> responseEntities = new EntityList<Entity>();

                                    if (randomNumber <= baseChanceToTruth)
                                    {
                                        response = DecidedMessage.PositiveResponse;
                                        responseType = "truth";
                                        responseEntities = DecidedMessage.ResponseEntitiesForOne ?? new EntityList<Entity>();
                                    }
                                    else if (randomNumber <= baseChanceToTruth + baseChanceToMakeUp)
                                    {
                                        response = DecidedMessage.DirectRefusalResponse;
                                        responseType = "lie";
                                        responseEntities = DecidedMessage.ResponseEntitiesForTwo ?? new EntityList<Entity>();
                                    }
                                    else if (randomNumber <= baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance)
                                    {
                                        response = DecidedMessage.IgnorantResponse;
                                        responseType = "ignore";
                                        responseEntities = DecidedMessage.ResponseEntitiesForThree ?? new EntityList<Entity>();
                                    }
                                    else if (randomNumber <= baseChanceToTruth + baseChanceToMakeUp + baseChanceToClaimIgnorance + baseChanceToDerail)
                                    {
                                        response = DecidedMessage.DerailingResponse;
                                        responseType = "derail";
                                        responseEntities = DecidedMessage.ResponseEntitiesForFour ?? new EntityList<Entity>();
                                    }
                                    else
                                    {
                                        response = DecidedMessage.FlatteringResponse;
                                        responseType = "flirt";
                                        responseEntities = DecidedMessage.ResponseEntitiesForFive ?? new EntityList<Entity>();
                                    }

                                    // Now use the correct entities in the announcement
                                    Sender.AnnounceToParty(
                                        Loc.Cat(Receiver.ReferredToNames[0], ": ", response),
                                        new Color(0, 255, 0) * (Darken ? 0.3f : 1.0f),
                                        new EntityList<Entity> { Receiver }.Union(responseEntities)
                                    );

                                }
                            }
                        }
                        else
                        {
                            DecidedMessage.SentCycle = Game1.GameWorld.Cycle;
                            Receiver.MessagesNotRespondedTo.Add(DecidedMessage);

                            Color c = (Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender) ||
                                       Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Receiver)) ?
                                       new Color(0, 255, 255) : new Color(0, 75, 75);

                            Sender.AnnounceToParty(Sender.ReferredToNames[0] + ": " + DecidedMessage.MessageContent, c, new EntityList<Entity> { Sender }.Union(DecidedMessage.Subjects));
                            Sender.CooldownCycles += (int)Math.Round(30 / Sender.Speed);

                            bool PlaySound = Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender) ||
                                             (Sender.Room == null && Sender.Block.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t))) ||
                                             (Sender.Room != null && Sender.Room.Architects.Any(t => Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(t)));

                            if (PlaySound)
                            {
                                Game1.SFX.Add(Game1.TalkSounds[Sender.VoiceType]);
                            }
                        }

                        if(Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects.Contains(Sender))
                        {
                            Sender.Animate(PotentialAnimation);
                        }
                    }
                }
            }
        }
    }
}
