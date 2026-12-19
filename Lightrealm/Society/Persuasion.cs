using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Lightrealm.Quests;

namespace Lightrealm
{
    public static class Persuasion
    {
        static World W => Game1.GameWorld;
        static Party P => W?.GamePlayerAssociation?.ActiveParty;
        static string First(Architect a) => a == null ? "" : (a.Name ?? a.ReferredToNames[0]).Split(' ')[0];

        // the asks
        public sealed class Ask
        {
            public string Id;
            public string Say;
            // their answer when they give in
            public string Yes;
            public Action<Architect, Architect, QuestStep> Effect;
        }

        static Architect Other(QuestStep st) => st != null && st.Ents.TryGetValue("other", out int id) ? QuestLocate.Live(id) as Architect : null;
        static Object ItemOf(QuestStep st) => st != null && st.Ents.TryGetValue("item", out int id) ? QuestLocate.Live(id) as Object : null;

        static void Drop(Architect t, Object o)
        {
            if (o == null || !QuestLocate.Holds(t, o) || t.Block == null)
            {
                return;
            }
            if (t.MainHeldObject == o)
            {
                t.MainHeldObject = null;
            }
            if (t.OffHeldObject == o)
            {
                t.OffHeldObject = null;
            }
            t.Inventory.Remove(o); t.Clothing.Remove(o);
            if (t.Room != null)
            {
                t.Room.Objects.Add(o);
                o.Room = t.Room;
            }
            else
            {
                t.Block.Objects.Add(o);
            }
            o.Block = t.Block;
        }

        const int Peace = 50;   // at this opinion nobody turns on you for being an intruder

        // outside a quest: only someone against you has anything to be talked out of, and some never listen
        static string NothingToSay(Architect by, Architect t)
        {
            string who = Game1.Capitalize(t.ReferredToNames[0]);
            if (CombatBrain.IsBoss(t) || W.WildRaces.Contains(t.Race) || W.ConstructRaces.Contains(t.Race))
            {
                return Loc.En("persuasion.beyond_words", ("T", who));
            }
            bool against = t.CombatCycles > 0 || t.TargetArchitect == by || t.GetOpinion(by.ArchitectILookLike) < 0 || t.OppositionTags.Contains("intruders");
            return against ? null : Loc.En("persuasion.not_against_you", ("T", who));
        }

        static void StandDown(Architect t)
        {
            t.TargetArchitect = null; t.Task = ""; t.CyclesLeftInTask = 0; t.CombatCycles = 0;
            t.OppositionTags.Remove("alllife");
            // (they used to agree and attack again a moment later: what they thought of you hadn't changed)
            foreach (var p in P?.Architects?.Where(x => x != null && x.IsAlive && x != t).ToList() ?? new List<Architect>())
            {
                if (t.GetOpinion(p.ArchitectILookLike) < Peace)
                {
                    t.SetOpinion(p.ArchitectILookLike, Peace, "persuaded");
                }
            }
        }

