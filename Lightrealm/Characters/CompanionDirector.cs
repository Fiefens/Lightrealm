using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class CompanionDirector
    {
        // who, and their marks
        public static Architect Me => Game1.GameWorld == null ? null : Multiplayer.Active ? MultiplayerGame.OwnCharacter() : Game1.MostRecentPartyTurnArchitect;

        static bool Has(Architect a, string k) => a?.SentCompanionMessages != null && a.SentCompanionMessages.Contains(k);
        static void Mark(Architect a, string k)
        {
            if (a?.SentCompanionMessages != null && !a.SentCompanionMessages.Contains(k))
            {
                a.SentCompanionMessages.Add(k);
            }
        }
        public static bool Discovered(Architect a, string flag) => Has(a, "d:" + flag);
        public static void Discover(Architect a, string flag)
        {
            if (a != null && a == Me)
            {
                Mark(a, "d:" + flag);
            }
        }
        static bool Guide => Companion.Mode >= 2;
        static bool Has(Architect a) => a != null && a.CompanionColor != "nocomp" && Companion.Enabled && Game1.LocalUi(a);

        static string Name(Architect a) => a != null && Game1.FlamingSphereNames.TryGetValue(a.CompanionColor ?? "", out var n) ? n : "";
        static string N(Entity e)
        {
            string n = e == null ? "" : (e.ReferredToNames != null && e.ReferredToNames.Count > 0 ? e.ReferredToNames[0] ?? e.Name ?? "" : e.Name ?? "");
            return System.Text.RegularExpressions.Regex.Replace(n, @"\s*\[[^\]]*\]\s*$", "");   // ("diorite exit door [<]": the list's exit mark)
        }

        // facts about the world (also used by tests)
        public static List<Architect> Hostiles(Architect me)
        {
            var here = me?.Room != null ? me.Room.Architects : me?.Block?.Architects;
            if (here == null)
            {
                return new List<Architect>();
            }
            return here.Where(x => x != null && x != me && x.IsAlive && CommandProcessor.PathHostile(me, x)).ToList();
        }

        static bool Vit(Object o) => o != null && o.Materials.Count > 0 && o.Materials[0]?.Name == "vitalium" && (o.Type == "fragment" || o.Type == "prism");
        public static int Wealth(Architect me) => me?.Inventory == null ? 0 : me.Inventory.Where(Vit).Sum(o => Math.Max(1, o.Value()));
        public static int FragmentValue(Architect me)
        {
            var f = me?.Inventory?.FirstOrDefault(o => o != null && o.Type == "fragment" && Vit(o)) ?? ObjectsHere(me)?.FirstOrDefault(o => o != null && o.Type == "fragment" && Vit(o));
            return f != null ? Math.Max(1, f.Value()) : 10;
        }
        // How many fragments a value is (rounded up: what you'd hand over)
        public static int InFragments(Architect me, int value) { int fv = FragmentValue(me); return (value + fv - 1) / fv; }
        public static int WealthFragments(Architect me) => Wealth(me) / FragmentValue(me);
        public static int Fragments(Architect me) => me?.Inventory == null ? 0 : me.Inventory.Count(o => o != null && o.Type == "fragment" && Vit(o));
        public static bool InMarket(Architect me) => me?.Structure != null && me.Structure.Type == "market";
        static readonly HashSet<string> DangerTypes = new HashSet<string> { "keep", "camp", "lair", "fort", "fortress", "bastion", "garrison", "stronghold", "sanctum",
            "tomb", "hoard", "spire", "cove", "core", "heart", "prison", "armory", "monument", "preserve", "outpost" };
        public static int Debt(Architect me) => InMarket(me) ? Math.Max(0, -me.Structure.MarketDebtOf(me)) : 0;
        public static bool HoldsWeapon(Architect me) => me != null && ((me.MainHeldObject?.IsWeapon ?? false) || (me.OffHeldObject?.IsWeapon ?? false));
        public static Object CarriedWeapon(Architect me) => me?.Inventory?.FirstOrDefault(o => o != null && o.IsWeapon);
        public static bool HasWeapon(Architect me) => HoldsWeapon(me) || CarriedWeapon(me) != null;
        static EntityList<Object> ObjectsHere(Architect me) => me?.Room != null ? me.Room.Objects : me?.Block?.Objects;

        // the cheapest weapon in this market you can pay for (null: none)
        public static Object CheapestWeapon(Architect me)
        {
            if (!InMarket(me))
            {
                return null;
            }
            int w = Wealth(me);
            return ObjectsHere(me)?.Where(o => o != null && o.IsWeapon && o.Value() <= w).OrderBy(o => o.Value()).ThenBy(o => o.ID).FirstOrDefault();
        }
        public static bool IsClothing(Object o) => o != null && o.IsWearable && !o.IsWeapon && !Vit(o);
        static bool IsLoot(Object o) => o != null && (o.IsWeapon || o.IsWearable || o.IsConsumable || o.Type == "fragment" || o.Imbuements.Count > 0);

        public static bool Settlement(Location l) => l != null && Game1.GameWorld.SettlementTypes.Contains(l.Type);

        static readonly string[] DirIds = { "n", "ne", "e", "se", "s", Loc.En("game1.sw"), "w", "nw" };
        // A compass word for a step (dx east, dz south)
        public static string Dir(int dx, int dz)
        {
            if (dx == 0 && dz == 0)
            {
                return "";
            }
            double ang = Math.Atan2(dx, -dz);   // 0 = north, clockwise
            int i = (int)Math.Round(ang / (Math.PI / 4));
            i = ((i % 8) + 8) % 8;
            return Loc.T("companion.dir." + DirIds[i]);
        }
        static int Cheb(int dx, int dz) => Math.Max(Math.Abs(dx), Math.Abs(dz));

        public static string Where(Architect me, Entity e)
        {
            Block b = e is Architect x ? x.Block : e is Object o ? o.Block ?? o.Room?.Structure?.Block : null;
            Structure s = e is Architect xa ? xa.Structure : (e as Object)?.Room?.Structure;
            if (s != null && s != me.Structure)
            {
                return Loc.T("companion.where.inside", ("place", N(s)));
            }
            if (b == null || me.Block == null || b == me.Block)
            {
                return Loc.T("companion.where.here");
            }
            int dx = b.X - me.Block.X, dz = b.Z - me.Block.Z;
            return Loc.T("companion.where.blocks", ("n", Cheb(dx, dz)), ("dir", Dir(dx, dz)));
        }

        static (int X, int Z) MapPos(Architect me)
        {
            if (Game1.GameState == "travelmenu")
            {
                var p = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
                return (p.MapCursorX, p.MapCursorZ);
            }
            return me.Location != null ? (me.Location.X, me.Location.Z) : (0, 0);
        }

        // the nearest unclaimed clearing within 6 tiles
        public static Location NearClearing(Architect me)
        {
            var (x, z) = MapPos(me);
            return Game1.GameWorld.AllLocations.Where(l => Clearings.Is(l) && l.ClearingState != 2 && l != me.Location && Cheb(l.X - x, l.Z - z) <= 6 && Cheb(l.X - x, l.Z - z) > 0)
                .OrderBy(l => Cheb(l.X - x, l.Z - z)).ThenBy(l => l.ID).FirstOrDefault();
        }

        public static Location NearPlace(Architect me)
        {
            var (x, z) = MapPos(me);
            return Game1.GameWorld.AllLocations.Where(l => l != null && l != me.Location && !Has(me, "v:" + l.ID) && Cheb(l.X - x, l.Z - z) <= 6 && Cheb(l.X - x, l.Z - z) > 0
                    && !Clearings.Is(l) && Threat.Assess(l) <= ThreatTier.Risky)
                .OrderBy(l => Cheb(l.X - x, l.Z - z)).ThenBy(l => l.ID).FirstOrDefault();
        }
        static (string, object)[] TilesTo(Architect me, Location l)
        {
            var (x, z) = MapPos(me);
            return new (string, object)[] { ("n", Cheb(l.X - x, l.Z - z)), ("dir", Dir(l.X - x, l.Z - z)), ("place", l.Name) };
        }

        static IEnumerable<Entity> Hooks(Architect me, string how)
        {
            bool InDistrict(Entity e) => e is Architect x ? x.District == me.District && x.IsAlive && x.UnconsciousCycles <= 0
                : e is Object o && !me.Inventory.Contains(o) && (o.Block?.District == me.District || o.Room?.Structure?.Block?.District == me.District);
            var found = new List<Entity>();
            if (how != "examine" && Game1.GameWorld.AllQuests != null)
            {
                foreach (var q in Game1.GameWorld.AllQuests)
                {
                    if (q?.Plan == null || q.Dissolved || q.Plan.State != "waiting")
                    {
                        continue;
                    }
                    var e = Entity.EntityGetOrNull<Entity>(q.Plan.HookId);
                    if (e == null || !InDistrict(e))
                    {
                        continue;
                    }
                    if ((how == "offerassistance" && e is Architect) || (how == "read" && e is Object))
                    {
                        found.Add(e);
                    }
                }
            }
            found.AddRange(Game1.LoadedHooks.Where(e => e != null && e.HookedObjective != null && e.HookedObjective.RequiredInteraction == how
                && Quests.QuestRuntime.IsWaitingHook(e) && InDistrict(e) && !found.Contains(e)));
            return found.OrderBy(e => e.ID);
        }

        static string Giver(Entity e) => e is Architect a && !string.IsNullOrEmpty(a.Name) ? (a.ReferredToNames.FirstOrDefault() ?? a.Name) : N(e);

        static Architect Faltering(Architect me) => Hostiles(me).FirstOrDefault(e => e.TargetArchitect == me && e.MaxEnergy > 0 && e.Energy < e.MaxEnergy / 4 && Game1.GameWorld.HumanoidRaces.Contains(e.Race)
            && Surrender.DemandChance(me, e) >= 10);
        static Architect Outclassing(Architect me) { int p = Threat.PartyLevel(); return Hostiles(me).Where(e => e.Level >= p + 3).OrderByDescending(e => e.Level).FirstOrDefault(); }
        static Object Exposed(Architect me, int from = 70) => me.BodyParts.Where(p => p != null && p.Exposure >= from).OrderByDescending(p => p.Exposure).FirstOrDefault();
        public static int HeavyPct(Architect me, Object o)
        {
            if (me == null || o == null)
            {
                return 0;
            }
            double w = o.IsMagical ? o.Weight * 0.2 : o.SpecialLooted ? o.Weight * 0.25 : o.Weight;
            double end = 1 - 0.025 * (me.Endurance - 1);
            return (int)Math.Min(70, Math.Round(w / 10000.0 * 0.5 * end * 100));
        }
        public const int HeavyFrom = 25;
        // hurt, out of the fight, nobody hostile in sight, and not resting already (or on auto heal)
        static bool Hurt(Architect me) => me.CombatCycles == 0 && me.IsAlive && (me.Energy < me.MaxEnergy * 0.6m || me.Pain > 20)
            && !me.AutoHeal && me.HealTryCycles == 0 && Hostiles(me).Count == 0;
        static bool Arena => Game1.CombatSimActive;   // walking off the edge there ends the arena: no "leave" advice

        // rules
        public class Say
        {
            public string Id;
            public (string, object)[] Slots = Array.Empty<(string, object)>();
            public string Pulse;
            public Entity PulseAt;        // or an entity in the scene
            public bool StopsRule;        // e.g. "nothing here fits your purse"
            public Say(string id, params (string, object)[] slots) { Id = id; Slots = slots; }
        }

        public class Rule
        {
            public string Id;
            public string[] Contexts;                    // null: any
            public Func<Architect, bool> When;
            public List<Func<Architect, Say>> Steps = new();
            public double[] Wait;                        // seconds stuck before each step (0: as soon as it applies)
            public bool Notice;                          // a notice
            public bool PerFight;                        // one step per fight, only in the first fights unless AnyFight
            public bool AnyFight;
            public bool PerVisit;                        // one step per visit to the context
            public bool Critical;                        // what to do right now: at once, ahead of other lines
            public bool Lesson;                          // still worth reading once the moment has passed
            public bool GuideOnly;                       // not said in "Only when stuck"
        }

        static Say T(string id, params (string, object)[] slots) => new Say(id, slots);
        static Say Pulse(string key) => new Say(null) { Pulse = key };
        static Say PulseE(Entity e) => e == null ? null : new Say(null) { PulseAt = e };

        public const int HelpFights = 3;

        public static readonly List<Rule> Rules = new()
        {
            // the market
            new Rule { Id = "market.debt", Contexts = new[] { "market" }, When = a => Debt(a) > 0, Wait = new[] { 1.0, 10 },
                Steps = { a => T("companion.market.debt", ("debt", InFragments(a, Debt(a)))), a => Pulse("trade") } },
            new Rule { Id = "market.weapon", Contexts = new[] { "market" }, When = a => !HasWeapon(a) && Debt(a) == 0, Wait = new[] { 2.0, 8, 8 },
                Steps = {
                    a => T("companion.market.weapon.1", ("fragments", WealthFragments(a))),
                    a => CheapestWeapon(a) is Object w ? T("companion.market.weapon.2", ("item", N(w)), ("price", InFragments(a, w.Value())))
                                                        : new Say("companion.market.weapon.2b", ("fragments", WealthFragments(a))) { StopsRule = true },
                    a => Pulse("trade") } },
            new Rule { Id = "market.wield", Contexts = new[] { "market", "town", "outside", "inside" }, When = a => !HoldsWeapon(a) && CarriedWeapon(a) != null && a.MainHeldObject == null && a.CombatCycles == 0 && (a?.Location != null && (DangerTypes.Contains(a.Location.Type) || Threat.Dangerous(a.Location))),
                Wait = new[] { 2.0, 8 }, Steps = { a => T("companion.market.wield", ("weapon", N(CarriedWeapon(a)))), a => Pulse("menu") } },
            new Rule { Id = "market.leave", Contexts = new[] { "market" }, When = a => HoldsWeapon(a) && Debt(a) == 0 && !Discovered(a, "left_market"), Wait = new[] { 4.0, 10 },
                Steps = {
                    a => ObjectsHere(a)?.FirstOrDefault(o => o != null && o.Type == "exit door") is Object d ? T("companion.market.leave", ("door", N(d))) : null,
                    a => PulseE(ObjectsHere(a)?.FirstOrDefault(o => o != null && o.Type == "exit door")) } },
            new Rule { Id = "trade.idle", Contexts = new[] { "trade" }, When = a => Debt(a) == 0 && !HasWeapon(a), Wait = new[] { 4.0 },
                Steps = { a => T("companion.trade.idle") } },

            // out in the world
            new Rule { Id = "town.help", Contexts = new[] { "town", "outside", "inside" }, When = a => Hooks(a, "offerassistance").Any(), Wait = new[] { 8.0, 15 },
                Steps = {
                    a => Hooks(a, "offerassistance").FirstOrDefault() is Entity g ? T("companion.town.help", ("giver", Giver(g)), ("where", Where(a, g))) : null,
                    a => PulseE(Hooks(a, "offerassistance").FirstOrDefault()) } },
            new Rule { Id = "town.read", Contexts = new[] { "town", "outside", "inside" }, When = a => Hooks(a, "read").Any(), Wait = new[] { 12.0 },
                Steps = { a => Hooks(a, "read").FirstOrDefault() is Entity e ? T("companion.town.read", ("item", N(e)), ("where", Where(a, e))) : null } },
            new Rule { Id = "town.examine", Contexts = new[] { "town", "outside", "inside" }, When = a => Hooks(a, "examine").Any(), Wait = new[] { 12.0 },
                Steps = { a => Hooks(a, "examine").FirstOrDefault() is Entity e ? T("companion.town.examine", ("item", N(e)), ("where", Where(a, e))) : null } },
            new Rule { Id = "clearing.claim", Contexts = new[] { "outside" },
                When = a => Clearings.Is(a.Location) && a.Location.ClearingState == 1 && a.District != null && Clearings.CampBlock(a.District) is Block cb && cb != a.Block
                            && !Clearings.Holders(a.Location, a.District, Game1.GameWorld.GamePlayerAssociation.ActiveParty.Architects).Any(),
                Wait = new[] { 3.0 },
                Steps = { a => Clearings.CampBlock(a.District) is Block cb ? T("companion.clearing.claim", ("where", Loc.T("companion.where.blocks", ("n", Cheb(cb.X - a.Block.X, cb.Z - a.Block.Z)), ("dir", Dir(cb.X - a.Block.X, cb.Z - a.Block.Z))))) : null } },
            new Rule { Id = "rest", Contexts = new[] { "town", "outside", "inside", "market" }, When = Hurt, Wait = new[] { 2.0, 8 },   // (quicker: another fight can come fast)
                Steps = { a => T("companion.rest"), a => Pulse("orb") } },
            new Rule { Id = "town.leave", Contexts = new[] { "town", "outside" }, When = a => !Arena && !Hooks(a, "offerassistance").Any() && !Discovered(a, "left_district") && !Hurt(a) && a.Block != null,
                Wait = new[] { 12.0, 15 },
                Steps = { a => T("companion.town.leave", ("place", a.Location?.Name ?? "")), a => Pulse(Loc.En("companion_director.pad") + NearestEdge(a)) } },
            // Drift: the job's place is here but its target isn't in sight
            new Rule { Id = "drift.directions", Contexts = new[] { "town", "outside", "inside" }, When = a => JobTargetHere(a) != null && !Discovered(a, "asked_directions"), Wait = new[] { 20.0 },
                Steps = { a => JobTargetHere(a) is Entity e ? T("companion.drift.directions", ("target", N(e))) : null } },
            // (loot.sweep, inside.exit, menu.idle cut 12-09: too chatty for what they said)

            // the world map
            new Rule { Id = "map.clearing", Contexts = new[] { "map" }, Notice = true, GuideOnly = true, When = a => NearClearing(a) != null, Wait = new[] { 0.5 },
                Steps = { a => NearClearing(a) is Location l ? T("companion.map.clearing", TilesTo(a, l)) : null } },
            new Rule { Id = "map.nearby", Contexts = new[] { "map" }, Notice = true, GuideOnly = true, When = a => NearClearing(a) == null && NearPlace(a) != null, Wait = new[] { 0.5 },
                Steps = { a => NearPlace(a) is Location l ? T("companion.map.nearby", TilesTo(a, l)) : null } },
            new Rule { Id = "map.move", Contexts = new[] { "map" }, Critical = true, When = a => !Discovered(a, "map_moved"), Wait = new[] { 0.5 },
                Steps = { a => T("companion.map.move") } },

            // fights: help in the first fights, two wordings, then silent
            new Rule { Id = "fight.flee", Contexts = new[] { "fight" }, PerFight = true, Critical = true, When = a => !Arena && a.Energy < a.MaxEnergy * 0.4m, Wait = new[] { 0.5, 0.5 },
                Steps = { a => T(a.Structure != null ? "companion.fight.flee.1b" : "companion.fight.flee.1"), a => T("companion.fight.flee.2") } },
            new Rule { Id = "fight.outmatched", Contexts = new[] { "fight" }, PerFight = true, AnyFight = true, When = a => !Arena && Outclassing(a) != null, Wait = new[] { 0.5, 0.5 },
                Steps = {
                    a => Outclassing(a) is Architect e ? T("companion.fight.outmatched.1", ("enemy", N(e)), ("lv", e.Level), ("party", Threat.PartyLevel())) : null,
                    a => Outclassing(a) is Architect e ? T("companion.fight.outmatched.2", ("enemy", N(e)), ("lv", e.Level), ("party", Threat.PartyLevel())) : null } },
            new Rule { Id = "fight.surrender", Contexts = new[] { "fight" }, PerFight = true, AnyFight = true, When = a => Faltering(a) != null, Wait = new[] { 0.5, 0.5 },
                Steps = {
                    a => Faltering(a) is Architect e ? T("companion.fight.surrender.1", ("enemy", N(e))) : null,
                    a => Faltering(a) is Architect e ? T("companion.fight.surrender.2", ("enemy", N(e))) : null } },
            // left hanging open: said until they've fixed it twice while it mattered
            new Rule { Id = "fight.exposed", Contexts = new[] { "fight" }, PerFight = true, AnyFight = true, Critical = true, Lesson = true,
                When = a => !KnowsStance(a) && Exposed(a, OpenFrom) != null && (_strikesOpen >= 2 || _hitOpen || Exposed(a, 100) != null), Wait = new[] { 0.0 },
                Steps = {
                    a => OpenLine(a, "companion.fight.open.1"), a => OpenLine(a, "companion.fight.open.2"), a => OpenLine(a, "companion.fight.open.3") } },
            // they know it, but have let it slide
            new Rule { Id = "fight.forgot", Contexts = new[] { "fight" }, PerFight = true, AnyFight = true, Critical = true, Lesson = true,
                When = a => KnowsStance(a) && _strikesOpen >= ForgotAfter && Exposed(a, 80) != null, Wait = new[] { 0.0 },
                Steps = { a => OpenLine(a, "companion.fight.open.again"), a => OpenLine(a, "companion.fight.open.again") } },
            // out of reach
            new Rule { Id = "fight.approach", Contexts = new[] { "fight" }, PerFight = true, Critical = true, When = a => !_struckThisFight && !CanStrikeNow() && !ActionBar.ButtonRect("approach").IsEmpty, Wait = new[] { 0.4, 0.4 },
                Steps = {
                    a => new Say("companion.fight.approach.1", ("enemy", Hostiles(a).FirstOrDefault() is Architect e ? N(e) : Loc.T("companion.someone"))) { Pulse = "approach" },
                    a => new Say("companion.fight.approach.2") { Pulse = "approach" } } },
            new Rule { Id = "fight.strike", Contexts = new[] { "fight" }, PerFight = true, Critical = true, When = a => !_struckThisFight && CanStrikeNow(), Wait = new[] { 0.4, 0.4 },
                Steps = {
                    a => Hostiles(a).FirstOrDefault() is Architect e ? new Say("companion.fight.strike.1", ("enemy", N(e))) { Pulse = "strike" } : null,
                    a => Hostiles(a).FirstOrDefault() is Architect e ? T("companion.fight.strike.2", ("enemy", N(e))) : null } },
            new Rule { Id = "fight.react", Contexts = new[] { "reaction" }, PerFight = true, Critical = true, When = a => true, Wait = new[] { 0.0, 0.0 },
                Steps = {
                    a => Hostiles(a).FirstOrDefault(e => e.TargetArchitect == a) is Architect e ? T("companion.fight.react.1", ("enemy", N(e))) : T("companion.fight.react.1", ("enemy", Loc.T("companion.someone"))),
                    a => T("companion.fight.react.2") } },

            // menus
            new Rule { Id = "paths.idle", Contexts = new[] { "paths" }, When = a => a.SpendableLevels > 0, Wait = new[] { 3.0 },
                Steps = { a => T("companion.paths.idle") } },
        };

        // repositioning: known once they've done it twice with something open (once could be an accident)
        public const int OpenFrom = 45, FixesToKnow = 2, ForgotAfter = 5;
        static int _strikesOpen;
        static bool _hitOpen;
        static int Fixes(Architect a) => a?.SentCompanionMessages?.Count(m => m.StartsWith("fix#")) ?? 0;
        public static bool KnowsStance(Architect a) => Fixes(a) >= FixesToKnow;

        static Say OpenLine(Architect a, string id) => Exposed(a, OpenFrom) is Object p ? new Say(id, ("part", p.Type), ("n", _strikesOpen)) { Pulse = "reposition" } : null;

        // CommandProcessor.RunCommand: the player did something
        public static void Acted(Architect a, string cmd)
        {
            if (cmd != "reposition" && cmd != "retract")
            {
                return;
            }
            if (a.CombatCycles > 0 && Exposed(a, OpenFrom) != null && Fixes(a) < FixesToKnow)
            {
                Mark(a, "fix#" + (Fixes(a) + 1));
            }
            _fixed++;
            _strikesOpen = 0;
            _hitOpen = false;
        }
        static int _fixed;

        // Object.TakeDamageFromObject: a blow landed
        public static void Hit(Object part)
        {
            if (part?.Owner is Architect a && a == Me && part.Exposure >= OpenFrom)
            {
                _hitOpen = true;
            }
        }

        static Entity JobTargetHere(Architect a)
        {
            var q = DriftDirector.ActiveQuest;
            var st = q?.Plan?.Step;
            var m = st == null ? null : Quests.QuestModules.Objective(st.Objective);
            if (m == null || a?.Location == null)
            {
                return null;
            }
            var c = Quests.StepCtx.For(q, st);
            if (m.Place(c) != a.Location)
            {
                return null;
            }
            var e = m.Touched(c).Select(t => t.E).FirstOrDefault(x => x != null);
            if (e is Architect t && t.Block == a.Block)
            {
                return null;
            }
            if (e is Object o && (o.Block == a.Block || a.Inventory.Contains(o)))
            {
                return null;
            }
            return e;
        }

        static bool CanStrikeNow() => TestInReach || !ActionBar.ButtonRect("strike").IsEmpty;
        internal static bool TestInReach;

        public static string NearestEdge(Architect a)
        {
            int x = a.Block.X, z = a.Block.Z;
            int n = z, s = 6 - z, w = x, e = 6 - x, m = Math.Min(Math.Min(n, s), Math.Min(w, e));
            return m == n ? "n" : m == s ? "s" : m == w ? "w" : "e";
        }

        static Rule RuleById(string id) => Rules.FirstOrDefault(r => r.Id == id);

        // state
        static double _clock, _stuck, _inCtx, _lastTick;
        static string _ctx;
        static int _visit, _unanswered;
        static string _fingerprint;
        static bool _inFight, _struckThisFight;
        static int _fight;                                   // this fight's number (1 = the first)
        static readonly HashSet<int> _inv = new(), _foes = new();
        static int _souls = -1, _pathSum = -1, _yieldedToMe = -1, _iYielded = -1, _clearingState = -1, _locId = -1;
        static (int, int) _mapCursor;
        static bool _wasInMarket;
        static readonly List<(Say S, double From, Func<bool> Still)> _firsts = new();

        // the first time something opens up for them (the rest of the firsts went with "Guide me")
        static readonly HashSet<string> Openings = new() { "soul", "channel", "heal", "captive", "yielded", "potion", "imbued", "heavy", "claim" };
        static readonly HashSet<int> _objectsAtFightStart = new();
        static Object _heldAtFightStart;
        static Architect _who;

        static void ResetFor(Architect me)
        {
            _who = me; _ctx = null; _stuck = 0; _visit = 0; _unanswered = 0; _fingerprint = null; _inFight = false; _struckThisFight = false;
            _inv.Clear(); _foes.Clear(); _firsts.Clear();
            _souls = me?.SpendableLevels ?? -1; _pathSum = PathSum(me); _yieldedToMe = me?.ArchitectsWhoSurrenderedToMe.Count ?? -1; _iYielded = me?.ArchitectsWhoISurrenderedTo.Count ?? -1;
            _clearingState = me?.Location?.ClearingState ?? -1; _locId = me?.Location?.ID ?? -1; _wasInMarket = InMarket(me);
            if (me != null)
            {
                foreach (var o in me.Inventory) _inv.Add(o.ID);
            }
            _fight = me?.SentCompanionMessages?.Count(s => s.StartsWith("fight#")) ?? 0;
            Highlight = null; HighlightEntity = null;
        }

        public static void Clear() => ResetFor(null);

        static int PathSum(Architect me) => me == null ? -1 : PathScreen.Paths.Sum(p => p.Get(me));

        public static void Progress() { _stuck = 0; _unanswered = 0; }

        // Game1.CalculateAttackCore: the local player struck
        public static void Struck(Architect a)
        {
            if (a != null && a == Me)
            {
                _struckThisFight = true;
                _strikesOpen++;
                Progress();
            }
        }

        public static void QuestStarted(Quest q, Architect by)
        {
            var me = Me;
            if (me == null || by != me || !Has(me) || !Guide)
            {
                return;
            }
            var giver = q?.Plan == null ? null : Entity.EntityGetOrNull<Entity>(q.Plan.HookId);
            First(me, "quest", giver != null ? T("companion.first.quest", ("giver", N(giver))) : null);
        }
        public static void QuestDone(Quest q)
        {
            var me = Me;
            if (me == null || !Has(me) || !Guide)
            {
                return;
            }
            First(me, "quest_done", T("companion.first.quest_done"));
        }

        public static void TooFar(Architect a)
        {
            var me = Me;
            if (a == null || a != me || !Has(me) || Has(me, "r:fight.approach:fight" + _fight))
            {
                return;
            }
            int step = Has(me, "r:fight.approach:0") ? (Has(me, "r:fight.approach:1") ? 2 : 1) : 0;
            if (step >= 2)
            {
                return;
            }
            Mark(me, "r:fight.approach:" + step); Mark(me, "r:fight.approach:fight" + _fight);
            var e = Hostiles(me).FirstOrDefault();
            Show(me, new Say(step == 0 ? "companion.fight.approach.1" : "companion.fight.approach.2", ("enemy", e != null ? N(e) : Loc.T("companion.someone"))) { Pulse = "approach" }, "fight.approach", critical: true);
        }

        static void First(Architect me, string flag, Say s, Func<bool> still = null)
        {
            if (Has(me, Loc.En("companion_director.first") + flag))
            {
                return;
            }
            Mark(me, Loc.En("companion_director.first") + flag);
            if (s == null || !(Guide || Openings.Contains(flag)))
            {
                return;
            }
            _firsts.Add((s, _clock + 1.5, still));   // a moment to take in what happened first
        }

        static string Context(Game1 game, Architect me)
        {
            if ((!game.IsActive && !IgnoreFocus) || me == null || !me.IsAlive)
            {
                return null;
            }
            string gs = Game1.GameState;
            if (gs == "reaction")
            {
                return "reaction";
            }
            if (gs == "tradegui")
            {
                return "trade";
            }
            if (gs == "travelmenu")
            {
                return "map";
            }
            if (gs != "partyturn")
            {
                return null;
            }
            if (Game1.InInventory)
            {
                return PathScreen.Open ? "paths" : "menu";
            }
            if (Game1.IsInGui || InteractionWheel.IsOpen || Game1.CommandBuilderStage != "none")
            {
                return null;
            }
            if (me.CombatCycles > 0 && Hostiles(me).Any())
            {
                return "fight";
            }
            if (me.Structure != null)
            {
                return me.Structure.Type == "market" ? "market" : "inside";
            }
            return Settlement(me.Location) ? "town" : "outside";
        }

        static string Fingerprint(Architect me)
        {
            var p = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty;   // gone after death (deadsave)
            return string.Join("|", me.Location?.ID, me.District?.ID, me.Block?.ID, me.Room?.ID, me.Structure?.ID, me.Inventory?.Count, me.MainHeldObject?.ID, me.OffHeldObject?.ID,
                me.Clothing?.Count, me.SpendableLevels, me.CombatCycles > 0, Debt(me), p?.MapCursorX, p?.MapCursorZ, Game1.GameState, Game1.InInventory);
        }

        // early in Game1.Update, beside Companion.Update
        public static void Update(Game1 game, float dt, Point mouse)
        {
            dt = (float)(dt * Speed);
            _clock += dt;
            var me = Me;
            if (me != _who)
            {
                ResetFor(me);
            }
            if (me == null || !Has(me) || Game1.GameWorld?.GamePlayerAssociation?.ActiveParty == null || Tutorial.Active)
            {
                Highlight = null;
                HighlightEntity = null;
                return;
            }

            // progress: anything that changed the player's situation
            string fp = Fingerprint(me);
            if (fp != _fingerprint)
            {
                if (_fingerprint != null)
                {
                    Progress();
                }
                _fingerprint = fp;
            }
            bool click = Game1.currentMouseState.LeftButton == ButtonState.Pressed && Game1.previousMouseState.LeftButton == ButtonState.Released;
            if (click && (Game1.InInventory || Game1.GameState == "tradegui"))
            {
                Progress();
            }

            Observe(me);

            string ctx = Context(game, me);
            if (ctx != _ctx)
            {
                _ctx = ctx;
                _stuck = 0;
                _inCtx = 0;
                _visit++;
            }
            if (ctx != null)
            {
                _inCtx += dt;
                if (!Companion.Visible)
                {
                    _stuck += dt;   // (reading isn't being stuck)
                }
            }

            // the highlight goes once its button is used (or after a while)
            if ((Highlight != null || HighlightEntity != null) && (_clock - _highlightSince > 25 || (click && HighlightRect().Contains(mouse))))
            {
                Highlight = null;
                HighlightEntity = null;
            }

            if (_clock - _lastTick < 0.25)
            {
                return;
            }
            _lastTick = _clock;

            // firsts, once the fight is over
            for (int i = 0; i < _firsts.Count; i++)
            {
                bool stale; try { stale = _firsts[i].Still != null && !_firsts[i].Still(); } catch { stale = true; }
                if (stale)
                {
                    _firsts.RemoveAt(i);
                    i--;
                    continue;
                } // (e.g. the soul's already spent)
                if ((me.CombatCycles > 0 && Hostiles(me).Any()) || _clock < _firsts[i].From)
                {
                    break;
                }
                Show(me, _firsts[i].S, "first", _firsts[i].Still, _firsts[i].Still);
                _firsts.RemoveAt(i);
                break;
            }

            if (ctx == null)
            {
                return;
            }
            var (rule, say) = Pick(me, ctx, _stuck, _inCtx, Companion.Visible);
            if (say == null)
            {
                return;
            }
            int step = LastStep, fight = _fight, fixedBefore = _fixed;
            if (rule.Lesson)
            {
                Show(me, say, rule.Id, () => _fixed == fixedBefore, () => _fixed == fixedBefore, rule.Critical);   // (stays until they've done it)
            }
            else
            {
                Show(me, say, rule.Id, () => { try { return rule.When(me) && (rule.Contexts == null || rule.Contexts.Contains(_ctx)); } catch { return false; } },
                    () => rule.When(me), rule.Critical, () => Unsay(me, rule.Id, step, fight));
            }
            if (!rule.Notice && rule.Wait[0] > 1)
            {
                _unanswered++;
            }
            _stuck = 0;
        }

        // never read: it may be said again
        static void Unsay(Architect me, string id, int step, int fight)
        {
            me.SentCompanionMessages.Remove($"r:{id}:{step}");
            me.SentCompanionMessages.Remove($"r:{id}:fight{fight}");
        }
        static int LastStep;

        internal static (Rule, Say) Pick(Architect me, string ctx, double stuck, double inCtx = -1, bool criticalOnly = false)
        {
            foreach (var r in Rules)
            {
                if (r.Contexts != null && !r.Contexts.Contains(ctx))
                {
                    continue;
                }
                if (criticalOnly && !r.Critical)
                {
                    continue;
                }
                if (r.GuideOnly && !Guide)
                {
                    continue;
                }
                if (Has(me, $"r:{r.Id}:done"))
                {
                    continue;
                }
                int i = 0;
                while (i < r.Steps.Count && Has(me, $"r:{r.Id}:{i}")) i++;
                int step = i;
                if (step >= r.Steps.Count)
                {
                    continue;
                }
                if (r.PerFight)
                {
                    if (!r.AnyFight && _fight > HelpFights)
                    {
                        continue;
                    }
                    if (Has(me, $"r:{r.Id}:fight{_fight}"))
                    {
                        continue;
                    }
                }
                if (r.PerVisit && _lastVisitFired.TryGetValue(r.Id, out int v) && v == _visit)
                {
                    continue;
                }
                bool applies;
                try { applies = r.When(me); } catch { applies = false; }
                if (!applies)
                {
                    continue;
                }
                double wait = r.Wait[Math.Min(step, r.Wait.Length - 1)];
                if (wait > 1 && !r.Notice && _unanswered >= 3)
                {
                    wait *= 2; // they've ignored three: slow down until they do something
                }
                if ((r.Critical && inCtx >= 0 ? inCtx : stuck) < wait)
                {
                    continue;
                }
                Say s;
                try { s = r.Steps[step](me); } catch { s = null; }
                if (s == null)
                {
                    continue;
                }
                Mark(me, $"r:{r.Id}:{step}");
                LastStep = step;
                if (s.StopsRule)
                {
                    Mark(me, $"r:{r.Id}:done");
                }
                if (r.PerFight)
                {
                    Mark(me, $"r:{r.Id}:fight{_fight}");
                }
                if (r.PerVisit)
                {
                    _lastVisitFired[r.Id] = _visit;
                }
                return (r, s);
            }
            return (null, null);
        }

        internal static int TestFight { get => _fight; set => _fight = value; }
        internal static void TestNewVisit() => _visit++;
        internal static bool TestStruck { set => _struckThisFight = value; }
        internal static void TestObserve(Architect me)
        {
            if (me != _who)
            {
                ResetFor(me);
            }
            Observe(me);
        }
        internal static List<string> TestPendingFirsts => _firsts.Select(f => f.S.Id).ToList();
        internal static void TestClearFirsts() => _firsts.Clear();

        static readonly Dictionary<string, int> _lastVisitFired = new();

        static void Observe(Architect me)
        {
            // fights: counted when one starts; the foes alive in it are watched for the first kill
            bool fighting = me.CombatCycles > 0 && Hostiles(me).Any();
            if (fighting && !_inFight)
            {
                _inFight = true;
                _struckThisFight = false;
                _strikesOpen = 0;
                _hitOpen = false;
                _fight++;
                Mark(me, "fight#" + _fight);
                _foes.Clear();
                _heldAtFightStart = me.MainHeldObject;
                _objectsAtFightStart.Clear();
                foreach (var o in ObjectsHere(me) ?? new EntityList<Object>())
                {
                    if (o != null)
                    {
                        _objectsAtFightStart.Add(o.ID);
                    }
                }
            }
            if (_inFight || _foes.Count > 0)
            {
                if (_inFight)
                {
                    foreach (var h in Hostiles(me)) _foes.Add(h.ID);
                }
                foreach (int id in _foes.ToList())
                {
                    var f = Entity.EntityGetOrNull<Architect>(id);
                    if (f != null && !f.IsAlive)
                    {
                        _foes.Remove(id);
                        var dropped = ObjectsHere(me)?.Where(o => o != null && o.IsWeapon && !_objectsAtFightStart.Contains(o.ID) && o != _heldAtFightStart).OrderByDescending(o => o.Value()).FirstOrDefault();
                        var mine = me.MainHeldObject;
                        // new on the floor since the fight began, and not the player's own
                        bool droppedAny = ObjectsHere(me)?.Any(o => o != null && !_objectsAtFightStart.Contains(o.ID) && o.Owner != me && o != _heldAtFightStart) == true;
                        First(me, "kill", dropped != null && mine != null && mine.IsWeapon && dropped.Value() > mine.Value()
                            ? T("companion.first.kill.better", ("enemy", N(f)), ("item", N(dropped)), ("weapon", N(mine)))
                            : droppedAny ? T("companion.first.kill", ("enemy", N(f))) : T("companion.first.kill.clean", ("enemy", N(f))));
                    }
                }
            }
            if (me.CombatCycles == 0 && _inFight)
            {
                _inFight = false;
                // the first fight over and hurt: the orb heals, and it can do so by itself after every fight
                if (me.IsAlive && !me.AutoHeal && me.Energy < me.MaxEnergy * 0.8m)
                {
                    First(me, "heal", new Say("companion.first.heal") { Pulse = "orb" }, () => me.IsAlive && !me.AutoHeal && me.HealTryCycles == 0 && me.CombatCycles == 0 && Hostiles(me).Count == 0 && me.Energy < me.MaxEnergy);
                }
            }
            if (!_inFight && !fighting)
            {
                _foes.Clear();
            }

            // new things picked up
            foreach (var o in me.Inventory)
            {
                if (o == null || _inv.Contains(o.ID))
                {
                    continue;
                }
                _inv.Add(o.ID);
                if (InMarket(me) && !o.IsWeapon && !IsClothing(o))
                {
                    continue;
                }
                if (HeavyPct(me, o) >= HeavyFrom)
                {
                    First(me, "heavy", T("companion.first.heavy", ("item", N(o)), ("pct", HeavyPct(me, o))), () => me.Inventory.Contains(o));
                }
                if (o.Imbuements.Count > 0 && !Vit(o))
                {
                    First(me, "imbued", T("companion.first.imbued", ("item", N(o))));
                }
                else if ((o != null && o.Type != null && o.Type.StartsWith("potion")))
                {
                    First(me, "potion", T("companion.first.potion", ("item", N(o))), () => me.Inventory.Contains(o));
                }
                else if ((o != null && (o.CompositionContent != null || o.LetterContent != null || o.Type == "skill scroll" || o.Type == "map" || o.Type == "book")))
                {
                    First(me, "readable", T("companion.first.readable", ("item", N(o))));
                }
                else if (IsClothing(o))
                {
                    First(me, "clothing", T("companion.first.clothing", ("item", N(o))), () => me.Inventory.Contains(o));
                }
            }
            if (me.Inventory.Count < _inv.Count - 8)
            {
                _inv.Clear();
                foreach (var o in me.Inventory) _inv.Add(o.ID);
            }

            // souls and paths
            if (_souls >= 0 && me.SpendableLevels > _souls)
            {
                First(me, "soul", T("companion.first.soul"), () => me.SpendableLevels > 0);
                if (Guide)
                {
                    _pendingPathsPulse = true;
                }
            }
            _souls = me.SpendableLevels;
            int ps = PathSum(me);
            if (_pathSum >= 0 && ps > _pathSum)
            {
                var p = PathScreen.Paths.Where(pp => pp.Get(me) > 0).OrderByDescending(pp => pp.Get(me)).FirstOrDefault(pp => pp.Get(me) >= 1);
                if (p != null)
                {
                    int lv = p.Get(me);
                    var next = PathScreen.LadderFor(p.Name).FirstOrDefault(r => r.Level > lv && !System.Text.RegularExpressions.Regex.IsMatch(r.Text.Trim(), @"^LVL \d+\+?: \+1 [A-Z]{3}\.?$"));
                    if (next.Text != null)
                    {
                        string txt = System.Text.RegularExpressions.Regex.Replace(next.Text.Trim(), @"^LVL \d+\+?: ", "");
                        First(me, "channel", T("companion.first.channel", ("path", p.Name), ("n", next.Level - lv), ("next", txt)));
                    }
                }
                _pendingPathsPulse = false;
            }
            _pathSum = ps;
            if (_pendingPathsPulse && Game1.InInventory && !PathScreen.Open && me.SpendableLevels > 0)
            {
                SetHighlight("paths");
                _pendingPathsPulse = false;
            }

            // surrenders
            int ytm = me.ArchitectsWhoSurrenderedToMe.Count, iy = me.ArchitectsWhoISurrenderedTo.Count;
            if (_yieldedToMe >= 0 && ytm > _yieldedToMe)
            {
                var who = me.ArchitectsWhoSurrenderedToMe.LastOrDefault(e => e != null && e.IsAlive);
                if (who != null)
                {
                    First(me, "captive", T("companion.first.captive", ("enemy", N(who))), () => who.IsAlive && !who.Bound);
                }
            }
            if (_iYielded >= 0 && iy > _iYielded)
            {
                First(me, "yielded", T("companion.first.yielded"));
            }
            _yieldedToMe = ytm; _iYielded = iy;

            // places
            int loc = me.Location?.ID ?? -1;
            if (loc != _locId)
            {
                if (_locId >= 0)
                {
                    Discover(me, "left_district");
                }
                if (me.Location != null)
                {
                    Mark(me, "v:" + loc);
                }
                _locId = loc;
                _clearingState = me.Location?.ClearingState ?? -1;
            }
            if (Clearings.Is(me.Location) && _clearingState == 1 && me.Location.ClearingState == 2)
            {
                First(me, "claim", T("companion.first.claim"));
            }
            _clearingState = me.Location?.ClearingState ?? -1;

            bool inMarket = InMarket(me);
            if (_wasInMarket && !inMarket && HasWeapon(me))
            {
                Discover(me, "left_market");
            }
            _wasInMarket = inMarket;

            var pp2 = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
            if (Game1.GameState == "travelmenu" && _mapCursor != default && _mapCursor != (pp2.MapCursorX, pp2.MapCursorZ))
            {
                Discover(me, "map_moved");
            }
            _mapCursor = (pp2.MapCursorX, pp2.MapCursorZ);
        }
        static bool _pendingPathsPulse;

        public static bool OnDeath(Architect a)
        {
            if (a == null || a.CompanionColor == "nocomp" || Has(a, "first:death"))
            {
                return true;
            }
            Mark(a, "first:death");
            string id = Game1.GameWorld?.Drift is DriftState { Joined: false } ? "drift.companion.first_death" : "companion.first.death";   // (Drift: the button says Drift Again)
            Companion.Queue(a, id, Prefix(a) + Loc.T(id));
            return true;
        }

        static string Prefix(Architect a) => Name(a) + ": ";

        static void Show(Architect me, Say s, string id, Func<bool> still = null, Func<bool> live = null, bool critical = false, Action missed = null)
        {
            if (s == null)
            {
                return;
            }
            if (s.Pulse != null)
            {
                SetHighlight(s.Pulse);
            }
            if (s.PulseAt != null)
            {
                HighlightEntity = s.PulseAt;
                Highlight = null;
                _highlightSince = _clock;
            }
            if (s.Id != null)
            {
                Companion.Queue(me, id + ":" + s.Id, Prefix(me) + Loc.Cap(Loc.T(s.Id, s.Slots)), still, live, critical, missed);
            }
            Log?.Invoke($"{_clock:0.0}s [{id}] {s.Id ?? (Loc.En("companion_director.pulse") + " ") + (s.Pulse ?? N(s.PulseAt)) + ")"}");
        }

        public static double Speed = 1;

        // Test runs: the clock runs even though the window isn't focused
        public static bool IgnoreFocus;

        // Test runs: every line and pulse as it's said
        public static Action<string> Log;

        public static string IntroLine(Architect a) => Prefix(a) + Loc.T("companion.intro", ("companion", Name(a)));

        // the pulse
        public static string Highlight;
        public static Entity HighlightEntity;
        static double _highlightSince;
        static void SetHighlight(string key) { Highlight = key; HighlightEntity = null; _highlightSince = _clock; }

        static Rectangle HighlightRect() => HighlightEntity != null ? RectOf(HighlightEntity) : RectOf(Highlight);

        public static Rectangle RectOf(Entity e)
        {
            if (e == null)
            {
                return Rectangle.Empty;
            }
            foreach (var (r, x) in InteractionWheel.LastSceneHitboxes)
            {
                if (x == e)
                {
                    return r;
                }
            }
            foreach (var (r, x) in Game1.EntityHitboxes)
            {
                if (x == e)
                {
                    return r;
                }
            }
            return Rectangle.Empty;
        }

        public static Rectangle RectOf(string key)
        {
            switch (key)
            {
                case "trade": return Game1.TradeButton.Visible ? Game1.TradeButton.Hitbox : Rectangle.Empty;
                case "menu": return !Game1.InInventory ? Game1.Inventory.Hitbox : Rectangle.Empty;
                case "paths": return Game1.InInventory && !PathScreen.Open ? PathScreen.OpenButton : Rectangle.Empty;
                case "orb": return Game1.InInventory ? Rectangle.Empty : Game1.HealRect;
                case "strike": return ActionBar.ButtonRect("strike");
                case "approach": return ActionBar.ButtonRect("approach");
                case "spell": return ActionBar.ButtonRect("spell");
                case "retract": return ActionBar.ButtonRect("retract");
                case "reposition": return ActionBar.ButtonRect("reposition").IsEmpty ? RectOf("exposure") : ActionBar.ButtonRect("reposition");
                case "exposure": return Game1.InInventory ? Rectangle.Empty : Game1.bodyPartsRect;
                case "pad:n": return Game1.InInventory ? Rectangle.Empty : HudSkin.PadCell(Game1.MovePadArea, 1, 0);
                case "pad:s": return Game1.InInventory ? Rectangle.Empty : HudSkin.PadCell(Game1.MovePadArea, 1, 2);
                case "pad:w": return Game1.InInventory ? Rectangle.Empty : HudSkin.PadCell(Game1.MovePadArea, 0, 1);
                case "pad:e": return Game1.InInventory ? Rectangle.Empty : HudSkin.PadCell(Game1.MovePadArea, 2, 1);
            }
            return Rectangle.Empty;
        }

        // the orb
        public static Rectangle OrbRect;
        public static long OrbFrame = -100;
        // Game1 draws the orb: the local player's orb is remembered
        public static void NoteOrb(Architect a, Rectangle r)
        {
            if (a == Me)
            {
                OrbRect = r;
                OrbFrame = Game1.DrawFrameNumber;
            }
        }

        // Near the end of Game1.Draw: the pulse
        public static void Draw(SpriteBatch sb, Color flame, Point mouse)
        {
            var me = Me;
            if (me == null || !Has(me) || Tutorial.Active)
            {
                return;
            }
            float t = (float)_clock;

            CompanionPanel.DrawPulse(sb, HighlightRect(), flame, t);
        }
    }
}
