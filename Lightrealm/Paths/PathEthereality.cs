using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class PathEthereality
    {
        public const int PhaseCycles = 50;
        public const decimal PhaseCost = 15, VeilCost = 20, UnveilCost = 10, CrossingCost = 35;
        static Color EtherColor => new Color(170, 130, 230);
        static World W => Game1.GameWorld;

        static void Sfx(Architect a, Microsoft.Xna.Framework.Audio.SoundEffect s)
        {
            if (s != null && W.GamePlayerAssociation.ActiveParty.Architects.Any(p => p.Block == a.Block && p.Room == a.Room))
            {
                Game1.SFX.Add(s);
            }
        }

        // LVL 4 phase
        public static bool Phase(Architect a)
        {
            if (PathUtil.Unknown(a, a.PathOfEtherealityLevel, 4))
            {
                return false;
            }
            if (Fractal.IsFractal(a) || a.Block == null)
            {
                PathUtil.Say(Loc.S("path_ethereality.you_are_already_outside_the_world"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, PhaseCost))
            {
                return false;
            }
            PathUtil.Tell(a, Loc.S("path_ethereality.slips_out_of_the_world", ("value", Game1.Capitalize(PathUtil.N(a)))), EtherColor, a);
            Fx.DiamondFx.Passive("phaseout", a);
            a.PhaseReturnPending = true;
            a.PhaseChoicePending = false;
            PathUtil.Cooldown(a, 5);   // the turn passes (the world runs on while they're away)
            a.Fractallize(PhaseCycles, keepInventory: true);
            return true;
        }

        public static void AfterRematerialize(Architect a)
        {
            if (a == null || !a.PhaseReturnPending)
            {
                return;
            }
            a.PhaseReturnPending = false;
            if (PathUtil.InParty(a))
            {
                a.PhaseChoicePending = true;
                return;
            } // the Phase screen, on their turn
            var opts = PhaseOptions(a);
            ApplyPhase(a, opts.Count == 0 ? 0 : W.rnd.Next(opts.Count));      // AI phasers pick at random
        }

        static readonly (string Dir, int Dx, int Dz)[] Sides = { ("north", 0, -1), ("east", 1, 0), ("south", 0, 1), ("west", -1, 0) };

        static Block Adjacent(Block b, int dx, int dz)
            => b?.District?.DistrictMap?.FirstOrDefault(x => x != null && x.X == b.X + dx && x.Z == b.Z + dz);

        public static List<(string Label, Block B, Structure S, Room R)> PhaseOptions(Architect a)
        {
            var list = new List<(string, Block, Structure, Room)>();
            var b = a?.Block;
            if (b == null)
            {
                return list;
            }
            if (a.Room == null)
            {
                var near = new List<Block> { b };
                foreach (var (_, dx, dz) in Sides)
                {
                    if (Adjacent(b, dx, dz) is Block adj)
                    {
                        near.Add(adj);
                    }
                }
                foreach (var nb in near)
                    foreach (var s in nb.Structures.Where(s => s != null && s.Rooms.Count > 0))
                        list.Add(("Enter " + (s.Name ?? s.Type) + (nb == b ? "" : (" " + Loc.En("path_ethereality.nearby"))), nb, s, s.Rooms[0]));
                foreach (var (dir, dx, dz) in Sides)
                    if (Adjacent(b, dx, dz) is Block adj)
                    {
                        list.Add(((Loc.En("path_ethereality.go_to_the_block") + " ") + dir, adj, null, null));
                    }
                list.Add((Loc.En("path_ethereality.stay_here"), b, null, null));
            }
            else
            {
                var r = a.Room;
                if (r.Objects.Any(o => o != null && o.Type == "exit door"))
                {
                    list.Add((Loc.En("path_ethereality.leave_through_the_exit"), r.Structure?.Block ?? b, null, null));
                }
                foreach (var d in r.Objects.OfType<Door>().Where(d => d.DestinationRoom != null && d.DestinationRoom != r && d.DestinationRoom.Structure == r.Structure))
                    list.Add((Loc.En("path_ethereality.go_through_the_door", ("direction", d.Direction)) + (string.IsNullOrEmpty(d.DestinationRoom.Name) ? "" : " to " + d.DestinationRoom.Name), r.Structure.Block, r.Structure, d.DestinationRoom));
                list.Add((Loc.En("path_ethereality.stay_here"), b, r.Structure, r));
            }
            return list;
        }

        public static void ApplyPhase(Architect a, int index)
        {
            if (a == null)
            {
                return;
            }
            a.PhaseChoicePending = false;
            var opts = PhaseOptions(a);
            if (opts.Count == 0)
            {
                return;
            }
            var (label, b, s, r) = opts[Math.Clamp(index, 0, opts.Count - 1)];
            Relocation.MoveWithin(a, b, s, r);
            // out of the fight, off the rope, past the lock
            a.CombatCycles = 0;
            a.TargetArchitect = null;
            foreach (var x in Game1.LoadedArchitects.Where(x => x != null && x.TargetArchitect == a)) x.TargetArchitect = null;
            if (a.DraggedBy != null || a.Bound)
            {
                Captives.LetGo(a);
                a.Bound = false;
            }
            PathUtil.Tell(a, Loc.S("path_ethereality.steps_back_out_of_the_fractal", ("value", Game1.Capitalize(PathUtil.N(a))), ("choice", (label == Loc.En("path_ethereality.stay_here") ? "." : $" ({label.ToLower()})."))), EtherColor, a);
            Fx.DiamondFx.Passive("phasein", a);
        }

        // LVL 6 veil / unveil
        public static bool Veil(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfEtherealityLevel, 6))
            {
                return false;
            }
            if (subject == a)
            {
                PathUtil.Say(Loc.S("path_ethereality.you_can_t_veil_yourself_phase"), Color.Yellow);
                return false;
            }
            if (subject is Architect t)
            {
                if (!t.IsAlive || !PathUtil.Near(a, t) || Fractal.IsFractal(t))
                {
                    PathUtil.Say(Loc.S("path_ethereality.there_s_no_one_like_that"), Color.Yellow);
                    return false;
                }
                // a veil is asked, not forced
                if (AnswersThemselves(a, t))
                {
                    t.VeilRequestFrom = a.ID;
                    PathUtil.Cooldown(a, 3);
                    PathUtil.Tell(a, Loc.S("path_ethereality.asks_to_veil", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(t))), EtherColor, a, t);
                    return true;
                }
                if (!(PathUtil.InParty(a) && PathUtil.InParty(t) && !AnswersThemselves(a, t)) && !(t.Energy < 50 && t.GetOpinion(a.ArchitectILookLike ?? a) >= -50 && t.TargetArchitect != a))
                {
                    PathUtil.Cooldown(a, 5);
                    PathUtil.Tell(a, Loc.S("path_ethereality.resists_the_veil", ("value", Game1.Capitalize(PathUtil.N(t)))), EtherColor, t);
                    Fx.DiamondFx.Passive("avoidthin", t, a);
                    return true;
                }
                if (!PathCosts.Spend(a, VeilCost))
                {
                    return false;
                }
                PathUtil.Cooldown(a, 20);
                DoVeil(a, t);
                return true;
            }
            if (subject is Object o)
            {
                if (o.IsBodyPart || !PathUtil.Near(a, o))
                {
                    PathUtil.Say(Loc.S("path_ethereality.there_s_nothing_like_that_nearby"), Color.Yellow);
                    return false;
                }
                if (!PathCosts.Spend(a, VeilCost))
                {
                    return false;
                }
                PathUtil.Cooldown(a, 20);
                Fx.DiamondFx.Passive("veil", a, o);
                Sfx(a, Game1.Expel);
                if (a.MainHeldObject == o)
                {
                    a.MainHeldObject = null;
                }
                if (a.OffHeldObject == o)
                {
                    a.OffHeldObject = null;
                }
                a.Inventory.Remove(o);
                o.Fractallize(Fractal.Permanent, a);
                o.VeiledById = a.ID;
                PathUtil.Tell(a, Loc.S("path_ethereality.fades_behind_s_veil", ("value", Game1.Capitalize(PathUtil.N(o))), ("value2", PathUtil.N(a))), EtherColor, a, o);
                return true;
            }
            PathUtil.Say(Loc.S("path_ethereality.you_can_only_veil_a_person"), Color.Yellow);
            return false;
        }

        static void DoVeil(Architect a, Architect t)
        {
            t.VeilRequestFrom = 0;
            PathUtil.Tell(a, Loc.S("path_ethereality.draws_a_veil_over_they_fade", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(t))), EtherColor, a, t);
            Fx.DiamondFx.Passive("veil", a, t);
            Sfx(a, Game1.Expel);
            t.Fractallize(Fractal.Permanent, keepInventory: true);
            t.VeiledById = a.ID;
        }

        public static bool AnswersThemselves(Architect a, Architect t)
        {
            if (!PathUtil.InParty(t))
            {
                return false;
            }
            if (!PathUtil.InParty(a))
            {
                return true; // a stranger veiling a party member: the player says yes or no
            }
            return Multiplayer.Active && MultiplayerGame.OwnerOf(t) >= 0 && MultiplayerGame.OwnerOf(t) != MultiplayerGame.OwnerOf(a);
        }

        // Who asked to veil this architect (null: nobody, or they're gone)
        public static Architect VeilAsker(Architect t) => t?.VeilRequestFrom > 0 ? Entity.EntityGetOrNull<Architect>(t.VeilRequestFrom) : null;

        public static bool AnswerVeil(Architect executor, bool yes)
        {
            var party = W.GamePlayerAssociation?.ActiveParty?.Architects;
            var t = executor.VeilRequestFrom != 0 ? executor
                : party?.FirstOrDefault(x => x != null && x.VeilRequestFrom != 0 && (!Multiplayer.Active || MultiplayerGame.OwnerOf(x) == MultiplayerGame.OwnerOf(executor)));
            if (t == null)
            {
                PathUtil.Say(Loc.S("path_ethereality.no_veil_asked"), Color.Yellow);
                return false;
            }
            var a = VeilAsker(t);
            t.VeilRequestFrom = 0;
            if (!yes)
            {
                if (a != null)
                {
                    PathUtil.Tell(a, Loc.S("path_ethereality.declines_the_veil", ("value", Game1.Capitalize(PathUtil.N(t)))), EtherColor, t, a);
                }
                return true;
            }
            if (a == null || !a.IsAlive || Fractal.IsFractal(a) || !t.IsAlive || Fractal.IsFractal(t) || !PathUtil.Near(a, t))
            {
                PathUtil.Say(Loc.S("path_ethereality.veil_too_late"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, VeilCost))
            {
                return false;
            }
            DoVeil(a, t);
            return true;
        }

        // everything this architect has veiled (still in the fractal realm)
        public static IEnumerable<Entity> Veiled(Architect a)
            => W.FractalArchitects.Where(x => x != null && x.VeiledById == a.ID).Cast<Entity>()
               .Concat(W.FractalObjects.Where(o => o != null && o.VeiledById == a.ID));

        public static bool Unveil(Architect a, Entity subject)
        {
            if (PathUtil.Unknown(a, a.PathOfEtherealityLevel, 6))
            {
                return false;
            }
            if (subject == null || !Veiled(a).Contains(subject))
            {
                PathUtil.Say(Loc.S("path_ethereality.you_have_veiled_nothing_like_that"), Color.Yellow);
                return false;
            }
            if (a.Block == null)
            {
                PathUtil.Say(Loc.S("path_ethereality.you_are_nowhere_to_bring_them"), Color.Yellow);
                return false;
            }
            if (!PathCosts.Spend(a, UnveilCost))
            {
                return false;
            }
            PathUtil.Cooldown(a, 10);
            var here = (a.Location, a.District, a.Block, a.Structure, a.Room);
            // back to your current room / block
            if (subject is Architect t)
            {
                t.RematerializeLocation = here;
                Fractal.Rematerialize(t);
                W.FractalArchitects.Remove(t);
                if (!Game1.LoadedArchitects.Contains(t))
                {
                    Game1.LoadedArchitects.Add(t);
                }
                Game1.LoadedArchitectsToRemove.Remove(t);
            }
            else if (subject is Object o)
            {
                o.RematerializeLocation = here;
                Fractal.Rematerialize(o);
                W.FractalObjects.Remove(o);
            }
            PathUtil.Tell(a, Loc.S("path_ethereality.lifts_the_veil_steps_back_into", ("value", Game1.Capitalize(PathUtil.N(a))), ("value2", PathUtil.N(subject))), EtherColor, a, subject);
            Fx.DiamondFx.Passive("unveil", a, subject);
            Sfx(a, Game1.Extract);
            return true;
        }

        // LVL 8 crossing
        public static List<Location> Destinations(Architect a)
            => W.AllLocations.Where(l => l != null && l.Explored && l != a?.Location && l.Districts.Count > 0).OrderBy(l => l.Name).ThenBy(l => l.ID).ToList();

        static bool CanCross(Architect a, bool say)
        {
            if (PathUtil.Unknown(a, a.PathOfEtherealityLevel, 8))
            {
                return false;
            }
            if (PathDaily.Used(a, "crossing"))
            {
                if (say)
                {
                    PathUtil.Say(Loc.S("path_ethereality.you_have_already_crossed_once_today"), Color.Yellow);
                }
                return false;
            }
            if (a.Energy < PathCosts.Adjusted(a, CrossingCost))
            {
                if (say)
                {
                    PathUtil.Say(Loc.S("path_ethereality.not_enough_energy"), Color.Orange);
                }
                return false;
            }
            if (Game1.GameWorld.GameMode != "chronicle")
            {
                if (say)
                {
                    PathUtil.Say(Loc.S("path_ethereality.there_is_nowhere_to_cross_to"), Color.Yellow);
                }
                return false;
            }
            return true;
        }

        public static bool Crossing(Architect a)
        {
            if (PathSoul.BlockLeaving(a))
            {
                return false; // a phylactery left in this district
            }
            if (!CanCross(a, true))
            {
                return false;
            }
            if (Destinations(a).Count == 0)
            {
                PathUtil.Say(Loc.S("path_ethereality.you_know_of_nowhere_else_to"), Color.Yellow);
                return false;
            }
            if (MultiplayerGame.IsMine(a))
            {
                CrossingScreen.Open(a);
            }
            return true;
        }

        public static void Choose(Architect a, Location dest)
        {
            if (Multiplayer.Active)
            {
                GroupTravel.RequestCrossing(dest.ID);
            }
            else
            {
                BeginCrossing(a, dest);
            }
        }

        public static bool BeginCrossing(Architect a, Location dest)
        {
            if (a == null || dest == null || !CanCross(a, true))
            {
                return false;
            }
            if (!PathCosts.Spend(a, CrossingCost))
            {
                return false;
            }
            PathDaily.Mark(a, "crossing");
            PathUtil.Cooldown(a, 5);
            Sfx(a, Game1.EtherealRupture);
            Fx.DiamondFx.Passive("crossing", a);
            PathUtil.Tell(a, Loc.S("path_ethereality.tears_the_world_open_and_leads", ("value", Game1.Capitalize(PathUtil.N(a))), ("dest", dest.Name)), EtherColor, a);
            // playtest 11-29
            var d = dest.Districts.FirstOrDefault();
            if (d != null)
            {
                LocationTransfer.QueuedTransfer = (dest, d, LocationTransfer.OutskirtsBlock(d), null, null, "crossing");
            }
            return true;
        }

        public static bool PartyWalksEthereal()
            => W?.GamePlayerAssociation?.ActiveParty?.Architects?.Any(a => a.IsAlive && a.PathOfEtherealityLevel >= 8) == true;
    }

    public static class VeilPrompt
    {
        static readonly Rectangle Panel = new Rectangle(1280 - 450, 400, 900, 200);
        static Rectangle AcceptBtn => new Rectangle(Panel.X + 60, Panel.Bottom - 84, 360, 64);
        static Rectangle DeclineBtn => new Rectangle(Panel.Right - 420, Panel.Bottom - 84, 360, 64);

        static Architect Asked()
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null || (Game1.GameState != "partyturn" && Game1.GameState != "otherturn"))
            {
                return null;
            }
            return party.FirstOrDefault(x => x != null && x.IsAlive && x.VeilRequestFrom != 0 && MultiplayerGame.IsMine(x) && PathEthereality.VeilAsker(x) != null);
        }

        public static bool Update(Point mouse, bool click)
        {
            var t = Asked();
            if (t == null || !click)
            {
                return false;
            }
            bool yes = AcceptBtn.Contains(mouse), no = DeclineBtn.Contains(mouse);
            if (!yes && !no)
            {
                return false;
            }
            if (Game1.MostRecentPartyTurnArchitect == null || !MultiplayerGame.IsMine(Game1.MostRecentPartyTurnArchitect))
            {
                return true; // (answer on your turn)
            }
            Game1.RunCommandWithSubjects(yes ? "accept_veil" : "decline_veil", new List<Entity>());
            return true;
        }

        public static void Draw(SpriteBatch sb, Point mouse)
        {
            var t = Asked();
            if (t == null)
            {
                return;
            }
            var a = PathEthereality.VeilAsker(t);
            UITheme.Panel(sb, Panel, Loc.En("path_ethereality.step_behind_the_veil"), true);
            Game1.DrawCenteredTextAtPosition(sb, Loc.T("path_ethereality.veil_prompt", ("value", Game1.Capitalize(a.ReferredToNames[0])), ("value2", t.Name)), Panel.Center.X, Panel.Y + 70, Game1.BabyShibafont, UITheme.Text);
            foreach (var (r, label) in new[] { (AcceptBtn, "Accept"), (DeclineBtn, "Decline") })
            {
                UITheme.ButtonFrame(sb, r, r.Contains(mouse), false);
                var sz = Game1.Shibafont.MeasureString(Loc.Show(label));
                sb.DrawString(Game1.Shibafont, Loc.Show(label), new Vector2(r.X + (r.Width - sz.X) / 2, r.Y + (r.Height - sz.Y) / 2), UITheme.Text);
            }
        }
    }
}