        public static readonly Dictionary<string, Ask> Asks = new Ask[]
        {
            new Ask { Id = "drop_grudge", Say = Loc.En("persuasion.you_must_let_go_of_this"), Yes = Loc.En("persuasion.fine_it_s_done_i_ll"),
                      Effect = (by, t, st) => { var x = Other(st); t.Grievances.RemoveAll(g => x == null || g.Item1 == x.ID); } },
            new Ask { Id = "forgive_debt", Say = Loc.En("persuasion.forgive_the_debt_it_s_not"), Yes = Loc.En("persuasion.hm_consider_it_forgiven"),
                      Effect = (by, t, st) => { var x = Other(st); if (x != null) x.Debts.RemoveAll(d => d.Creditor == t.ID); t.Grievances.RemoveAll(g => x != null && g.Item1 == x.ID); } },
            new Ask { Id = "release_captive", Say = Loc.En("persuasion.let_go_now"), Yes = Loc.En("persuasion.take_them_i_m_done_with"),
                      Effect = (by, t, st) => { var x = Other(st); if (x != null) { x.Bound = false; x.DraggedBy = null; } } },
            new Ask { Id = "leave_gate", Say = Loc.En("persuasion.look_the_other_way_for_a"), Yes = Loc.En("persuasion.i_didn_t_see_anything"),
                      Effect = (by, t, st) => { StandDown(t); t.HoldCycles = Math.Max(t.HoldCycles, 600); } },
            new Ask { Id = "hand_over_key", Say = Loc.En("persuasion.give_me_what_you_re_keeping"), Yes = Loc.En("persuasion.here_take_it_and_go"),
                      Effect = (by, t, st) => Drop(t, ItemOf(st)) },
            new Ask { Id = "testify", Say = Loc.En("persuasion.tell_them_what_did_everyone_should"), Yes = Loc.En("persuasion.all_right_i_ll_tell_them"),
                      Effect = (by, t, st) => { var x = Other(st); if (x != null) x.Reputation -= 20; } },
            new Ask { Id = "return_item", Say = Loc.En("persuasion.isn_t_yours_give_it_back"), Yes = Loc.En("persuasion.fine_take_it"),
                      Effect = (by, t, st) => Drop(t, ItemOf(st)) },
            new Ask { Id = "step_down", Say = Loc.En("persuasion.step_aside_your_time_is_over"), Yes = Loc.En("persuasion.maybe_you_re_right"),
                      Effect = (by, t, st) => { t.Reputation -= 15; } },
            new Ask { Id = "leave_town", Say = Loc.En("persuasion.leave_today_before_this_gets_worse"), Yes = Loc.En("persuasion.i_ll_be_gone_by_nightfall"),
                      Effect = (by, t, st) =>
                      {
                          var away = W.AllLocations.Where(l => l != t.Location && l?.Region != null && t.Location?.Region != null && l.Districts.Count > 0 && W.SettlementTypes.Contains(l.Type))
                                                   .OrderBy(l => Math.Abs(l.Region.X - t.Location.Region.X) + Math.Abs(l.Region.Z - t.Location.Region.Z)).ThenBy(l => l.ID).FirstOrDefault();
                          if (away != null)
                          {
                              t.NextMigrationLocation = away;
                              t.MigrationReason = Loc.En("persuasion.i_was_told_to_leave");
                          }
                      } },
            new Ask { Id = "stop_raid", Say = Loc.En("persuasion.call_off_the_raid_it_ends"), Yes = Loc.En("persuasion.fine_we_ll_stand_down"), Effect = (by, t, st) => StandDown(t) },
            new Ask { Id = "lower_toll", Say = Loc.En("persuasion.that_toll_is_robbery_let_us"), Yes = Loc.En("persuasion.half_then_go"), Effect = (by, t, st) => StandDown(t) },
            new Ask { Id = "reveal_lair", Say = Loc.En("persuasion.where_do_they_hide_tell_me"), Yes = Loc.En("persuasion.fine_i_ll_tell_you_where"),
                      Effect = (by, t, st) =>
                      {
                          var lair = W.AllLocations.Where(l => l?.Region != null && t.Location?.Region != null && W.CalamityStructures.Contains(l.Type))
                                                   .OrderBy(l => Math.Abs(l.Region.X - t.Location.Region.X) + Math.Abs(l.Region.Z - t.Location.Region.Z)).ThenBy(l => l.ID).FirstOrDefault();
                          if (lair != null && P != null && !P.CurrentlyMarkedRegions.Contains(lair.Region))
                          {
                              P.CurrentlyMarkedRegions.Add(lair.Region);
                              P.Intrigue.Add(new TextStorage(Loc.S("persuasion.told_you_of_a", ("name", t.Name), ("type", lair.Type), ("lair", lair.Name)), Color.Magenta, new EntityList<Entity>()));
                          }
                      } },
            new Ask { Id = "lend_part", Say = Loc.En("persuasion.i_need_what_you_ve_got"), Yes = Loc.En("persuasion.bring_it_back_in_one_piece"), Effect = (by, t, st) => Drop(t, ItemOf(st)) },
            new Ask { Id = "call_off_guards", Say = Loc.En("persuasion.tell_your_people_to_stand_down"), Yes = Loc.En("persuasion.stand_down_all_of_you"),
                      Effect = (by, t, st) => { foreach (var g in Game1.LoadedArchitects.Where(g => g != null && g.District == t.District && g.TargetArchitect != null && P != null && P.Architects.Contains(g.TargetArchitect)).ToList()) StandDown(g); } },
            new Ask { Id = "share_secret", Say = Loc.En("persuasion.you_know_something_out_with_it"), Yes = Loc.En("persuasion.all_right_listen"),
                      Effect = (by, t, st) =>
                      {
                          var ev = t.AssociatedEvents.Where(e => e != null && !string.IsNullOrEmpty(e.EventData)).LastOrDefault();
                          if (ev != null && P != null)
                          {
                              P.Intrigue.Add(new TextStorage(Loc.S("persuasion.s_secret", ("name", t.Name), ("event_data", ev.EventData)), Color.Magenta, new EntityList<Entity>()));
                          }
                      } },
            new Ask { Id = "take_back", Say = Loc.En("persuasion.take_back_what_you_said_about"), Yes = Loc.En("persuasion.i_spoke_too_soon_i_take"),
                      Effect = (by, t, st) => { var x = Other(st); if (x != null) x.Reputation += 10; } },
            new Ask { Id = "let_pass", Say = Loc.En("persuasion.let_us_through_we_mean_no"), Yes = Loc.En("persuasion.go_on_then"), Effect = (by, t, st) => StandDown(t) },
            new Ask { Id = "tell_where", Say = Loc.En("persuasion.where_is_i_know_you_know"), Yes = Loc.En("persuasion.fine_i_ll_tell_you"),
                      Effect = (by, t, st) => { var o = ItemOf(st); if (o != null && P != null) P.Intrigue.Add(new TextStorage(Loc.S("persuasion.told_you", ("name", t.Name), ("where", QuestLocate.Where(o))), Color.Magenta, new EntityList<Entity>())); } },
            new Ask { Id = "stop_following", Say = Loc.En("persuasion.stop_following_leave_them_be"), Yes = Loc.En("persuasion.fine_i_ll_leave_them_alone"), Effect = (by, t, st) => StandDown(t) },
            new Ask { Id = "make_peace", Say = Loc.En("persuasion.you_and_have_fought_long_enough"), Yes = Loc.En("persuasion.maybe_it_s_time_tell_them"),
                      Effect = (by, t, st) => { var x = Other(st); if (x != null) { t.RivalIds.Remove(x.ID); x.RivalIds.Remove(t.ID); t.Grievances.RemoveAll(g => g.Item1 == x.ID); x.Grievances.RemoveAll(g => g.Item1 == t.ID); } } },
            new Ask { Id = "calm_down", Say = Loc.En("persuasion.stop_this_doesn_t_have_to"), Yes = Loc.En("persuasion.fine_enough"), Effect = (by, t, st) => StandDown(t) },
        }.ToDictionary(a => a.Id);

