using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class DriftSetup
    {
        static World W => Game1.GameWorld;

        public sealed class Role
        {
            public string Id, Name, Kit, Blurb;
            public int[] Stats;
        }

        public static readonly Role[] Roles =
        {
            new Role { Id = "brawler", Name = Loc.En("drift_setup.brawler"), Kit = "knight", Stats = new[] { 7, 5, 4, 3, 1, 2, 6 }, Blurb = Loc.En("drift_setup.sword_helmet_and_breastplate_strong_and") },
            new Role { Id = "duelist", Name = Loc.En("drift_setup.duelist"), Kit = "duelist", Stats = new[] { 5, 7, 6, 3, 2, 1, 4 }, Blurb = Loc.En("drift_setup.a_fine_blade_and_quick_hands") },
            new Role { Id = "scout", Name = Loc.En("drift_setup.scout"), Kit = "scout", Stats = new[] { 3, 6, 7, 1, 4, 2, 5 }, Blurb = Loc.En("drift_setup.light_gear_for_long_roads_quick") },
            new Role { Id = "spy", Name = Loc.En("drift_setup.spy"), Kit = "spy", Stats = new[] { 2, 5, 6, 7, 4, 3, 1 }, Blurb = Loc.En("drift_setup.a_dagger_and_a_cloak_you") },
            new Role { Id = "mage", Name = Loc.En("drift_setup.mage"), Kit = "mage", Stats = new[] { 1, 2, 3, 5, 7, 6, 4 }, Blurb = Loc.En("drift_setup.a_little_magic_and_a_lot") },
        };

        public static Faction Chosen;
        public static List<Role> Offered = new List<Role>();
        // Factions drifted with before (Drift Again picks another)
        public static List<int> Past = new List<int>();
        public static string Problem;

        public static bool Prepare(World w)
        {
            Problem = null;
            foreach (var f in w.AllFactions.Where(f => f != null && !f.Dissolved)) FactionLife.EnsureAgenda(w, f);
            var ok = w.AllFactions.Where(Fit).ToList();
            if (ok.Count == 0)
            {
                Problem = Loc.T("drift.setup.no_faction");
                Chosen = null;
                return false;
            }
            var fresh = ok.Where(f => !Past.Contains(f.ID)).ToList();
            if (fresh.Count > 0)
            {
                ok = fresh;
            }
            // a faction with work for you first: the rival's plan, people near home
            Chosen = ok.OrderByDescending(f => Score(w, f)).ThenBy(_ => w.rnd.Next()).First();
            Offered = Roles.OrderBy(_ => w.rnd.Next()).Take(3).ToList();
            return true;
        }

        public static bool Fit(Faction f)
        {
            if (f == null || f.Dissolved)
            {
                return false;
            }
            var core = FactionLife.Core(f);
            var s = FactionLife.CoreStructure(f);
            var lead = FactionLife.Leader(f);
            return core != null && core.Districts.Count > 0 && s != null && s.Block?.District != null && lead != null && !lead.Bound && FactionLife.Members(f).Count(m => !m.Bound) >= 2;
        }

        static int Score(World w, Faction f)
        {
            int s = FactionLife.Members(f).Count();
            if (FactionLife.Rival(f)?.CurrentPlan != null)
            {
                s += 10;
            }
            if (FactionLife.Rival(f) != null)
            {
                s += 5;
            }
            return s;
        }

        // begin

        public static bool Begin(Role role)
        {
            var w = W;
            var f = Chosen;
            if (f == null || role == null)
            {
                return false;
            }
            w.ProgressToNextMorning();
            if (!Fit(f))
            {
                Problem = Loc.T("drift.setup.fell_apart", ("faction", f.Name));
                return false;
            }
            var core = FactionLife.Core(f);
            var lead = FactionLife.Leader(f);
            var me = MakeRecruit(w, f, role, null);
            if (me == null)
            {
                Problem = Loc.T("drift.setup.nobody_fit");
                return false;
            }

            w.GamePlayerAssociation = new Association(new EntityList<Architect>() { me }, "adventurer", me, core, true);
            me.Group = w.GamePlayerAssociation.ActiveParty;
            Game1.MostRecentPartyTurnArchitect = me;
            Game1.TheChosenOne = me;
            w.GameMode = "chronicle";   // (Drift plays as Chronicle underneath; World.Drift marks it)
            Game1.DoCompanionThing = Companion.Enabled;
            if (Game1.DoCompanionThing)
            {
                me.CompanionColor = Game1.Colors[Game1.r.Next(Game1.Colors.Count)];
            }

            var d = StartState(w, f, core, lead, role.Id, new List<Architect> { me });
            Game1.Exposition.Clear();
            foreach (var line in Synopsis(w, f, me, d)) Game1.Exposition.Add(new TextStorage(line, UITheme.Text, new EntityList<Entity>() { f }));
            Game1.OpeningExposition = true;
            Game1.ExpositionParagraphs = true;
            Game1.LoadIntoWorldFirstTime = true;
            return true;
        }

        public static List<Architect> BeginParty(List<(int Player, string Role, bool Companion)> picks)
        {
            var w = W;
            var f = Chosen;
            if (f == null || picks == null || picks.Count == 0)
            {
                Problem ??= Loc.T("drift.setup.nobody_fit");
                return null;
            }
            w.ProgressToNextMorning();
            if (!Fit(f))
            {
                Problem = Loc.T("drift.setup.fell_apart", ("faction", f.Name));
                return null;
            }
            var core = FactionLife.Core(f);
            var lead = FactionLife.Leader(f);
            var party = new List<Architect>();
            foreach (var p in picks)
            {
                var role = Roles.FirstOrDefault(r => r.Id == p.Role) ?? Roles[0];
                var a = MakeRecruit(w, f, role, party);
                if (a == null)
                {
                    Problem = Loc.T("drift.setup.not_enough_recruits", ("faction", f.Name), ("count", picks.Count));
                    return null;
                }
                party.Add(a);
            }
            w.GamePlayerAssociation = new Association(new EntityList<Architect>(party), "adventurer", party[0], core, true);
            for (int i = 0; i < picks.Count; i++)
            {
                var a = party[i];
                a.Group = w.GamePlayerAssociation.ActiveParty;
                if (picks[i].Companion)
                {
                    a.CompanionColor = Game1.Colors[Game1.r.Next(Game1.Colors.Count)];
                }
            }
            w.GameMode = "chronicle";
            var first = Roles.FirstOrDefault(r => r.Id == picks[0].Role) ?? Roles[0];
            StartState(w, f, core, lead, first.Id, party);
            return party;
        }

        static Architect MakeRecruit(World w, Faction f, Role role, List<Architect> taken)
        {
            var core = FactionLife.Core(f);
            var home = FactionLife.CoreStructure(f);
            var lead = FactionLife.Leader(f);
            var me = FindRecruit(w, f, core, lead, taken);
            if (me == null)
            {
                return null;
            }

            // out of wherever they were
            if (me.Room != null)
            {
                me.Room.Architects.Remove(me);
            }
            if (me.Block != null)
            {
                me.Block.Architects.Remove(me);
            }
            me.District?.DistrictArchitects.Remove(me);
            if (me.Group != null)
            {
                w.HistoricalEvents.Add(new Event(Loc.En("drift_setup.left_to_join", ("stamp", Event.Stamp()), ("me", me.Name), ("group", me.Group.Name), ("f", f.Name)), core.Region, new EntityList<Entity>() { me, me.Group, f }));
                me.Group.Architects.Remove(me);
            }
            me.Room = null; me.Block = null;
            me.Location = core; me.HomeLocation = core; me.District = home.Block.District;
            me.NextMigrationLocation = null;
            me.Bound = false;
            if (!me.SelfPopulated)
            {
                me.PopulateSelf(true);
            }
            me.Level = 1;
            var st = role.Stats;
            me.Strength = st[0]; me.Dexterity = st[1]; me.Agility = st[2]; me.Charisma = st[3]; me.Focus = st[4]; me.Creativity = st[5]; me.Endurance = st[6];
            me.MainInteractionAppendage = me.FindBodyPart("right hand") ?? me.MainInteractionAppendage;
            me.OffInteractionAppendage = me.FindBodyPart("left hand") ?? me.OffInteractionAppendage;
            me.KitOutArchitect(role.Kit);
            me.Energy = me.MaxEnergy;
            return me;
        }

        public static DriftState JoinFrom(World w, Faction f, List<Architect> party)
        {
            if (!Fit(f) || party == null || party.Count == 0)
            {
                return null;
            }
            return StartState(w, f, FactionLife.Core(f), FactionLife.Leader(f), null, party, joined: true);
        }

        static DriftState StartState(World w, Faction f, Location core, Architect lead, string roleId, List<Architect> party, bool joined = false)
        {
            var home = FactionLife.CoreStructure(f);
            var giver = PickGiver(w, f, core, lead);
            var d = new DriftState
            {
                FactionId = f.ID, GiverId = giver?.ID ?? lead.ID, StartStructureId = home.ID, StartLocationId = core.ID, Role = roleId, Joined = joined,
                PastFactions = new List<int>(Past),
            };
            w.Drift = d;
            if (!Past.Contains(f.ID))
            {
                Past.Add(f.ID);
            }
            foreach (var me in party)
            {
                foreach (var m in FactionLife.Members(f))
                {
                    m.ChangeOpinion(me, 60, Loc.En("drift_setup.a_new_recruit")); me.ChangeOpinion(m, 30, Loc.En("drift_setup.my_faction"));
                    // you know everyone in your faction by name, and they know you
                    if (m != me && !me.KnownArchitects.Contains(m))
                    {
                        me.KnownArchitects.Add(m);
                    }
                    if (m != me && !m.KnownArchitects.Contains(me))
                    {
                        m.KnownArchitects.Add(me);
                    }
                }
                foreach (var o in party)
                {
                    if (o != me)
                    {
                        me.ChangeOpinion(o, 30, Loc.En("drift_setup.my_faction"));
                    }
                }
                w.HistoricalEvents.Add(new Event(joined ? Loc.En("drift_setup.asked_to_take_them_in_and", ("stamp", Event.Stamp()), ("me", me.Name), ("f", f.Name)) : Loc.En("drift_setup.joined_as_its_newest_recruit", ("stamp", Event.Stamp()), ("me", me.Name), ("f", f.Name)), core.Region, new EntityList<Entity>() { me, f, core }).Typed("drift_join", me));
            }
            return d;
        }

        static Architect FindRecruit(World w, Faction f, Location core, Architect lead, List<Architect> taken = null)
        {
            bool Ok(Architect a) => a != null && (taken == null || !taken.Contains(a)) && a.IsAlive && !a.Bound && !a.IsCalamity && !a.Transient && a.Unit == null && a.Location != null
                                    && w.HumanoidRaces.Contains(a.Race) && a.Level <= 1 && a.Age >= Architect.AdultAge && a.Profession != "trader" && a.Profession != "guard"
                                    && FactionLife.FactionOf(a) == null && a.Location.Government != a && !(a.Location.Government is Group g && g.Architects.Contains(a))
                                    && a.AssociatedQuest == null;
            return w.AllHistoricalArchitects.Where(Ok)
                    .OrderBy(a => a.Race == lead?.Race ? 0 : 1).ThenBy(a => FactionLife.Tiles(core, a.Location)).ThenBy(a => a.ID).FirstOrDefault();
        }

        static Architect PickGiver(World w, Faction f, Location core, Architect lead)
        {
            bool Free(Architect a) => a != null && a.IsAlive && !a.Bound && a.Unit == null && !a.Transient;
            var atHome = FactionLife.Members(f).Where(a => Free(a) && a.Location == core).ToList();
            var g = atHome.Contains(lead) ? lead : atHome.OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
            if (g != null)
            {
                return g;
            }
            g = Free(lead) ? lead : FactionLife.Members(f).Where(Free).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
            if (g == null)
            {
                return null;
            }
            Bring(g, core, FactionLife.CoreStructure(f));
            return g;
        }

        public static void Bring(Architect a, Location core, Structure s)
        {
            if (a == null || core == null || s?.Block?.District == null || Game1.LoadedArchitects.Contains(a))
            {
                return;
            }
            if (a.Room != null)
            {
                a.Room.Architects.Remove(a);
            }
            if (a.Block != null)
            {
                a.Block.Architects.Remove(a);
            }
            a.District?.DistrictArchitects.Remove(a);
            a.Room = null; a.Block = null;
            a.Location = core; a.District = s.Block.District; a.NextMigrationLocation = null;
            if (!a.District.DistrictArchitects.Contains(a))
            {
                a.District.DistrictArchitects.Add(a);
            }
        }

        public static List<string> Synopsis(World w, Faction f, Architect me, DriftState d, string roleId = null, List<Architect> mates = null)
        {
            var lines = new List<string>();
            var core = FactionLife.Core(f);
            var lead = FactionLife.Leader(f);
            var rival = FactionLife.Rival(f);
            var role = Roles.FirstOrDefault(r => r.Id == (roleId ?? d.Role));
            int n = FactionLife.Members(f).Count();
            lines.Add(role != null
                ? Loc.T("drift.synopsis.you_are_role", ("name", me.Name), ("faction", f.Name), ("role", Loc.T("drift.role." + role.Id + ".name").ToLower()))
                : Loc.T("drift.synopsis.you_are", ("name", me.Name), ("faction", f.Name)));
            var others = (mates ?? new List<Architect>()).Where(m => m != me).ToList();
            if (others.Count > 0)
            {
                lines.Add(Loc.T("drift.synopsis.with_you", ("names", Game1.FormatAndList(others.Select(m => m.Name).ToList()))));
            }
            lines.Add(Loc.T("drift.synopsis.band_does", ("faction", f.Name), ("count", n), ("agenda", f.Agenda ?? "other"), ("place", core.Name), ("leader", lead.Name)));
            if (rival != null)
            {
                var rc = FactionLife.Core(rival);
                string where = rc != null ? Loc.T("drift.synopsis.rival_of", ("place", rc.Name)) : "";
                lines.Add(rival.CurrentPlan != null
                    ? Loc.T("drift.synopsis.rivals_planning", ("rival", rival.Name), ("of", where), ("plan", rival.CurrentPlan.Name))
                    : Loc.T("drift.synopsis.rivals", ("rival", rival.Name), ("of", where)));
            }
            var giver = d.Giver;
            string arrive = f.Organized ? Loc.T("drift.synopsis.wake_bastion", ("building", FactionLife.CoreStructure(f)?.Called()), ("place", core.Name)) : Loc.T("drift.synopsis.wake_house", ("house", Homes.Base(f.House)), ("place", core.Name));
            lines.Add(giver != null ? Loc.T("drift.synopsis.arrive_giver", ("where", arrive), ("giver", giver.Name)) : Loc.T("drift.synopsis.arrive", ("where", arrive)));
            return lines;
        }

        // placing

        public static bool PlaceAtStart(Architect me) => me != null && PlaceAtStart(new List<Architect> { me });

        static List<Object> StarterGear(World w, List<Architect> party, Structure s)
        {
            var list = new List<Object>();
            int n = party.Count;
            var civ = s.Block?.District?.Location?.HomeCivilization;
            Material cloth = civ?.CulturalCloth ?? (w.Cloths.Count > 0 ? w.Cloths[0] : w.Glass);
            Material Metal() => w.GetRandomMaterialByStrength(w.Metals, 2);
            Object Make(string type, Material m) => new Object(null, type, new EntityList<Material> { m }, null);

            var weapons = Lightrealm.Realms.CharacterCreator.StartingWeapons.OrderBy(_ => w.rnd.Next()).Take(Math.Min(Lightrealm.Realms.CharacterCreator.StartingWeapons.Length, 2 + n)).ToList();
            foreach (var t in weapons) list.Add(Make(t, Metal()));
            for (int i = 0; i < (n > 1 ? 2 : 1); i++)
            {
                var armor = Metal();
                list.Add(Make("helmet", armor));
                list.Add(Make("chestplate", armor));
            }
            var gl = Metal();
            list.Add(Make("left gauntlet", gl)); list.Add(Make("right gauntlet", gl));
            list.Add(Make("left boot", cloth)); list.Add(Make("right boot", cloth));
            for (int i = 0; i < 1 + n; i++) list.Add(Make("bandage", cloth));
            var fiber = s.Block?.District?.Location?.Region?.HarvestableFiber;
            if (fiber != null)
            {
                list.Add(Make("salve", fiber));
            }
            list.Add(Potion.Make(w, "potion of mending"));
            return list;
        }

        public static bool PlaceAtStart(List<Architect> party)
        {
            var d = W?.Drift;
            if (d == null || party == null || party.Count == 0)
            {
                return false;
            }
            var s = Entity.EntityGetOrNull<Structure>(d.StartStructureId);
            if (s?.Block == null || s.Rooms.Count == 0)
            {
                return false;
            }
            var room = s.Rooms[0];
            var dropped = new List<Object>();
            foreach (var me in party)
            {
                me.Block = s.Block; me.Room = room;
                if (!room.Architects.Contains(me))
                {
                    room.Architects.Add(me);
                }

                // the purge: what isn't plain cloth clothing goes on the floor
                var drop = me.Inventory.ToList();
                foreach (var c in me.Clothing.ToList())
                    if (!(c.IsPlainClothing && c.Materials.All(m => m?.Type == "cloth")))
                    {
                        drop.Add(c);
                        me.Clothing.Remove(c);
                    }
                me.Inventory.Clear();
                foreach (var o in drop)
                {
                    room.Objects.Add(o);
                    o.Room = room; o.Block = s.Block;
                }
                dropped.AddRange(drop);

                // then the recruit's own kit, carried: a salve, a bandage and a vial (user's call, 12-05)
                var home = s.Block?.District?.Location;
                var fiber = home?.Region?.HarvestableFiber;
                Material cloth = home?.HomeCivilization?.CulturalCloth ?? (W.Cloths.Count > 0 ? W.Cloths[0] : W.Glass);
                if (fiber != null)
                {
                    me.Inventory.Add(new Object(null, "salve", new EntityList<Material> { fiber }, null));
                }
                me.Inventory.Add(new Object(null, "bandage", new EntityList<Material> { cloth }, null));
                me.Inventory.Add(new Object(null, "vial", new EntityList<Material> { W.Glass, W.Vitalium }, null));
            }

            // the room's own generated loot goes
            foreach (var o in room.Objects.ToList())
            {
                if (dropped.Contains(o) || o is Door)
                {
                    continue;
                }
                if (Game1.FurnitureItems.Contains(o.Type))
                {
                    o.ContainedObjects?.Clear();
                }
                else
                {
                    room.Objects.Remove(o);
                }
            }
            foreach (var o in StarterGear(W, party, s))
            {
                room.Objects.Add(o);
                o.Room = room; o.Block = s.Block;
                dropped.Add(o);
            }

            // the giver waits here
            var giver = d.Giver;
            if (giver != null && giver.IsAlive && giver.District == s.Block.District && Game1.LoadedArchitects.Contains(giver))
            {
                giver.Room?.Architects.Remove(giver);
                if (giver.Room == null)
                {
                    giver.Block?.Architects.Remove(giver);
                }
                giver.Block = s.Block; giver.Room = room;
                if (!room.Architects.Contains(giver))
                {
                    room.Architects.Add(giver);
                }
                giver.Task = "idle"; giver.CyclesLeftInTask = 9999999;
            }
            if (dropped.Count > 0)
            {
                Game1.Announcements.Add(new TextStorage(Loc.T(party.Count > 1 ? "drift.start.gear_floor_party" : "drift.start.gear_floor", ("items", Game1.FormatAndList(dropped.Select(o => o.ReferredToNames.FirstOrDefault() ?? o.Type).Distinct().Take(6).ToList()))), Color.White, new EntityList<Entity>()));
            }
            if (giver != null)
            {
                Game1.Announcements.Add(new TextStorage(Loc.T("drift.start.giver_waiting", ("giver", giver.Name), ("him", DriftJobs.Him(giver))), Color.Magenta, new EntityList<Entity>() { giver }));
            }
            return true;
        }
    }
}
