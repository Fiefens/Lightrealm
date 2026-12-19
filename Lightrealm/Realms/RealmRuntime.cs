using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Realms.Script;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm.Realms
{
    [Serializable]
    public sealed class RunScript
    {
        public string Hook = "", Source = "";
    }


    public static class RealmRuntime
    {
        static World W => Game1.GameWorld;
        static RealmRunInfo Info => W?.Realm;
        public static bool Active => Info != null;

        [ThreadStatic] static Dictionary<string, LumenProgram> _compiled;
        static RealmStory _story; static RealmRunInfo _storyFor;

        public static RealmStory Story
        {
            get
            {
                if (Info == null)
                {
                    return new RealmStory();
                }
                if (_storyFor != Info)
                {
                    _storyFor = Info;
                    try { _story = string.IsNullOrEmpty(Info.StoryJson) ? new RealmStory() : RealmPackage.StoryFromJson(Info.StoryJson); }
                    catch { _story = new RealmStory(); }
                }
                return _story;
            }
        }

        static void EnsureState()
        {
            var i = Info;
            i.Scripts ??= new(); i.ArchitectDialogue ??= new(); i.ObjectBooks ??= new();
            i.Flags ??= new(); i.QuestStates ??= new(); i.ObjectivesDone ??= new(); i.Talked ??= new(); i.QuestSteps ??= new();
            if (!_stepsHooked)
            {
                _stepsHooked = true;
                Quests.QuestRuntime.ExternalSteps.Add(ActiveModuleSteps);
            }
        }

        // running scripts

        public static string LastScriptError;

        static LumenProgram Compile(string source, string hook, bool expression = false)
        {
            _compiled ??= new();
            string key = (expression ? "e:" : "s:") + hook + ":" + source;
            if (_compiled.TryGetValue(key, out var p))
            {
                return p;
            }
            p = expression ? LumenCompiler.CompileExpression(source, LumenCheck.ContextFor(hook)) : LumenCompiler.Compile(source, LumenCheck.ContextFor(hook));
            if (_compiled.Count > 500)
            {
                _compiled.Clear();
            }
            _compiled[key] = p;
            return p;
        }

        static LumenValue E(Entity e) => e == null ? LumenValue.Null : LumenValue.Entity(e.ID);

        public static LumenResult RunSource(string source, string hook, bool readOnly, params Entity[] context)
        {
            LumenProgram p;
            try { p = Compile(source, hook); }
            catch (LumenError e) { Report(Loc.En("realm_runtime.script_doesn_t_compile", ("hook", hook), ("message", e.Message))); return new LumenResult { Ok = false, Error = e.Message }; }
            var r = LumenVm.Run(p, new GameHost(readOnly), LumenBudget.Default, context.Select(E).ToArray());
            if (!r.Ok)
            {
                Report(Loc.En("realm_runtime.script_stopped", ("hook", hook), ("error", r.Error)));
            }
            return r;
        }

        static void Report(string msg)
        {
            LastScriptError = msg;
            try { Game1.MakeLocalObservation(Loc.S("realm_runtime.realm_script", ("msg", msg)), Color.Orange, new EntityList<Entity>()); } catch { }
        }

        public static LumenResult RunHook(Entity e, string hook, params Entity[] context)
        {
            if (!Active || e == null)
            {
                return null;
            }
            EnsureState();
            if (!Info.Scripts.TryGetValue(e.ID, out var list))
            {
                return null;
            }
            LumenResult last = null;
            foreach (var s in list.Where(x => x.Hook == hook).ToList()) last = RunSource(s.Source, hook, false, context);
            return last;
        }

        public static bool HasHook(Entity e, string hook) => Active && e != null && Info.Scripts != null && Info.Scripts.TryGetValue(e.ID, out var l) && l.Any(x => x.Hook == hook);

        // hooks from the game

        static readonly HashSet<string> TalkCommands = new() { "greet", "ask_name", "talk", "chat", "ask_about", "inform_quest", "ask_quest", "ask_directions" };

        public static bool OnCommand(Architect executor, string cmd, List<Entity> subjects)
        {
            if (!Active || executor == null)
            {
                return false;
            }
            // realm scripts answer the party
            if (EnemyAI.Acting)
            {
                return false;
            }
            EnsureState();
            var first = subjects?.FirstOrDefault();

            // an item with a "use" script
            if (cmd == "consume" && first is Object used && HasHook(used, "use"))
            {
                var r = RunHook(used, "use", used, executor, executor);
                bool keep = r != null && r.Ok && r.Value.Type == LumenType.Bool && !r.Value.Truthy;
                if (!keep)
                {
                    if (executor.MainHeldObject == used)
                    {
                        executor.MainHeldObject = null;
                    }
                    else if (executor.OffHeldObject == used)
                    {
                        executor.OffHeldObject = null;
                    }
                    else
                    {
                        executor.Inventory.Remove(used);
                    }
                }
                executor.CooldownCycles += 10;
                return true;
            }
            if ((cmd == "throw_item_at" || cmd == "throw_item") && first is Object thrown && HasHook(thrown, "throw"))
            {
                RunHook(thrown, "throw", thrown, executor, subjects.Count > 1 ? subjects[1] : null); // the throw itself still happens
            }

            // the gateway structure
            if (cmd == "enter" && first is Structure gs && gs.Type == RealmBuilder.GatewayStructureType)
            {
                if (Realmwalker.CanEnterGateway(executor))
                {
                    Realmwalker.EnterGateway(executor);
                }
                else if (LocalPlayer(executor))
                {
                    CommandProcessor.MakeObservation((executor.UnconsciousCycles > 0 ? Loc.S("realm_runtime.you_can_t_enter_the_gateway") : Loc.S("realm_runtime.you_can_t_enter_the_gateway_2")), Color.Yellow, new EntityList<Entity> { gs });
                }
                return true;
            }

            if (cmd == "read_object" && first is Object book && Info.ObjectBooks.TryGetValue(book.ID, out var bookId))
            {
                var b = Story.Books.FirstOrDefault(x => x.Id == bookId);
                if (b == null)
                {
                    return false;
                }
                // as the game's own books: the text goes to the observations log, a paragraph at a time
                if (LocalPlayer(executor))
                {
                    ReadBook(b, book);
                }
                executor.CooldownCycles += (int)Math.Round(20 / Math.Max(0.1, (double)executor.Speed));   // every copy: reading takes a moment
                return true;
            }

            if (TalkCommands.Contains(cmd) && first is Architect other && other != executor)
            {
                Talk(executor, other);
            }
            return false;
        }

        static bool LocalPlayer(Architect a) => !Multiplayer.Active || MultiplayerGame.IsMine(a);

        static void Talk(Architect actor, Architect other)
        {
            string bid = BlueprintId(other);
            if (bid != null && !Info.Talked.Contains(bid))
            {
                Info.Talked.Add(bid);
            }
            RunHook(other, "talk", other, actor);
            // quests this person gives start now
            foreach (var q in Story.Quests.Where(q => q.Giver == bid && State(q.Id) == "inactive")) StartQuest(q, actor);
            if (Info.ArchitectDialogue.TryGetValue(other.ID, out var did) && LocalPlayer(actor) && other.IsAlive)
            {
                var d = Story.Dialogues.FirstOrDefault(x => x.Id == did);
                if (d != null)
                {
                    OpenDialogue(actor, other, d);
                }
            }
        }

        public static void OnEnterLocation(Location l)
        {
            if (!Active || l == null)
            {
                return;
            }
            var actor = Game1.MostRecentPartyTurnArchitect;
            RunHook(l, "enter", l, actor);
        }

        public static void OnEnterStructure(Architect a, Structure s)
        {
            if (!Active || s == null || W.GamePlayerAssociation?.ActiveParty?.Architects.Contains(a) != true)
            {
                return;
            }
            RunHook(s, "enter", s, a);
        }

        public static void OnDeath(Architect a)
        {
            if (!Active)
            {
                return;
            }
            RunHook(a, "death", a, a.TargetArchitect);
        }

        public static void Tick()
        {
            if (!Active || W.GamePlayerAssociation == null)
            {
                return;
            }
            EnsureState();
            var story = Story;
            foreach (var q in story.Quests)
            {
                string st = State(q.Id);
                if (st == "inactive" && string.IsNullOrEmpty(q.Giver))
                {
                    StartQuest(q, Game1.MostRecentPartyTurnArchitect);
                    st = "active";
                }
                if (st == "active")
                {
                    CheckQuest(q);
                }
            }
            if (W.Cycle % 10 == 0)
            {
                foreach (var kv in Info.Scripts.Where(kv => kv.Value.Any(s => s.Hook == "turn")).ToList())
                    if (W.EntityLedger.TryGetValue(kv.Key, out var e) && e is Architect a && a.IsAlive && a.Control == ControlMode.Scripted
                        && a.UnconsciousCycles == 0 && Game1.LoadedArchitects.Contains(a))
                    {
                        RunHook(a, "turn", a, a);
                    }
            }
        }

        // quests

        public static string State(string questId) => Info?.QuestStates != null && Info.QuestStates.TryGetValue(questId, out var s) ? s : "inactive";

        static bool _stepsHooked;

        static IEnumerable<Quests.QuestStep> ActiveModuleSteps() =>
            Info?.QuestSteps == null ? Enumerable.Empty<Quests.QuestStep>() : Info.QuestSteps.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Value).Where(s => s.State == "active");

        public static void StartQuest(RealmQuest q, Architect actor)
        {
            if (State(q.Id) != "inactive")
            {
                return;
            }
            Info.QuestStates[q.Id] = "active";
            EnsureState();
            // module objectives, and the realm's own kinds that have obstacles (the module of the same name places them;
            // the realm still decides when they're done)
            foreach (var o in q.Objectives.Where(o => Quests.RealmQuestBridge.IsModule(o.Kind) || (o.Obstacles.Count > 0 && Quests.QuestModules.Objective(o.Kind) != null)))
            {
                var st = Quests.RealmQuestBridge.Build(o, bp => Info.Entities.TryGetValue(bp, out int id) ? id : (int?)null);
                Info.QuestSteps[q.Id + "/" + o.Id] = st;
                Quests.QuestRuntime.BeginExternal(st);
            }
            Announce(Loc.S("realm_runtime.new_quest", ("name", q.Name), ("description", q.Description)), Color.Gold);
            foreach (var s in q.Scripts.Where(s => s.Hook == "start")) RunSource(s.Source, "start", false, actor);
        }

        static void CheckQuest(RealmQuest q)
        {
            var party = W.GamePlayerAssociation.ActiveParty.Architects.Where(a => a.IsAlive).ToList();
            bool all = true;
            foreach (var o in q.Objectives)
            {
                string key = q.Id + "/" + o.Id;
                if (Info.ObjectivesDone.Contains(key))
                {
                    continue;
                }
                bool done = o.Kind switch
                {
                    "kill" => Placed(o.Target) is Architect t && !t.IsAlive,
                    "reach" => Placed(o.Target) is Location l && party.Any(a => a.Location == l && a.Block != null),
                    "collect" => party.Any(a => a.Inventory.Count(i => i.Type == o.Target) >= Math.Max(1, o.Count)),
                    "talk" => Info.Talked.Contains(o.Target),
                    "flag" => Info.Flags.TryGetValue(o.Target, out var f) && FlagValue(f).Truthy,
                    _ => ModuleDone(q, o, key),
                };
                if (State(q.Id) == "failed")
                {
                    return;
                }
                if (done)
                {
                    Info.ObjectivesDone.Add(key);
                    if (!string.IsNullOrEmpty(o.Text))
                    {
                        Announce(Loc.S("realm_runtime.done", ("name", q.Name), ("value", o.Text)), Color.PaleGoldenrod);
                    }
                }
                else
                {
                    all = false;
                }
            }
            if (all)
            {
                CompleteQuest(q);
            }
        }

        static bool ModuleDone(RealmQuest q, RealmObjective o, string key)
        {
            if (!Info.QuestSteps.TryGetValue(key, out var st))
            {
                return false;
            }
            var m = Quests.QuestModules.Objective(st.Objective);
            if (m == null)
            {
                return false;
            }
            var c = Quests.StepCtx.For(null, st);
            var status = m.Check(c, out string why);
            if (status == Quests.StepStatus.Failed)
            {
                st.State = "failed";
                Info.QuestStates[q.Id] = "failed";
                Announce(Loc.S("realm_runtime.quest_failed", ("name", q.Name), ("why", why)), Color.IndianRed);
                return false;
            }
            if (status != Quests.StepStatus.Done)
            {
                return false;
            }
            st.State = "done";
            foreach (var ob in st.Obstacles) Quests.QuestModules.Obstacle(ob.Module)?.AfterDone(c, ob);
            return true;
        }

        public static void CompleteQuest(RealmQuest q)
        {
            if (State(q.Id) == "complete")
            {
                return;
            }
            Info.QuestStates[q.Id] = "complete";
            Announce(Loc.S("realm_runtime.quest_complete", ("name", q.Name)), Color.Gold);
            var party = W.GamePlayerAssociation.ActiveParty.Architects.Where(a => a.IsAlive).ToList();
            foreach (var a in party)
                foreach (var r in q.Rewards)
                    for (int i = 0; i < Math.Max(1, r.Count); i++) a.Inventory.Add(MakeItem(r.Type, r.Materials.FirstOrDefault()));
            foreach (var s in q.Scripts.Where(s => s.Hook == "complete")) RunSource(s.Source, "complete", false, party.FirstOrDefault());
        }

        static void Announce(LocString text, Color c)
        {
            var p = W.GamePlayerAssociation?.ActiveParty?.Architects.FirstOrDefault();
            if (p != null)
            {
                p.AnnounceToParty(text, c, new EntityList<Entity>());
            }
        }

        public static Entity Placed(string blueprintId) =>
            blueprintId != null && Info?.Entities != null && Info.Entities.TryGetValue(blueprintId, out int id) && W.EntityLedger.TryGetValue(id, out var e) ? e : null;

        static string BlueprintId(Entity e) => Info.Entities.FirstOrDefault(kv => kv.Value == e.ID).Key;

        static Object MakeItem(string type, string material)
        {
            Material m = null;
            if (!string.IsNullOrEmpty(material))
            {
                W.Materials.TryGetValue(material, out m);
            }
            m ??= RealmValidator.ClothingTypes.Contains(type) ? W.Cloths[0] : W.Metals.OrderBy(x => x.Toughness).First();
            return new Object(null, type, new EntityList<Material> { m }, null);
        }

        // flags

        static string FlagText(LumenValue v) => v.Type switch
        {
            LumenType.Int => "i:" + v.Num,
            LumenType.Bool => "b:" + v.Num,
            LumenType.Str => "s:" + v.Str,
            LumenType.Entity => "e:" + v.Num,
            _ => "n:",
        };
        static LumenValue FlagValue(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length < 2)
            {
                return LumenValue.Null;
            }
            string body = s.Substring(2);
            return s[0] switch
            {
                'i' => LumenValue.Int(long.TryParse(body, out var n) ? n : 0),
                'b' => LumenValue.Bool(body == "1"),
                's' => LumenValue.String(body),
                'e' => LumenValue.Entity(long.TryParse(body, out var e) ? e : 0),
                _ => LumenValue.Null,
            };
        }

        // the game host

        sealed class GameHost : ILumenHost
        {
            readonly bool _readOnly;
            public GameHost(bool readOnly) { _readOnly = readOnly; }

            public int Random(int lo, int hi) => _readOnly ? lo : W.rnd.Next(lo, hi + 1);

            static Architect A(LumenValue v) => v.Type == LumenType.Entity && W.EntityLedger.TryGetValue((int)v.Num, out var e) ? e as Architect : null;
            static Entity Ent(LumenValue v) => v.Type == LumenType.Entity && W.EntityLedger.TryGetValue((int)v.Num, out var e) ? e : null;
            static int N(LumenValue v) => (int)Math.Clamp(v.Type == LumenType.Int || v.Type == LumenType.Bool ? v.Num : 0, -100000, 100000);
            static string S(LumenValue v) => v.ToString();

            public LumenValue Call(string name, LumenValue[] a)
            {
                // create / read / update / delete for anything in the realm (Script/LuminousWorld.cs)
                if (LuminousWorld.Call(name, a, spec => { var parts = spec.Split('|'); return MakeItem(parts[0], parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null); }) is LumenValue crud)
                {
                    return crud;
                }
                switch (name)
                {
                    case "entity": return LumenValue.Entity(Placed(S(a[0]))?.ID ?? 0);
                    case "name": return LumenValue.String(Ent(a[0])?.Name ?? "");
                    case "energy": return LumenValue.Int((long)(A(a[0])?.Energy ?? 0));
                    case "maxenergy": return LumenValue.Int((long)(A(a[0])?.MaxEnergy ?? 0));
                    case "level": return LumenValue.Int(A(a[0])?.Level ?? 0);
                    case "alive": return LumenValue.Bool(A(a[0])?.IsAlive ?? false);
                    case "conscious": { var x = A(a[0]); return LumenValue.Bool(x != null && x.IsAlive && x.UnconsciousCycles == 0); }
                    case "inparty": return LumenValue.Bool(A(a[0]) is Architect p && W.GamePlayerAssociation.ActiveParty.Architects.Contains(p));
                    case "has": return LumenValue.Bool(A(a[0])?.Inventory.Any(i => i.Type == S(a[1])) ?? false);
                    case "count": return LumenValue.Int(A(a[0])?.Inventory.Count(i => i.Type == S(a[1])) ?? 0);
                    case "flag": return Info.Flags.TryGetValue(S(a[0]), out var f) ? FlagValue(f) : LumenValue.Null;
                    case "quest": return LumenValue.String(State(S(a[0])));
                    case "location": { var x = Ent(a[0]); var l = (x as Architect)?.Location; return LumenValue.String(l == null ? "" : BlueprintId(l) ?? ""); }
                }
                if (_readOnly)
                {
                    return LumenValue.Null;
                }
                switch (name)
                {
                    case "say": Announce(S(a[0]), Color.LightSkyBlue); return LumenValue.Null;
                    case "setflag":
                        if (Info.Flags.Count < 500 || Info.Flags.ContainsKey(S(a[0])))
                        {
                            Info.Flags[S(a[0])] = FlagText(a[1]);
                        }
                        return LumenValue.Null;
                    case "heal":
                        {
                            var x = A(a[0]);
                            if (x != null && x.IsAlive)
                            {
                                x.Energy = Math.Min(x.MaxEnergy, x.Energy + Math.Max(0, N(a[1])));
                            }
                            return LumenValue.Null;
                        }
                    case "hurt":
                        {
                            var x = A(a[0]);
                            if (x != null && x.IsAlive)
                            {
                                x.Energy -= Math.Max(0, N(a[1]));
                            }
                            return LumenValue.Null;
                        }
                    case "bleed":
                        {
                            var x = A(a[0]);
                            if (x != null)
                            {
                                x.Bleeding += Math.Max(0, N(a[1]));
                            }
                            return LumenValue.Null;
                        }
                    case "pain":
                        {
                            var x = A(a[0]);
                            if (x != null)
                            {
                                x.Pain += Math.Max(0, N(a[1]));
                            }
                            return LumenValue.Null;
                        }
                    case "knockout":
                        {
                            var x = A(a[0]);
                            if (x != null && x.IsAlive)
                            {
                                x.UnconsciousCycles = Math.Max(x.UnconsciousCycles, Math.Clamp(N(a[1]), 0, 5000));
                            }
                            return LumenValue.Null;
                        }
                    case "hold":
                        {
                            var x = A(a[0]);
                            if (x != null && x.IsAlive)
                            {
                                x.HoldCycles = Math.Max(x.HoldCycles, Math.Clamp(N(a[1]), 0, 5000));
                            }
                            return LumenValue.Null;
                        }
                    case "give":
                    {
                        var x = A(a[0]); string type = S(a[1]);
                        if (x == null || !RealmValidator.KnownObjectTypes.Contains(type))
                        {
                            return LumenValue.Null;
                        }
                        var item = MakeItem(type, a.Length > 2 ? S(a[2]) : null);
                        x.Inventory.Add(item);
                        return LumenValue.Entity(item.ID);
                    }
                    case "take":
                    {
                        var x = A(a[0]); var item = x?.Inventory.FirstOrDefault(i => i.Type == S(a[1]));
                        if (item == null)
                        {
                            return LumenValue.False;
                        }
                        x.Inventory.Remove(item);
                        return LumenValue.True;
                    }
                    case "attack":
                    {
                        var x = A(a[0]); var t = A(a[1]);
                        if (x != null && t != null && x != t && x.IsAlive && t.IsAlive)
                        {
                            x.TargetArchitect = t;
                            x.CombatCycles = Math.Max(x.CombatCycles, 5);
                        }
                        return LumenValue.Null;
                    }
                    case "hostile":
                        {
                            var x = A(a[0]);
                            if (x != null && !x.OppositionTags.Contains("alllife"))
                            {
                                x.OppositionTags.Add("alllife");
                            }
                            return LumenValue.Null;
                        }
                    case "calm":
                        {
                            var x = A(a[0]);
                            if (x != null)
                            {
                                x.OppositionTags.Remove("alllife");
                                x.TargetArchitect = null;
                                x.CombatCycles = 0;
                            }
                            return LumenValue.Null;
                        }
                    case "learnspell":
                    {
                        var x = A(a[0]); var sp = W.AllSpells.FirstOrDefault(s => s.Metadata == S(a[1]));
                        if (x != null && sp != null && !x.SpellsKnown.Contains(sp))
                        {
                            x.SpellsKnown.Add(sp);
                        }
                        return LumenValue.Null;
                    }
                    case "startquest":
                        {
                            var q = Story.Quests.FirstOrDefault(q => q.Id == S(a[0]));
                            if (q != null)
                            {
                                StartQuest(q, Game1.MostRecentPartyTurnArchitect);
                            }
                            return LumenValue.Null;
                        }
                    case "completequest":
                        {
                            var q = Story.Quests.FirstOrDefault(q => q.Id == S(a[0]));
                            if (q != null)
                            {
                                CompleteQuest(q);
                            }
                            return LumenValue.Null;
                        }
                    case "dialogue":
                        {
                            var x = A(a[0]);
                            if (x != null)
                            {
                                Info.ArchitectDialogue[x.ID] = S(a[1]);
                            }
                            return LumenValue.Null;
                        }
                    case "cutscene": PlayCutscene(S(a[0])); return LumenValue.Null;
                }
                return LumenValue.Null;
            }
        }

        // the conversation / book window (local UI)

        sealed class Window
        {
            public int Actor, Speaker;
            public string Dialogue, Node;
            public RealmBook Book;
            public List<(int index, string text)> Choices = new();
        }
        static Window _win;
        public static bool WindowOpen => _win != null;

        static void OpenDialogue(Architect actor, Architect speaker, RealmDialogue d)
        {
            _win = new Window { Actor = actor.ID, Speaker = speaker.ID, Dialogue = d.Id, Node = d.Start };
            RefreshChoices();
        }

        public static List<string> BookLines(RealmBook b, Object item)
        {
            var lines = new List<string> { Loc.En("realm_runtime.you_read", ("T", (string.IsNullOrWhiteSpace(b.Title) ? item?.ReferredToNames.FirstOrDefault() ?? Loc.En("realm_runtime.the_book") : b.Title))) };
            foreach (var para in (b.Text ?? "").Replace("\r", "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries))
                if (para.Trim().Length > 0)
                {
                    lines.Add(para.Trim().Replace("\n", " "));
                }
            return lines;
        }

        public static List<string> LastRead;

        static void ReadBook(RealmBook b, Object item)
        {
            LastRead = BookLines(b, item);
            bool first = true;
            foreach (var line in LastRead)
            {
                CommandProcessor.MakeObservation(line, first ? Color.Honeydew : Color.Wheat, new EntityList<Entity> { item });
                first = false;
            }
        }

        static RealmDialogueNode CurrentNode()
        {
            var d = Story.Dialogues.FirstOrDefault(x => x.Id == _win.Dialogue);
            return d?.Nodes.FirstOrDefault(n => n.Id == _win.Node);
        }

        static void RefreshChoices()
        {
            var node = CurrentNode();
            _win.Choices.Clear();
            if (node == null)
            {
                _win = null;
                return;
            }
            for (int i = 0; i < node.Choices.Count; i++)
            {
                var c = node.Choices[i];
                bool ok = true;
                if (!string.IsNullOrWhiteSpace(c.Condition))
                {
                    try
                    {
                        var p = Compile(c.Condition, "condition", expression: true);
                        var r = LumenVm.Run(p, new GameHost(readOnly: true), LumenBudget.Default, E(W.EntityLedger.GetValueOrDefault(_win.Speaker)), E(W.EntityLedger.GetValueOrDefault(_win.Actor)));
                        ok = r.Ok && r.Value.Truthy;
                    }
                    catch (LumenError) { ok = false; }
                }
                if (ok)
                {
                    _win.Choices.Add((i, c.Text));
                }
            }
        }

        public static void ApplyChoice(int actorId, int speakerId, string dialogueId, string nodeId, int choice)
        {
            if (!Active)
            {
                return;
            }
            EnsureState();
            var d = Story.Dialogues.FirstOrDefault(x => x.Id == dialogueId);
            var node = d?.Nodes.FirstOrDefault(n => n.Id == nodeId);
            if (node == null || choice < 0 || choice >= node.Choices.Count)
            {
                return;
            }
            var c = node.Choices[choice];
            var actor = W.EntityLedger.GetValueOrDefault(actorId);
            var speaker = W.EntityLedger.GetValueOrDefault(speakerId);
            if (!string.IsNullOrWhiteSpace(c.Effect))
            {
                RunSource(c.Effect, "choice", false, speaker, actor);
            }
            // this player's window moves on
            if (_win != null && _win.Actor == actorId && _win.Dialogue == dialogueId && _win.Node == nodeId)
            {
                if (string.IsNullOrEmpty(c.Next))
                {
                    _win = null;
                }
                else
                {
                    _win.Node = c.Next;
                    RefreshChoices();
                }
            }
        }

        static Rectangle Panel => new(560, 760, 1440, 560);
        static Rectangle ChoiceRect(int i) => new(Panel.X + 40, Panel.Y + 250 + i * 64, Panel.Width - 80, 56);
        static Rectangle CloseRect => new(Panel.Right - 260, Panel.Bottom - 80, 220, 56);

        public static void PlayCutscene(string id)
        {
            var story = Story;
            var c = story.Cutscenes.FirstOrDefault(x => x.Id == id);
            if (c == null || Lightrealm.Realms.Creator.RealmCreator.R != null && Game1.GameState == Lightrealm.Realms.Creator.RealmCreator.Edit)
            {
                return;
            }
            CutscenePlayer.Play(c, t => story.CutsceneTextures.FirstOrDefault(x => x.Id == t), s => story.Sounds.FirstOrDefault(x => x.Id == s));
        }

        public static bool UpdateWindow(Game1 game)
        {
            if (CutscenePlayer.Update(game))
            {
                return true; // a cutscene takes the screen
            }
            if (_win == null)
            {
                return false;
            }
            if (!Active || Game1.GameState != "partyturn" && Game1.GameState != "otherturn")
            {
                if (!Active)
                {
                    _win = null;
                }
                return false;
            }
            if (ScreenKit.Key(Keys.Escape) || ScreenKit.Pressed(CloseRect))
            {
                _win = null;
                ScreenKit.Consume(game);
                return true;
            }
            if (_win.Book == null)
            {
                for (int i = 0; i < _win.Choices.Count; i++)
                    if (ScreenKit.Pressed(ChoiceRect(i)) || ScreenKit.Key(Keys.D1 + i))
                    {
                        int choice = _win.Choices[i].index;
                        if (Multiplayer.Active)
                        {
                            MultiplayerGame.Submit("rwchoice", _win.Actor, Game1.GameState, new { Speaker = _win.Speaker, Dialogue = _win.Dialogue, Node = _win.Node, Choice = choice });
                        }
                        else
                        {
                            ApplyChoice(_win.Actor, _win.Speaker, _win.Dialogue, _win.Node, choice);
                        }
                        break;
                    }
            }
            ScreenKit.Consume(game);
            return true;
        }

        public static void DrawWindow(SpriteBatch sb)
        {
            if (CutscenePlayer.Playing)
            {
                CutscenePlayer.Draw(sb);
                return;
            }
            if (_win == null || !Active)
            {
                return;
            }
            if (Game1.GameState != "partyturn" && Game1.GameState != "otherturn")
            {
                return;
            }
            var p = Panel;
            if (_win.Book != null)
            {
                UITheme.Panel(sb, p, _win.Book.Title, true, ScreenKit.RealmwalkerColor);
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, _win.Book.Text, new Rectangle(p.X + 40, p.Y + 80, p.Width - 80, p.Height - 180), UITheme.Text);
                ScreenKit.Button(sb, CloseRect, "Close");
                return;
            }
            var node = CurrentNode();
            if (node == null)
            {
                _win = null;
                return;
            }
            var speaker = W.EntityLedger.GetValueOrDefault(_win.Speaker);
            UITheme.Panel(sb, p, speaker?.Name ?? "", true, ScreenKit.RealmwalkerColor);
            ScreenKit.Wrapped(sb, Game1.Shibafont, node.Text, new Rectangle(p.X + 40, p.Y + 80, p.Width - 80, 160), UITheme.Text);
            for (int i = 0; i < _win.Choices.Count && i < 4; i++)
                ScreenKit.Button(sb, ChoiceRect(i), $"{i + 1}.  {_win.Choices[i].text}");
            ScreenKit.Button(sb, CloseRect, _win.Choices.Count == 0 ? Loc.En("command_processor.goodbye") : "Leave");
        }

        public static string WindowState => _win == null ? null : _win.Book != null ? Loc.En("realm_runtime.book") + _win.Book.Title : $"{_win.Dialogue}:{_win.Node}";
        public static void CloseWindow() => _win = null;
        // Test hook: choose the i-th offered choice as a click would
        public static bool TestChoose(int offered)
        {
            if (_win == null || _win.Book != null || offered >= _win.Choices.Count)
            {
                return false;
            }
            int choice = _win.Choices[offered].index;
            if (Multiplayer.Active)
            {
                MultiplayerGame.Submit("rwchoice", _win.Actor, Game1.GameState, new { Speaker = _win.Speaker, Dialogue = _win.Dialogue, Node = _win.Node, Choice = choice });
            }
            else
            {
                ApplyChoice(_win.Actor, _win.Speaker, _win.Dialogue, _win.Node, choice);
            }
            return true;
        }
    }
}