        public static string Line(Ask a, Architect t, QuestStep st)
        {
            var x = Other(st); var i = ItemOf(st);
            return a.Say.Replace("{T}", First(t)).Replace("{X}", x?.Name ?? "them").Replace("{I}", i?.Name ?? "it").Replace("{L}", t?.Location?.Name ?? Loc.En("persuasion.this_place"));
        }

        // pending (every copy alike)
        public sealed class Pending
        {
            public int By, Target; public string Ask; public int QuestId = -1, Step = -1;
            public string Mode;
            public int Bars;          // minigame difficulty
            public float Window;      // half-width of each bar's window (fraction of the track)
            public float Speed;       // track lengths per second
        }
        public static readonly SortedDictionary<int, Pending> Waiting = new SortedDictionary<int, Pending>();

        static (Quest Q, QuestStep St) StepFor(Pending p)
        {
            if (p.QuestId < 0)
            {
                return (null, null);
            }
            var q = W.AllQuests.ToList().FirstOrDefault(x => x?.ID == p.QuestId);
            return q?.Plan == null || p.Step < 0 || p.Step >= q.Plan.Steps.Count ? (null, null) : (q, q.Plan.Steps[p.Step]);
        }

        // the step this try is for (its names go in the line on screen)
        public static QuestStep StepOf(Pending p, Architect t) => p.QuestId == -3 ? null : StepWanting(t, "persuade")?.St ?? StepFor(p).St;

        static (Quest Q, int Index, QuestStep St)? StepWanting(Architect t, string objective)
        {
            foreach (var q in W.AllQuests.ToList().Where(q => q?.Plan != null && q.Plan.State == "active").OrderBy(q => q.ID))
                if (q.Plan.Step is QuestStep main)
                {
                    foreach (var st in main.AllWays())   // (a journey step's other ways: persuading may be one of them)
                        if (st.Objective == objective && st.Ents.TryGetValue("target", out int id) && id == t.ID && st.State == "active")
                        {
                            return (q, q.Plan.Current, st);
                        }
                }
            // realm quests' steps
            foreach (var st in QuestRuntime.ExternalSteps.SelectMany(f => f()))
                if (st.Objective == objective && st.Ents.TryGetValue("target", out int id) && id == t.ID && st.State == "active")
                {
                    return (null, -1, st);
                }
            return null;
        }

