using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class StructureShots
    {
        static bool _started, _began, _setUp;
        static int _frames, _scene = -1, _waitFrames;
        static Location _dest;
        static bool _mapShot; static int _mapWait;
        static List<Structure> _original;

        static readonly (string name, (string type, int variant, string color)[] items)[] Scenes =
        {
            ("town", new[] { ("house", 1, "gray"), ("big house", 1, "gray"), ("tavern", 2, "brown"), ("market", 1, "brown"), ("shrine", 1, "white"), ("forge", 1, "gray") }),
            ("town_red", new[] { ("house", 2, "red"), ("house", 3, "maroon"), ("tavern", 1, "red"), ("library", 1, "coral"), ("watchtower", 1, "red"), ("market", 3, "orange") }),
            ("lairs", new[] { ("keep", 1, "red"), ("tower", 1, "gray"), ("fortress", 1, "purple"), ("monument", 1, "gray"), ("stronghold", 1, "maroon"), ("fort", 1, "blue") }),
            ("special", new[] { ("sanctum", 1, "white"), ("spire", 1, "purple"), ("commune", 1, "gray"), ("hoard", 1, "brown"), ("ship", 1, "brown"), ("dock", 1, "brown") }),
            ("capital", new[] { ("archway", 1, "white"), ("hallway", 1, "gray"), ("toroid", 1, "lightblue"), ("pyramid", 1, "yellow"), ("towers", 1, "gray"), ("outpost", 1, "green") }),
            ("constructs", new[] { ("core", 1, "white"), ("corephotonexus", 1, "white"), ("scaffold", 1, "cyan"), ("heart", 1, "black"), ("scum", 1, "black"), ("scum", 2, "magenta") }),
            ("prism", new[] { ("prism", 1, "gray"), ("monument", 1, "gray"), ("prism", 1, "white"), ("prism", 1, "brown"), ("prism", 1, "black"), ("prism", 1, "purple") }),
            ("rest", new[] { ("bastion", 1, "gray"), ("market", 2, "brown"), ("scum", 3, "black"), ("shrine", 2, "white"), ("tavern", 3, "brown"), ("house", 1, "gray") }),
        };

        static World W => Game1.GameWorld;

        public static bool BiomeMode;
        static int _biome = -1;
        static string _origBiome;

        public static void Tick(Game1 game)
        {
            if (Game1.GameState == "mainscreen" && !_started)
            {
                _started = true;
                Game1.CurrentlySelectedWorldAge = 60;
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                return;
            }
            if (!_began)
            {
                if (Game1.GameState == "choosegamemode" && W != null)
                {
                    Begin();
                }
                return;
            }

            _frames++;

            // Action bar run
            if (ActionMode && _steps != null)
            {
                var who = Game1.MostRecentPartyTurnArchitect;
                if (Game1.GameState == "partyturn" && who != null && who.IsAlive)
                {
                    _awayFrames = 0;
                }
                else if (++_awayFrames > 1200 || (who != null && !who.IsAlive))
                {
                    ActionLog(Loc.En("structure_shots.stopped_at_step_state_player", ("step", _step), ("gameState", Game1.GameState), ("T", (who == null ? "missing" : who.IsAlive ? "alive" : "dead"))));
                    string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "actionbar.png"));
                    System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "actionbar_log.txt"), _actionLog);
                    game.Exit();
                    return;
                }
            }

            switch (Game1.GameState)
            {
                case "travelmenu":
                    if (_dest == null)
                    {
                        _dest = W.AllLocations.FirstOrDefault(l => (l.Type == "town" || l.Type == "city") && l.Region != null && l.Districts.Count > 0)
                                           ?? W.AllLocations.First(l => l.Region != null && l.Districts.Count > 0);
                    }
                    var p = W.GamePlayerAssociation.ActiveParty;
                    p.MapCursorX = _dest.Region.X; p.MapCursorZ = _dest.Region.Z; p.MapCursorDistrict = 0;
                    if (!_mapShot)
                    {
                        // one shot of the world map (tiles, travel buttons) before travelling on
                        if (++_mapWait == 20)
                        {
                            Game1.UpdateTravelButtons();
                            foreach (var reg in W.WorldMap)
                            {
                                if (reg != null)
                                {
                                    reg.Explored = true;
                                    if (reg.Location != null)
                                    {
                                        reg.Location.Explored = true;
                                    }
                                }
                            }
                        } // test only: lift the fog to see the tiles
                        if (_mapWait == 60)
                        {
                            string bs0 = Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "shot.png";
                            UIPreview.ShotName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(bs0)), "worldmap.png");
                            UIPreview.ExitAfterShot = false; UIPreview.ReadyToShoot = true;
                        }
                        if (_mapWait < 70)
                        {
                            break;
                        }
                        _mapShot = true; UIPreview.ShotName = null;
                    }
                    if (_frames % 30 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Enter);
                    }
                    break;
                case "exposition":
                    if (_frames % 15 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Space);
                    }
                    break;
                case "partyturn":
                    Scenes_Tick(game);
                    break;
                default:
                    if (_frames % 40 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.Escape);
                    }
                    break;
            }
        }

        static void Begin()
        {
            _began = true;
            var w = W;
            var chosen = w.AllHistoricalArchitects.First(a => a.IsAlive && a.Location != null && w.HumanoidRaces.Contains(a.Race));
            Game1.TheChosenOne = chosen;
            chosen.PopulateSelf(true);
            w.GamePlayerAssociation = new Association(new EntityList<Architect>() { chosen }, "adventurer", chosen, chosen.Location, true);
            Game1.MostRecentPartyTurnArchitect = chosen;
            w.GamePlayerAssociation.Associates.Add(chosen);
            if (chosen.District != null)
            {
                chosen.District.DistrictArchitects.Remove(chosen);
            }
            if (chosen.Group != null)
            {
                chosen.Group.Architects.Remove(chosen);
            }
            chosen.Group = w.GamePlayerAssociation.ActiveParty;
            chosen.Level = 1;
            w.GameMode = "chronicle";
            Game1.UpdateTravelButtons();
            Game1.SwitchState("travelmenu", false);
        }

        static Material MaterialOfColor(string color)
            => W.Materials.Values.FirstOrDefault(m => m.Color == color && W.Stones.Contains(m))
            ?? W.Materials.Values.FirstOrDefault(m => m.Color == color)
            ?? W.Stones.First();

        public static bool RoomMode;
        static int _room = -1;
        static Structure _roomStructure;
        static readonly (string type, string matType)[] RoomScenes =
        {
            ("house", "stone"), ("house", "wood"), ("house", "metal"),
            ("sanctum", "stone"), ("sanctum", "wood"), ("sanctum", "metal"),
            ("hoard", "stone"), ("hoard", "wood"), ("hoard", "metal"),
        };
        static readonly string[] AllFurniture =
        {
            "altar", "armor stand", "barrel", "bed", "bin", "bookcase", "bush", "chair", "chest", "chromaweaver", "console",
            "forge", "keg", "magma channel", "pedestal", "pillar", "plant", "raft", "rug", "shadow fountain",
            "statue", "pylon", "table", "target board", "tool rack", "tree", "weapon rack", "well", "staircase",
        };

        static void Rooms_Tick()
        {
            var me = Game1.MostRecentPartyTurnArchitect;
            if (me?.Block == null)
            {
                return;
            }
            if (_roomStructure == null)
            {
                _roomStructure = me.Block.Structures.FirstOrDefault(s => s.Rooms.Count > 0 && !s.Reinforced)
                    ?? me.Block.District.DistrictMap.SelectMany(b => b.Structures).FirstOrDefault(s => s.Rooms.Count > 0);
                if (_roomStructure == null)
                {
                    UIPreview.ExitAfterShot = true;
                    UIPreview.ReadyToShoot = true;
                    return;
                }
                if (_roomStructure.Block != me.Block)
                {
                    me.Block.Architects.Remove(me);
                    me.Block = _roomStructure.Block;
                    me.Block.Architects.Add(me);
                }
                me.Block.Architects.Remove(me);
                me.Room = _roomStructure.Rooms[0];
                me.Room.Architects.Add(me);
                Game1.GameWorld.GamePlayerAssociation.ActiveParty.RoomsUnsearched.Clear();
                _waitFrames = 0;
            }
            if (UIPreview.ReadyToShoot)
            {
                return;
            }
            if (_room >= 0 && ++_waitFrames < 40)
            {
                return;
            }

            _room++;
            if (_room >= RoomScenes.Length)
            {
                UIPreview.ExitAfterShot = true;
                return;
            }
            var (type, matType) = RoomScenes[_room];
            var s = _roomStructure;
            s.Type = type;
            var mat = W.Materials.Values.FirstOrDefault(m => m.Type == matType && Game1.ColorConverter.ContainsKey(m.Color ?? "")) ?? W.Stones.First();
            s.Materials = new EntityList<Material> { mat };

            var room = me.Room;
            foreach (var o in room.Objects.ToList())
                if (!(o is Door) && o.Type != "exit door")
                {
                    room.Objects.Remove(o);
                }
            // a share of the furniture per shot, spread around the player
            int per = (int)Math.Ceiling(AllFurniture.Length / (double)RoomScenes.Length) + 1;
            var mats = W.Materials.Values.Where(m => Game1.ColorConverter.ContainsKey(m.Color ?? "")).ToList();
            for (int i = 0; i < per; i++)
            {
                string ft = AllFurniture[(_room * (per - 1) + i) % AllFurniture.Length];
                var fm = i % 2 == 0 ? mat : mats[(i * 37 + _room * 11) % mats.Count];
                Object o;
                try { o = new Object(null, ft, new EntityList<Material> { fm }, null); }
                catch (Exception) { o = new Object(null, ft, new EntityList<Material> { fm }, false, false, null, null, 10, false, null, null, null, false); }
                o.Rotation = Math.PI * (0.15 + 1.7 * i / per) + Math.PI;    // around the back and sides
                o.Distance = 60 + (i % 3) * 45;
                o.Room = room;
                room.Objects.Add(o);
            }
            _waitFrames = 0;
            string baseShot = Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "roomshots.png";
            UIPreview.ShotName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(baseShot)),
                System.IO.Path.GetFileNameWithoutExtension(baseShot) + $"_{_room}_{type}_{matType}.png");
            UIPreview.ExitAfterShot = _room == RoomScenes.Length - 1;
            _pendingShot = 20;
        }

        public static bool ActionMode;
        static List<(int Wait, Action Act, string Shot)> _steps;
        static int _step = -1, _stepWait, _awayFrames;
        static Architect _foe, _beast;
        static readonly List<string> _actionLog = new();

        static void ActionLog(string s) { _actionLog.Add(s); }

        static string Said(int from) => string.Join(" | ", Game1.Announcements.Skip(from).Select(a => a.Data).Where(t => !string.IsNullOrWhiteSpace(t)).Take(3));

        static void Actions_Tick()
        {
            var me = Game1.MostRecentPartyTurnArchitect;
            if (me?.Block == null)
            {
                return;
            }
            if (_steps == null)
            {
                SetUpFight(me);
            }
            // the fight is only scenery
            foreach (var a in (me.Room != null ? me.Room.Architects : me.Block.Architects).ToList())
                if (a != null && a != me && a.CooldownCycles < 30)
                {
                    a.CooldownCycles = 30;
                }
            if (UIPreview.ReadyToShoot)
            {
                return;
            }
            if (Game1.GameState != "partyturn" || Game1.CommandBuilderStage == "execution")
            {
                return; // let a turn play out
            }
            if (_stepWait-- > 0)
            {
                return;
            }
            _step++;
            if (_step >= _steps.Count)
            {
                string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "actionbar.png"));
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "actionbar_log.txt"), _actionLog);
                ActionBar.DebugMouse = null;
                UIPreview.ExitAfterShot = true; UIPreview.ReadyToShoot = true;
                return;
            }
            var (wait, act, shot) = _steps[_step];
            try { act?.Invoke(); } catch (Exception ex) { ActionLog(Loc.En("structure_shots.step_threw", ("step", _step), ("getType", ex.GetType().Name), ("message", ex.Message))); }
            _stepWait = shot != null ? Math.Max(wait, 12) : wait;
            if (shot != null)
            {
                string baseShot = Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "actionbar.png";
                UIPreview.ShotName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(baseShot)),
                    System.IO.Path.GetFileNameWithoutExtension(baseShot) + "_" + shot + ".png");
                UIPreview.ExitAfterShot = false;
                _pendingShot = 6;
            }
        }

        static void SetUpFight(Architect me)
        {
            var block = me.Block;
            Architect Bring(Func<Architect, bool> pick)
            {
                var a = block.Architects.FirstOrDefault(x => x != me && x.IsAlive && pick(x))
                        ?? Game1.LoadedArchitects.FirstOrDefault(x => x != me && x.IsAlive && x.Room == null && pick(x));
                if (a == null)
                {
                    return null;
                }
                if (a.Block != block)
                {
                    a.Block?.Architects.Remove(a);
                    a.Block = block;
                    block.Architects.Add(a);
                }
                if (!Game1.LoadedArchitects.Contains(a))
                {
                    Game1.LoadedArchitects.Add(a);
                }
                a.TargetArchitect = me; a.CombatCycles = 5; a.CooldownCycles = 40;
                me.GetDistance(a);
                return a;
            }
            _foe = Bring(x => W.HumanoidRaces.Contains(x.Race));
            _beast = Bring(x => !W.HumanoidRaces.Contains(x.Race) && x.BodyParts.Count > 1);
            ActionLog(Loc.En("structure_shots.foe_beast_parts", ("foe", _foe?.Name), ("race", _foe?.Race?.Name), ("beast", _beast?.Name), ("raceB", _beast?.Race?.Name), ("T", (_beast == null ? "" : string.Join(", ", _beast.BodyParts.Select(p => p.Type))))));
            if (_foe != null)
            {
                me.PinnedDistance.Add(_foe);
            }
            if (_beast != null)
            {
                me.PinnedDistance.Add(_beast);
            }

            var metal = W.Materials.Values.FirstOrDefault(m => m.Type == "metal") ?? W.Stones.First();
            var dagger = new Object(null, "dagger", new EntityList<Material> { metal }, null);
            me.MainHeldObject = dagger;
            foreach (var s in W.AllSpells.Take(4)) me.SpellsKnown.Add(s);
            foreach (var s in W.AllSkills.Take(3)) me.SkillsKnown.Add(s);
            foreach (var p in me.BodyParts.Where(p => p.Type.Contains("arm") || p.Type == "head" || p.Type == "torso")) p.Exposure = 40;
            me.CooldownCycles = 0;
            me.PathOfLightLevel = 2; me.PathOfHeatLevel = 4;      // conjure spark

            Vector2 Btn(string kind, int nth = 0) => ActionBar.DebugButtons.Where(b => b.Kind == kind).Skip(nth).Select(b => b.Center).DefaultIfEmpty(new Vector2(-1)).First();
            void Mouse(Vector2 v, bool down) { ActionBar.DebugMouse = new Point((int)v.X, (int)v.Y); ActionBar.DebugDown = down; }
            void MouseP(Point? p, bool down)
            {
                if (p.HasValue)
                {
                    ActionBar.DebugMouse = p;
                    ActionBar.DebugDown = down;
                }
                else
                {
                    ActionLog(Loc.En("structure_shots.no_point_to_move_to"));
                }
            }
            int ann = 0;
            void Mark() => ann = Game1.Announcements.Count;

            _steps = new List<(int, Action, string)>
            {
                (20, () => { ActionLog((Loc.En("structure_shots.buttons") + " ") + string.Join(", ", ActionBar.DebugButtons.Select(b => b.Kind))); Mouse(Btn("strike"), false); }, "hover"),
                (2, () => Mouse(Btn("strike"), true), null),
                (4, () => MouseP(ActionBar.DebugPartPoint(_foe, "head"), true), "strike_drag"),
                (40, () => { Mark(); Mouse(new Vector2(ActionBar.DebugMouse.Value.X, ActionBar.DebugMouse.Value.Y), false); }, null),
                (2, () => ActionLog((Loc.En("structure_shots.strike_release") + " ") + Said(ann)), null),
                (2, () => Mouse(Btn("strike", 1), false), null),
                (2, () => Mouse(Btn("strike", 1), true), null),
                (4, () => { if (_beast != null) MouseP(ActionBar.DebugPartPoint(_beast, _beast.BodyParts.Last().Type), true); }, "creature_strike"),
                (2, () => Mouse(new Vector2(1280, 1300), true), null),
                (4, () => { Mark(); Mouse(new Vector2(1280, 1300), false); }, null),
                (2, () => ActionLog((Loc.En("structure_shots.strike_released_on_nothing") + " ") + (Said(ann) == "" ? Loc.En("structure_shots.nothing_happened") : Said(ann))), null),
                // spell, dragged: hold the button, move onto a spell, onto the foe, let go
                (2, () => Mouse(Btn("spell"), false), null),
                (2, () => Mouse(Btn("spell"), true), null),
                (2, () => Mouse(ActionBar.DebugSpellNodes.FirstOrDefault(), true), null),
                (4, () => Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), true), "spell_drag"),
                (40, () => { Mark(); Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), false); }, null),
                (2, () => ActionLog((Loc.En("structure_shots.dragged_spell_onto_foe") + " ") + Said(ann)), null),
                // spell, clicked: click the button, click a spell, click two people, click Cast
                (2, () => Mouse(Btn("spell"), false), null),
                (2, () => Mouse(Btn("spell"), true), null),
                (2, () => Mouse(Btn("spell"), false), null),
                (2, () => Mouse(ActionBar.DebugSpellNodes.FirstOrDefault(), false), null),
                (2, () => Mouse(ActionBar.DebugSpellNodes.FirstOrDefault(), true), null),
                (2, () => Mouse(ActionBar.DebugSpellNodes.FirstOrDefault(), false), null),
                (2, () => Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), false), null),
                (2, () => Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), true), null),
                (2, () => Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), false), null),
                (2, () =>
                {
                    var fr = InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect;
                    var other = InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity is Architect a && a != me && a != _foe && Vector2.Distance(h.Rect.Center.ToVector2(), fr.Center.ToVector2()) > 80);
                    ActionLog((Loc.En("structure_shots.second_spell_target") + " ") + (other.Entity?.Name ?? Loc.En("structure_shots.none_found")));
                    if (other.Entity != null)
                    {
                        Mouse(other.Rect.Center.ToVector2(), true);
                    }
                }, null),
                (2, () => Mouse(new Vector2(ActionBar.DebugMouse.Value.X, ActionBar.DebugMouse.Value.Y), false), null),
                (2, () => MouseP(ActionBar.DebugObjectsToggle, false), "spell_multi"),
                (2, () => MouseP(ActionBar.DebugCastButton, false), null),
                (40, () => { Mark(); MouseP(ActionBar.DebugCastButton, true); }, null),
                (2, () => Mouse(new Vector2(ActionBar.DebugMouse.Value.X, ActionBar.DebugMouse.Value.Y), false), null),
                (2, () => ActionLog((Loc.En("structure_shots.clicked_two_target_cast") + " ") + Said(ann)), null),
                // ability with no target: let go on its node
                (2, () => Mouse(Btn("ability"), false), null),
                (2, () => Mouse(Btn("ability"), true), null),
                (4, () => { ActionLog((Loc.En("structure_shots.abilities") + " ") + string.Join(", ", ActionBar.DebugWheel.Select(w => w.Label))); Mouse(ActionBar.DebugWheel.First(w => w.Label.StartsWith("Conjure")).Pos, true); }, "ability_wheel"),
                (40, () => { Mark(); Mouse(ActionBar.DebugWheel.First(w => w.Label.StartsWith("Conjure")).Pos, false); }, null),
                (2, () => ActionLog((Loc.En("structure_shots.conjure_spark_no_target") + " ") + Said(ann)), null),
                // targeted ability: drag flamestrike onto the foe
                (2, () => Mouse(Btn("ability"), false), null),
                (2, () => Mouse(Btn("ability"), true), null),
                (2, () => Mouse(ActionBar.DebugWheel.First(w => w.Label.StartsWith("Flamestrike")).Pos, true), null),
                (4, () => Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), true), "ability_target"),
                (40, () => { Mark(); Mouse(InteractionWheel.SceneHitboxes.FirstOrDefault(h => h.Entity == _foe).Rect.Center.ToVector2(), false); }, null),
                (2, () => ActionLog((Loc.En("structure_shots.flamestrike_on_foe") + " ") + Said(ann)), null),
                // ability whose subject isn't in the scene: let go on it -> the normal picker opens
                (2, () => Mouse(Btn("ability"), false), null),
                (2, () => Mouse(Btn("ability"), true), null),
                (2, () => Mouse(ActionBar.DebugWheel.First(w => w.Label.StartsWith("Heat")).Pos, true), null),
                (2, () => Mouse(ActionBar.DebugWheel.First(w => w.Label.StartsWith("Heat")).Pos, false), null),
                (1, () => { ActionLog((Loc.En("structure_shots.heat_object_released_on_node_builder") + " ") + Game1.CommandBuilderStage + (Loc.En("structure_shots.command") + " ") + Game1.SelectedCommand); Game1.CommandBuilderStage = "none"; }, null),
                (2, () => Mouse(Btn("retract"), false), null),
                (2, () => Mouse(Btn("retract"), true), null),
                (4, () => MouseP(ActionBar.DebugPartPoint(me, "head"), true), "retract_drag"),
                (40, () => { Mark(); Mouse(new Vector2(ActionBar.DebugMouse.Value.X, ActionBar.DebugMouse.Value.Y), false); }, null),
                (2, () => ActionLog((Loc.En("structure_shots.retract_release") + " ") + Said(ann) + (" " + Loc.En("structure_shots.head_exposure_now", ("exposure", me.FindBodyPart("head")?.Exposure)))), null),
                (2, () => Mouse(Btn("skill"), false), null),
                (2, () => Mouse(Btn("skill"), true), null),
                (2, () => Mouse(Btn("skill"), false), null),
                (4, () => { var r = ActionBar.DebugSkillRows.FirstOrDefault(); Mouse(r.Center.ToVector2(), false); }, "skill_wheel"),
                (2, () => Mouse(new Vector2(200, 1300), true), null),
                (2, () => Mouse(new Vector2(200, 1300), false), null),
                (10, () => { ActionBar.DebugMouse = null; ActionLog((Loc.En("structure_shots.final_buttons") + " ") + string.Join(", ", ActionBar.DebugButtons.Select(b => b.Kind))); }, "after"),
            };
        }

        static void Scenes_Tick(Game1 game)
        {
            if (RoomMode)
            {
                Rooms_Tick();
                return;
            }
            if (ActionMode)
            {
                Actions_Tick();
                return;
            }
            var me = Game1.MostRecentPartyTurnArchitect;
            if (me?.Block == null || me.Room != null || me.Structure != null)
            {
                return;
            }
            var block = me.Block;
            if (Environment.GetEnvironmentVariable("LIGHTREALM_PRONE") == "1")
            {
                foreach (var who in block.Architects) who.OnGround = true; // test the prone sheet
            }
            if (Environment.GetEnvironmentVariable("LIGHTREALM_PRONE") == "1")
            {
                me.OnGround = true;
            }
            if (!_setUp)
            {
                _setUp = true;
                _original = block.Structures.ToList();
                _waitFrames = 0;
            }
            if (UIPreview.ReadyToShoot)
            {
                return;
            }
            if (_scene >= 0 && ++_waitFrames < 40)
            {
                return;
            }
            if (_biome >= 0 && ++_waitFrames < 140)
            {
                return;
            }

            if (BiomeMode)
            {
                _origBiome ??= block.Biome;
                _biome++;
                if (_biome >= Game1.PlatformBiomes.Length)
                {
                    block.Biome = _origBiome;
                    return;
                }
                block.Biome = Game1.PlatformBiomes[_biome];
                block.Structures.Clear();
                _waitFrames = 0;
                string bs = Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "biomeshots.png";
                UIPreview.ShotName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(bs)),
                    System.IO.Path.GetFileNameWithoutExtension(bs) + "_" + block.Biome + ".png");
                UIPreview.ExitAfterShot = _biome == Game1.PlatformBiomes.Length - 1;
                _pendingShot = 100;   // let the backdrop crossfade finish
                return;
            }

            _scene++;
            if (_scene >= Scenes.Length)
            {
                UIPreview.ExitAfterShot = true;
                return;
            }

            block.Structures.Clear();
            var (name, items) = Scenes[_scene];
            for (int i = 0; i < items.Length; i++)
            {
                var (type, variant, color) = items[i];
                var s = new Structure(type, new EntityList<Object>(), new EntityList<Room>(), block,
                    new EntityList<Material> { MaterialOfColor(color) }, new List<string>(), new List<string> { "torches" }, 3, 0, 0);
                s.DrawIndex = i + 1;
                s.Variant = variant;
                block.Structures.Add(s);
            }
            _waitFrames = 0;
            string baseShot = Environment.GetEnvironmentVariable("LIGHTREALM_UISHOT") ?? "structshots.png";
            UIPreview.ShotName = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(baseShot)),
                System.IO.Path.GetFileNameWithoutExtension(baseShot) + "_" + name + ".png");
            UIPreview.ExitAfterShot = _scene == Scenes.Length - 1;
            _pendingShot = 20;
        }

        static int _pendingShot;

        public static void AfterTick()
        {
            if (_pendingShot > 0 && --_pendingShot == 0)
            {
                UIPreview.ReadyToShoot = true;
            }
        }
    }
}
