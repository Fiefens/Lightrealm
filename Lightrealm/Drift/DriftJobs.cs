using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class DriftJobs
    {
        static World W => Game1.GameWorld;
        static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "them";
        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        internal static string Grievance(string raw, Architect off)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "";
            }
            string s = raw.StartsWith(" ") || raw.StartsWith("'") ? First(off) + raw : raw;
            s = s.Trim().TrimEnd(',', ' ');
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\byours\b", "mine");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\byour\b", "my");
            s = System.Text.RegularExpressions.Regex.Replace(s, @"\byou\b", "me");
            if (!s.EndsWith(".") && !s.EndsWith("!") && !s.EndsWith("?"))
            {
                s += ".";
            }
            return Cap(s);
        }

        static DriftJobs()
        {
            if (!Persuasion.Asks.ContainsKey("join_faction"))
            {
                Persuasion.Asks["join_faction"] = new Persuasion.Ask
                {
                    Id = "join_faction", Say = Loc.En("drift_jobs.there_s_a_place_for_you"), Yes = Loc.En("drift_jobs.all_right_i_m_with_you"),
                    Effect = (by, t, st) => DriftDirector.Join(t),
                };
            }
        }
        public static void Touch() { }

        // the board

        public static List<DriftJob> MakeBoard(DriftState d)
        {
            Touch();
            QuestModules.EnsureReady();
            var f = d.Faction;
            var core = d.Core;
            if (f == null || core == null)
            {
                return new List<DriftJob>();
            }
            var all = new List<DriftJob>();
            int radius = d.Radius;
            for (int tries = 0; tries < 4 && all.Select(j => j.Kind).Distinct().Count() < 2; tries++)
            {
                all = Candidates(d, f, core, radius).ToList();
                radius = radius >= 999 ? 999 : radius + 6;
            }
            var board = new List<DriftJob>();
            var used = new HashSet<int>();
            // the agenda's work first: a rival's plan to foil
            foreach (var kind in new[] { "foil" }.Concat(all.Select(j => j.Kind).Where(k => k != "foil").Distinct().OrderBy(_ => W.rnd.Next())))
            {
                var j = all.FirstOrDefault(x => x.Kind == kind && (x.TargetId == 0 || !used.Contains(x.TargetId)));
                if (j == null)
                {
                    continue;
                }
                board.Add(j);
                if (j.TargetId != 0)
                {
                    used.Add(j.TargetId);
                }
                if (board.Count >= 2 + W.rnd.Next(3))
                {
                    break;
                }
            }
            return board;
        }

        public static string Why(DriftState d)
        {
            var f = d.Faction; var core = d.Core;
            if (f == null || core == null)
            {
                return "no faction/core";
            }
            var kinds = Candidates(d, f, core, 999).GroupBy(j => j.Kind).Select(g => $"{g.Key} {g.Count()} (nearest {g.Min(j => FactionLife.Tiles(core, QuestModules.Objective(j.Steps[0].Objective)?.Place(StepCtx.For(null, j.Steps[0]))))})");
            var hum = W.AllHistoricalArchitects.Where(a => a != null && a.IsAlive && !a.Bound && W.HumanoidRaces.Contains(a.Race)).ToList();
            var free = hum.Where(a => FactionLife.FactionOf(a) == null && a.Level >= 2).ToList();
            var reach = free.Where(a => QuestGen.Free(a) && QuestLocate.Reachable(a)).ToList();
            var near = reach.Where(a => FactionLife.Tiles(core, QuestLocate.WhereIs(a)) <= d.Radius).ToList();
            return Loc.En("drift_jobs.any_distance_recruit_stages_humanoid_factionless", ("T", string.Join("; ", kinds)), ("hum", hum.Count), ("free", free.Count), ("reach", reach.Count), ("radius", d.Radius), ("near", near.Count))
                 + (" " + Loc.En("drift_jobs.towns_within", ("radius", d.Radius), ("T", string.Join(", ", W.AllLocations.Where(l => l != null && l != core && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0 && FactionLife.Tiles(core, l) <= d.Radius).Select(l => Loc.En("drift_jobs.t_gov_people_reachable_free_clearing", ("l", l.Name), ("type", l.Type), ("tiles", FactionLife.Tiles(core, l)), ("getType", l.Government?.GetType().Name), ("allHistoricalArchite", W.AllHistoricalArchitects.Count(a => a != null && a.IsAlive && a.Location == l)), ("allHistoricalArchiteB", W.AllHistoricalArchitects.Count(a => a != null && a.Location == l && QuestLocate.Reachable(a))), ("allHistoricalArchiteC", W.AllHistoricalArchitects.Count(a => a != null && a.Location == l && QuestLocate.Reachable(a) && QuestGen.Free(a))), ("is", Clearings.Is(l))))))))
                 + (" " + Loc.En("drift_jobs.foil_factions_with_a_plan", ("allFactions", W.AllFactions.Count(x => x != null && x != f && !x.Dissolved && x.CurrentPlan != null))));
        }

        public static bool StillGood(DriftJob j)
        {
            var st = j?.Steps?.FirstOrDefault();
            if (j?.Kind == "message")
            {
                var ret = j.Steps.LastOrDefault();
                return ret != null && ret.Ents.TryGetValue("to", out int tid) && QuestLocate.Reachable(QuestLocate.Live(tid) as Architect);
            }
            var m = QuestModules.Objective(st?.Objective);
            return m != null && m.Validate(StepCtx.For(null, st)) == null;
        }

        static IEnumerable<DriftJob> Candidates(DriftState d, Faction f, Location core, int radius)
        {
            var giver = d.Giver;
            var party = W.GamePlayerAssociation?.ActiveParty?.Architects?.Where(a => a != null).ToList() ?? new List<Architect>();
            int level = party.Count == 0 ? 1 : party.Max(a => a.Level);
            var members = FactionLife.Members(f).ToList();
            var memberIds = new HashSet<int>(members.Select(m => m.ID));
            bool Near(Location l) => l != null && FactionLife.Tiles(core, l) <= radius;
            bool SafeAt(Location l) => !d.Gentle || (l != null && !W.CalamityStructures.Contains(l.Type) && !Clearings.Is(l));
            bool Fair(Architect t) => !d.Gentle || t.Level <= Math.Max(4, level + 2);
            bool Open(Architect t) => t != null && t.IsAlive && !t.Bound && !t.IsCalamity && !t.Transient && !memberIds.Contains(t.ID) && !party.Contains(t)
                                        && QuestGen.Free(t) && QuestLocate.Reachable(t) && Near(QuestLocate.WhereIs(t)) && SafeAt(QuestLocate.WhereIs(t));
            bool Target(Architect t) => Open(t) && Fair(t);
            var rival = FactionLife.Rival(f);

            // foil: a plan aimed at us, or the rival's plan - take one of its executors out of it
            foreach (var other in W.AllFactions.Where(x => x != null && x != f && !x.Dissolved && x.CurrentPlan != null)
                                               .OrderBy(x => x == rival ? 0 : 1).ThenBy(x => FactionLife.Tiles(core, FactionLife.Core(x))))
            {
                var p = other.CurrentPlan;
                bool aimedAtUs = p.ObjectiveEntities.SelectMany(x => x).Any(e => e != null && (memberIds.Contains(e.ID) || e == core || e == f.House));
                if (other != rival && !aimedAtUs && FactionLife.Positive(other) == FactionLife.Positive(f))
                {
                    continue;
                }
                var exec = p.PlanInitiators.Where(Plan.Able).Where(Target).OrderBy(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                if (exec == null)
                {
                    continue;
                }
                var at = QuestLocate.WhereIs(exec);
                string aim = Game1.FormatAndList(p.ObjectiveEntities.SelectMany(x => x).Where(e => e != null && !(e is District)).Select(e => e.Name).Where(n => !string.IsNullOrEmpty(n)).Distinct().Take(3).ToList());
                var j = Job("foil", Loc.T("drift.job.foil.title", ("faction", other.Name), ("plan", p.Name)), exec);
                j.PlanId = p.ID; j.PlanFactionId = other.ID;
                j.Lines[0] = Loc.T("drift.job.foil.0", ("faction", other.Name), ("name", exec.Name), ("first", First(exec)));
                j.Lines[1] = Loc.T("drift.job.foil.1", ("plan", p.Name), ("aim", string.IsNullOrEmpty(aim) ? Loc.T("drift.job.foil.something_ours") : aim), ("name", exec.Name), ("place", at.Name), ("first", First(exec)), ("sex", exec.Sex));
                j.Lines[2] = Steps(at, exec, Loc.T("drift.job.foil.do", ("first", First(exec)), ("sex", exec.Sex)), giver, core);
                j.Steps.Add(Subdue(exec, at));
                yield return j;
            }

            // grudge: someone who wronged one of us
            foreach (var m in members.OrderBy(_ => W.rnd.Next()))
                foreach (var g in m.Grievances.ToList())
                {
                    var off = Entity.EntityGetOrNull<Architect>(g.Item1);
                    if (!Target(off))
                    {
                        continue;
                    }
                    var at = QuestLocate.WhereIs(off);
                    string wrong = Grievance(g.Item2, off);
                    var j = Job("grudge", Loc.T("drift.job.grudge.title", ("name", off.Name)), off);
                    string who = m == giver ? "me" : m.Name;
                    j.Lines[0] = m == giver ? Loc.T("drift.job.grudge.0_me", ("name", off.Name), ("sex", off.Sex))
                                            : Loc.T("drift.job.grudge.0", ("name", off.Name), ("member", m.Name), ("sex", off.Sex));
                    j.Lines[1] = (wrong.Length > 0 ? (m == giver ? wrong : Loc.T("drift.job.grudge.words", ("member", First(m)), ("wrong", wrong))) + " " : "") + Loc.T("drift.job.grudge.1", ("first", First(off)), ("place", at.Name), ("sex", off.Sex), ("mine", m == giver ? "yes" : "no"));
                    j.Lines[2] = Steps(at, off, Loc.T("drift.job.grudge.do", ("first", First(off)), ("sex", off.Sex)), giver, core);
                    j.Steps.Add(Subdue(off, at));
                    yield return j;
                    break;
                }

            // rescue: one of ours is held
            foreach (var m in members.Where(m => m.Bound && QuestGen.Free(m) && QuestLocate.Reachable(m) && Near(QuestLocate.WhereIs(m)) && SafeAt(QuestLocate.WhereIs(m))).OrderBy(m => m.ID))
            {
                var at = QuestLocate.WhereIs(m);
                var holder = m.Master;
                // never "free one of ours" from our own fort, or from one of us
                if (at == core || FactionGarrison.Owner(at) == f || f.SatelliteGroups.Any(g => g?.Base == at))
                {
                    continue;
                }
                if (holder != null && (memberIds.Contains(holder.ID) || FactionLife.FactionOf(holder) == f))
                {
                    continue;
                }
                var j = Job("rescue", Loc.T("drift.job.rescue.title", ("name", m.Name)), m);
                j.Lines[0] = Loc.T("drift.job.rescue.0", ("name", m.Name), ("sex", m.Sex));
                j.Lines[1] = Loc.T("drift.job.rescue.1", ("first", First(m)), ("place", at.Name), ("by", holder != null && holder.IsAlive ? Loc.T("drift.job.rescue.by", ("holder", holder.Name)) : ""), ("sex", m.Sex));
                j.Lines[2] = Loc.T("drift.job.rescue.2", ("place", at.Name), ("first", First(m)), ("sex", m.Sex), ("home", core.Name), ("giver", First(giver)));
                j.Steps.Add(new QuestStep { Objective = "free", Journal = Loc.En("drift_jobs.free_held_in", ("m", m.Name), ("at", at.Name)), DoneLine = Loc.En("drift_jobs.is_free", ("first", First(m))) }.Ent("captive", m));
                yield return j;
            }

            // reclaim: something stolen from one of ours
            foreach (var o in W.AllArtifacts.Where(o => o != null && o.StolenFromId != 0 && (memberIds.Contains(o.StolenFromId) || o.StolenFromId == f.ID) && QuestGen.Free(o)).OrderBy(o => o.ID))
            {
                var (holder, kept, at) = QuestLocate.Item(o);
                if (at == null || !Near(at) || !SafeAt(at) || at == core)
                {
                    continue;
                }
                if (holder != null && (party.Contains(holder) || memberIds.Contains(holder.ID)))
                {
                    continue;
                }
                var owner = Entity.EntityGetOrNull<Architect>(o.StolenFromId);
                var j = Job("reclaim", Loc.T("drift.job.reclaim.title", ("item", o.Name)), holder);
                j.ItemId = o.ID;
                string whose = owner != null ? (owner == giver ? Loc.T("drift.job.reclaim.mine") : Loc.T("drift.job.reclaim.theirs", ("owner", owner.Name))) : Loc.T("drift.job.reclaim.ours");
                j.Lines[0] = Loc.T("drift.job.reclaim.0", ("item", o.Name), ("whose", whose));
                j.Lines[1] = Loc.T("drift.job.reclaim.1", ("place", at.Name), ("with", holder != null ? Loc.T("drift.job.reclaim.with", ("holder", holder.Name)) : kept != null ? Loc.T("drift.job.reclaim.kept", ("building", kept.Called())) : ""));
                j.Lines[2] = Loc.T("drift.job.reclaim.2", ("place", at.Name), ("find", holder != null ? Loc.T("drift.job.reclaim.find_holder", ("holder", holder.Name), ("sex", holder.Sex), ("item", o.Name)) : kept != null ? Loc.T("drift.job.reclaim.find_kept", ("item", o.Name), ("building", kept.Called())) : Loc.T("drift.job.reclaim.find", ("item", o.Name))), ("home", core.Name), ("giver", First(giver)));
                j.Steps.Add(new QuestStep { Objective = "recover", Journal = Loc.En("drift_jobs.recover_in", ("o", o.Name), ("at", at.Name)), DoneLine = Loc.En("drift_jobs.you_have", ("o", o.Name)) }.Ent("item", o));
                j.Steps.Add(new QuestStep { Objective = "return", Say = Loc.En("drift_jobs.goes_back_to_in", ("o", o.Name), ("giver", giver?.Name), ("core", core.Name)), Journal = Loc.En("drift_jobs.give_to_in", ("o", o.Name), ("giver", giver?.Name), ("core", core.Name)), DoneLine = $"{First(giver)} takes {o.Name}." }.Ent("item", o).Ent("to", giver));
                yield return j;
                break;
            }

            // raze: the rival's house or building (not one of the first jobs)
            if (!d.Gentle && rival != null && FactionLife.CoreStructure(rival) is Structure rs && rs.Block != null && QuestGen.Free(rs) && Near(FactionLife.Core(rival)))
            {
                var at = FactionLife.Core(rival);
                var j = Job("raze", Loc.T("drift.job.raze.title", ("building", rs.Called())), null);
                j.StructureId = rs.ID; j.PlaceId = at.ID;
                j.Lines[0] = Loc.T("drift.job.raze.0", ("rival", rival.Name), ("building", rs.Called()));
                j.Lines[1] = Loc.T("drift.job.raze.1", ("place", at.Name));
                j.Lines[2] = Loc.T("drift.job.raze.2", ("place", at.Name), ("building", rs.Called()), ("home", core.Name), ("giver", First(giver)));
                j.Steps.Add(new QuestStep { Objective = "raze", Journal = Loc.En("drift_jobs.burn_down_in", ("called", rs.Called()), ("at", at.Name)), DoneLine = $"{Cap(rs.Called())} burns." }.Ent("structure", rs));
                yield return j;
            }

            // recruit: someone worth having, near home
            foreach (var t in W.AllHistoricalArchitects.Where(a => Open(a) && a.Age >= 16 && FactionLife.FactionOf(a) == null && a.Location?.Government != a && (a.Location?.Government as Group)?.Leader != a && W.HumanoidRaces.Contains(a.Race) && a.Reputation > -40)
                                                     .OrderBy(a => FactionLife.Tiles(core, QuestLocate.WhereIs(a))).ThenBy(a => a.ID).Take(6).OrderBy(_ => W.rnd.Next()).Take(3))
            {
                var at = QuestLocate.WhereIs(t);
                var j = Job("recruit", Loc.T("drift.job.recruit.title", ("name", t.Name), ("faction", f.Name)), t);
                j.Lines[0] = Loc.T("drift.job.recruit.0", ("name", t.Name), ("sex", t.Sex));
                j.Lines[1] = Loc.T("drift.job.recruit.1", ("first", First(t)), ("place", at.Name), ("faction", f.Name), ("sex", t.Sex));
                j.Lines[2] = Loc.T("drift.job.recruit.2", ("place", at.Name), ("first", First(t)), ("sex", t.Sex), ("home", core.Name), ("giver", First(giver)));
                j.Steps.Add(new QuestStep { Objective = "persuade", Journal = Loc.En("drift_jobs.persuade_in_to_join", ("t", t.Name), ("at", at.Name), ("f", f.Name)), DoneLine = Loc.En("drift_jobs.is_one_of_you_now", ("first", First(t))) }.Ent("target", t).Val("ask", "join_faction"));
                yield return j;
            }

            // outlaw: a thief or raider near home (order's work above all)
            foreach (var t in W.AllHistoricalArchitects.Where(a => Target(a) && W.HumanoidRaces.Contains(a.Race) && (a.Reputation < -40 || (a.OppositionTags?.Contains("bandit") ?? false)))
                                                     .OrderBy(a => FactionLife.Tiles(core, QuestLocate.WhereIs(a))).ThenBy(a => a.ID).Take(1))
            {
                var at = QuestLocate.WhereIs(t);
                var j = Job("outlaw", Loc.T("drift.job.outlaw.title", ("name", t.Name)), t);
                j.Lines[0] = Loc.T("drift.job.outlaw.0", ("name", t.Name), ("sex", t.Sex));
                j.Lines[1] = Loc.T("drift.job.outlaw.1", ("first", First(t)), ("place", at.Name), ("sex", t.Sex));
                j.Lines[2] = Steps(at, t, Loc.T("drift.job.outlaw.do", ("first", First(t)), ("sex", t.Sex)), giver, core);
                j.Steps.Add(Subdue(t, at));
                yield return j;
            }

            // scout: the rival's home - who's there, what they're doing
            if (rival != null && FactionLife.Core(rival) is Location rl && rl != core && Near(rl) && SafeAt(rl))
            {
                var who = FactionLife.Members(rival).Where(a => QuestLocate.Reachable(a) && QuestLocate.WhereIs(a) == rl && QuestGen.Free(a)).OrderBy(a => a.ID).FirstOrDefault()
                       ?? rl.Districts.SelectMany(x => x.DistrictArchitects).Where(a => a != null && a.IsAlive && !a.Bound && QuestGen.Free(a) && QuestLocate.Reachable(a) && W.HumanoidRaces.Contains(a.Race)).OrderBy(a => a.ID).FirstOrDefault();
                if (who != null)
                {
                    var j = Job("scout", Loc.T("drift.job.scout.title", ("rival", rival.Name)), who);
                    j.PlaceId = rl.ID;
                    j.Lines[0] = Loc.T("drift.job.scout.0", ("rival", rival.Name));
                    j.Lines[1] = Loc.T("drift.job.scout.1", ("place", rl.Name), ("name", who.Name), ("sex", who.Sex));
                    j.Lines[2] = Loc.T("drift.job.scout.2", ("place", rl.Name), ("name", who.Name), ("sex", who.Sex), ("home", core.Name), ("giver", First(giver)));
                    j.Steps.Add(new QuestStep { Objective = "reach", Journal = Loc.En("drift_jobs.go_to_where_keep", ("rl", rl.Name), ("rival", rival.Name)), DoneLine = Loc.En("drift_jobs.you_re_in", ("rl", rl.Name)) }.Ent("place", rl));
                    j.Steps.Add(new QuestStep { Objective = "talk", Say = Loc.En("drift_jobs.find_here_and_talk", ("who", who.Name)), Journal = Loc.En("drift_jobs.talk_to_in", ("who", who.Name), ("rl", rl.Name)), DoneLine = Loc.En("drift_jobs.said_more_than_meant_to", ("first", First(who)), ("he", He(who))) }.Ent("who", who));
                    yield return j;
                }
            }

            // message: carry word to someone who matters in a town nearby
            var towns = W.AllLocations.Where(l => l != null && l != core && W.SettlementTypes.Contains(l.Type) && l.Districts.Count > 0 && Near(l) && SafeAt(l))
                                      .OrderBy(l => FactionLife.Tiles(core, l)).ThenBy(l => l.ID).Take(3).ToList();
            foreach (var town in towns.OrderBy(_ => W.rnd.Next()).Take(2))
            {
                var head = town.Government as Architect ?? (town.Government as Group)?.Leader;
                var to = head != null && Open(head) ? head
                       : W.AllHistoricalArchitects.Where(a => a != null && a.Location == town && W.HumanoidRaces.Contains(a.Race) && a.Age >= 16 && Open(a)).OrderByDescending(a => a.Level).ThenBy(a => a.ID).FirstOrDefault();
                if (to == null)
                {
                    continue;
                }
                string what = Loc.T("drift.job.message.about", ("agenda", f.Agenda ?? ""));
                bool boss = to == head;
                var j = Job("message", Loc.T("drift.job.message.title", ("name", to.Name)), to);
                j.PlaceId = town.ID;
                j.Lines[0] = Loc.T("drift.job.message.0", ("name", to.Name), ("place", town.Name));
                j.Lines[1] = Loc.T("drift.job.message.1", ("first", First(to)), ("boss", boss ? "yes" : "no"), ("place", town.Name), ("what", what), ("sex", to.Sex));
                j.Lines[2] = Loc.T("drift.job.message.2", ("place", town.Name), ("name", to.Name), ("sex", to.Sex), ("home", core.Name), ("giver", First(giver)));
                // the complication
                // else a thug near the town); deal with them, then deliver. Without one, it's a plain errand.
                var thief = (rival != null ? FactionLife.Members(rival).Where(Target) : Enumerable.Empty<Architect>())
                    .Concat(W.AllHistoricalArchitects.Where(a => Target(a) && W.HumanoidRaces.Contains(a.Race) && (a.Reputation < -40 || (a.OppositionTags?.Contains("bandit") ?? false))))
                    .Where(a => a != to)
                    .OrderBy(a => FactionLife.Tiles(town, QuestLocate.WhereIs(a))).ThenBy(a => a.ID).FirstOrDefault();
                if (thief != null && FactionLife.Tiles(town, QuestLocate.WhereIs(thief)) <= 6)
                {
                    var tat = QuestLocate.WhereIs(thief);
                    bool theirs = rival != null && FactionLife.FactionOf(thief) == rival;
                    j.Lines[1] += " " + Loc.T(theirs ? "drift.job.message.twist_rival" : "drift.job.message.twist_thug", ("name", thief.Name), ("first", First(thief)), ("rival", rival?.Name), ("place", tat.Name), ("sex", thief.Sex));
                    j.Lines[2] += " " + Loc.T("drift.job.message.twist_steps", ("first", First(thief)), ("place", tat.Name), ("sex", thief.Sex));
                    j.Steps.Add(new QuestStep { Objective = "subdue", Journal = Loc.En("drift_jobs.in_means_to_take_the_letter", ("thief", thief.Name), ("tat", tat.Name), ("him", Him(thief))), DoneLine = Loc.En("drift_jobs.won_t_be_reading_anyone_s", ("first", First(thief))) }.Ent("target", thief));
                }
                j.Steps.Add(new QuestStep { Objective = "return", Say = Loc.En("drift_jobs.the_letter_is_for_in", ("to", to.Name), ("town", town.Name)), Journal = Loc.En("drift_jobs.give_the_letter_to_in", ("to", to.Name), ("town", town.Name)), DoneLine = Loc.En("drift_jobs.takes_the_letter", ("first", First(to))) }.Ent("to", to));
                yield return j;
            }
        }

        static DriftJob Job(string kind, string title, Architect target) => new DriftJob { Kind = kind, Title = title, TargetId = target?.ID ?? 0 };

        static QuestStep Subdue(Architect t, Location at) =>
            new QuestStep { Objective = "subdue", Journal = Loc.En("drift_jobs.deal_with_last_seen_in_make", ("t", t.Name), ("at", at.Name), ("him", Him(t)), ("himB", Him(t)), ("himC", Him(t))), DoneLine = Loc.En("drift_jobs.is_dealt_with", ("first", First(t))) }.Ent("target", t);

        static string Steps(Location at, Architect t, string what, Architect giver, Location core) =>
            Loc.T("drift.job.steps", ("place", at.Name), ("name", t.Name), ("sex", t.Sex), ("what", what), ("home", core.Name), ("giver", First(giver)));

        public static string He(Architect a) => a?.Sex == "female" ? "she" : a?.Sex == "male" ? "he" : "they";
        public static string Him(Architect a) => a?.Sex == "female" ? "her" : a?.Sex == "male" ? "him" : "them";

        // taking a job

        public static Quest Build(DriftState d, DriftJob j, Architect taker = null)
        {
            QuestModules.EnsureReady();
            var giver = d.Giver;
            if (giver == null || !StillGood(j))
            {
                return null;
            }
            var q = new Quest(W, plot: true);
            var plan = new QuestPlan { HookId = giver.ID, AskerId = giver.ID, HookModule = "person", Seed = $"drift: {j.Kind} ({j.Title})", Finale = "drift" };
            q.Plan = plan;
            foreach (var st in j.Steps) plan.Steps.Add(Copy(st));
            if (j.Kind == "message")
            {
                // the would-be thief is gone (dead, held, away): just the errand, then
                plan.Steps.RemoveAll(x => x.Objective == "subdue" && QuestModules.Objective("subdue")?.Validate(StepCtx.For(null, x)) != null);
                var by = taker != null && taker.IsAlive ? taker : W.GamePlayerAssociation?.ActiveParty?.Architects?.FirstOrDefault(a => a != null && a.IsAlive);
                if (by == null)
                {
                    return null;
                }
                var sheet = d.Core?.HomeCivilization?.CulturalSheet ?? giver.HomeLocation?.HomeCivilization?.CulturalSheet;
                if (sheet == null)
                {
                    return null;
                }
                var letter = new Object(null, "scroll", new EntityList<Material>() { sheet }, giver);
                by.Inventory.Add(letter);
                plan.Steps.First(x => x.Objective == "return").Ents["item"] = letter.ID;
            }
            if (plan.Steps.Last().Objective != "return" || plan.Steps.Last().Ents.GetValueOrDefault("to") != giver.ID)
            {
                plan.Steps.Add(new QuestStep { Objective = "talk", Say = Loc.En("drift_jobs.go_back_to_in", ("giver", giver.Name), ("core", d.Core?.Name)), Journal = Loc.En("drift_jobs.report_back_to_in", ("giver", giver.Name), ("core", d.Core?.Name)), Link = "drift.report" }.Ent("who", giver));
            }
            foreach (var st in plan.Steps)
            {
                if (st.Objective is "talk" or "return" or "reach")
                {
                    continue;
                }
                if (d.Gentle)
                {
                    Gentle(q, st);
                }
                else
                {
                    var probe = new QuestStep { Objective = st.Objective == "subdue" ? "capture" : st.Objective, Ents = st.Ents, Vals = st.Vals };
                    QuestGen.PickObstacles(W, q, probe);
                    st.Obstacles.AddRange(probe.Obstacles);
                }
            }
            giver.AssociatedQuest = q;
            foreach (var st in plan.Steps)
                foreach (var id in st.Ents.Values)
                {
                    var e = QuestLocate.Live(id);
                    if (e == null || e == giver)
                    {
                        continue;
                    }
                    if (e is Object o)
                    {
                        W.PlotUsed.Add(o.ID);
                        o.AssociatedQuest ??= q;
                    }
                    else if (e is Architect a && st.Objective != "return")
                    {
                        W.PlotUsed.Add(a.ID);
                    }
                    else if (e is Structure)
                    {
                        W.PlotUsed.Add(e.ID);
                    }
                }
            W.AllQuests.Add(q);
            return q;
        }

        // the first jobs: a guard or two at most, often a trap; never more
        internal static void Gentle(Quest q, QuestStep st)
        {
            var c = StepCtx.For(q, st);
            string obj = st.Objective == "subdue" ? "capture" : st.Objective;
            bool Fits(string id) => QuestModules.Obstacle(id)?.Fits(obj, c) == true;
            if (Fits("knowingguards") && W.rnd.Next(100) < 50)
            {
                st.Guard("knowingguards", ("count", "1"));
            }
            if (Fits("traps") && W.rnd.Next(100) < 60)
            {
                st.Guard("traps", ("count", "1")); // (was 30: the playtest met none)
            }
            st.Vals["preset"] = "1";
        }

        static QuestStep Copy(QuestStep s) => new QuestStep
        {
            Objective = s.Objective, Say = s.Say, SpeakerId = s.SpeakerId, Journal = s.Journal, DoneLine = s.DoneLine, Link = s.Link,
            Ents = new Dictionary<string, int>(s.Ents), Vals = new Dictionary<string, string>(s.Vals),
        };
    }
}