        public static string Begin(Architect by, Architect t)
        {
            if (t == null || !t.IsAlive)
            {
                return Loc.En("persuasion.there_s_nobody_to_persuade");
            }
            if (t.UnconsciousCycles > 0)
            {
                return Loc.En("persuasion.can_t_hear_you", ("T", Game1.Capitalize(t.ReferredToNames[0])));
            }
            if (Waiting.ContainsKey(by.ID))
            {
                return Loc.En("persuasion.you_re_already_making_your_case");
            }
            var want = StepWanting(t, "persuade");
            string askId = want?.St.V("ask") ?? (t.CombatCycles > 0 || t.TargetArchitect == by ? "calm_down" : "let_pass");
            if (!Asks.TryGetValue(askId, out var ask))
            {
                ask = Asks["let_pass"];
            }
            if (want?.St is QuestStep ws && ws.Vals.TryGetValue("refused", out var rf) && rf == "1")
            {
                return Loc.En("persuasion.won_t_hear_another_word_from", ("T", Game1.Capitalize(t.ReferredToNames[0])));
            }
            if (want == null && NothingToSay(by, t) is string idle)
            {
                return idle;
            }
            int opinion = t.GetOpinion(by);
            int bars = Math.Clamp(3 + Math.Clamp(t.Level - by.Level, 0, 2) + (opinion < 0 ? 1 : 0), 3, 5);
            float window = Math.Clamp(0.045f + by.Charisma * 0.004f, 0.045f, 0.10f);
            float speed = 0.85f + 0.07f * Math.Clamp(t.Level, 0, 8);
            Waiting[by.ID] = new Pending { By = by.ID, Target = t.ID, Ask = ask.Id, Mode = "persuade", QuestId = want?.Q?.ID ?? -1, Step = want?.Index ?? -1, Bars = bars, Window = window, Speed = speed };
            if (want != null && want.Value.Q == null)
            {
                Waiting[by.ID].QuestId = -2; // (a realm step: found again by target)
            }
            by.AnnounceToParty($"{First(by)}: \"{Line(ask, t, want?.St)}\"", UITheme.Social, new EntityList<Entity>() { by, t });
            return null;
        }

        public static void Resolve(int byId, bool won)
        {
            if (!Waiting.TryGetValue(byId, out var p) || p.Mode != "persuade")
            {
                return;
            }
            Waiting.Remove(byId);
            var by = Entity.EntityGetOrNull<Architect>(p.By); var t = Entity.EntityGetOrNull<Architect>(p.Target);
            if (by == null || t == null || !t.IsAlive)
            {
                return;
            }
            var (q, st) = StepFor(p);
            if (p.QuestId == -2)
            {
                st = StepWanting(t, "persuade")?.St ?? StepWanting(t, "confront")?.St;
            }
            else if (st != null && st.Objective != "persuade" && st.Objective != "confront")
            {
                st = StepWanting(t, "persuade")?.St ?? st; // (persuading is one of a journey step's other ways)
            }
            var ask = Asks.TryGetValue(p.Ask, out var a) ? a : Asks["let_pass"];
            if (won)
            {
                t.AnnounceToParty($"{First(t)}: \"{ask.Yes}\"", UITheme.Social, new EntityList<Entity>() { t });
                ask.Effect?.Invoke(by, t, st);
                t.ChangeOpinion(by, 10, "persuaded");
                QuestRuntime.Interacted(by, t, "persuaded");
                if (st != null && st.Objective == "confront")
                {
                    Comply(by, t, st);
                }
                if (p.QuestId == -3)
                {
                    Gatekeeper.Persuaded(by, t);
                }
            }
            else
            {
                int fails = 1;
                if (st != null)
                {
                    fails = int.TryParse(st.V("fails"), out int f) ? f + 1 : 1;
                    st.Vals["fails"] = fails.ToString();
                }
                t.ChangeOpinion(by, -8, "annoyed");
                if (fails >= 3)
                {
                    t.AnnounceToParty(Loc.S("persuasion.enough_i_won_t_hear_another", ("first", First(t))), UITheme.Danger, new EntityList<Entity>() { t });
                    if (st != null && st.Objective == "persuade")
                    {
                        st.Vals["refused"] = "1";
                    }
                    t.Task = "killtarget"; t.TargetArchitect = by; t.CyclesLeftInTask = 2000;
                    t.Target = (by.Location, by.District, by.Block, by.Room);
                }
                else
                {
                    t.AnnounceToParty(Loc.S("persuasion.more_tr", ("first", First(t)), ("value", new[] { Loc.En("persuasion.i_don_t_think_so"), Loc.En("persuasion.nice_words_no"), Loc.En("persuasion.you_ll_have_to_do_better") }[fails % 3]), ("value2", 3 - fails), ("choice", (3 - fails == 1 ? "y" : Loc.S("persuasion.ies")))), UITheme.Notice, new EntityList<Entity>() { t });
                }
            }
        }

