using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;
using Microsoft.Xna.Framework;

namespace Lightrealm
{
    public static class DriftDirector
    {
        static World W => Game1.GameWorld;
        static DriftState D => W?.Drift;
        static Party P => W?.GamePlayerAssociation?.ActiveParty;
        static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "they";

        public static bool Comrades(Architect a, Architect b)
        {
            var d = D;
            if (d == null || a == null || b == null || P == null || !P.Architects.Contains(b))
            {
                return false;
            }
            return FactionLife.FactionOf(a)?.ID == d.FactionId || FactionGrounds(a, d);
        }

        // not on the rolls, but they live in the faction's fort or bastion
        static bool FactionGrounds(Architect a, DriftState d) => FactionGarrison.Owner(a.HomeLocation)?.ID == d.FactionId;

        // "Name: \"line\"" - a faction member speaking
        public static LocString Says(Architect a, LocString line) => Loc.S("drift.says", ("who", First(a)), ("line", line));

        // Two pieces of speech, one after the other
        static LocString Then(LocString a, LocString b) => Loc.S("drift.then", ("a", a), ("b", b));

        // this copy's player is the one talking (always, in single-player)
        static bool Local(Architect by) => !Multiplayer.Active || by == null || MultiplayerGame.OwnerOf(by) == Multiplayer.LocalId;

        public static bool IsMember(Architect a) => D != null && FactionLife.FactionOf(a)?.ID == D.FactionId;

        public static Quest ActiveQuest => D == null || D.ActiveQuestId == 0 ? null : W.AllQuests.ToList().FirstOrDefault(q => q?.ID == D.ActiveQuestId);

        // talking

        public const string AskForWork = "ask_for_work";

        public static Architect WorkGiverHere(Architect me)
        {
            if (Tutorial.Active)
            {
                return Tutorial.HeadHere(me); // the tutorial's camp head (Tutorial/Tutorial.cs)
            }
            var d = D;
            if (d == null || me == null || P == null)
            {
                return null;
            }
            var here = (System.Collections.Generic.IEnumerable<Architect>)me.Room?.Architects ?? me.Block?.Architects;
            if (here == null)
            {
                return null;
            }
            var people = here.Where(a => a != null && a.IsAlive && a.UnconsciousCycles <= 0 && !P.Architects.Contains(a) && IsMember(a)).ToList();
            return people.FirstOrDefault(a => a.ID == d.GiverId) ?? people.FirstOrDefault();
        }

        public static bool Talked(Architect by, Entity target, string how)
        {
            if (Tutorial.Talked(by, target, how))
            {
                return true;
            }
            if (FactionJoin.Talked(by, target, how))
            {
                return true; // (join_faction / leave_faction: Drift/FactionJoin.cs)
            }
            var d = D;
            if (d == null || how != AskForWork || !(target is Architect t))
            {
                return false;
            }
            if (!t.IsAlive || t.UnconsciousCycles > 0)
            {
                return true;
            }
            if (!IsMember(t))
            {
                by.AnnounceToParty(Loc.S("drift.talk.no_work_here", ("who", First(t))), Color.Gray, new EntityList<Entity>() { t });
                return true;
            }
            if (t.TargetArchitect != null && P.Architects.Contains(t.TargetArchitect) && t.Task == "killtarget")
            {
                return true; // (they're busy beating you)
            }
            if (t.ID != d.GiverId)
            {
                // the giver is gone (dead, held): whoever of them you talk to takes it up
                var g = d.Giver;
                if (g == null || !g.IsAlive || g.Bound)
                {
                    d.GiverId = t.ID;
                    by.AnnounceToParty(Says(t, g != null ? Loc.S("drift.talk.giver_gone", ("giver", First(g))) : Loc.S("drift.talk.orders_now")), Color.Magenta, new EntityList<Entity>() { t });
                }
                else
                {
                    Remark(by, t);
                    return true;
                }
            }
            var q = ActiveQuest;
            if (q != null && q.Plan.State == "active")
            {
                // back with it done: the quest's own talk step finishes it (JobDone follows)
                if (q.Plan.Step is QuestStep st && st.Objective == "talk" && st.Ents.TryGetValue("who", out int wid) && wid == t.ID)
                {
                    return true;
                }
                if (Local(by))
                {
                    DriftScreen.OpenJob(d.Active, reminder: true, by);
                }
                return true;
            }
            if (d.PendingDebrief != null)
            {
                by.AnnounceToParty(Says(t, d.PendingDebrief), Color.Magenta, new EntityList<Entity>() { t });
                d.PendingDebrief = null;
            }
            OpenBoard(by);
            return true;
        }

