using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class FactionJoin
    {
        public const string Join = "join_faction", Leave = "leave_faction";
        static World W => Game1.GameWorld;
        static Party P => W?.GamePlayerAssociation?.ActiveParty;
        static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "they";
        static LocString Says(Architect a, LocString line) => DriftDirector.Says(a, line);

        public static bool ModeAllows => W != null && W.Drift == null && !Tutorial.Active && W.GameMode is "chronicle" or "ascendant";

        public static bool AtCore(Architect me, Faction f)
        {
            if (me == null || f == null)
            {
                return false;
            }
            if (!f.Organized)
            {
                return f.House != null && me.Room?.Structure == f.House;
            }
            return me.Location != null && me.Location == FactionLife.Core(f);
        }

        public static Architect AskHere(Architect me)
        {
            if (!ModeAllows || me == null || P == null)
            {
                return null;
            }
            var here = (IEnumerable<Architect>)me.Room?.Architects ?? me.Block?.Architects;
            if (here == null)
            {
                return null;
            }
            var people = here.Where(a => a != null && a.IsAlive && a.UnconsciousCycles <= 0 && !a.Bound && !P.Architects.Contains(a)).OrderBy(a => a.ID).ToList();
            foreach (var a in people)
            {
                var f = FactionLife.FactionOf(a);
                if (f == null || !AtCore(me, f))
                {
                    continue;
                }
                var lead = FactionLife.Leader(f);
                return people.Contains(lead) ? lead : a;
            }
            return null;
        }

        // the seal in a faction's bastion (or fort): imprint it and its people take you for one of their own
        public const string Seal = "take_seal";

        public static Faction SealHere(Architect me)
        {
            if (!ModeAllows || me?.Room?.Structure == null || me.Room.Structure.Type is not ("bastion" or "fort"))
            {
                return null;
            }
            var f = FactionGarrison.Owner(me.Location);
            return f == null || f.Dissolved ? null : f;
        }

        public static void TakeSeal(Architect by)
        {
            void Say(string id, Faction of, string other = "") => by.AnnounceToParty(Loc.S(id, ("faction", of?.Name ?? ""), ("other", other)), Color.Gray, new EntityList<Entity>());
            if (W?.Drift != null)
            {
                Say("drift.join.taken", W.Drift.Faction);
                return;
            }
            var f = SealHere(by);
            if (f == null || P == null)
            {
                Say("drift.seal.none", null);
                return;
            }
            var party = P.Architects.Where(a => a != null && a.IsAlive).ToList();
            var other = party.Select(FactionLife.FactionOf).FirstOrDefault(x => x != null);
            if (other != null)
            {
                Say("drift.seal.other", f, other.Name);
                return;
            }
            // blood between you: the seal won't cover it
            if (party.Any(p => p.KilledPeopleWhoActuallyMatter.Any(k => k != null && f.SatelliteGroups.Any(g => g != null && g.Architects.Contains(k)))))
            {
                Say("drift.seal.blood", f);
                return;
            }
            if (DriftSetup.JoinFrom(W, f, party) == null)
            {
                Say("drift.seal.not_now", f);
                return;
            }
            by.CooldownCycles += (int)Math.Round(20 / Math.Max(0.1, by.Speed));
            foreach (var a in Game1.LoadedArchitects.Where(a => a != null && a.IsAlive && DriftDirector.Comrades(a, by)).ToList())
            {
                foreach (var p in party)
                {
                    if (a.GetOpinion(p.ArchitectILookLike) < 60)
                    {
                        a.SetOpinion(p.ArchitectILookLike, 60, "none");
                    }
                }
                if (a.TargetArchitect != null && party.Contains(a.TargetArchitect))
                {
                    a.TargetArchitect = null; a.Task = ""; a.CyclesLeftInTask = 0;
                }
            }
            by.AnnounceToParty(Loc.S("drift.seal.taken", ("faction", f.Name), ("giver", W.Drift.Giver?.Name ?? "")), Color.Gold, new EntityList<Entity>() { f });
        }

        public static Architect LeaveHere(Architect me)
        {
            var d = W?.Drift;
            if (d == null || !d.Joined || me == null || !AtCore(me, d.Faction))
            {
                return null;
            }
            return DriftDirector.WorkGiverHere(me);
        }

        public static string Refusal(Faction f, Architect asker, List<Architect> party)
        {
            if (!DriftSetup.Fit(f))
            {
                return "drift.join.no.not_now";
            }
            var other = party.Select(FactionLife.FactionOf).FirstOrDefault(x => x != null);
            if (other != null)
            {
                return other == FactionLife.Rival(f) ? "drift.join.no.rival" : "drift.join.no.other";
            }
            if (party.Any(a => asker.GetOpinion(a) < -20))
            {
                return "drift.join.no.dislike";
            }
            if (FactionLife.Positive(f) && party.Any(a => a.Reputation < -40))
            {
                return "drift.join.no.outlaw";
            }
            return null;
        }

        public static bool Talked(Architect by, Entity target, string how)
        {
            if (how != Join && how != Leave)
            {
                return false;
            }
            if (!(target is Architect t) || !t.IsAlive || t.UnconsciousCycles > 0 || P == null)
            {
                return true;
            }
            if (t.TargetArchitect != null && P.Architects.Contains(t.TargetArchitect) && t.Task == "killtarget")
            {
                return true; // (they're busy fighting you)
            }
            if (how == Leave)
            {
                DoLeave(by, t);
                return true;
            }

            var f = FactionLife.FactionOf(t);
            if (W.Drift != null)
            {
                by.AnnounceToParty(W.Drift.FactionId == f?.ID ? Says(t, Loc.S("drift.join.already", ("faction", f.Name))) : Loc.S("drift.join.taken", ("faction", W.Drift.Faction?.Name ?? "")), Color.Gray, new EntityList<Entity>() { t });
                return true;
            }
            if (!ModeAllows || f == null)
            {
                by.AnnounceToParty(Loc.S("drift.join.nobody", ("who", First(t))), Color.Gray, new EntityList<Entity>() { t });
                return true;
            }
            if (!AtCore(by, f))
            {
                var core = f.Organized ? FactionLife.Core(f)?.Name : f.House?.Called();
                by.AnnounceToParty(Says(t, Loc.S("drift.join.come_home", ("core", core ?? ""))), Color.Magenta, new EntityList<Entity>() { t });
                return true;
            }
            var party = P.Architects.Where(a => a != null && a.IsAlive).ToList();
            string no = Refusal(f, t, party);
            if (no != null)
            {
                var other = party.Select(FactionLife.FactionOf).FirstOrDefault(x => x != null);
                by.AnnounceToParty(Says(t, Loc.S(no, ("faction", f.Name), ("other", other?.Name ?? ""))), Color.Magenta, new EntityList<Entity>() { t });
                return true;
            }
            var d = DriftSetup.JoinFrom(W, f, party);
            if (d == null)
            {
                by.AnnounceToParty(Says(t, Loc.S("drift.join.no.not_now", ("faction", f.Name))), Color.Magenta, new EntityList<Entity>() { t });
                return true;
            }
            by.AnnounceToParty(Says(t, Loc.S("drift.join.yes", ("faction", f.Name), ("agenda", FactionLife.AgendaLine(f)))), Color.Magenta, new EntityList<Entity>() { t, f });
            by.AnnounceToParty(Loc.S("drift.join.joined", ("faction", f.Name), ("giver", d.Giver?.Name ?? First(t))), Color.Gold, new EntityList<Entity>() { f, d.Giver });
            return true;
        }

        static void DoLeave(Architect by, Architect t)
        {
            var d = W.Drift;
            if (d == null || FactionLife.FactionOf(t)?.ID != d.FactionId)
            {
                by.AnnounceToParty(Loc.S("drift.leave.not_member", ("who", First(t))), Color.Gray, new EntityList<Entity>() { t });
                return;
            }
            if (!d.Joined)
            {
                by.AnnounceToParty(Says(t, Loc.S("drift.leave.drift")), Color.Magenta, new EntityList<Entity>() { t });
                return;
            } // (a Drift game: this is who you are)
            if (d.Journey != null || (DriftDirector.ActiveQuest is Quest q && q.Plan.State == "active"))
            {
                by.AnnounceToParty(Says(t, Loc.S("drift.leave.not_now")), Color.Magenta, new EntityList<Entity>() { t });
                return;
            }
            var f = d.Faction;
            End(d, Loc.En("faction_join.left_of_their_own_accord", ("stamp", Event.Stamp()), ("T", string.Join(", ", P.Architects.Where(a => a != null).Select(a => a.Name))), ("f", f?.Name)), -15);
            by.AnnounceToParty(Says(t, Loc.S("drift.leave.bye")), Color.Magenta, new EntityList<Entity>() { t });
            by.AnnounceToParty(Loc.S("drift.leave.left", ("faction", f?.Name ?? "")), Color.Gold, new EntityList<Entity>() { f });
        }

        public static bool Expelled(DriftState d)
        {
            if (d == null || !d.Joined || P == null)
            {
                return false;
            }
            var f = d.Faction;
            var foe = Game1.LoadedArchitects.FirstOrDefault(a => a != null && a.IsAlive && a.Task == "killtarget" && a.TargetArchitect != null && P.Architects.Contains(a.TargetArchitect) && FactionLife.FactionOf(a) == f);
            if (foe == null && f != null && !f.Dissolved)
            {
                return false;
            }
            if (DriftDirector.ActiveQuest is Quest q && q.Plan.State == "active")
            {
                q.Plan.State = "failed";
                if (q.Plan.Step != null)
                {
                    q.Plan.Step.FailReason = Loc.En("faction_join.you_are_no_longer_one_of");
                }
            }
            End(d, f == null || f.Dissolved ? Loc.En("faction_join.broke_apart_and_its_newest_members", ("stamp", Event.Stamp()), ("f", f?.Name))
                                             : Loc.En("faction_join.of_turned_on_and_that_was", ("stamp", Event.Stamp()), ("foe", foe.Name), ("f", f.Name), ("targetArchitect", foe.TargetArchitect.Name), ("first", First(foe.TargetArchitect))), -30);
            P.Architects.FirstOrDefault(a => a != null && a.IsAlive)?.AnnounceToParty(Loc.S(f == null || f.Dissolved ? "drift.join.dissolved" : "drift.join.expelled", ("faction", f?.Name ?? "")), Color.Red, new EntityList<Entity>() { f });
            return true;
        }

        static void End(DriftState d, string history, int opinion)
        {
            var f = d.Faction;
            if (f != null)
            {
                foreach (var m in FactionLife.Members(f))
                    foreach (var a in P.Architects.Where(a => a != null)) m.ChangeOpinion(a, opinion, Loc.En("faction_join.left_us"));
            }
            W.HistoricalEvents.Add(new Event(history, FactionLife.Core(f)?.Region, new EntityList<Entity>(P.Architects.Where(a => a != null)) { f }));
            if (d.Journey != null)
            {
                Journeys.Release(d, d.Journey, P.Architects.FirstOrDefault(a => a != null && a.IsAlive));
            }
            DriftScreen.Close();
            W.Drift = null;
        }
    }
}