        // confronting
        public static readonly string[] Demands = { "item", "pay", "leave", "come" };
        public static string DemandLabel(string d, Architect t, QuestStep st) => d switch
        {
            "item" => Loc.En("persuasion.give_back", ("itemOf", ItemOf(st)?.Name ?? "it")),
            "pay" => Loc.En("persuasion.pay_what_you_owe", ("other", Other(st)?.Name ?? "them")),
            "leave" => Loc.En("persuasion.leave_alone", ("other", Other(st)?.Name ?? "them")),
            "come" => Loc.En("persuasion.you_re_coming_with_me"),
            _ => "\"...\"",
        };

        public static void BeginConfront(Architect by, Architect t, Quest q, int index, QuestStep st)
        {
            if (Waiting.ContainsKey(by.ID))
            {
                return;
            }
            Waiting[by.ID] = new Pending { By = by.ID, Target = t.ID, Mode = "confront", QuestId = q?.ID ?? -2, Step = index, Ask = (st.V("demand", "item") switch { "item" => "return_item", "pay" => "forgive_debt", "leave" => "stop_following", _ => "calm_down" }) };
            st.Vals["menu"] = "1";
            by.AnnounceToParty(Loc.S("persuasion.you_face", ("name", t.ReferredToNames[0])), UITheme.Event, new EntityList<Entity>() { t });
        }

        public static void ResolveConfront(int byId, string choice)
        {
            if (!Waiting.TryGetValue(byId, out var p) || (p.Mode != "confront" && p.Mode != "gate"))
            {
                return;
            }
            Waiting.Remove(byId);
            if (p.Mode == "gate")
            {
                Quests.Gatekeeper.Resolve(p, choice);
                return;
            } // a keeper at a door (Quests/MoreObstacles.cs)
            var by = Entity.EntityGetOrNull<Architect>(p.By); var t = Entity.EntityGetOrNull<Architect>(p.Target);
            var (q, st) = StepFor(p);
            if (p.QuestId == -2)
            {
                st = StepWanting(t, "confront")?.St;
            }
            if (by == null || t == null || !t.IsAlive || st == null)
            {
                return;
            }
            switch (choice)
            {
                case "demand":
                {
                    string demand = st.V("demand", "item");
                    by.AnnounceToParty($"{First(by)}: {DemandLabel(demand, t, st)}", UITheme.Social, new EntityList<Entity>() { by, t });
                    bool beaten = CaptureObjective.Defeated(t) || t.ArchitectsWhoISurrenderedTo.Any(a => P != null && P.Architects.Contains(a));
                    int guards = Game1.LoadedArchitects.Count(g => g != null && g.IsAlive && g != t && g.Block == t.Block && g.Group != null && g.Group == t.Group);
                    int chance = beaten ? 100 : Math.Clamp(45 + (by.Level - t.Level) * 12 + by.Charisma * 2 - guards * 15, 10, 90);
                    if (W.rnd.Next(100) < chance)
                    {
                        Comply(by, t, st);
                    }
                    else
                    {
                        t.AnnounceToParty($"{First(t)}: \"{(guards > 0 ? Loc.En("persuasion.you_and_what_army_look_around_2") : Loc.En("persuasion.make_me"))}\"", UITheme.Danger, new EntityList<Entity>() { t });
                        t.Task = "killtarget"; t.TargetArchitect = by; t.CyclesLeftInTask = 2000; t.Target = (by.Location, by.District, by.Block, by.Room);
                        st.Vals["menu"] = "0"; st.Vals["refusedonce"] = "1";   // beat them, and the menu comes back
                    }
                    break;
                }
                case "persuade":
                {
                    Waiting[by.ID] = new Pending { By = by.ID, Target = t.ID, Ask = p.Ask, Mode = "persuade", QuestId = p.QuestId, Step = p.Step,
                                                   Bars = Math.Clamp(3 + Math.Clamp(t.Level - by.Level, 0, 2), 3, 5), Window = Math.Clamp(0.07f + by.Charisma * 0.006f, 0.07f, 0.16f), Speed = 0.7f + 0.06f * Math.Clamp(t.Level, 0, 8) };
                    by.AnnounceToParty($"{First(by)}: \"{Line(Asks[p.Ask], t, st)}\"", UITheme.Social, new EntityList<Entity>() { by, t });
                    break;
                }
                case "fight":
                    by.AnnounceToParty(Loc.S("persuasion.draws_on", ("first", First(by)), ("name", t.ReferredToNames[0])), UITheme.Combat, new EntityList<Entity>() { t });
                    t.Task = "killtarget"; t.TargetArchitect = by; t.CyclesLeftInTask = 2000; t.Target = (by.Location, by.District, by.Block, by.Room);
                    st.Vals["menu"] = "0"; st.Vals["refusedonce"] = "1";
                    break;
                default:   // walk away
                    st.Vals["menu"] = "0"; st.Vals["menuafter"] = ((long)W.Cycle + 300).ToString();
                    break;
            }
        }

