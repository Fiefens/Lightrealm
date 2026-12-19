using Microsoft.Xna.Framework.Content;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    [Serializable]
    public class Party : Group
    {
        public int MapCursorDistrict { get; set; } = 0;

        public List<TextStorage> Intrigue = new List<TextStorage>();

        public Architect originalLeader = null;

        public int MapCursorX;
        public int MapCursorZ;

        public bool ReceivedPlanMessageThisLoad = true;

        public EntityList<Room> RoomsUnsearched = new EntityList<Room>();
        [System.Runtime.Serialization.OptionalField] public EntityList<Room> SweepScouted = new EntityList<Room>();

        public EntityList<Objective> ActiveObjectives = new EntityList<Objective>();

        public EntityList<Architect> IntriguingArchitects { get; set; } = new EntityList<Architect>();
        public List<Region> CurrentlyMarkedRegions { get; set; } = new List<Region>();
        public Unit CurrentEvent;
        [System.Runtime.Serialization.OptionalField] public Vessel Vessel;
        public bool PortSailing;   // put out from a port: sailing until they land
        [System.Runtime.Serialization.OptionalField] public bool QuestMarkerHintSaid;
        [System.Runtime.Serialization.OptionalField] public Dictionary<int, ThreatNote> KnownThreat = new Dictionary<int, ThreatNote>();
        [System.Runtime.Serialization.OptionalField] public HashSet<int> ThreatConfirmed = new HashSet<int>();

        public Party() : base()
        {
        }

        public void ClearSkillData()
        {
            foreach (Architect a in Architects)
            {
                a.BodySlamReady = false;
                a.DoubleStrikeReady = false;
                a.DropKickReady = false;
                a.FinaleReady = false;
                a.LegSweepReady = false;
                a.QuickStrikeReady = false;
                a.SeveringStrikeReady = false;

                a.UsedSkills = new EntityList<Entity>();
                a.StudiedSkillThisLocation = false;
                a.ExtraFocusTicks = 0;
            }
        }

        public Party(EntityList<Architect> architects, string type, Architect leader, Location basee)
            : base(architects, type, leader, basee)
        {
            // Constructor logic, if any, goes here.

            originalLeader = leader;
        }

    }

    public static class PartyFollow
    {
        static World W => Game1.GameWorld;
        static EntityList<Architect> Party => W?.GamePlayerAssociation?.ActiveParty?.Architects;

        public const string Controlled = "Controlled", Following = "Following", Stationary = "Stationary";

        // the member's mode, as Party Management shows it
        public static string Mode(Architect a) => a.PartyActive ? Controlled : a.PartyFollowing && !Multiplayer.Active ? Following : Stationary;

        public static void Cycle(Architect a)
        {
            var party = Party;
            if (party == null || !party.Contains(a))
            {
                return;
            }
            string m = Mode(a);
            if (m == Controlled)
            {
                if (party.Count(x => x.PartyActive) <= 1)
                {
                    return; // someone has to stay controlled
                }
                a.PartyActive = false; a.PartyFollowing = true;
                if (Game1.MostRecentPartyTurnArchitect == a)
                {
                    Game1.MostRecentPartyTurnArchitect = Leader(a) ?? a;
                }
            }
            else if (m == Following)
            {
                a.PartyFollowing = false;
                a.Task = "";
                a.TargetArchitect = null;
            }
            else
            {
                a.PartyActive = true;
                a.PartyFollowing = false;
                a.Task = "";
                a.TargetArchitect = null;
            }
        }

        public static void JoinFollowing(Architect a)
        {
            var party = Party;
            if (party == null || a == null || Multiplayer.Active)
            {
                return;
            }
            if (!party.Contains(a))
            {
                party.Add(a);
            }
            if (party.Count(x => x != a && x.PartyActive) == 0)
            {
                return; // the only one: they're controlled
            }
            a.PartyActive = false; a.PartyFollowing = true;
        }

        // this member runs the follower AI
        public static bool Applies(Architect a) => a != null && !Multiplayer.Active && !a.PartyActive && a.PartyFollowing && Party?.Contains(a) == true;

        public static bool ReactsAlone(Architect a) => a != null && !Multiplayer.Active && !a.PartyActive;

        public static bool CarriedAlong(Architect a) => a != null && !Multiplayer.Active && !a.PartyActive;

        public static Architect Leader(Architect a)
        {
            var party = Party;
            if (party == null)
            {
                return null;
            }
            var m = Game1.MostRecentPartyTurnArchitect;
            if (m != null && m != a && m.IsAlive && m.PartyActive && party.Contains(m))
            {
                return m;
            }
            return party.FirstOrDefault(x => x != null && x != a && x.IsAlive && x.PartyActive);
        }

        static int _leaderTargetId;
        public static void NoteAttack(Architect attacker, Architect defender)
        {
            var party = Party;
            if (party == null || attacker == null || defender == null || !attacker.PartyActive || !party.Contains(attacker) || party.Contains(defender))
            {
                return;
            }
            _leaderTargetId = defender.ID;
        }

        static bool SameArea(Architect a, Architect b) => a.District == b.District && a.Block == b.Block && a.Room == b.Room;

        static bool Fightable(Architect a, Architect t) => t != null && t != a && t.IsAlive && !t.Bound && !Party.Contains(t) && SameArea(a, t)
            && !Fractal.IsFractal(t) && !a.ArchitectsWhoSurrenderedToMe.Contains(t) && !Party.Any(p => p.ArchitectsWhoSurrenderedToMe.Contains(t));

        public static Architect Target(Architect a, Architect lead)
        {
            var party = Party;
            var t = _leaderTargetId != 0 ? Entity.EntityGetOrNull<Architect>(_leaderTargetId) : null;
            if (Fightable(a, t))
            {
                return t;
            }
            var here = (a.Room != null ? a.Room.Architects : a.Block?.Architects)?.ToList() ?? new List<Architect>();
            return here.Where(x => Fightable(a, x) && (x.Task == "killtarget" || x.Task == "disabletarget") && x.TargetArchitect != null && party.Contains(x.TargetArchitect))
                       .OrderBy(x => x.TargetArchitect == a ? 0 : 1).ThenBy(x => x.ID).FirstOrDefault();
        }

        public static Attack Tick(Architect a)
        {
            if (!Applies(a) || !a.IsAlive || a.CooldownCycles > 0 || a.UnconsciousCycles > 0 || a.HoldCycles > 0 || a.Bound || Fractal.IsFractal(a))
            {
                return null;
            }
            if (TimeFreeze.IsFrozen(a) || a.Block == null)
            {
                return null;
            }
            var lead = Leader(a);
            if (lead == null)
            {
                return null;
            }

            // healing items, the way enemies use them (EnemyAI): low on energy, or bleeding badly
            if ((a.Energy < a.MaxEnergy * 0.4m || a.Bleeding > 6) && a.HealStrikes < 3)
            {
                var items = a.Inventory.Where(o => o != null && (o.Type == "salve" || o.Type == "bandage" || o.Type == "vial")).ToList();
                if (items.Count > 0)
                {
                    var pick = a.Bleeding > 4 ? items.FirstOrDefault(o => o.Type == "bandage") ?? items[0] : items.FirstOrDefault(o => o.Type == "vial") ?? items[0];
                    CommandProcessor.RunCommand(a, "consume", new List<Entity> { pick }, Game1.LoadedArchitects, W, Game1.r, "");
                    a.CooldownCycles = Math.Max(a.CooldownCycles, 10);
                    return null;
                }
            }

            var t = Target(a, lead);
            if (t != null)
            {
                a.CombatCycles = Math.Max(a.CombatCycles, 100);
                a.Task = "killtarget"; a.TargetArchitect = t;   // (enemies read this: who is after whom)
                if (EnemyAI.TryAct(a, t))
                {
                    return null; // skills, spells, path abilities, throwing
                }
                return Strike(a, t);
            }
            if (a.Task == "killtarget")
            {
                a.Task = "";
                a.TargetArchitect = null;
            }

            // keep up: the leader's block / room in this district (out of a fight)
            if (lead.District == a.District && lead.Block != null && !SameArea(a, lead))
            {
                Relocation.MoveWithin(a, lead.Block, lead.Room?.Structure, lead.Room);
                a.CooldownCycles += (int)Math.Round(Math.Max(5, 20 / Math.Max(0.1, a.Speed)));
            }
            return null;
        }

        static Attack Strike(Architect a, Architect t)
        {
            var main = a.MainHeldObject; var off = a.OffHeldObject;
            Object weapon = main != null && main.IsWeapon ? main : off != null && off.IsWeapon ? off : a.MainInteractionAppendage
                            ?? a.BodyParts.Where(b => b != null && b.Integrity > 0).OrderBy(b => b.ID).FirstOrDefault();
            if (weapon == null || t.BodyParts.Count == 0)
            {
                return null;
            }
            if (a.GetDistance(t) > weapon.WeaponMaximumRange)
            {
                a.ModifyDistance(t, -2);
                a.CooldownCycles += (int)Math.Round(15 / Math.Max(0.1, a.Speed));
                a.AnnounceToParty(Loc.S("architect.gets_closer_to", ("name", a.ReferredToNames[0]), ("target_architect", t.ReferredToNames[0])), Color.DarkMagenta, new EntityList<Entity>() { a, t });
                return null;
            }
            var parts = t.BodyParts.Where(b => b != null).ToList();
            int total = parts.Sum(b => 25 + (a.BlindCycles > 0 ? 0 : b.Exposure));
            int roll = W.rnd.Next(Math.Max(1, total)), acc = 0;
            var part = parts[0];
            foreach (var b in parts)
            {
                acc += 25 + (a.BlindCycles > 0 ? 0 : b.Exposure);
                if (roll < acc)
                {
                    part = b;
                    break;
                }
            }
            string verb = weapon.DamageType switch { "slashing" => "slash", "piercing" => "stab", "bashing" => "bash", "thrashing" => "lash", _ => "attack" };
            return new Attack(verb, a, part, weapon);
        }
    }
}
