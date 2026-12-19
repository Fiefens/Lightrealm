using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Lightrealm.Realms.Script;

namespace Lightrealm.Realms
{
    public static partial class RealmValidator
    {
        public static readonly HashSet<string> ClothingTypes = new()
        {
            "robe", "cape", "hood", "kilt", "large hat", "small hat", "pants", "shorts", "skirt", "leggings", "longsleeve shirt",
            "shortsleeve shirt", "uppershirt", "undergarment", "brassiere", "straps", "wraps", "left boot", "right boot",
            "left shoe", "right shoe", "left glove", "right glove", "left gauntlet", "right gauntlet", "left wristwrap",
            "right wristwrap", "chestplate", "helmet", "amulet", "flair",
        };

        public static readonly HashSet<string> KnownMaterials = new()
        {
            "cotton", "enchromalite", "fleece", "hemp", "jute", "leather", "linen", "papyrus", "parchment", "silk", "wool",
            "basalt", "clay", "diorite", "gneiss", "granite", "isodust", "marble", "mudstone", "salt", "sandstone", "slate", "soapstone", "vitalium",
            "archaeon", "glass",
            "ash", "birch", "cedar", "fir", "hickory", "maple", "oak", "palm", "spruce", "walnut",
            "brass", "bronze", "chromium", "copper", "darkstone", "gold", "illuminite", "iron", "lead", "nickel", "palladium", "platinum", "prismite",
            "shadesteel", "silver", "steel", "tarnished", "tin", "titanium", "tungsten", "zinc",
            "amethyst", "aquamarine", "diamond", "emerald", Loc.En("world.lapis_lazuli"), "opal", "peridot", "ruby", "sapphire", "tanzanite", "topaz", "turquoise",
        };

        public static readonly string[] ReservedWords = { "fiefens", "fefene", "revenantentertainment", Loc.En("realm_validator_deep.revenant_entertainment"), "admin", "moderator", "staff", "official" };

        public static readonly string[] FlagWords = { "nsfw", "porn", "nazi", "gore" };

