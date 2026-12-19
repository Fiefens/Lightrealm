using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class TutorialRun
    {
        static int _frames, _stepFrames, _shots;
        static string _last;
        static bool _acted, _started, _shot;
        static readonly List<string> _log = new();
        static string Dir => Environment.GetEnvironmentVariable("LIGHTREALM_SHOTDIR") ?? ".";
        static string LogPath => Environment.GetEnvironmentVariable("LIGHTREALM_UITEST_LOG") ?? "tutorial_run.txt";

        static Entity East => Game1.GameWorld.ExtraEntities.First(e => e.Name == "east");

        static void Say(string s) { _log.Add(s); try { File.WriteAllLines(LogPath, _log); } catch { } }

        static void Done(Game1 game, bool ok, string why)
        {
            Say((ok ? "PASS " : "FAIL ") + why);
            try { File.WriteAllLines(LogPath, _log); } catch { }
            game.Exit();
        }

        static void Shoot(string name) { UIPreview.ShotName = Path.Combine(Dir, name + ".png"); UIPreview.ExitAfterShot = false; UIPreview.ReadyToShoot = true; }

        public static void Tick(Game1 game)
        {
            _frames++;
            if (UIPreview.ReadyToShoot)
            {
                return; // (a screenshot is pending this frame)
            }
            if (!_started)
            {
                if (Game1.GameState != "mainscreen")
                {
                    return;
                }
                _started = true;
                Tutorial.Testing = true;   // (nothing written to this machine's gamedata or step log)
                Tutorial.StepLog.Echo = s => Say("  " + s);
                Game1.CurrentlySelectedWorldAge = int.TryParse(Environment.GetEnvironmentVariable("LIGHTREALM_AGE"), out int age) ? age : 100;
                Game1.SeedPrompt = Environment.GetEnvironmentVariable("LIGHTREALM_DET_SEED") ?? "";
                Say("tutorialrun: Tutorial button pressed");
                Tutorial.Begin();
                return;
            }
            if (_frames > 60 * 60 * 12)
            {
                Done(game, false, $"timed out in state {Game1.GameState}, at {Tutorial.TestFocus}/{Tutorial.Current?.Id}");
                return;
            }

            if (!Tutorial.Active)
            {
                if (_last != null && Game1.GameState == (Game1.beta ? "worldgenscreen" : "driftrole"))
                {
                    if (!_shot)
                    {
                        _shot = true;
                        _stepFrames = 0;
                        return;
                    }
                    if (++_stepFrames == 60)
                    {
                        Shoot("tut_99_end");
                        return;
                    }
                    if (_stepFrames > 70)
                    {
                        var c = Tutorial.Camp;
                        Done(game, Game1.MostRecentPartyTurnArchitect == null, $"the tutorial ended on {Game1.GameState}, the camp cleared");
                    }
                }
                return;
            }
            var me = Tutorial.Me; var camp = Tutorial.Camp;
            if (me == null || camp == null)
            {
                return;
            }

            string at = Tutorial.TestFocus + "/" + Tutorial.Current?.Id;
            if (at != _last)
            {
                _last = at;
                _stepFrames = 0;
                _acted = false;
                Say($"{at} [{string.Join(",", Tutorial.Finished)}] - \"{Tutorial.Current?.Text}\"");
            }
            _stepFrames++;
            if (_stepFrames > 60 * 60)
            {
                Done(game, false, $"stuck on step {Tutorial.Current?.Id} (state {Game1.GameState}, builder {Game1.CommandBuilderStage}, gui {Game1.IsInGui}, " +
                    $"turn {Game1.MostRecentPartyTurnArchitect?.Name}, in {me.Structure?.Name ?? "-"}, room objects {string.Join(",", me.Room?.Objects.Select(o => o.Type) ?? new string[0])}, cd {me.CooldownCycles}) last: " + string.Join(" | ", Game1.Announcements.Skip(Math.Max(0, Game1.Announcements.Count - 5)).Select(a => a.Data)));
                return;
            }

            // one screenshot per line, a moment after it starts (it has faded in)
            if (_stepFrames == 40)
            {
                Shoot($"tut_{++_shots:00}_{at.Replace('/', '_').Replace('.', '_')}");
                return;
            }
            if (_stepFrames < 50)
            {
                return;
            }

            // the item card after a pick up: OK
            if (Game1.IsInGui && Game1.ItemPickupGuiLines.Count > 0)
            {
                Game1.ItemPickupGuiLines.Clear();
                Game1.IsInGui = false;
                return;
            }
            // the "enters X" card after going into a building: Continue
            if (Game1.GameState == "exposition")
            {
                if (_stepFrames % 15 == 0)
                {
                    UIPreview.InjectKeys.Add(Keys.Space);
                }
                return;
            }
            if (Game1.GameState == "partyturn" && Game1.CommandBuilderStage != "none" && _stepFrames % 120 == 0)
            {
                Game1.CommandBuilderStage = "none";   // (a reaction key that landed a frame late)
            }
            bool myTurn = Game1.GameState == "partyturn" && Game1.CommandBuilderStage == "none";

            void Once(string cmd, params Entity[] on)
            {
                if (myTurn && (!_acted || _stepFrames % 400 == 0))
                {
                    _acted = true;
                    Game1.RunCommandWithSubjects(cmd, on.ToList());
                }
            }
            void Walk(Block to)
            {
                if (!myTurn || _stepFrames % 60 != 0 || me.Structure != null)
                {
                    return;
                }
                string way = to.X > me.Block.X ? "east" : to.X < me.Block.X ? "west" : to.Z > me.Block.Z ? "south" : to.Z < me.Block.Z ? "north" : null;
                if (way != null)
                {
                    Game1.RunCommandWithSubjects("move_direction", new List<Entity> { Game1.GameWorld.ExtraEntities.First(e => e.Name == way) });
                }
            }
            void Menu(Action then)
            {
                if (myTurn && !Game1.InInventory && !_acted)
                {
                    _acted = true;
                    Game1.InInventory = true;
                }
                else if (Game1.InInventory && _stepFrames % 60 == 0)
                {
                    then();
                }
            }

            switch (Tutorial.Current?.Id)
            {
                case "intro": break;   // (it moves on by itself)
                case "move": Walk(camp.Head.Block); break;
                case "wheel":
                    if (myTurn && !InteractionWheel.IsOpen)
                    {
                        InteractionWheel.DebugOpen(camp.Head, CompanionDirector.RectOf(camp.Head), CompanionDirector.RectOf(camp.Head).Center);
                    }
                    break;
                case "ask":
                    if (InteractionWheel.IsOpen && _stepFrames > 60)
                    {
                        InteractionWheel.Close();
                        Game1.RunCommandWithSubjects("ask_for_work", new List<Entity> { camp.Head });
                    }
                    else if (DriftScreen.Open && _stepFrames > 120)
                    {
                        DriftScreen.Choose("more");
                        DriftScreen.Choose("take");
                    }
                    break;
                case "exit": Once("leave_structure"); break;
                case "storehouse": Walk(camp.Storehouse.Block); break;
                case "storehouse.in": Once("enter", camp.Storehouse); break;
                case "take": Once("pick_up_item", camp.Rack[1]); break;
                case "hold": Menu(() => { Game1.InInventory = false; Game1.RunCommandWithSubjects("wield_item", new List<Entity> { CompanionDirector.CarriedWeapon(me) }); }); break;
                case "stall": Walk(camp.Stall.Block); break;
                case "stall.in": Once("enter", camp.Stall); break;
                case "trade": Once("pick_up_item", camp.Stock[3]); break;
                case "pay":
                    if (myTurn && _stepFrames % 6 == 0)
                    {
                        Game1.RunCommandWithSubjects("drop_item", new List<Entity> { me.Inventory.First(o => o.Type == "fragment") });
                    }
                    break;
                case "menu": Menu(() => { }); break;
                case "paths": PathScreen.Open = true; break;
                case "channel":
                    if (_stepFrames > 90)
                    {
                        PathScreen.Channel(me, PathScreen.Paths[0]);
                        PathScreen.Open = false;
                        Game1.InInventory = false;
                    }
                    break;
                case "library": Walk(camp.Library.Block); break;
                case "library.in": Once("enter", camp.Library); break;
                case "tome": Once("pick_up_item", camp.Tome); break;
                case "read": Menu(() => { Game1.InInventory = false; Game1.RunCommandWithSubjects("read_object", new List<Entity> { camp.Tome }); }); break;
                case "cast": Once("cast_spell_at_1", camp.Tome.SpecialKnowledge, me.Room != null ? me.Room.Objects.First(o => o.Type != "exit door") : me.Block.Objects.First()); break;
                case "search":
                    if (me.Structure == null)
                    {
                        Walk(camp.Den.Block);
                    }
                    break;
                case "den": Once("enter", camp.Den); break;
                case "pet": Once("pet", camp.Shiba); break;
                case "shrine": Walk(camp.Shrine.Block); break;
                case "shrine.in": Once("enter", camp.Shrine); break;
                case "react":
                case "react2":
                    if (Game1.GameState == "reaction" && _stepFrames > 70 && _stepFrames % 20 == 0)
                    {
                        UIPreview.InjectKeys.Add(Keys.S);
                    }
                    break;
                case "approach": Once("approach", camp.Bandit); break;
                case "reposition":
                case "cover": Once("reposition"); break;
                case "retract": Once("retract", me.BodyParts.OrderByDescending(p => p.Exposure).First()); break;
                case "strike":
                case "again":
                case "aim":
                case "finish":
                    if (myTurn && _stepFrames % 40 == 0)
                    {
                        // a strike as the player's drag makes it
                        var part = camp.Bandit.BodyParts.Where(p => p.Integrity > 0).OrderByDescending(p => p.Exposure).First();
                        Game1.CalculateAttack("slash", me, part, "", me.MainHeldObject);
                        me.CooldownCycles += 20;
                        Say($"    strike {part.Type}: bandit {camp.Bandit.Energy}/{camp.Bandit.MaxEnergy}, me {me.Energy}/{me.MaxEnergy}, lesson {Tutorial.At}");
                    }
                    break;
                case "falter":
                    if (myTurn && _stepFrames % 120 == 0)
                    {
                        Game1.RunCommandWithSubjects("demand_surrender", new List<Entity> { camp.Bandit });
                    }
                    break;
                case "leave":
                    if (me.Structure == null && _stepFrames > 100)
                    {
                        Tutorial.TryLeave(me); // (the edge walk: Architect.Move's hook)
                    }
                    else if (me.Structure != null)
                    {
                        Once("leave_structure");
                    }
                    break;
            }
        }
    }
}