        public static void OpenBoard(Architect by = null)
        {
            var d = D;
            if (d == null)
            {
                return;
            }
            d.Board.RemoveAll(j => j.Kind == "journey" ? !Journeys.StillGood(j) : !DriftJobs.StillGood(j));
            if (Journeys.Enabled)
            {
                // journeys replace the board
                if (!d.Board.Any(j => j.Kind == "journey") && Journeys.Charge(d) is DriftJob charge)
                {
                    d.Board = new List<DriftJob> { charge };
                }
                if (d.Board.Count == 1 && d.Board[0].Kind == "journey")
                {
                    if (Local(by))
                    {
                        DriftScreen.OpenBoard(by);
                        DriftScreen.Pick(d.Board[0]);
                    }
                    return;
                }
                d.Board.RemoveAll(j => j.Kind == "journey");
            }
            if (d.Board.Count < 2)
            {
                d.Board = DriftJobs.MakeBoard(d);
            }
            if (Local(by))
            {
                DriftScreen.OpenBoard(by);
            }
        }

        static void Remark(Architect by, Architect t)
        {
            var d = D; var f = d.Faction; var g = d.Giver; var rival = FactionLife.Rival(f);
            var lines = new List<LocString>
            {
                Loc.S("drift.remark.talk_to", ("giver", First(g)), ("he", Cap(DriftJobs.He(g)))),
                rival != null ? Loc.S("drift.remark.rival", ("rival", rival.Name)) : Loc.S("drift.remark.own", ("faction", f.Name)),
            };
            if (d.JobsDone > 0)
            {
                lines.Add(Squabble(t, g, rival) ?? lines[0]);
            }
            by.AnnounceToParty(Says(t, lines[W.rnd.Next(lines.Count)]), Color.Magenta, new EntityList<Entity>() { t });
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        static LocString Squabble(Architect m, Architect g, Faction rival)
        {
            var d = D;
            string[] all = { "drift.squabble.sends_new_one", rival != null ? "drift.squabble.gone_after_rival" : "drift.squabble.likes_to_wait", "drift.squabble.between_us", "drift.squabble.bone" };
            var fresh = all.Where(s => !d.Said.Contains(s)).ToList();
            if (fresh.Count == 0)
            {
                return null;
            }
            var id = fresh[W.rnd.Next(fresh.Count)];
            d.Said.Add(id);
            return Loc.S(id, ("giver", First(g)), ("rival", rival?.Name), ("he", DriftJobs.He(g)));
        }

        // the job dialog

        public static void Do(Architect by, string op, DriftJob j)
        {
            var d = D;
            if (d == null || j == null)
            {
                return;
            }
            if (Multiplayer.Active && !MultiplayerGame.Applying)
            {
                if (by == null)
                {
                    return;
                }
                TurnActions.SendDrift(by.ID, op, j == d.Active ? -1 : d.Board.IndexOf(j), Key(j));
                return;
            }
            ApplyOp(by, op, j);
        }

        public static string Key(DriftJob j) => j == null ? "" : $"{j.Kind}:{j.TargetId}:{j.PlanId}:{j.ItemId}:{j.StructureId}:{j.PlaceId}";

        public static void ApplyNet(int player, int byId, string op, int index, string key)
        {
            var d = D;
            var by = Entity.EntityGetOrNull<Architect>(byId);
            if (d == null || by == null || !by.IsAlive || P == null || !P.Architects.Contains(by) || MultiplayerGame.OwnerOf(by) != player)
            {
                return;
            }
            var j = index < 0 ? d.Active : index < d.Board.Count ? d.Board[index] : null;
            if (j == null || Key(j) != key)
            {
                if (Local(by) && op != "pick")
                {
                    OpenBoard(by);
                }
                return;
            }
            ApplyOp(by, op, j);
        }

        static void ApplyOp(Architect by, string op, DriftJob j)
        {
            var d = D;
            switch (op)
            {
                case "pick":
                {
                    // "here is a map to his last known location"
                    var place = QuestModules.Objective(j.Steps.FirstOrDefault()?.Objective)?.Place(StepCtx.For(null, j.Steps.First()));
                    if (P != null && place?.Region != null && !P.CurrentlyMarkedRegions.Contains(place.Region))
                    {
                        P.CurrentlyMarkedRegions.Add(place.Region);
                    }
                    break;
                }
                case "more": j.Asked = Math.Min(2, j.Asked + 1); break;
                case "take":
                    if (d.Active != null)
                    {
                        if (Local(by))
                        {
                            DriftScreen.OpenJob(d.Active, true, by);
                        }
                        break;
                    } // (someone else took one first)
                    if (!Accept(j, by) && Local(by))
                    {
                        DriftScreen.OpenBoard(by);
                    }
                    break;
                case "sorry": Insulted(by); break;
            }
        }

        // "Say no more" (at whatever level): the job becomes a quest
        public static bool Accept(DriftJob j, Architect by = null)
        {
            var d = D; by ??= P?.Architects.FirstOrDefault(a => a.IsAlive);
            if (d == null || j == null || by == null)
            {
                return false;
            }
            if (j.Kind == "journey")
            {
                if (Journeys.Begin(d, j, by))
                {
                    return true;
                }
                by.AnnounceToParty(Says(d.Giver, Loc.S("drift.talk.no_good")), Color.Magenta, new EntityList<Entity>() { d.Giver });
                d.Board.Remove(j);
                return false;
            }
            var q = DriftJobs.Build(d, j, by);
            if (q == null)
            {
                by.AnnounceToParty(Says(d.Giver, Loc.S("drift.talk.no_good")), Color.Magenta, new EntityList<Entity>() { d.Giver });
                d.Board.Remove(j);
                return false;
            }
            d.Active = j; d.ActiveQuestId = q.ID;
            d.Board.Remove(j);
            QuestRuntime.Start(q, by);
            if (j.Steps.Any(s => s.Objective == "subdue") && d.Gentle)
            {
                by.AnnounceToParty(Says(d.Giver, Loc.S("drift.talk.tie_them")), Color.Magenta, new EntityList<Entity>() { d.Giver });
            }
            d.Log.Add(Loc.En("drift_director.took_after_question_s", ("kind", j.Kind), ("title", j.Title), ("asked", j.Asked)));
            return true;
        }

        // "I'm sorry?": the giver has had enough of you
        public static void Insulted(Architect by = null)
        {
            var d = D; var g = d?.Giver; by ??= P?.Architects.FirstOrDefault(a => a.IsAlive);
            if (g == null || by == null)
            {
                return;
            }
            by.AnnounceToParty(Says(g, Loc.S("drift.talk.having_a_laugh")), Color.Red, new EntityList<Entity>() { g });
            g.ChangeOpinion(by, -50, Loc.En("drift_director.wasted_my_time"));
            g.Task = "killtarget"; g.TargetArchitect = by; g.CyclesLeftInTask = 600; g.Target = (by.Location, by.District, by.Block, by.Room);
            d.Log.Add(Loc.En("drift_director.insulted_the_giver"));
        }

        // finishing

        public static void JobDone(Quest q, Architect by)
        {
            var d = D;
            if (d == null || q == null || q.ID != d.ActiveQuestId)
            {
                return;
            }
            var j = d.Active; var f = d.Faction; var g = d.Giver;
            by ??= P?.Architects.FirstOrDefault(a => a.IsAlive);
            d.JobsDone++;
            d.Active = null; d.ActiveQuestId = 0;
            if (g != null && by != null)
            {
                g.ChangeOpinion(by, 25, Loc.En("drift_director.did_the_job"));
            }
            var target = QuestLocate.Live(j?.TargetId ?? 0) as Architect;
            string what = j?.Kind switch
            {
                "foil" => Loc.En("drift_director.foiled_s_plan", ("faction", Entity.EntityGetOrNull<Faction>(j.PlanFactionId)?.Name), ("plan", Entity.EntityGetOrNull<Plan>(j.PlanId)?.Name)),
                "grudge" or "outlaw" => Loc.En("drift_director.dealt_with", ("target", target?.Name)),
                "rescue" => $"freed {target?.Name}",
                "reclaim" => Loc.En("drift_director.took_back", ("object", Entity.EntityGetOrNull<Object>(j.ItemId)?.Name)),
                "recruit" => Loc.En("drift_director.brought_into", ("target", target?.Name), ("f", f?.Name)),
                "raze" => Loc.En("drift_director.burned_down", ("called", Entity.EntityGetOrNull<Structure>(j.StructureId)?.Called())),
                "scout" => Loc.En("drift_director.spied_on_in", ("rival", FactionLife.Rival(f)?.Name ?? Loc.En("drift_director.the_rival")), ("location", Entity.EntityGetOrNull<Location>(j.PlaceId)?.Name)),
                "message" => Loc.En("drift_director.carried_word_from_to", ("f", f?.Name), ("target", target?.Name)),
                _ => Loc.En("drift_director.did_a_job"),
            };
            var core = d.Core;
            var ents = new EntityList<Entity>() { f };
            if (by != null)
            {
                ents.Add(by);
            }
            if (target != null)
            {
                ents.Add(target);
            }
            W.HistoricalEvents.Add(new Event($"{Event.Stamp()} {by?.Name}, of {f?.Name}, {what}.", (target?.Location ?? core)?.Region, ents).Typed("drift_job", by));

            LocString say = Loc.S("drift.done.good");
            if (j?.Kind == "foil")
            {
                var pf = Entity.EntityGetOrNull<Faction>(j.PlanFactionId);
                var p = Entity.EntityGetOrNull<Plan>(j.PlanId);
                if (pf != null && p != null && pf.CurrentPlan == p)
                {
                    p.Sabotage(by, Loc.En("drift_director.the_work_of_of", ("by", by?.Name), ("f", f?.Name)));
                    FactionLife.FoilNow(W, pf);
                    say = Then(say, Loc.S("drift.done.foiled", ("plan", p.Name), ("faction", pf.Name)));
                }
                else
                {
                    say = Then(say, Loc.S("drift.done.foiled_anyway"));
                }
            }
            else if (j?.Kind == "recruit" && target != null)
            {
                Join(target);
                say = Then(say, Loc.S("drift.done.recruit", ("who", First(target))));
            }
            else if (j?.Kind == "rescue")
            {
                say = Then(say, Loc.S("drift.done.rescue", ("who", First(target))));
            }
            else if (j?.Kind == "scout")
            {
                say = Then(say, Loc.S("drift.done.scout"));
            }
            else
            {
                say = Then(say, Loc.S("drift.done.other"));
            }
            if (d.JobsDone == 4)
            {
                say = Then(say, Loc.S("drift.done.further"));
            }
            d.PendingDebrief = null;
            if (g != null && by != null && g.IsAlive && g.District == by.District)
            {
                by.AnnounceToParty(Says(g, say), Color.Magenta, new EntityList<Entity>() { g });
            }
            else
            {
                d.PendingDebrief = say;
            }
            d.Log.Add($"done: {what}");
            // someone of the faction has a word about it, now and then
            if (by != null && W.rnd.Next(3) == 0)
            {
                var m = FactionLife.Members(f).FirstOrDefault(x => x != g && x.IsAlive && x.District == by.District && Game1.LoadedArchitects.Contains(x));
                var line = m != null ? Squabble(m, g, FactionLife.Rival(f)) : null;
                if (line != null)
                {
                    by.AnnounceToParty(Loc.S("drift.says_under_breath", ("who", First(m)), ("sex", m.Sex), ("line", line)), Color.Gray, new EntityList<Entity>() { m });
                }
            }
            d.Board.Clear();   // (new work next time you ask)
        }

        public static void Join(Architect t)
        {
            var f = D?.Faction;
            if (f == null || t == null || !t.IsAlive || FactionLife.FactionOf(t) == f)
            {
                return;
            }
            var g = f.SatelliteGroups.FirstOrDefault();
            if (g == null)
            {
                return;
            }
            g.Architects.Add(t);
            var core = FactionLife.Core(f);
            if (core != null && t.Location != core)
            {
                t.NextMigrationLocation = core;
                t.MigrationReason = $"I'm joining {f.Name}.";
            }
            W.HistoricalEvents.Add(new Event(Loc.En("drift_director.was_recruited_to_of", ("stamp", Event.Stamp()), ("t", t.Name), ("g", g.Name), ("f", f.Name)), core?.Region, new EntityList<Entity>() { t, g, f }));
        }

        public static void Tick()
        {
            var d = D;
            if (d == null)
            {
                return;
            }
            if (FactionJoin.Expelled(d))
            {
                return; // (a joined membership ends when they turn on you)
            }
            // the giver keeps to home: one who wandered off (out of the loaded world) heads back
            var g = d.Giver; var home = Entity.EntityGetOrNull<Location>(d.StartLocationId);
            if (g != null && home != null && g.IsAlive && !g.Bound && g.Location != home && g.NextMigrationLocation == null && !Game1.LoadedArchitects.Contains(g))
            {
                g.NextMigrationLocation = home;
                g.MigrationReason = Loc.En("drift_director.i_m_needed_at_home");
            }
            if (d.ActiveQuestId == 0)
            {
                return;
            }
            var q = ActiveQuest;
            if (q != null && q.Plan?.State == "active")
            {
                if (d.Journey != null)
                {
                    Journeys.Tick();
                }
                return;
            } // (twist reveals on arrival)
            if (q != null && q.Plan?.State == "done")
            {
                return; // (JobDone handles it)
            }
            string why = q?.Plan?.Steps?.FirstOrDefault(s => s.State == "failed")?.FailReason ?? q?.Plan?.EndedEarly ?? Loc.En("drift_director.it_came_to_nothing");
            if (d.Journey != null)
            {
                Journeys.LegFailed(d, why);
                return;
            } // (a journey's leg resolves itself: Drift/Journeys.cs)
            d.PendingDebrief = Loc.S("drift.done.failed", ("why", Cap(why)));
            d.Log.Add($"failed: {d.Active?.Title} ({why})");
            d.Active = null; d.ActiveQuestId = 0;
            d.Board.Clear();
        }
    }
}