        // they give in to the demand
        static void Comply(Architect by, Architect t, QuestStep st)
        {
            string demand = st.V("demand", "item");
            StandDown(t);
            switch (demand)
            {
                case "item":
                    Drop(t, ItemOf(st));
                    t.AnnounceToParty(Loc.S("persuasion.throws_down_take_it", ("first", First(t)), ("value", ItemOf(st)?.ReferredToNames[0] ?? "it")), UITheme.Social, new EntityList<Entity>() { t });
                    break;
                case "pay":
                {
                    var x = Other(st);
                    int owed = x == null ? 0 : t.Debts.Where(d => d.Creditor == x.ID).Sum(d => d.Amount);
                    int paid = Math.Min(Math.Max(owed, 1), Math.Max(0, t.Wealth));
                    t.Wealth -= paid;
                    if (x != null)
                    {
                        x.Wealth += paid;
                    }
                    if (x != null)
                    {
                        t.Debts.RemoveAll(d => d.Creditor == x.ID);
                        x.Grievances.RemoveAll(g => g.Item1 == t.ID);
                    }
                    t.AnnounceToParty(Loc.S("persuasion.fine_here_tell_we_re_square", ("first", First(t)), ("paid", paid), ("value", x?.Name.Split(' ')[0] ?? "them")), UITheme.Social, new EntityList<Entity>() { t });
                    break;
                }
                case "leave":
                {
                    var x = Other(st);
                    t.Grievances.RemoveAll(g => x != null && g.Item1 == x.ID);
                    t.AnnounceToParty(Loc.S("persuasion.all_right_i_ll_leave_be", ("first", First(t)), ("value", x?.Name.Split(' ')[0] ?? "them")), UITheme.Social, new EntityList<Entity>() { t });
                    break;
                }
                case "come":
                    t.ArchitectsWhoISurrenderedTo.Add(by); by.ArchitectsWhoSurrenderedToMe.Add(t);
                    t.HoldCycles = Math.Max(t.HoldCycles, 1500);
                    t.AnnounceToParty(Loc.S("persuasion.i_ll_come_quietly", ("first", First(t))), UITheme.Social, new EntityList<Entity>() { t });
                    break;
            }
            st.Vals["complied"] = by.ID.ToString();
        }

        public static Pending Mine()
        {
            foreach (var p in Waiting.Values)
            {
                var by = Entity.EntityGetOrNull<Architect>(p.By);
                if (by == null)
                {
                    continue;
                }
                bool local = !Multiplayer.Active ? (P != null && P.Architects.Contains(by)) : MultiplayerGame.OwnerOf(by) == Multiplayer.LocalId;
                if (local)
                {
                    return p;
                }
            }
            return null;
        }

        public static void Submit(Pending p, bool won)
        {
            if (Multiplayer.Active)
            {
                TurnActions.SendPersuade(p.By, won);
            }
            else
            {
                Resolve(p.By, won);
            }
        }
        public static void SubmitChoice(Pending p, string choice)
        {
            if (Multiplayer.Active)
            {
                TurnActions.SendConfront(p.By, choice);
            }
            else
            {
                ResolveConfront(p.By, choice);
            }
        }

        public static void Prune()
        {
            foreach (var p in Waiting.Values.ToList())
            {
                var by = Entity.EntityGetOrNull<Architect>(p.By); var t = Entity.EntityGetOrNull<Architect>(p.Target);
                if (by == null || t == null || !by.IsAlive || !t.IsAlive || by.District != t.District)
                {
                    Waiting.Remove(p.By);
                }
            }
        }
    }
}
