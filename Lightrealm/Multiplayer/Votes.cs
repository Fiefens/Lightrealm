using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class SweepVote
    {
        static readonly HashSet<int> _wants = new HashSet<int>();
        static int _room;

        static Party P => Game1.GameWorld?.GamePlayerAssociation?.ActiveParty;

        public static bool On => P != null && (P.RoomsUnsearched.Count > 0 || P.Architects.Any(a => a.SearchRoom != null));

        public static Room SharedRoom()
        {
            var p = P;
            if (p == null)
            {
                return null;
            }
            var mains = DisturbanceVote.Voters()
                .Select(pl => p.Architects.FirstOrDefault(a => a.IsAlive && a.PartyActive && System.Math.Max(0, MultiplayerGame.OwnerOf(a)) == pl))
                .ToList();
            if (mains.Count == 0 || mains.Any(a => a == null || a.Room == null))
            {
                return null;
            }
            var room = mains[0].Room;
            return mains.All(a => a.Room == room) ? room : null;
        }

        static void Sync()
        {
            var r = SharedRoom();
            if (r == null || r.ID != _room)
            {
                _wants.Clear();
                _room = r?.ID ?? 0;
            }
        }

        public static bool Wants(int player) { Sync(); return _wants.Contains(player); }
        public static bool Any { get { Sync(); return _wants.Count > 0; } }

        public static bool Ask(Architect asker)
        {
            if (On)
            {
                Game1.MakeLocalObservation(Loc.S("sweep_vote.the_party_is_already_sweeping_the"), UITheme.Notice, new EntityList<Entity>());
                return false;
            }
            // a sweep passes everyone's turns by itself
            if (Timeline.InCombat)
            {
                Game1.MakeLocalObservation(Loc.S("sweep_vote.not_in_the_middle_of_a"), UITheme.Notice, new EntityList<Entity>());
                return false;
            }
            if (SharedRoom() == null)
            {
                Game1.MakeLocalObservation(Loc.S("sweep_vote.everyone_has_to_be_in_this"), UITheme.Notice, new EntityList<Entity>());
                return false;
            }
            return true;
        }

        // applied "svote" (every copy, same order)
        public static void Cast(int player)
        {
            Sync();
            var room = SharedRoom();
            if (room == null || On || Timeline.InCombat)
            {
                return;
            }
            bool now = !_wants.Contains(player);
            if (now)
            {
                _wants.Add(player);
            }
            else
            {
                _wants.Remove(player);
            }
            LocString who = Multiplayer.Player(player)?.Name ?? ("player " + player);
            LogSight.Everyone++;
            try
            {
                Game1.Announcements.Add(new TextStorage((now ? Loc.S("sweep_vote.wants_to_sweep_the_for_loot", ("who", who), ("value", room.Structure?.Type ?? "building")) : Loc.S("sweep_vote.changed_their_mind", ("who", who))),
                    now ? Color.LightGreen : Color.Orange, new EntityList<Entity>()));
            }
            finally { LogSight.Everyone--; }
            if (!DisturbanceVote.Voters().All(_wants.Contains))
            {
                return;
            }
            _wants.Clear();
            P.SweepScouted?.Clear();
            P.RoomsUnsearched.AddRange(room.Structure.Rooms);
            LogSight.Everyone++;
            try { Game1.Announcements.Add(new TextStorage(Loc.S("sweep_vote.the_party_sweeps_the_building_together"), Color.LightGreen, new EntityList<Entity>())); }
            finally { LogSight.Everyone--; }
        }

        public static void Stop(LocString why)
        {
            if (!On)
            {
                return;
            }
            _wants.Clear();
            P.RoomsUnsearched.Clear();
            foreach (var a in P.Architects) a.SearchRoom = null;
            Multiplayer.Notice(why);
        }

        // Under the scene: who has asked to sweep
        public static void Draw(SpriteBatch sb)
        {
            if (!Multiplayer.Active || Multiplayer.Phase != "game" || Game1.GameState != "partyturn")
            {
                return;
            }
            var voters = DisturbanceVote.Voters();
            if (voters.Count < 2)
            {
                return;
            }
            string line = null;
            if (On)
            {
                line = Loc.T("sweep_vote.sweeping_the_building_together_room_s", ("rooms_unsearched_count", P.RoomsUnsearched.Count));
            }
            else if (Any)
            {
                line = Loc.T("sweep_vote.sweep_the_building", ("join", string.Join("   ", voters.Select(p => $"{Multiplayer.Player(p)?.Name ?? "player " + p}: {(_wants.Contains(p) ? "yes" : "...")}"))));
            }
            if (line == null)
            {
                return;
            }
            var font = Game1.BabyShibafont;
            var at = new Vector2(700, 140);
            sb.DrawString(font, Loc.Show(line), at + new Vector2(2, 2), Color.Black);
            sb.DrawString(font, Loc.Show(line), at, Color.White);
        }
    }

    public static class GatherVote
    {
        static readonly HashSet<int> _wants = new HashSet<int>();
        static string _for = "";
        static string _baseText = "";

        static void Sync()
        {
            string st = Game1.GameState;
            if (st != _for)
            {
                _for = st;
                _wants.Clear();
            }
        }

        public static bool Wants(int player) { Sync(); return _wants.Contains(player); }
        public static bool Any { get { Sync(); return _wants.Count > 0; } }

        public static bool Fits(bool leave) => leave ? Game1.GameState == "gathering" : Game1.GameState == "travelmenu" && CanGatherHere();

        static bool CanGatherHere()
        {
            var w = Game1.GameWorld; var p = w?.GamePlayerAssociation?.ActiveParty;
            if (p == null)
            {
                return false;
            }
            int i = p.MapCursorX + p.MapCursorZ * w.Width;
            return i >= 0 && i < w.WorldMap.Count() && w.WorldMap[i].Location == null;
        }

        // applied "gvote" (every copy, same order)
        public static void Cast(Game1 g, int player, bool leave)
        {
            Sync();
            if (!Fits(leave))
            {
                return;
            }
            bool now = !_wants.Contains(player);
            if (now)
            {
                _wants.Add(player);
            }
            else
            {
                _wants.Remove(player);
            }
            LocString who = Multiplayer.Player(player)?.Name ?? ("player " + player);
            LogSight.Everyone++;
            try
            {
                Game1.Announcements.Add(new TextStorage((now ? Loc.S("gather_vote.wants_to", ("who", who), ("choice", (leave ? Loc.S("gather_vote.move_on") : Loc.S("gather_vote.stop_and_gather_here")))) : Loc.S("gather_vote.changed_their_mind", ("who", who))), now ? Color.LightGreen : Color.Orange, new EntityList<Entity>()));
            }
            finally { LogSight.Everyone--; }

            if (!DisturbanceVote.Voters().All(_wants.Contains))
            {
                return;
            }
            _wants.Clear();
            var party = Game1.GameWorld.GamePlayerAssociation.ActiveParty;
            if (leave)
            {
                Game1.UpdateTravelButtons();
                Game1.SwitchState("travelmenu", false);
                party.ClearSkillData();
            }
            else
            {
                party.Architects[0].CompanionMessage("explaingather", "");
                Game1.SwitchState("gathering", false);
            }
        }

        // Under the map / the gathering screen: who has asked
        public static void Draw(SpriteBatch sb)
        {
            if (!Multiplayer.Active || Multiplayer.Phase != "game")
            {
                return;
            }
            string st = Game1.GameState;
            if (st != "travelmenu" && st != "gathering")
            {
                return;
            }
            Sync();
            bool leave = st == "gathering";
            var voters = DisturbanceVote.Voters();
            if (voters.Count < 2)
            {
                return;
            }
            // someone else asked to stop
            if (!leave)
            {
                var b = Game1.StopAndGather;
                if (!b.Text.StartsWith((Loc.En("gather_vote.yes") + " ")))
                {
                    _baseText = b.Text;
                }
                bool othersAsked = _wants.Any(p => p != Multiplayer.LocalId) && !_wants.Contains(Multiplayer.LocalId);
                b.Text = othersAsked && _baseText.Length > 0 ? (Loc.En("gather_vote.yes") + " ") + char.ToLower(_baseText[0]) + _baseText.Substring(1) : _baseText;
                b.Selected = othersAsked;
            }
            string line;
            if (_wants.Count == 0)
            {
                line = (leave ? Loc.T("gather_vote.leaving_is_up_to_everyone_press") : Loc.T("gather_vote.gathering_is_up_to_everyone_press"));
            }
            else
            {
                line = (leave ? (Loc.En("gather_vote.move_on_2") + "  ") : (Loc.En("gather_vote.stop_and_gather_here_2") + "  ")) + string.Join("   ", voters.Select(p => $"{Multiplayer.Player(p)?.Name ?? "player " + p}: {(_wants.Contains(p) ? "yes" : "...")}"));
            }
            var font = Game1.BabyShibafont;
            var at = leave ? new Vector2(560, 1200) : new Vector2(100, 1060);
            sb.DrawString(font, Loc.Show(line), at + new Vector2(2, 2), Color.Black);
            sb.DrawString(font, Loc.Show(line), at, _wants.Count == 0 ? Color.Gray : Color.White);
        }
    }

    public static class DisturbanceVote
    {
        static readonly Dictionary<int, bool> _votes = new Dictionary<int, bool>();
        static object _event;

        static void Sync()
        {
            var ev = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.CurrentEvent;
            if (!ReferenceEquals(ev, _event))
            {
                _event = ev;
                _votes.Clear();
            }
        }

        public static List<int> Voters()
        {
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            if (party == null)
            {
                return new List<int>();
            }
            return party.Where(a => a != null && a.IsAlive).Select(a => System.Math.Max(0, MultiplayerGame.OwnerOf(a))).Distinct().OrderBy(i => i).ToList();
        }

        public static bool Voted(int player) { Sync(); return _votes.ContainsKey(player); }

        static object _resolvedFor;
        public static void HostCheck()
        {
            if (!Multiplayer.IsHost || !Multiplayer.Active || Game1.GameState != "exposition")
            {
                return;
            }
            var ev = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.CurrentEvent;
            if (ev == null || ReferenceEquals(ev, _resolvedFor))
            {
                return;
            }
            Sync();
            var voters = Voters();
            bool Here(int p) => Multiplayer.Player(p) is MpPlayer mp && mp.Connected;
            var away = voters.Where(p => !Here(p)).ToList();
            if (away.Count == 0)
            {
                return; // everyone's here: the votes settle it themselves
            }
            var present = voters.Where(Here).ToList();
            if (present.Count > 0 && present.All(p => _votes.TryGetValue(p, out var v) && v))
            {
                _resolvedFor = ev;
                MultiplayerGame.Submit("dresolve", 0, "exposition", new { Yes = true });
            }
        }

        // applied "dresolve": the question is settled
        public static void Resolved() { Sync(); _votes.Clear(); }

        public static bool? Cast(int player, bool yes)
        {
            Sync();
            _votes[player] = yes;
            LocString who = Multiplayer.Player(player)?.Name ?? ("player " + player);
            LogSight.Everyone++;   // a vote is for the whole party
            try { Game1.Announcements.Add(new TextStorage(Loc.Cat(who, " ", (yes ? Loc.S("disturbance_vote.wants_to_approach") : Loc.S("disturbance_vote.would_rather_avoid_it")), "."), yes ? Color.LightGreen : Color.Orange, new EntityList<Entity>())); }
            finally { LogSight.Everyone--; }
            bool? outcome = null;
            if (!yes)
            {
                outcome = false;
            }
            else if (Voters().All(p => _votes.TryGetValue(p, out var v) && v))
            {
                outcome = true;
            }
            if (outcome != null)
            {
                _votes.Clear();
            }
            return outcome;
        }

        // Under the question: who has answered and who it's waiting for
        public static void Draw(SpriteBatch sb)
        {
            if (!Multiplayer.Active || Multiplayer.Phase != "game" || Game1.GameState != "exposition")
            {
                return;
            }
            if (Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.CurrentEvent == null)
            {
                return;
            }
            Sync();
            var font = Game1.BabyShibafont;
            var parts = Voters().Select(p =>
            {
                string n = Multiplayer.Player(p)?.Name ?? ("player " + p);
                return _votes.TryGetValue(p, out var v) ? $"{n}: {(v ? "yes" : "no")}" : $"{n}: ...";
            });
            string line = Loc.T("disturbance_vote.everyone_must_agree_to_approach", ("join", string.Join("   ", parts)));
            if (!Voted(Multiplayer.LocalId))
            {
                line += Loc.T("disturbance_vote.y_n_or_the_buttons");
            }
            sb.DrawString(font, Loc.Show(line), new Vector2(100, 1100), Color.White);
        }
    }
}