        static readonly Regex LinkLike = new(@"(https?://|www\.|\b[a-z0-9-]+\.(com|net|org|gg|io|ru|xyz)\b|@[a-z0-9-]+\.[a-z]{2,}|discord\.gg)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static Func<char, bool> CanDraw;

        static void Deep(RealmBlueprint r, RealmReport rep, Func<string, string, string, string> idCheck)
        {
            var archIds = new HashSet<string>(); var locIds = new HashSet<string>(r.Locations.Select(l => l.Id));
            var allIds = new List<string>();
            var archs = new List<(RealmArchitect a, RealmLocation l, RealmStructure s, RealmRoom room)>();
            var objs = new List<(RealmObject o, string where)>();
            foreach (var l in r.Locations)
                foreach (var d in l.Districts ?? new())
                {
                    foreach (var a in d.Architects ?? new()) { archs.Add((a, l, null, null)); foreach (var o in a.Inventory ?? new()) objs.Add((o, $"architect {a.Id}")); }
                    foreach (var o in d.Objects ?? new()) objs.Add((o, $"district {d.Id}"));
                    foreach (var s in d.Structures ?? new())
                        foreach (var room in s.Rooms ?? new())
                        {
                            foreach (var a in room.Architects ?? new()) { archs.Add((a, l, s, room)); foreach (var o in a.Inventory ?? new()) objs.Add((o, $"architect {a.Id}")); }
                            foreach (var o in room.Objects ?? new()) objs.Add((o, $"room {room.Id}"));
                        }
                }
            foreach (var x in archs) archIds.Add(x.a.Id);
            allIds.AddRange(archIds); allIds.AddRange(locIds); allIds.AddRange(objs.Select(o => o.o.Id));
            foreach (var l in r.Locations) foreach (var d in l.Districts ?? new()) { allIds.Add(d.Id); foreach (var s in d.Structures ?? new()) { allIds.Add(s.Id); allIds.AddRange((s.Rooms ?? new()).Select(x => x.Id)); } }

            // custom races and materials
            var raceIds = new HashSet<string>();
            foreach (var cr in r.Races ?? new())
            {
                idCheck(cr.Id, $"race {cr.Id}", null);
                raceIds.Add(cr.Id ?? "");
                if (!KnownRaces.Contains(cr.Base ?? ""))
                {
                    rep.Add(Severity.Error, "race", $"race {cr.Id}", Loc.En("realm_validator_deep.base_race_doesn_t_exist", ("base", cr.Base)));
                }
                if (PlayerRaces.Contains(cr.Id ?? "") || KnownRaces.Contains(cr.Id ?? ""))
                {
                    rep.Add(Severity.Error, "race", $"race {cr.Id}", Loc.En("realm_validator_deep.a_custom_race_can_t_reuse"));
                }
                TexRef(r, rep, cr.Texture, $"race {cr.Id}", TextureKind.Race);
            }
            foreach (var m in r.Materials ?? new())
            {
                idCheck(m.Id, $"material {m.Id}", null);
                if (string.IsNullOrWhiteSpace(m.Base))
                {
                    rep.Add(Severity.Error, "material", $"material {m.Id}", Loc.En("realm_validator_deep.a_material_needs_a_base_material"));
                }
                if (m.Toughness is < 0 or > 20)
                {
                    rep.Add(Severity.Error, "material", $"material {m.Id}", Loc.En("realm_validator_deep.toughness_must_be_0_20"));
                }
            }
            // materials: built-in names, or the realm's own (by ID or name)
            var mats = new HashSet<string>(KnownMaterials);
            foreach (var m in r.Materials ?? new()) { mats.Add(m.Id ?? ""); mats.Add(m.Name ?? ""); }
            void Mat(string name, string where)
            {
                if (!string.IsNullOrEmpty(name) && !mats.Contains(name))
                {
                    rep.Add(Severity.Error, "material", where, Loc.En("realm_validator_deep.unknown_material", ("name", name)));
                }
            }
            foreach (var m in r.Materials ?? new())
            {
                if (!KnownMaterials.Contains(m.Base ?? ""))
                {
                    rep.Add(Severity.Error, "material", $"material {m.Id}", Loc.En("realm_validator_deep.base_material_doesn_t_exist", ("base", m.Base)));
                }
            }
            foreach (var (o, where) in objs) foreach (var m in o.Materials ?? new()) Mat(m, $"object {o.Id}");
            foreach (var l in r.Locations)
                foreach (var d in l.Districts ?? new())
                    foreach (var s in d.Structures ?? new())
                    {
                        Mat(s.Material, $"structure {s.Id}");
                        foreach (var room in s.Rooms ?? new()) foreach (var door in room.Doors ?? new()) Mat(door.Material, $"room {room.Id}");
                    }
            foreach (var q in r.Quests ?? new()) foreach (var rw in q.Rewards ?? new()) foreach (var m in rw.Materials ?? new()) Mat(m, $"quest {q.Id}");
            foreach (var c in r.Civilizations ?? new())
                foreach (var at in c.Attire ?? new())
                    if (!ClothingTypes.Contains(at.Type ?? ""))
                    {
                        rep.Add(Severity.Error, "attire", $"civilization {c.Id}", Loc.En("realm_validator_deep.is_not_clothing", ("type", at.Type)));
                    }

            // factions and groups
            foreach (var f in r.Factions ?? new())
            {
                idCheck(f.Id, $"faction {f.Id}", null);
                if (!string.IsNullOrEmpty(f.Civilization) && !(r.Civilizations ?? new()).Any(c => c.Id == f.Civilization))
                {
                    rep.Add(Severity.Error, "missing-ref", $"faction {f.Id}", Loc.En("realm_validator.civilization_does_not_exist", ("civilization", f.Civilization)));
                }
                if ((f.Members?.Count ?? 0) == 0)
                {
                    rep.Add(Severity.Warning, "faction", $"faction {f.Id}", Loc.En("realm_validator_deep.a_faction_with_no_members_isn"));
                }
                foreach (var m in f.Members ?? new())
                {
                    if (!archIds.Contains(m))
                    {
                        rep.Add(Severity.Error, "missing-ref", $"faction {f.Id}", Loc.En("realm_validator_deep.member_is_not_an_architect", ("m", m)));
                    }
                }
            }
            foreach (var g in r.Groups ?? new())
            {
                idCheck(g.Id, $"group {g.Id}", null);
                foreach (var m in g.Members ?? new())
                {
                    if (!archIds.Contains(m))
                    {
                        rep.Add(Severity.Error, "missing-ref", $"group {g.Id}", Loc.En("realm_validator_deep.member_is_not_an_architect", ("m", m)));
                    }
                }
            }

            // books and dialogue references
            var books = new HashSet<string>();
            foreach (var b in r.Books ?? new())
            {
                idCheck(b.Id, $"book {b.Id}", null);
                books.Add(b.Id ?? "");
                if (string.IsNullOrWhiteSpace(b.Text))
                {
                    rep.Add(Severity.Warning, "book", $"book {b.Id}", Loc.En("realm_validator_deep.empty_book"));
                }
            }
            foreach (var (o, where) in objs)
                if (!string.IsNullOrEmpty(o.Book) && !books.Contains(o.Book))
                {
                    rep.Add(Severity.Error, "missing-ref", $"object {o.Id}", Loc.En("realm_validator_deep.book_does_not_exist", ("book", o.Book)));
                }
            var dialogues = new HashSet<string>((r.Dialogues ?? new()).Select(d => d.Id ?? ""));
            foreach (var x in archs)
                if (!string.IsNullOrEmpty(x.a.Dialogue) && !dialogues.Contains(x.a.Dialogue))
                {
                    rep.Add(Severity.Error, "missing-ref", $"architect {x.a.Id}", Loc.En("realm_validator_deep.dialogue_does_not_exist", ("dialogue", x.a.Dialogue)));
                }

            // scripts (all of them, with what sets which flags)
            var flagsSet = new HashSet<string>();
            void Script(string src, string hook, string where, bool expression = false)
            {
                if (string.IsNullOrWhiteSpace(src))
                {
                    return;
                }
                foreach (var p in LumenCheck.Check(src, hook, expression, allIds)) rep.Add(Severity.Error, "script", where, p);
                try
                {
                    var prog = expression ? LumenCompiler.CompileExpression(src, LumenCheck.ContextFor(hook)) : LumenCompiler.Compile(src, LumenCheck.ContextFor(hook));
                    foreach (var f in prog.FlagsSet) flagsSet.Add(f);
                }
                catch (LumenError) { }
            }
            void Scripts(List<RealmScript> list, string where, params string[] hooks)
            {
                foreach (var s in list ?? new())
                {
                    if (!hooks.Contains(s.Hook))
                    {
                        rep.Add(Severity.Error, "script-hook", where, Loc.En("realm_validator_deep.isn_t_a_hook_here_use", ("hook", s.Hook), ("T", string.Join(", ", hooks))));
                    }
                    Script(s.Source, s.Hook, $"{where} ({s.Hook} script)");
                }
            }
            foreach (var l in r.Locations)
            {
                Scripts(l.Scripts, $"location {l.Id}", "enter");
                foreach (var d in l.Districts ?? new()) foreach (var s in d.Structures ?? new()) Scripts(s.Scripts, $"structure {s.Id}", "enter");
            }
            foreach (var x in archs)
            {
                Scripts(x.a.Scripts, $"architect {x.a.Id}", "talk", "turn", "death");
                if ((x.a.Scripts ?? new()).Any(s => s.Hook == "turn") && x.a.Control != ControlMode.Scripted)
                {
                    rep.Add(Severity.Warning, "script", $"architect {x.a.Id}", Loc.En("realm_validator_deep.has_a_turn_script_but_isn"));
                }
            }
            foreach (var (o, where) in objs) Scripts(o.Scripts, $"object {o.Id}", "use", "throw");
            foreach (var d in r.Dialogues ?? new())
                foreach (var n in d.Nodes ?? new())
                    foreach (var c in n.Choices ?? new())
                    {
                        Script(c.Condition, "condition", Loc.En("realm_validator_deep.dialogue_node_condition", ("id", d.Id), ("idB", n.Id)), expression: true);
                        Script(c.Effect, "choice", Loc.En("realm_validator_deep.dialogue_node_effect", ("id", d.Id), ("idB", n.Id)));
                    }
            foreach (var q in r.Quests ?? new()) Scripts(q.Scripts, $"quest {q.Id}", "start", "complete");

            // conversations: every node reachable, no endless loops
            foreach (var d in r.Dialogues ?? new())
            {
                idCheck(d.Id, $"dialogue {d.Id}", null);
                var nodes = (d.Nodes ?? new()).GroupBy(n => n.Id ?? "").ToDictionary(g => g.Key, g => g.First());
                if ((d.Nodes ?? new()).Count != nodes.Count)
                {
                    rep.Add(Severity.Error, "duplicate-id", $"dialogue {d.Id}", Loc.En("realm_validator_deep.two_nodes_share_an_id"));
                }
                if (!nodes.ContainsKey(d.Start ?? ""))
                {
                    rep.Add(Severity.Error, "dialogue", $"dialogue {d.Id}", Loc.En("realm_validator_deep.start_node_does_not_exist", ("start", d.Start)));
                    continue;
                }
                foreach (var n in nodes.Values)
                    foreach (var c in n.Choices ?? new())
                        if (!string.IsNullOrEmpty(c.Next) && !nodes.ContainsKey(c.Next))
                        {
                            rep.Add(Severity.Error, "missing-ref", Loc.En("realm_validator_deep.dialogue_node", ("id", d.Id), ("idB", n.Id)), Loc.En("realm_validator_deep.choice_leads_to_which_is_not", ("next", c.Next)));
                        }
                var seen = new HashSet<string> { d.Start }; var todo = new Queue<string>(seen);
                while (todo.Count > 0)
                    foreach (var c in nodes[todo.Dequeue()].Choices ?? new())
                        if (!string.IsNullOrEmpty(c.Next) && nodes.ContainsKey(c.Next) && seen.Add(c.Next))
                        {
                            todo.Enqueue(c.Next);
                        }
                foreach (var n in nodes.Keys.Where(k => !seen.Contains(k))) rep.Add(Severity.Warning, "dialogue-unreachable", $"dialogue {d.Id}", Loc.En("realm_validator_deep.node_can_never_be_reached", ("n", n)));
                // nodes that can end the conversation, then everything that can reach one of them
                var canEnd = new HashSet<string>(nodes.Values.Where(n => (n.Choices ?? new()).Count == 0 || n.Choices.Any(c => string.IsNullOrEmpty(c.Next))).Select(n => n.Id));
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    foreach (var n in nodes.Values)
                    {
                        if (!canEnd.Contains(n.Id) && n.Choices.Any(c => canEnd.Contains(c.Next ?? "")))
                        {
                            canEnd.Add(n.Id);
                            grew = true;
                        }
                    }
                }
                foreach (var n in seen.Where(k => !canEnd.Contains(k))) rep.Add(Severity.Warning, "dialogue-loop", $"dialogue {d.Id}", Loc.En("realm_validator_deep.from_node_the_conversation_can_never", ("n", n)));
            }

            // reachability from the gateway: the map, then rooms
            var reachable = ReachableLocations(r);
            if (reachable != null)
            {
                foreach (var l in r.Locations.Where(l => !reachable.Contains(l.Id)))
                    rep.Add(Severity.Warning, "unreachable", $"location {l.Id}", Loc.En("realm_validator_deep.the_party_can_t_get_here"));
            }
            foreach (var l in r.Locations)
                foreach (var d in l.Districts ?? new())
                    foreach (var s in d.Structures ?? new())
                    {
                        var rooms = s.Rooms ?? new();
                        if (rooms.Count == 0)
                        {
                            continue;
                        }
                        var links = rooms.ToDictionary(x => x.Id ?? "", _ => new HashSet<string>());
                        foreach (var room in rooms)
                        {
                            foreach (var door in room.Doors ?? new())
                                if (links.ContainsKey(door.To ?? ""))
                                {
                                    links[room.Id ?? ""].Add(door.To);
                                    links[door.To].Add(room.Id ?? "");
                                }
                        }
                        var got = new HashSet<string> { rooms[0].Id ?? "" }; var q = new Queue<string>(got);
                        while (q.Count > 0)
                        {
                            foreach (var n in links[q.Dequeue()])
                            {
                                if (got.Add(n))
                                {
                                    q.Enqueue(n);
                                }
                            }
                        }
                        foreach (var room in rooms.Where(x => !got.Contains(x.Id ?? "")))
                            rep.Add((room.Architects?.Count ?? 0) + (room.Objects?.Count ?? 0) > 0 ? Severity.Error : Severity.Warning, "unreachable", Loc.En("realm_validator.room_in", ("id", room.Id), ("idB", s.Id)), Loc.En("realm_validator_deep.no_door_leads_to_this_room"));
                    }

            // the boss: reachable
            foreach (var x in archs.Where(x => x.a.Boss))
                if (reachable != null && !reachable.Contains(x.l.Id))
                {
                    rep.Add(Severity.Warning, "boss", $"architect {x.a.Id}", Loc.En("realm_validator_deep.the_boss_can_t_be_reached"));
                }

            // quests: everything resolves and every objective can be done (no dead ends)
            foreach (var q in r.Quests ?? new())
            {
                string qw = $"quest {q.Id}";
                idCheck(q.Id, qw, null);
                if (!string.IsNullOrEmpty(q.Giver) && !archIds.Contains(q.Giver))
                {
                    rep.Add(Severity.Error, "missing-ref", qw, Loc.En("realm_validator_deep.giver_is_not_an_architect", ("giver", q.Giver)));
                }
                if ((q.Objectives?.Count ?? 0) == 0)
                {
                    rep.Add(Severity.Warning, "quest", qw, Loc.En("realm_validator_deep.a_quest_with_no_objectives_completes"));
                }
                var oids = new HashSet<string>();
                foreach (var o in q.Objectives ?? new())
                {
                    string ow = $"{qw} objective {o.Id}";
                    if (string.IsNullOrWhiteSpace(o.Id) || !oids.Add(o.Id))
                    {
                        rep.Add(Severity.Error, "id", ow, Loc.En("realm_validator_deep.objectives_need_ids_unique_within_the"));
                    }
                    switch (o.Kind)
                    {
                        case "kill":
                        {
                            var t = archs.FirstOrDefault(x => x.a.Id == o.Target);
                            if (t.a == null)
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.is_not_an_architect_so_it", ("target", o.Target)));
                            }
                            else if (reachable != null && !reachable.Contains(t.l.Id))
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.can_t_be_reached_from_the", ("target", o.Target)));
                            }
                            break;
                        }
                        case "talk":
                        {
                            var t = archs.FirstOrDefault(x => x.a.Id == o.Target);
                            if (t.a == null)
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.is_not_an_architect", ("target", o.Target)));
                            }
                            else if (t.a.Hostile || t.a.Boss)
                            {
                                rep.Add(Severity.Warning, "quest", ow, Loc.En("realm_validator_deep.is_hostile_talking_to_them_may", ("target", o.Target)));
                            }
                            break;
                        }
                        case "reach":
                            if (!locIds.Contains(o.Target ?? ""))
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.is_not_a_location", ("target", o.Target)));
                            }
                            else if (reachable != null && !reachable.Contains(o.Target))
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.can_t_be_reached_from_the", ("target", o.Target)));
                            }
                            break;
                        case "collect":
                        {
                            if (!KnownObjectTypes.Contains(o.Target ?? ""))
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.is_not_an_object_type", ("target", o.Target)));
                                break;
                            }
                            int available = objs.Where(x => x.o.Type == o.Target).Sum(x => Math.Max(1, x.o.Count));
                            bool scripted = r.Locations.Any(_ => true) && AnyScriptGives(r, o.Target);
                            if (available < Math.Max(1, o.Count) && !scripted)
                            {
                                rep.Add(Severity.Error, "quest-dead-end", ow, Loc.En("realm_validator_deep.only_exist_in_the_realm_the", ("available", available), ("target", o.Target), ("max", Math.Max(1, o.Count))));
                            }
                            break;
                        }
                        case "flag":
                            // checked after every script has been read
                            break;
                        default:
#if SERVER
                            // (the quest modules are game code: the server leaves module objectives to the game's own check at upload)
                            break;
#else
                            if (Quests.RealmQuestBridge.IsModule(o.Kind))
                            {
                                // a shared quest module: its parameters and obstacles
                                var placedIds = new HashSet<string>(archIds.Concat(locIds).Concat(objs.Select(x => x.o.Id))
                                    .Concat(r.Locations.SelectMany(l => l.Districts ?? new()).SelectMany(d => d.Structures ?? new()).Select(s => s.Id)).Where(x => !string.IsNullOrEmpty(x)));
                                foreach (var why in Quests.RealmQuestBridge.Check(o, placedIds.Contains)) rep.Add(Severity.Error, "quest", ow, why);
                                break;
                            }
                            rep.Add(Severity.Error, "quest", ow, Loc.En("realm_validator_deep.unknown_objective_kind_kill_reach_collect", ("kind", o.Kind), ("T", string.Join(", ", Quests.QuestModules.Objectives.Keys))));
                            break;
#endif
                    }
                }
                foreach (var rw in q.Rewards ?? new())
                    if (!KnownObjectTypes.Contains(rw.Type ?? ""))
                    {
                        rep.Add(Severity.Error, "object-type", qw, Loc.En("realm_validator_deep.reward_is_not_an_object_type", ("type", rw.Type)));
                    }
            }
            foreach (var q in r.Quests ?? new())
                foreach (var o in (q.Objectives ?? new()).Where(o => o.Kind == "flag"))
                    if (!flagsSet.Contains(o.Target ?? ""))
                    {
                        rep.Add(Severity.Error, "quest-dead-end", Loc.En("realm_validator_deep.quest_objective", ("id", q.Id), ("idB", o.Id)), Loc.En("realm_validator_deep.no_script_ever_sets_the_flag", ("target", o.Target)));
                    }

            // content rules and reserved names (flagged for a moderator; never blocks play)
            foreach (var (where, text) in AllText(r))
            {
                if (string.IsNullOrEmpty(text))
                {
                    continue;
                }
                string lower = text.ToLowerInvariant();
                if (LinkLike.IsMatch(text))
                {
                    rep.Add(Severity.Flag, "content-link", where, Loc.En("realm_validator_deep.text_looks_like_a_link_or"));
                }
                foreach (var w in FlagWords.Where(w => Regex.IsMatch(lower, @"\b" + Regex.Escape(w) + @"\b"))) rep.Add(Severity.Flag, "content-word", where, Loc.En("realm_validator_deep.text_contains", ("w", w)));
                foreach (var w in ReservedWords.Where(w => lower.Replace(" ", "").Contains(w.Replace(" ", ""))))
                    rep.Add(where.StartsWith("realm") ? Severity.Error : Severity.Flag, "reserved-name", where, Loc.En("realm_validator_deep.is_a_reserved_name", ("w", w)));
                if (CanDraw != null && text.Any(ch => ch != '\n' && !CanDraw(ch)))
                {
                    rep.Add(Severity.Warning, "font", where, Loc.En("realm_validator_deep.text_has_characters_the_game_s"));
                }
            }
        }

        static bool AnyScriptGives(RealmBlueprint r, string type)
        {
            string needle = "\"" + type + "\"";
            bool Has(IEnumerable<RealmScript> s) => (s ?? Enumerable.Empty<RealmScript>()).Any(x => (x.Source ?? "").Contains("give(") && (x.Source ?? "").Contains(needle));
            return (r.Quests ?? new()).Any(q => Has(q.Scripts) || (q.Rewards ?? new()).Any(x => x.Type == type))
                || r.Locations.Any(l => Has(l.Scripts) || (l.Districts ?? new()).Any(d => (d.Architects ?? new()).Any(a => Has(a.Scripts)) || (d.Structures ?? new()).Any(s => Has(s.Scripts) || (s.Rooms ?? new()).Any(rm => (rm.Architects ?? new()).Any(a => Has(a.Scripts)) || (rm.Objects ?? new()).Any(o => Has(o.Scripts))))))
                || (r.Dialogues ?? new()).Any(d => (d.Nodes ?? new()).Any(n => (n.Choices ?? new()).Any(c => (c.Effect ?? "").Contains("give(") && (c.Effect ?? "").Contains(needle))));
        }

        static void TexRef(RealmBlueprint r, RealmReport rep, string id, string where, params TextureKind[] kinds)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }
            var t = (r.Textures ?? new()).FirstOrDefault(x => x.Id == id);
            if (t == null)
            {
                rep.Add(Severity.Error, "missing-texture", where, Loc.En("realm_validator.texture_does_not_exist", ("id", id)));
            }
            else if (!kinds.Contains(t.Kind))
            {
                rep.Add(Severity.Error, "texture-kind", where, Loc.En("realm_validator.texture_is_a_texture_expected", ("id", id), ("kind", t.Kind), ("T", string.Join(" or ", kinds))));
            }
        }

        public static HashSet<string> ReachableLocations(RealmBlueprint r)
        {
            var gate = r.Locations?.FirstOrDefault(l => l.Id == r.Gateway);
            if (gate == null || r.Map == null)
            {
                return null;
            }
            int w = r.Map.Width, h = r.Map.Length;
            if (w <= 0 || h <= 0 || w > 1024 || h > 1024)
            {
                return null;
            }
            var biome = new string[w * h];
            for (int i = 0; i < biome.Length; i++) biome[i] = r.Map.DefaultBiome;
            foreach (var t in r.Map.Biomes ?? new())
            {
                if (t.X >= 0 && t.Z >= 0 && t.X < w && t.Z < h)
                {
                    biome[t.X + t.Z * w] = t.Biome;
                }
            }
            var locAt = new Dictionary<int, string>();
            foreach (var l in r.Locations)
                if (l.X >= 0 && l.Z >= 0 && l.X < w && l.Z < h)
                {
                    locAt[l.X + l.Z * w] = l.Id;
                    if (!string.IsNullOrEmpty(l.Biome))
                    {
                        biome[l.X + l.Z * w] = l.Biome;
                    }
                }
            bool Land(int i) => locAt.ContainsKey(i) || !Impassable.Contains(biome[i] ?? "");
            var seen = new bool[w * h]; var q = new Queue<int>();
            int start = gate.X + gate.Z * w;
            if (start < 0 || start >= seen.Length)
            {
                return null;
            }
            seen[start] = true; q.Enqueue(start);
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, z = i / w;
                foreach (var (nx, nz) in HexNeighbours(x, z))
                {
                    if (nx < 0 || nz < 0 || nx >= w || nz >= h)
                    {
                        continue;
                    }
                    int n = nx + nz * w;
                    if (!seen[n] && Land(n))
                    {
                        seen[n] = true;
                        q.Enqueue(n);
                    }
                }
            }
            return new HashSet<string>(locAt.Where(kv => seen[kv.Key]).Select(kv => kv.Value));
        }

        public static IEnumerable<(string where, string text)> AllText(RealmBlueprint r)
        {
            yield return (Loc.En("realm_validator_deep.realm_name"), r.Name);
            yield return (Loc.En("realm_validator_deep.realm_description"), r.Description);
            foreach (var t in r.Tags ?? new()) yield return (Loc.En("realm_validator_deep.realm_tag"), t);
            foreach (var c in r.Civilizations ?? new()) { yield return ($"civilization {c.Id}", c.Name); yield return ($"civilization {c.Id}", c.Description); }
            foreach (var x in r.Races ?? new()) { yield return ($"race {x.Id}", x.Name); yield return ($"race {x.Id}", x.Description); }
            foreach (var x in r.Materials ?? new()) yield return ($"material {x.Id}", x.Name);
            foreach (var x in r.Factions ?? new()) { yield return ($"faction {x.Id}", x.Name); yield return ($"faction {x.Id}", x.Plan); }
            foreach (var x in r.Groups ?? new()) yield return ($"group {x.Id}", x.Name);
            foreach (var x in r.Books ?? new()) { yield return ($"book {x.Id}", x.Title); yield return ($"book {x.Id}", x.Text); }
            foreach (var q in r.Quests ?? new())
            {
                yield return ($"quest {q.Id}", q.Name); yield return ($"quest {q.Id}", q.Description);
                foreach (var o in q.Objectives ?? new()) yield return ($"quest {q.Id}", o.Text);
            }
            foreach (var d in r.Dialogues ?? new())
                foreach (var n in d.Nodes ?? new())
                {
                    yield return (Loc.En("realm_validator_deep.dialogue_node", ("id", d.Id), ("idB", n.Id)), n.Text);
                    foreach (var c in n.Choices ?? new()) yield return (Loc.En("realm_validator_deep.dialogue_node", ("id", d.Id), ("idB", n.Id)), c.Text);
                }
            foreach (var l in r.Locations ?? new())
            {
                yield return ($"location {l.Id}", l.Name);
                foreach (var d in l.Districts ?? new())
                {
                    yield return ($"district {d.Id}", d.Name);
                    foreach (var a in d.Architects ?? new()) yield return ($"architect {a.Id}", a.Name);
                    foreach (var o in d.Objects ?? new()) yield return ($"object {o.Id}", o.Name);
                    foreach (var s in d.Structures ?? new())
                    {
                        yield return ($"structure {s.Id}", s.Name);
                        foreach (var room in s.Rooms ?? new())
                        {
                            foreach (var a in room.Architects ?? new()) yield return ($"architect {a.Id}", a.Name);
                            foreach (var o in room.Objects ?? new()) yield return ($"object {o.Id}", o.Name);
                        }
                    }
                }
            }
        }
    }
}
