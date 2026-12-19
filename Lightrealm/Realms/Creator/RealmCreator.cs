using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Lightrealm.Realms.Script;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using K = Microsoft.Xna.Framework.Input.Keys;

namespace Lightrealm.Realms.Creator
{
    public static class RealmCreator
    {
        public const string Home = "rchome", Edit = "rceditor", PlayMenu = "rwplay";
        public static bool Owns(string s) => s == Home || s == Edit || s == PlayMenu;
        static Color Teal => ScreenKit.CreatorColor;

        public static Action<RealmBlueprint> UploadAction;
        public static Func<RealmBlueprint, string> UploadStatus;

        // state
        public static RealmBlueprint R;
        static bool _dirty;
        static readonly List<string> _undo = new();
        static string _status = "";
        static Color _statusColor = UITheme.TextMuted;
        static readonly string[] Tabs = { Loc.EnLabel("button.settings"), "World", "District", "Structure", "People", Loc.En("game1.items"), "Content", Loc.En("path_screen.lore"), "Textures", Loc.En("realm_creator.validate"), Loc.En("realm_creator.scripts") };
        public const int ScriptsTab = 10;
        public static int Tab;
        public static object Sel;
        static RealmDistrict _district;
        static readonly CreatorUi.InspectorState _insp = new();
        static int _listScroll;
        static RealmReport _report;

        static void Status(string s, Color? c = null) { _status = s; _statusColor = c ?? UITheme.TextMuted; }

        // nested editing
        static readonly List<(int Tab, object Sel)> _trail = new();

        static void Drill(object o)
        {
            if (o == null)
            {
                return;
            }
            _trail.Add((Tab, Sel));
            SelectCore(o);
        }

        // opens another tab on something, one level deeper (Done comes back)
        static void DrillTab(int tab, object o)
        {
            _trail.Add((Tab, Sel));
            Tab = tab; _listScroll = 0;
            SelectCore(o);
        }

        // Done: back to what was being edited before the last Drill
        static void Back()
        {
            if (_trail.Count == 0)
            {
                return;
            }
            var (t, s) = _trail[^1];
            _trail.RemoveAt(_trail.Count - 1);
            PixelEditor.Flush();
            Tab = t;
            SelectCore(s);
            if (s is RealmStructure st)
            {
                _structure = st;
            }
        }

        static string Where(object o) => o == null ? Tabs[Tab] : o is RealmBlueprint ? Loc.EnLabel("button.settings") : Describe(o);

        // Called before any change: a snapshot for Undo
        public static void Changing()
        {
            string now = RealmPackage.ToJson(R, indented: false);
            if (_undo.Count == 0 || _undo[^1] != now)
            {
                _undo.Add(now);
            }
            if (_undo.Count > 60)
            {
                _undo.RemoveAt(0);
            }
            _dirty = true;
            _report = null;
        }

        static void Undo()
        {
            if (_undo.Count == 0)
            {
                return;
            }
            R = RealmPackage.Parse(_undo[^1]);
            _undo.RemoveAt(_undo.Count - 1);
            Sel = null; _district = null; _dirty = true; _report = null; _trail.Clear();
            CreatorUi.Unfocus();
            Status("Undone.");
        }

        public static void Open(RealmBlueprint r)
        {
            R = r; _dirty = false; _undo.Clear(); Sel = null; _district = null; Tab = 1; _report = null; _trail.Clear();
            CreatorModel.Normalize(r);   // (bosses follow levels; older realms)
            PixelEditor.Reset();
            Status($"Opened {r.Name}.");
            Game1.SwitchState(Edit, false);
        }

        public static void Save()
        {
            CreatorUi.Unfocus();
            PixelEditor.Flush();
            CreatorModel.Save(R);
            _dirty = false;
            Status(Loc.En("realm_creator.saved_to", ("getFileName", Path.GetFileName(CreatorModel.PathFor(R)))), UITheme.Success);
        }

        // main menu: Play / Create

        static Rectangle PlayCard(int i) => new(1280 - 990 + i * 670, 300, 640, 820);

        public static bool MainMenu(Game1 game)
        {
            if (Game1.NewGameButton.Clicked())
            {
                Game1.SwitchState(PlayMenu, false);
                ScreenKit.Consume(game);
                return true;
            }
            if (Game1.JoinGameButton.Clicked())
            {
                OpenHome();
                ScreenKit.Consume(game);
                return true;
            }
            return false;
        }

        public static void OpenHome() { _homeSel = -1; Game1.SwitchState(Home, false); }

        static void UpdatePlay(Game1 game)
        {
            if (ScreenKit.Pressed(PlayCard(0)) || ScreenKit.Key(K.N))
            {
                RealmwalkerScreens.OpenNewGame();
                return;
            }
            if (ScreenKit.Pressed(PlayCard(1)) || ScreenKit.Key(K.J))
            {
                Game1.PrepareNewGame();
                MultiplayerScreens.OpenJoin();
                Game1.SwitchState("joingame", false);
                return;
            }
            if (ScreenKit.Pressed(PlayCard(2)) || ScreenKit.Key(K.L))
            {
                SaveMenu.Open();
                Game1.SwitchState("loadinggamemenu", false);
                return;
            }
            // the extras that used to sit on the title and world-generation screens
            if (ScreenKit.Pressed(ExtraRect(0)))
            {
                Tutorial.Begin();
                return;
            }
            if (ScreenKit.Pressed(ExtraRect(1)))
            {
                Game1.PrepareNewGame();
                Game1.CombatSimActive = true;
                Game1.Announcements.Clear();
                Game1.SwitchState("generatingworld", false);
                return;
            }
            if (ScreenKit.Pressed(ExtraRect(2)))
            {
                Game1.SwitchState("combatsim", false);
                return;
            }
            if (ScreenKit.Pressed(ScreenKit.BackRect) || ScreenKit.Key(K.Escape))
            {
                Game1.SwitchState("mainscreen", false);
            }
        }

        static Rectangle ExtraRect(int i) => new(2560 - 80 - 420, 1300 - (2 - i) * 84, 420, 68);
        static readonly string[] Extras = { Loc.En("realm_creator.play_tutorial"), Loc.EnLabel("button.combat_arena"), Loc.En("realm_creator.combat_sim_test") };

        // Create: your realms

        static int _homeSel = -1, _homeScroll;
        static List<RealmEntry> _mine = new();
        static readonly Rectangle HomeList = new(80, 200, 1300, 1060);
        static readonly Rectangle HomeDetail = new(1440, 200, 1040, 1060);
        static Rectangle HomeBtn(int i) => new(HomeDetail.X + 40 + (i % 2) * 490, HomeDetail.Bottom - 280 + (i / 2) * 90, 470, 72);
        static Rectangle NewRect => new(2560 - 400, 1300, 320, 72);

        // the realm server account (name and upload)
        static string _nameDraft = "";
        static bool _nameFocus;
        static Rectangle AccountRect => new(HomeDetail.X + 40, HomeDetail.Y + 560, HomeDetail.Width - 80, 60);
        static Rectangle NameBox => new(HomeDetail.X + 40, HomeDetail.Y + 640, 620, 64);
        static Rectangle NameSave => new(HomeDetail.X + 680, HomeDetail.Y + 640, 320, 64);

        static void UpdateAccount()
        {
            if (!Server.RealmServerClient.SignedIn && ScreenKit.Pressed(AccountRect))
            {
                Status(Server.RealmServerClient.SignIn() ? Loc.En("realm_creator.signed_in_to_the_realm_server", ("T", (Server.RealmServerClient.Name == null ? Loc.En("realm_creator.choose_your_lightrealm_name") : " as " + Server.RealmServerClient.Name))) : Server.RealmServerClient.LastError,
                    Server.RealmServerClient.SignedIn ? UITheme.Success : UITheme.Danger);
            }
            if (!Server.RealmServerClient.SignedIn)
            {
                return;
            }
            if (ScreenKit.Click)
            {
                _nameFocus = ScreenKit.Hover(NameBox);
            }
            if (_nameFocus)
            {
                MultiplayerScreens.Type(ref _nameDraft, ScreenKit.Keys, 20);
            }
            if (ScreenKit.Pressed(NameSave) && _nameDraft.Trim().Length > 0)
            {
                Status(Server.RealmServerClient.SetName(_nameDraft) ? (Loc.En("realm_creator.your_lightrealm_name_is") + " ") + Server.RealmServerClient.Name + "." : Server.RealmServerClient.LastError,
                    Server.RealmServerClient.LastError == "" ? UITheme.Success : UITheme.Danger);
            }
        }

        static void Upload(RealmBlueprint bp)
        {
            var rep = RealmValidator.Validate(bp);
            if (!rep.Ok)
            {
                Status(Loc.En("realm_creator.fix_the_errors_first_open_it"), UITheme.Danger);
                return;
            }
            if (!Server.RealmServerClient.EnsureSignedIn())
            {
                Status(Server.RealmServerClient.LastError, UITheme.Danger);
                return;
            }
            if (string.IsNullOrEmpty(Server.RealmServerClient.Name))
            {
                Status(Loc.En("realm_creator.choose_your_lightrealm_name_first_below"), UITheme.Notice);
                return;
            }
            void Send(bool official)
            {
                var r = Server.RealmServerClient.Upload(bp, official);
                Status(r.Message, r.Ok ? UITheme.Success : UITheme.Danger);
                if (r.Ok)
                {
                    bp.Version++;
                    CreatorModel.Save(bp);
                } // the next upload is the next version
            }
            CreatorUi.Confirm(Loc.En("realm_creator.upload_to_the_unrated_list_you"),
                () =>
                {
                    if (Server.RealmServerClient.IsAdmin)
                    {
                        CreatorUi.Confirm(Loc.En("realm_creator.you_re_signed_in_as_the"), () => Send(true), () => Send(false));
                    }
                    else
                    {
                        Send(false);
                    }
                });
        }

        static void UpdateHome(Game1 game)
        {
            _mine = RealmLibrary.List(RealmList.Mine);
            UploadAction ??= Upload;
            UploadStatus ??= bp => Server.RealmServerClient.UploadStatus(bp.Id);
            if (CreatorUi.UpdateModals())
            {
                return;
            }
            UpdateAccount();
            int rows = ScreenKit.VisibleRows(HomeList);
            if (ScreenKit.Hover(HomeList) && ScreenKit.Scroll != 0)
            {
                _homeScroll = Math.Clamp(_homeScroll + ScreenKit.Scroll, 0, Math.Max(0, _mine.Count - rows));
            }
            for (int i = 0; i < rows && i + _homeScroll < _mine.Count; i++)
                if (ScreenKit.Pressed(ScreenKit.Row(HomeList, i)))
                {
                    _homeSel = i + _homeScroll;
                }
            var sel = _homeSel >= 0 && _homeSel < _mine.Count ? _mine[_homeSel] : null;
            if (ScreenKit.Pressed(NewRect) || ScreenKit.Key(K.N))
            {
                var r = CreatorModel.NewRealm(Loc.En("realm_creator.new_realm"));
                CreatorModel.Save(r);
                Open(r);
                return;
            }
            if (sel != null)
            {
                if (ScreenKit.Pressed(HomeBtn(0)) || ScreenKit.Key(K.Enter))
                {
                    try { Open(RealmPackage.Load(sel.Path)); }
                    catch (Exception ex) { Status((Loc.En("realm_creator.can_t_open_it") + " ") + ex.Message, UITheme.Danger); }
                    return;
                }
                if (ScreenKit.Pressed(HomeBtn(1)))
                {
                    try { CreatorModel.Copy(sel.Load()); Status("Copied."); } catch (Exception ex) { Status(ex.Message, UITheme.Danger); }
                }
                if (ScreenKit.Pressed(HomeBtn(2)))
                {
                    CreatorUi.Confirm(Loc.En("realm_creator.delete_this_can_t_be_undone", ("sel", sel.Name)),
                        () => { CreatorModel.Delete(sel); _homeSel = -1; Status("Deleted."); });
                }
                if (UploadAction != null && ScreenKit.Pressed(HomeBtn(3)))
                {
                    try { UploadAction(sel.Load()); } catch (Exception ex) { Status(ex.Message, UITheme.Danger); }
                }
            }
            if (ScreenKit.Pressed(ScreenKit.BackRect) || ScreenKit.Key(K.Escape))
            {
                Game1.SwitchState("mainscreen", false);
            }
        }

        static void DrawHome(SpriteBatch sb)
        {
            ScreenKit.Breadcrumb(sb, Teal, Loc.En("realm_creator.realm_creator"));
            var banner = Loc.En("realm_creator.realm_creator_2");
            var bsz = ScreenKit.Measure(Game1.Shibafont, banner);
            ScreenKit.Draw(sb, Game1.Shibafont, banner, new Vector2(1280 - bsz.X / 2, 120), Teal);
            int rows = ScreenKit.VisibleRows(HomeList);
            UITheme.Panel(sb, new Rectangle(HomeList.X - 10, HomeList.Y - 10, HomeList.Width + 20, HomeList.Height + 20), null);
            if (_mine.Count == 0)
            {
                ScreenKit.Wrapped(sb, Game1.Shibafont, Loc.En("realm_creator.you_haven_t_made_a_realm"), new Rectangle(HomeList.X + 30, HomeList.Y + 30, HomeList.Width - 60, 200), UITheme.TextMuted);
            }
            for (int i = 0; i < rows && i + _homeScroll < _mine.Count; i++)
            {
                var e = _mine[i + _homeScroll];
                var r = ScreenKit.Row(HomeList, i);
                bool s = i + _homeScroll == _homeSel;
                UITheme.Fill(sb, r, s ? UITheme.TabFill : UITheme.PanelFill * (ScreenKit.Hover(r) ? 0.95f : 0.7f));
                if (s)
                {
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, 6, r.Height), Teal);
                }
                ScreenKit.Draw(sb, Game1.Shibafont, e.Name, new Vector2(r.X + 30, r.Y + 8), UITheme.Text);
                string sub = e.Problem ?? Loc.En("realm_creator.level_version", ("level", e.Level), ("version", e.Version), ("gameVersion", e.GameVersion)) + (UploadStatus != null ? " - " + UploadStatus(new RealmBlueprint { Id = e.Id }) : "");
                ScreenKit.Draw(sb, Game1.BabyShibafont, sub, new Vector2(r.X + 30, r.Y + 50), e.Problem != null ? UITheme.Notice : UITheme.TextMuted);
                if (e.GameVersion != Game1.Version && e.Problem == null)
                {
                    ScreenKit.Lock(sb, new Vector2(r.Right - 40, r.Center.Y), UITheme.Notice);
                }
            }
            UITheme.Panel(sb, HomeDetail, Loc.En("realmwalker_screens.realm"));
            var sel = _homeSel >= 0 && _homeSel < _mine.Count ? _mine[_homeSel] : null;
            if (sel != null)
            {
                ScreenKit.Draw(sb, Game1.Shibafont, sel.Name, new Vector2(HomeDetail.X + 40, HomeDetail.Y + 80), Teal);
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, sel.Description, new Rectangle(HomeDetail.X + 40, HomeDetail.Y + 140, HomeDetail.Width - 80, 400), UITheme.Text);
                ScreenKit.Button(sb, HomeBtn(0), "Open");
                ScreenKit.Button(sb, HomeBtn(1), "Copy");
                ScreenKit.Button(sb, HomeBtn(2), Loc.EnLabel("button.delete"));
                if (UploadAction != null)
                {
                    ScreenKit.Button(sb, HomeBtn(3), "Upload...");
                }
            }
            // realm server account
            if (!Server.RealmServerClient.SignedIn)
            {
                ScreenKit.Button(sb, AccountRect, Loc.En("realm_creator.sign_in_to_the_realm_server"));
            }
            else
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realm_creator.realm_server", ("T", (Server.RealmServerClient.Name ?? Loc.En("realm_creator.no_name_yet"))), ("TB", (Server.RealmServerClient.IsAdmin ? (" " + Loc.En("realm_creator.administrator")) : Server.RealmServerClient.Role == "moderator" ? (" " + Loc.En("realm_creator.moderator")) : ""))), new Vector2(AccountRect.X, AccountRect.Y + 16), UITheme.TextMuted);
                ScreenKit.TextBox(sb, NameBox, _nameDraft, _nameFocus, Loc.En("realm_creator.lightrealm_name_3_20_characters"));
                ScreenKit.Button(sb, NameSave, Loc.En("realm_creator.set_name"));
            }
            ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
            ScreenKit.Button(sb, NewRect, Loc.En("realm_creator.new_realm"));
            if (!string.IsNullOrEmpty(_status))
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, _status, new Vector2(440, 1322), _statusColor);
            }
            CreatorUi.DrawModals(sb);
        }

        // the editor

        static readonly Rectangle TabStrip = new(80, 116, 2400, 64);
        static readonly Rectangle Left = new(80, 210, 620, 1060);
        static readonly Rectangle Center = new(730, 210, 1060, 1060);
        static readonly Rectangle Right = new(1820, 210, 660, 1060);
        static readonly Rectangle Wide = new(730, 210, 1750, 1060);
        static Rectangle Bar(int i) => new(2560 - 80 - (i + 1) * 300, 1300, 280, 72);   // 0 = rightmost
        static Rectangle UndoRect => new(420, 1300, 220, 72);
        static bool WideInspector => Tab >= 4 && Tab <= 7 || Tab == 0;
        static Rectangle InspectorRect => WideInspector ? Wide : Right;

        public static void Update(Game1 game)
        {
            string st = Game1.GameState;
            if (st == PlayMenu)
            {
                UpdatePlay(game);
                return;
            }
            if (st == Home)
            {
                UpdateHome(game);
                return;
            }
            if (R == null)
            {
                OpenHome();
                return;
            }
            if (CutscenePlayer.Update(game))
            {
                return; // the Play preview of a cutscene
            }
            if (CreatorUi.UpdateModals())
            {
                return;
            }
            bool ctrl = Keyboard.GetState().IsKeyDown(K.LeftControl) || Keyboard.GetState().IsKeyDown(K.RightControl);

            for (int i = 0; i < Tabs.Length; i++)
                if (ScreenKit.Pressed(ScreenKit.Tab(TabStrip, i, Tabs.Length)))
                {
                    CreatorUi.Unfocus();
                    _trail.Clear();
                    Tab = i;
                    _listScroll = 0;
                    _insp.Scroll = 0;
                    if (i == 9)
                    {
                        RunValidate();
                    }
                }

            if (ctrl && ScreenKit.Key(K.S))
            {
                Save();
            }
            if (ctrl && ScreenKit.Key(K.Z) && CreatorUi.FocusKey == null)
            {
                Undo();
            }
            if (ScreenKit.Pressed(UndoRect))
            {
                Undo();
            }
            if (ScreenKit.Pressed(Bar(2)))
            {
                Tab = 9;
                RunValidate();
            }
            if (ScreenKit.Pressed(Bar(1)))
            {
                Save();
            }
            if (ScreenKit.Pressed(Bar(0)))
            {
                TestPlay();
            }
            if (_trail.Count > 0 && ScreenKit.Key(K.Escape) && CreatorUi.FocusKey == null && !PixelEditor.Busy)
            {
                Back();
                return;
            }
            if (ScreenKit.Pressed(ScreenKit.BackRect) || (ScreenKit.Key(K.Escape) && CreatorUi.FocusKey == null && !PixelEditor.Busy))
            {
                if (_dirty)
                {
                    CreatorUi.Confirm(Loc.En("realm_creator.leave_without_saving_your_changes_since"), () => { R = null; OpenHome(); });
                }
                else
                {
                    R = null;
                    OpenHome();
                }
                return;
            }

            switch (Tab)
            {
                case 1: UpdateWorld(); break;
                case 2: UpdateDistrict(); break;
                case 3: UpdateStructure(); break;
                case 4: UpdateList(PeopleItems()); break;
                case 5: UpdateList(ItemItems()); break;
                case 6: UpdateList(ContentItems()); break;
                case 7: UpdateList(StoryItems()); break;
                case 8: UpdateTextures(); break;
                case 9: UpdateValidate(); return;
                case ScriptsTab: UpdateScripts(); return;
            }
            var target = Tab == 0 ? R : Sel;
            if (target != null)
            {
                CreatorUi.Inspector(null, InspectorRect, Fields(target), _insp, Key(target), Changing, Drill);
            }
        }

        static string Key(object o) => o?.GetHashCode().ToString() ?? "none";

        public static void Select(object o) { _trail.Clear(); SelectCore(o); }

        static void SelectCore(object o)
        {
            CreatorUi.Unfocus();
            Sel = o; _insp.Scroll = 0;
            if (o is RealmDistrict d)
            {
                _district = d;
            }
            if (o is RealmTextureData t)
            {
                PixelEditor.Load(t);
            }
        }

        public static void Draw(SpriteBatch sb)
        {
            ScreenKit.Background(sb);
            string st = Game1.GameState;
            if (st == PlayMenu)
            {
                ScreenKit.Breadcrumb(sb, UITheme.Accent, "Play");
                ScreenKit.Card(sb, PlayCard(0), Loc.En("realmwalker_screens.new_game"), Loc.En("realm_creator.uncharted_or_realmwalker_alone_or_with"), false, true, UITheme.Accent);
                ScreenKit.Card(sb, PlayCard(1), Loc.En("realm_creator.join_game"), Loc.En("realm_creator.join_a_friend_s_game_with"), false, true, UITheme.Accent);
                ScreenKit.Card(sb, PlayCard(2), Loc.EnLabel("button.load_game"), Loc.En("realm_creator.carry_on_from_a_save"), false, true, UITheme.Accent);
                for (int i = 0; i < Extras.Length; i++) ScreenKit.Button(sb, ExtraRect(i), Extras[i]);
                ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
                return;
            }
            if (st == Home)
            {
                DrawHome(sb);
                return;
            }
            if (R == null)
            {
                return;
            }

            var crumbs = new List<string> { Loc.En("realm_creator.realm_creator"), (R.Name ?? "") + (_dirty ? " *" : ""), Tabs[Tab] };
            if (Sel != null && Tab != 0)
            {
                crumbs.Add(Describe(Sel));
            }
            ScreenKit.Breadcrumb(sb, Teal, crumbs.ToArray());
            ScreenKit.Tabs(sb, TabStrip, Tabs, Tab, Teal);

            switch (Tab)
            {
                case 1: DrawWorld(sb); break;
                case 2: DrawDistrict(sb); break;
                case 3: DrawStructure(sb); break;
                case 4: DrawList(sb, PeopleItems(), Loc.En("realm_creator.everyone_in_the_realm")); break;
                case 5: DrawList(sb, ItemItems(), Loc.En("realm_creator.every_item_placed_in_the_realm")); break;
                case 6: DrawList(sb, ContentItems(), Loc.En("realm_creator.civilizations_races_materials_factions_groups")); break;
                case 7: DrawList(sb, StoryItems(), Loc.En("realm_creator.quests_conversations_books_cutscenes_and_sounds")); break;
                case 8: DrawTextures(sb); break;
                case 9: DrawValidate(sb); break;
                case ScriptsTab: DrawScripts(sb); break;
            }
            if (Tab != 9 && Tab != ScriptsTab)
            {
                var target = Tab == 0 ? R : Sel;
                var ir = InspectorRect;
                UITheme.Panel(sb, new Rectangle(ir.X - 10, ir.Y - 10, ir.Width + 20, ir.Height + 20), null);
                if (target != null)
                {
                    CreatorUi.Inspector(sb, ir, Fields(target), _insp, Key(target), Changing, Drill);
                }
                else
                {
                    ScreenKit.Wrapped(sb, Game1.BabyShibafont, Loc.En("realm_creator.select_something_to_edit_it_here"), new Rectangle(ir.X + 20, ir.Y + 20, ir.Width - 40, 100), UITheme.TextMuted);
                }
            }

            ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
            ScreenKit.Button(sb, UndoRect, Loc.En("realm_creator.undo"), _undo.Count > 0);
            ScreenKit.Button(sb, Bar(2), Loc.En("realm_creator.validate"));
            ScreenKit.Button(sb, Bar(1), _dirty ? Loc.En("realm_creator.save") : "Save");
            ScreenKit.Button(sb, Bar(0), Loc.En("realm_creator.test_play"));
            if (!string.IsNullOrEmpty(_status))
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(_status, 1100), new Vector2(680, 1322), _statusColor);
            }
            CreatorUi.DrawModals(sb);
            if (CutscenePlayer.Playing)
            {
                CutscenePlayer.Draw(sb);
            }
        }

        static string Describe(object o) => o switch
        {
            RealmLocation l => CreatorModel.Label(l),
            RealmDistrict d => "District " + d.Id,
            RealmStructure s => CreatorModel.Label(s),
            RealmRoom r => "Room " + r.Id,
            RealmArchitect a => CreatorModel.Label(a),
            RealmObject x => CreatorModel.Label(x),
            RealmScript s => Loc.En("realm_creator.script") + s.Hook + ")",
            RealmCivilization c => "Civilization " + (string.IsNullOrEmpty(c.Name) ? c.Id : c.Name),
            RealmRace r => "Race " + r.Name,
            RealmMaterial m => "Material " + m.Name,
            RealmFaction f => "Faction " + f.Name,
            RealmGroup g => "Group " + g.Name,
            RealmQuest q => (Loc.En("realm_creator.quest") + " ") + q.Name,
            RealmObjective ob => (Loc.En("realm_creator.objective") + " ") + ob.Id,
            RealmObstacle ro => (Loc.En("realm_creator.obstacle") + " ") + ro.Module,
            RealmDialogue d => (Loc.En("realm_creator.dialogue") + " ") + d.Id,
            RealmDialogueNode n => (Loc.En("realm_creator.node") + " ") + n.Id,
            RealmDialogueChoice c => "Choice",
            RealmBook b => "Book " + b.Title,
            RealmCutscene c => (Loc.En("realm_creator.cutscene") + " ") + (string.IsNullOrEmpty(c.Name) ? c.Id : c.Name),
            RealmCutsceneFrame => "Frame",
            RealmSound s => "Sound " + (string.IsNullOrEmpty(s.Name) ? s.Id : s.Name),
            RealmTextureData t => "Texture " + t.Id,
            RealmDoor d => (Loc.En("realm_creator.door_to") + " ") + d.To,
            RealmAttire a => (Loc.En("realm_creator.attire") + " ") + a.Type,
            AdvancedItem ai => (Loc.En("realm_creator.advanced") + " ") + CreatorModel.Label(ai.Ob),
            _ => "",
        };

        // generic master list (left)

        sealed class Item { public string Label; public object Obj; public bool Header; public Func<object> Add; }

        static void UpdateList(List<Item> items)
        {
            int rows = Left.Height / 60;
            if (ScreenKit.Hover(Left) && ScreenKit.Scroll != 0)
            {
                _listScroll = Math.Clamp(_listScroll + ScreenKit.Scroll * 3, 0, Math.Max(0, items.Count - rows));
            }
            for (int i = 0; i < rows && i + _listScroll < items.Count; i++)
            {
                var it = items[i + _listScroll];
                var r = new Rectangle(Left.X, Left.Y + i * 60, Left.Width, 54);
                if (it.Header && it.Add != null && ScreenKit.Pressed(new Rectangle(r.Right - 120, r.Y, 120, 54)))
                {
                    Changing();
                    var o = it.Add();
                    if (o != null)
                    {
                        Select(o);
                    }
                    return;
                }
                if (!it.Header && ScreenKit.Pressed(r))
                {
                    Select(it.Obj);
                    return;
                }
            }
        }

        static void DrawList(SpriteBatch sb, List<Item> items, string title)
        {
            UITheme.Panel(sb, new Rectangle(Left.X - 10, Left.Y - 10, Left.Width + 20, Left.Height + 20), null);
            int rows = Left.Height / 60;
            if (items.Count == 0)
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, title + Loc.En("realm_creator.none_yet"), new Rectangle(Left.X + 20, Left.Y + 20, Left.Width - 40, 120), UITheme.TextMuted);
            }
            for (int i = 0; i < rows && i + _listScroll < items.Count; i++)
            {
                var it = items[i + _listScroll];
                var r = new Rectangle(Left.X, Left.Y + i * 60, Left.Width, 54);
                if (it.Header)
                {
                    ScreenKit.Draw(sb, Game1.Shibafont, it.Label, new Vector2(r.X + 8, r.Y + 8), Teal);
                    if (it.Add != null)
                    {
                        ScreenKit.Button(sb, new Rectangle(r.Right - 120, r.Y, 120, 54), Loc.En("creator_ui.add"));
                    }
                    continue;
                }
                bool s = it.Obj == Sel;
                UITheme.Fill(sb, r, s ? UITheme.TabFill : UITheme.PanelFill * (ScreenKit.Hover(r) ? 0.95f : 0.6f));
                if (s)
                {
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, 6, r.Height), Teal);
                }
                ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(it.Label, r.Width - 40), new Vector2(r.X + 20, r.Y + 12), UITheme.Text);
            }
        }

        static List<Item> PeopleItems() => CreatorModel.Architects(R).Select(x => new Item
        {
            Obj = x.a, Label = $"{CreatorModel.Label(x.a)} - L{x.a.Level} {x.a.Race}{(x.a.Boss ? " BOSS" : x.a.Hostile ? " hostile" : "")} - {CreatorModel.Label(x.l)}{(x.s != null ? " / " + CreatorModel.Label(x.s) : "")}",
        }).ToList();

        static List<Item> ItemItems() => CreatorModel.Objects(R).Select(x => new Item { Obj = x.o, Label = $"{CreatorModel.Label(x.o)} - {x.where}" }).ToList();

        static List<Item> ContentItems()
        {
            var l = new List<Item>();
            l.Add(new Item { Header = true, Label = "Civilizations", Add = () => { var c = new RealmCivilization { Id = CreatorModel.NewId(R, "civ"), Race = "luminarch" }; R.Civilizations.Add(c); return c; } });
            l.AddRange(R.Civilizations.Select(c => new Item { Obj = c, Label = $"{(string.IsNullOrEmpty(c.Name) ? c.Id : c.Name)} ({c.Race})" }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.races"), Add = () => { var r = new RealmRace { Id = CreatorModel.NewId(R, "race"), Name = Loc.En("realm_creator.new_race") }; R.Races.Add(r); return r; } });
            l.AddRange(R.Races.Select(r => new Item { Obj = r, Label = $"{r.Name} (from {r.Base})" }));
            l.Add(new Item { Header = true, Label = "Materials", Add = () => { var m = new RealmMaterial { Id = CreatorModel.NewId(R, "mat"), Name = Loc.En("realm_creator.new_material") }; R.Materials.Add(m); return m; } });
            l.AddRange(R.Materials.Select(m => new Item { Obj = m, Label = $"{m.Name} (from {m.Base})" }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.factions"), Add = () => { var f = new RealmFaction { Id = CreatorModel.NewId(R, "faction"), Name = Loc.En("realm_creator.new_faction"), Civilization = R.Civilizations.FirstOrDefault()?.Id ?? "" }; R.Factions.Add(f); return f; } });
            l.AddRange(R.Factions.Select(f => new Item { Obj = f, Label = $"{f.Name} ({f.Members.Count} members)" }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.groups"), Add = () => { var g = new RealmGroup { Id = CreatorModel.NewId(R, "group"), Name = Loc.En("realm_creator.new_group") }; R.Groups.Add(g); return g; } });
            l.AddRange(R.Groups.Select(g => new Item { Obj = g, Label = $"{g.Name} ({g.Members.Count} members)" }));
            return l;
        }

        static List<Item> StoryItems()
        {
            var l = new List<Item>();
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.quests"), Add = () => { var q = new RealmQuest { Id = CreatorModel.NewId(R, "quest"), Name = Loc.En("realm_creator.new_quest") }; R.Quests.Add(q); return q; } });
            l.AddRange(R.Quests.Select(q => new Item { Obj = q, Label = $"{q.Name} ({q.Objectives.Count} objectives)" }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.dialogue"), Add = () => { var d = new RealmDialogue { Id = CreatorModel.NewId(R, "talk"), Start = "n1" }; d.Nodes.Add(new RealmDialogueNode { Id = "n1", Text = Loc.En("realm_creator.hello_traveller") }); R.Dialogues.Add(d); return d; } });
            l.AddRange(R.Dialogues.Select(d => new Item { Obj = d, Label = $"{d.Id} ({d.Nodes.Count} lines)" }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.books"), Add = () => { var b = new RealmBook { Id = CreatorModel.NewId(R, "book"), Title = Loc.En("realm_creator.untitled") }; R.Books.Add(b); return b; } });
            l.AddRange(R.Books.Select(b => new Item { Obj = b, Label = b.Title }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.cutscenes"), Add = () => { var c = new RealmCutscene { Id = CreatorModel.NewId(R, "cutscene"), Name = Loc.En("realm_creator.new_cutscene") }; c.Frames.Add(new RealmCutsceneFrame { Caption = Loc.En("realm_creator.long_ago") }); R.Cutscenes.Add(c); return c; } });
            l.AddRange(R.Cutscenes.Select(c => new Item { Obj = c, Label = $"{(string.IsNullOrEmpty(c.Name) ? c.Id : c.Name)} ({c.Frames.Count} frames)" }));
            l.Add(new Item { Header = true, Label = Loc.En("realm_creator.sounds"), Add = () => { var s = new RealmSound { Id = CreatorModel.NewId(R, "sound"), Name = Loc.En("realm_creator.new_sound") }; R.Sounds.Add(s); return s; } });
            l.AddRange(R.Sounds.Select(s => new Item { Obj = s, Label = $"{(string.IsNullOrEmpty(s.Name) ? s.Id : s.Name)}{(string.IsNullOrEmpty(s.Data) ? (" " + Loc.En("realm_creator.empty")) : $" ({s.Data.Length * 3 / 4 / 1024} KB)")}" }));
            return l;
        }

        // World tab

        enum WorldTool { Select, Location, Paint }
        static WorldTool _wtool = WorldTool.Select;
        static string _brush = "forest";
        static Rectangle WToolRect(int i) => new(Left.X + i * 210, Left.Y, 200, 60);
        static Rectangle BiomeRect(int i) => new(Left.X + (i % 2) * 310, Left.Y + 80 + (i / 2) * 64, 300, 56);
        static Rectangle LocRow(int i) => new(Left.X, Left.Y + 520 + i * 56, Left.Width, 50);
        // the map is drawn the way the game's world map is
        const float HexX = 13f, HexZ = 10f, HexTile = 12f;
        static float HexScale => Math.Min((Center.Width - 8) / (R.Map.Width * HexX + HexX / 2), (Center.Height - 50) / ((R.Map.Length - 1) * HexZ + HexTile));

        public static Action<SpriteBatch, string, Rectangle, Color> DrawBiomeTile;

        static Rectangle TileRect(int x, int z)
        {
            float k = HexScale;
            float px = Center.X + x * HexX * k + (z % 2 == 1 ? HexX * k / 2 : 0), pz = Center.Y + z * HexZ * k;
            int size = (int)Math.Ceiling(HexTile * k);
            return new Rectangle((int)px, (int)pz, size, size);
        }

        static (int x, int z)? TileUnderMouse()
        {
            float k = HexScale, best = float.MaxValue; (int, int)? hit = null;
            var m = ScreenKit.Mouse;
            int zGuess = (int)((m.Y - Center.Y) / (HexZ * k));
            for (int z = Math.Max(0, zGuess - 1); z <= Math.Min(R.Map.Length - 1, zGuess + 1); z++)
                for (int x = 0; x < R.Map.Width; x++)
                {
                    var c = TileRect(x, z).Center;
                    float d = (c.X - m.X) * (c.X - m.X) + (c.Y - m.Y) * (c.Y - m.Y);
                    if (d < best)
                    {
                        best = d;
                        hit = (x, z);
                    }
                }
            return hit != null && best <= (HexTile * k * 0.62f) * (HexTile * k * 0.62f) ? hit : null;
        }

        static void UpdateWorld()
        {
            for (int i = 0; i < 3; i++)
            {
                if (ScreenKit.Pressed(WToolRect(i)))
                {
                    _wtool = (WorldTool)i;
                }
            }
            if (_wtool == WorldTool.Paint)
            {
                for (int i = 0; i < CreatorModel.Biomes.Length; i++)
                {
                    if (ScreenKit.Pressed(BiomeRect(i)))
                    {
                        _brush = CreatorModel.Biomes[i];
                    }
                }
            }
            var locs = R.Locations;
            for (int i = 0; i < locs.Count && i < 9; i++)
            {
                if (_wtool != WorldTool.Paint && ScreenKit.Pressed(LocRow(i)))
                {
                    Select(locs[i]);
                }
            }

            var under = TileUnderMouse();
            if (under == null)
            {
                return;
            }
            var (x, z) = under.Value;
            bool held = Game1.currentMouseState.LeftButton == ButtonState.Pressed;
            if (_wtool == WorldTool.Paint && held)
            {
                if (CreatorModel.BiomeAt(R, x, z) != _brush)
                {
                    if (ScreenKit.Click)
                    {
                        Changing();
                    }
                    else
                    {
                        _dirty = true;
                    }
                    CreatorModel.Paint(R, x, z, _brush);
                }
                return;
            }
            if (!ScreenKit.Click)
            {
                return;
            }
            var at = CreatorModel.LocationAt(R, x, z);
            if (at != null)
            {
                Select(at);
                return;
            }
            if (_wtool == WorldTool.Location)
            {
                Changing();
                var l = CreatorModel.AddLocation(R, x, z);
                if (l != null)
                {
                    Select(l);
                    Status(Loc.En("realm_creator.added_a_location_at", ("x", x), ("z", z)));
                }
            }
        }

        static readonly Dictionary<string, Color> BiomeColors = new()
        {
            ["plains"] = new Color(124, 168, 82), ["forest"] = new Color(44, 110, 52), ["lightforest"] = new Color(86, 142, 70),
            ["desert"] = new Color(214, 190, 120), ["mountain"] = new Color(120, 112, 104), ["snowpeak"] = new Color(230, 234, 240),
            ["taiga"] = new Color(70, 110, 96), ["tundra"] = new Color(176, 186, 170), ["ocean"] = new Color(40, 76, 148),
            ["ethereal"] = new Color(160, 120, 210), ["water"] = new Color(70, 120, 190), ["void"] = new Color(14, 12, 20),
        };
        static Color BiomeColor(string b) => BiomeColors.TryGetValue(b ?? "", out var c) ? c : Color.Gray;

        static void DrawWorld(SpriteBatch sb)
        {
            string[] tools = { "Select", "Location", "Paint" };
            for (int i = 0; i < 3; i++) ScreenKit.Button(sb, WToolRect(i), tools[i], true, (int)_wtool == i, Teal);
            if (_wtool == WorldTool.Paint)
            {
                for (int i = 0; i < CreatorModel.Biomes.Length; i++)
                {
                    var r = BiomeRect(i);
                    ScreenKit.Button(sb, r, "   " + CreatorModel.Biomes[i], true, _brush == CreatorModel.Biomes[i], Teal);
                    UITheme.Fill(sb, new Rectangle(r.X + 10, r.Y + 14, 28, 28), BiomeColor(CreatorModel.Biomes[i]));
                }
            }
            else
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, _wtool == WorldTool.Location ? Loc.En("realm_creator.click_an_empty_tile_to_add") : Loc.En("realm_creator.click_a_location_to_select_it"), new Rectangle(Left.X, Left.Y + 80, Left.Width, 160), UITheme.TextMuted);
            }
            if (_wtool != WorldTool.Paint)
            {
                ScreenKit.Draw(sb, Game1.Shibafont, "Locations", new Vector2(Left.X, Left.Y + 470), Teal);
                for (int i = 0; i < R.Locations.Count && i < 9; i++)
                {
                    var l = R.Locations[i]; var r = LocRow(i);
                    ScreenKit.Button(sb, r, CreatorUi.Clip($"{CreatorModel.Label(l)} ({l.Type}){(l.Id == R.Gateway ? (" " + Loc.En("realm_creator.gateway")) : "")}", r.Width - 20), true, Sel == l, Teal);
                }
            }
            float k = HexScale;
            for (int z = 0; z < R.Map.Length; z++)
                for (int x = 0; x < R.Map.Width; x++)
                {
                    string b = CreatorModel.BiomeAt(R, x, z);
                    var tr = TileRect(x, z);
                    if (DrawBiomeTile != null)
                    {
                        // void is drawn as the void tile, dimmed, so you can see where it is
                        if (b == "void")
                        {
                            DrawBiomeTile(sb, "void", tr, Color.White * 0.35f);
                        }
                        else
                        {
                            DrawBiomeTile(sb, b == "water" ? "ocean" : b, tr, b == "water" ? new Color(170, 210, 255) : Color.White);
                        }
                    }
                    else
                    {
                        UITheme.Fill(sb, new Rectangle(tr.X + tr.Width / 6, tr.Y, tr.Width * 2 / 3, tr.Height), BiomeColor(b));
                    }
                }
            foreach (var l in R.Locations)
            {
                var r = TileRect(l.X, l.Z);
                bool gate = l.Id == R.Gateway;
                UITheme.Diamond(sb, new Vector2(r.Center.X, r.Center.Y), HexTile * k * 0.7f, gate ? ScreenKit.RealmwalkerColor : l == Sel ? Teal : Color.White, ring: !gate);
            }
            var hover = TileUnderMouse();
            if (hover != null)
            {
                var (x, z) = hover.Value;
                if (DrawBiomeTile != null)
                {
                    DrawBiomeTile(sb, "outline", TileRect(x, z), Color.White);
                }
                else
                {
                    UITheme.Outline(sb, TileRect(x, z), Color.White, 2);
                }
                ScreenKit.Draw(sb, Game1.BabyShibafont, $"({x},{z}) {CreatorModel.BiomeAt(R, x, z)}", new Vector2(Center.X, Center.Bottom - 40), UITheme.Text);
            }
        }

        // District tab

        enum DistrictTool { Select, Structure, Person, Item, Biome }
        static DistrictTool _dtool = DistrictTool.Select;
        static Rectangle DToolRect(int i) => new(Center.X + i * 212, Center.Y, 204, 60);
        static Rectangle Cell(int x, int z) => new(Center.X + 80 + x * 130, Center.Y + 90 + z * 130, 124, 124);
        static Rectangle DistRow(int i) => new(Left.X, Left.Y + i * 58, Left.Width, 52);

        static List<(RealmLocation l, RealmDistrict d)> AllDistricts() => R.Locations.SelectMany(l => l.Districts.Select(d => (l, d))).ToList();

        static void UpdateDistrict()
        {
            var ds = AllDistricts();
            if (_district == null || !ds.Any(x => x.d == _district))
            {
                _district = ds.FirstOrDefault().d;
            }
            for (int i = 0; i < ds.Count && i < 18; i++)
            {
                if (ScreenKit.Pressed(DistRow(i)))
                {
                    _district = ds[i].d;
                    Select(ds[i].d);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                if (ScreenKit.Pressed(DToolRect(i)))
                {
                    _dtool = (DistrictTool)i;
                }
            }
            if (_district == null)
            {
                return;
            }
            bool isGate = ds.First(x => x.d == _district).l.Id == R.Gateway;
            for (int z = 0; z < 7; z++)
                for (int x = 0; x < 7; x++)
                {
                    if (!ScreenKit.Pressed(Cell(x, z)))
                    {
                        continue;
                    }
                    var d = _district;
                    switch (_dtool)
                    {
                        case DistrictTool.Select:
                        {
                            object pick = CreatorModel.StructureAt(d, x, z) ?? (object)d.Architects.FirstOrDefault(a => a.X == x && a.Z == z) ?? d.Objects.FirstOrDefault(o => o.X == x && o.Z == z);
                            Select(pick ?? (object)d);
                            break;
                        }
                        case DistrictTool.Structure:
                            if (isGate)
                            {
                                Status(Loc.En("realm_creator.the_gateway_must_stay_empty"), UITheme.Notice);
                                break;
                            }
                            if (CreatorModel.StructureAt(d, x, z) != null)
                            {
                                Select(CreatorModel.StructureAt(d, x, z));
                                break;
                            }
                            Changing(); Select(CreatorModel.AddStructure(R, d, x, z)); break;
                        case DistrictTool.Person:
                            if (isGate)
                            {
                                Status(Loc.En("realm_creator.the_gateway_must_stay_empty"), UITheme.Notice);
                                break;
                            }
                            { Changing(); var a = CreatorModel.NewArchitect(R, x, z); d.Architects.Add(a); Select(a); }
                            break;
                        case DistrictTool.Item:
                            if (isGate)
                            {
                                Status(Loc.En("realm_creator.the_gateway_must_stay_empty"), UITheme.Notice);
                                break;
                            }
                            { Changing(); var o = CreatorModel.NewObject(R, "chest", x, z); d.Objects.Add(o); Select(o); }
                            break;
                        case DistrictTool.Biome:
                        {
                            Changing();
                            var b = d.Blocks.FirstOrDefault(bb => bb.X == x && bb.Z == z);
                            if (b == null)
                            {
                                d.Blocks.Add(b = new RealmBlock { X = x, Z = z });
                            }
                            int k = Array.IndexOf(CreatorModel.Biomes, b.Biome);
                            b.Biome = k + 1 >= CreatorModel.Biomes.Length ? "" : CreatorModel.Biomes[k + 1];
                            if (b.Biome == "")
                            {
                                d.Blocks.Remove(b);
                            }
                            break;
                        }
                    }
                }
        }

        static void DrawDistrict(SpriteBatch sb)
        {
            var ds = AllDistricts();
            UITheme.Panel(sb, new Rectangle(Left.X - 10, Left.Y - 10, Left.Width + 20, Left.Height + 20), null);
            for (int i = 0; i < ds.Count && i < 18; i++)
                ScreenKit.Button(sb, DistRow(i), CreatorUi.Clip($"{CreatorModel.Label(ds[i].l)} / {(string.IsNullOrEmpty(ds[i].d.Name) ? ds[i].d.Id : ds[i].d.Name)}", Left.Width - 30), true, ds[i].d == _district, Teal);
            string[] tools = { "Select", "Structure", "Person", "Item", Loc.En("realm_creator.block_biome") };
            for (int i = 0; i < 5; i++) ScreenKit.Button(sb, DToolRect(i), tools[i], true, (int)_dtool == i, Teal);
            if (_district == null)
            {
                return;
            }
            var d = _district;
            var loc = ds.First(x => x.d == d).l;
            for (int z = 0; z < 7; z++)
                for (int x = 0; x < 7; x++)
                {
                    var c = Cell(x, z);
                    var block = d.Blocks.FirstOrDefault(b => b.X == x && b.Z == z);
                    UITheme.Fill(sb, c, BiomeColor(block?.Biome is { Length: > 0 } bb ? bb : (string.IsNullOrEmpty(loc.Biome) ? CreatorModel.BiomeAt(R, loc.X, loc.Z) : loc.Biome)) * 0.8f);
                    var s = CreatorModel.StructureAt(d, x, z);
                    if (s != null)
                    {
                        UITheme.Fill(sb, new Rectangle(c.X + 10, c.Y + 10, c.Width - 20, c.Height - 50), new Color(90, 70, 60));
                        ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(CreatorModel.Label(s), c.Width - 8), new Vector2(c.X + 4, c.Bottom - 36), UITheme.Text);
                        if (s == Sel)
                        {
                            UITheme.Outline(sb, c, Teal, 4);
                        }
                    }
                    int n = 0;
                    foreach (var a in d.Architects.Where(a => a.X == x && a.Z == z))
                    {
                        UITheme.Diamond(sb, new Vector2(c.X + 20 + n * 22, c.Y + 22), 18, a.Boss ? UITheme.Danger : a.Hostile ? UITheme.Notice : Color.White);
                        if (a == Sel)
                        {
                            UITheme.Outline(sb, c, Teal, 4);
                        }
                        n++;
                    }
                    foreach (var o in d.Objects.Where(o => o.X == x && o.Z == z))
                    {
                        UITheme.Fill(sb, new Rectangle(c.Right - 26 - (n % 4) * 18, c.Y + 12, 12, 12), Color.Gold);
                        if (o == Sel)
                        {
                            UITheme.Outline(sb, c, Teal, 4);
                        }
                        n++;
                    }
                    if (x == 3 && z == 3 && loc.Id == R.Gateway)
                    {
                        UITheme.Diamond(sb, new Vector2(c.Center.X, c.Center.Y), 60, ScreenKit.RealmwalkerColor, ring: true);
                    }
                    if (ScreenKit.Hover(c))
                    {
                        UITheme.Outline(sb, c, Color.White, 2);
                    }
                }
            ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realm_creator.7_x_7_blocks_white_people", ("label", CreatorModel.Label(loc))), new Vector2(Center.X + 80, Center.Y + 90 + 7 * 130 + 6), UITheme.TextMuted);
        }

        // Structure tab

        static RealmStructure _structure;
        static Rectangle RoomBox(int i) => new(Center.X + 40 + (i % 4) * 255, Center.Y + 90 + (i / 4) * 200, 230, 150);
        static Rectangle AddRoomRect => new(Center.X + 40, Center.Y, 300, 60);

        static void UpdateStructure()
        {
            var all = CreatorModel.Structures(R).ToList();
            if (Sel is RealmStructure s0)
            {
                _structure = s0;
            }
            if (_structure == null || !all.Any(x => x.s == _structure))
            {
                _structure = all.FirstOrDefault().s;
            }
            for (int i = 0; i < all.Count && i < 18; i++)
            {
                if (ScreenKit.Pressed(DistRow(i)))
                {
                    Select(all[i].s);
                    _structure = all[i].s;
                }
            }
            if (_structure == null)
            {
                return;
            }
            if (ScreenKit.Pressed(AddRoomRect))
            {
                Changing();
                var parent = Sel as RealmRoom;
                Select(CreatorModel.AddRoom(R, _structure, parent != null && _structure.Rooms.Contains(parent) ? parent : null));
            }
            for (int i = 0; i < _structure.Rooms.Count && i < 16; i++)
            {
                if (ScreenKit.Pressed(RoomBox(i)))
                {
                    Select(_structure.Rooms[i]);
                }
            }
        }

        static void DrawStructure(SpriteBatch sb)
        {
            var all = CreatorModel.Structures(R).ToList();
            UITheme.Panel(sb, new Rectangle(Left.X - 10, Left.Y - 10, Left.Width + 20, Left.Height + 20), null);
            if (all.Count == 0)
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, Loc.En("realm_creator.no_structures_yet_place_one_on"), new Rectangle(Left.X + 20, Left.Y + 20, Left.Width - 40, 120), UITheme.TextMuted);
            }
            for (int i = 0; i < all.Count && i < 18; i++)
                ScreenKit.Button(sb, DistRow(i), CreatorUi.Clip($"{CreatorModel.Label(all[i].s)} - {CreatorModel.Label(all[i].l)}", Left.Width - 30), true, all[i].s == _structure, Teal);
            if (_structure == null)
            {
                return;
            }
            ScreenKit.Button(sb, AddRoomRect, Sel is RealmRoom ? Loc.En("realm_creator.room_off_this_one") : Loc.En("realm_creator.room_2"));
            var rooms = _structure.Rooms;
            // doors as lines between room boxes
            for (int i = 0; i < rooms.Count && i < 16; i++)
                foreach (var door in rooms[i].Doors)
                {
                    int j = rooms.FindIndex(r => r.Id == door.To);
                    if (j < 0 || j >= 16)
                    {
                        continue;
                    }
                    UITheme.Line(sb, RoomBox(i).Center.ToVector2(), RoomBox(j).Center.ToVector2(), Color.Gold, 4);
                }
            for (int i = 0; i < rooms.Count && i < 16; i++)
            {
                var r = RoomBox(i); var room = rooms[i];
                UITheme.Panel(sb, r, null, false, room == Sel ? Teal : UITheme.EdgeDim);
                ScreenKit.Draw(sb, Game1.BabyShibafont, (i == 0 ? (Loc.En("realm_creator.entrance") + " ") : "") + room.Id, new Vector2(r.X + 12, r.Y + 10), i == 0 ? ScreenKit.RealmwalkerColor : UITheme.Text);
                ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realm_creator.people_items", ("architects", room.Architects.Count), ("objects", room.Objects.Count)), new Vector2(r.X + 12, r.Y + 50), UITheme.TextMuted);
                ScreenKit.Draw(sb, Game1.BabyShibafont, string.Join(", ", room.Doors.Select(d => d.Direction)), new Vector2(r.X + 12, r.Y + 90), UITheme.TextFaint);
            }
            if (_structure.Texture is { Length: > 0 } tex && R.Textures.FirstOrDefault(t => t.Id == tex) is RealmTextureData td)
            {
                sb.Draw(RealmTextures.Get(PixelEditor.Cached(td), UITheme.Pixel.GraphicsDevice), new Rectangle(Center.Right - 240, Center.Y, 200, 200), Color.White);
            }
        }

        // Scripts tab: every script in the realm, one editor

        sealed class ScriptRef
        {
            public string Owner, Hook;
            public object OwnerObj;
            public RealmScript Script;          // hook scripts
            public List<RealmScript> List;      // ... and the list it's in
            public Func<string> Get; public Action<string> Set;
            public bool Expression;             // a condition: one expression
        }

        static int _scriptSel = -1, _scriptScroll, _fnScroll;
        static readonly CodeEditor _code = new();
        static ScriptRef _loaded;
        static bool _codeTouched;
        static string _fnHover = "";

        static List<ScriptRef> AllScripts()
        {
            var l = new List<ScriptRef>();
            void Add(string owner, object o, List<RealmScript> list)
            {
                foreach (var s in list) l.Add(new ScriptRef { Owner = owner, OwnerObj = o, Script = s, List = list, Hook = s.Hook, Get = () => s.Source, Set = v => s.Source = v });
            }
            foreach (var loc in R.Locations) Add("Location " + CreatorModel.Label(loc), loc, loc.Scripts);
            foreach (var (s, _, _) in CreatorModel.Structures(R)) Add("Structure " + CreatorModel.Label(s), s, s.Scripts);
            foreach (var x in CreatorModel.Architects(R)) Add("Person " + CreatorModel.Label(x.a), x.a, x.a.Scripts);
            foreach (var x in CreatorModel.Objects(R)) Add("Item " + CreatorModel.Label(x.o), x.o, x.o.Scripts);
            foreach (var q in R.Quests) Add((Loc.En("realm_creator.quest") + " ") + q.Name, q, q.Scripts);
            foreach (var d in R.Dialogues)
                foreach (var n in d.Nodes)
                    foreach (var ch in n.Choices)
                    {
                        var c = ch;
                        if (!string.IsNullOrWhiteSpace(c.Condition))
                        {
                            l.Add(new ScriptRef { Owner = $"Reply \"{c.Text}\" ({d.Id}/{n.Id})", OwnerObj = c, Hook = "condition", Expression = true, Get = () => c.Condition, Set = v => c.Condition = v });
                        }
                        if (!string.IsNullOrWhiteSpace(c.Effect))
                        {
                            l.Add(new ScriptRef { Owner = $"Reply \"{c.Text}\" ({d.Id}/{n.Id})", OwnerObj = c, Hook = "choice", Get = () => c.Effect, Set = v => c.Effect = v });
                        }
                    }
            return l;
        }

        // everything a script can be put on, for New Script
        static List<(string Label, List<RealmScript> List, string Hook)> ScriptOwners()
        {
            var l = new List<(string, List<RealmScript>, string)>();
            foreach (var loc in R.Locations) l.Add(("Location " + CreatorModel.Label(loc), loc.Scripts, "enter"));
            foreach (var (s, _, _) in CreatorModel.Structures(R)) l.Add(("Structure " + CreatorModel.Label(s), s.Scripts, "enter"));
            foreach (var x in CreatorModel.Architects(R)) l.Add(("Person " + CreatorModel.Label(x.a), x.a.Scripts, "talk"));
            foreach (var x in CreatorModel.Objects(R)) l.Add(("Item " + CreatorModel.Label(x.o) + " (" + x.where + ")", x.o.Scripts, "use"));
            foreach (var q in R.Quests) l.Add(((Loc.En("realm_creator.quest") + " ") + q.Name, q.Scripts, "complete"));
            return l;
        }

        static readonly Rectangle ScriptList = new(80, 290, 620, 980);
        static Rectangle NewScriptRect => new(80, 210, 620, 64);
        static readonly Rectangle CodeRect = new(730, 290, 1290, 860);
        static readonly Rectangle FnRect = new(2050, 210, 430, 1060);
        static Rectangle HookRect => new(730, 210, 420, 64);
        static Rectangle OwnerRect => new(1170, 210, 420, 64);
        static Rectangle DeleteScriptRect => new(1610, 210, 410, 64);
        static Rectangle ProblemRect => new(730, 1160, 1290, 110);
        static ScriptRef SelectedScript(List<ScriptRef> all) => _scriptSel >= 0 && _scriptSel < all.Count ? all[_scriptSel] : null;
        static int ErrorLine;
        static string Problem = "";

        public static void ShowScript(int i) { _scriptSel = i; _loaded = null; _code.Focused = true; }

        static object KeyOf(ScriptRef s) => s.Script != null ? s.Script : (s.OwnerObj, s.Hook);

        static string[] ContextOf(ScriptRef s) => s == null ? new string[0] : LumenCheck.ContextFor(s.Hook);

        static void CheckCode(ScriptRef s)
        {
            Problem = ""; ErrorLine = -1;
            if (s == null || string.IsNullOrWhiteSpace(_code.Text))
            {
                return;
            }
            try
            {
                if (s.Expression)
                {
                    LumenCompiler.CompileExpression(_code.Text, ContextOf(s));
                }
                else
                {
                    LumenCompiler.Compile(_code.Text, ContextOf(s));
                }
            }
            catch (LumenError e) { Problem = e.Message; ErrorLine = e.Line - 1; return; }
            var p = ScriptStatus(_code.Text, s.Hook, s.Expression);
            Problem = p;
        }

        static void UpdateScripts()
        {
            var all = AllScripts();
            var cur = SelectedScript(all);
            // the editor shows the selected script
            if (cur == null || _loaded == null || !Equals(KeyOf(cur), KeyOf(_loaded)))
            {
                if (cur != null)
                {
                    _code.Load(cur.Get());
                    _loaded = cur;
                    _codeTouched = false;
                    CheckCode(cur);
                }
                else
                {
                    _loaded = null;
                }
            }
            int rows = ScriptList.Height / 60;
            if (ScreenKit.Hover(ScriptList) && ScreenKit.Scroll != 0)
            {
                _scriptScroll = Math.Clamp(_scriptScroll + ScreenKit.Scroll * 3, 0, Math.Max(0, all.Count - rows));
            }
            for (int i = 0; i < rows && i + _scriptScroll < all.Count; i++)
                if (ScreenKit.Pressed(new Rectangle(ScriptList.X, ScriptList.Y + i * 60, ScriptList.Width, 54)))
                {
                    _scriptSel = i + _scriptScroll;
                    _code.Focused = true;
                    return;
                }
            if (ScreenKit.Pressed(NewScriptRect))
            {
                var owners = ScriptOwners();
                CreatorUi.Pick(Loc.En("realm_creator.new_script_on"), owners.Select(o => o.Label), pick =>
                {
                    var o = owners.First(x => x.Label == pick);
                    Changing();
                    var s = new RealmScript { Hook = o.Hook, Source = "// " + o.Hook + ": " + string.Join(", ", LumenCheck.ContextFor(o.Hook)) + ("\n" + Loc.En("realm_creator.say_something_happens") + "\n") };
                    o.List.Add(s);
                    _scriptSel = AllScripts().FindIndex(x => x.Script == s);
                    _code.Focused = true;
                });
                return;
            }
            if (cur != null)
            {
                if (cur.Script != null && ScreenKit.Pressed(HookRect))
                {
                    CreatorUi.Pick(Loc.En("realm_creator.when_does_it_run"), LumenCheck.Hooks.OrderBy(h => h), h => { Changing(); cur.Script.Hook = h; _loaded = null; });
                }
                if (ScreenKit.Pressed(OwnerRect))
                {
                    CreatorUi.Unfocus();
                    _code.Focused = false;
                    var tab = cur.OwnerObj switch { RealmLocation => 1, RealmStructure => 3, RealmArchitect => 4, RealmObject => 5, _ => 7 };
                    DrillTab(tab, cur.OwnerObj is RealmDialogueChoice ? R.Dialogues.FirstOrDefault(d => d.Nodes.Any(n => n.Choices.Contains(cur.OwnerObj))) : cur.OwnerObj);
                    return;
                }
                if (cur.Script != null && ScreenKit.Pressed(DeleteScriptRect))
                {
                    CreatorUi.Confirm(Loc.En("realm_creator.delete_this_script"), () => { Changing(); cur.List.Remove(cur.Script); _scriptSel = -1; _loaded = null; });
                }
                bool wasFocused = _code.Focused;
                if (_code.Update(CodeRect))
                {
                    if (!_codeTouched)
                    {
                        Changing();
                        _codeTouched = true;
                    }
                    cur.Set(_code.Text); _dirty = true; _report = null;
                    CheckCode(cur);
                }
                CreatorUi.FocusKey = _code.Focused ? "luminous-editor" : (CreatorUi.FocusKey == "luminous-editor" ? null : CreatorUi.FocusKey);
                if (!_code.Focused)
                {
                    _codeTouched = false;
                }
                if (ErrorLine >= 0 && ScreenKit.Pressed(ProblemRect))
                {
                    _code.GoTo(ErrorLine);
                }
            }
            // the function list: click to put a call in at the cursor
            var fns = FunctionList(cur);
            int frows = (FnRect.Height - 220) / 40;
            if (ScreenKit.Hover(FnRect) && ScreenKit.Scroll != 0)
            {
                _fnScroll = Math.Clamp(_fnScroll + ScreenKit.Scroll * 3, 0, Math.Max(0, fns.Count - frows));
            }
            _fnHover = "";
            for (int i = 0; i < frows && i + _fnScroll < fns.Count; i++)
            {
                var r = new Rectangle(FnRect.X + 10, FnRect.Y + 60 + i * 40, FnRect.Width - 20, 38);
                var it = fns[i + _fnScroll];
                if (ScreenKit.Hover(r))
                {
                    _fnHover = it.Doc;
                }
                if (it.Insert != null && cur != null && ScreenKit.Pressed(r))
                {
                    _code.Focused = true;
                    _code.Insert(it.Insert);
                    if (!_codeTouched)
                    {
                        Changing();
                        _codeTouched = true;
                    }
                    cur.Set(_code.Text);
                    _dirty = true;
                    CheckCode(cur);
                }
            }
        }

        sealed class FnItem { public string Label, Doc, Insert; public Color C; public bool Header; }

        static List<FnItem> FunctionList(ScriptRef cur)
        {
            var l = new List<FnItem>();
            l.Add(new FnItem { Header = true, Label = Loc.En("realm_creator.variables_here") });
            foreach (var c in ContextOf(cur)) l.Add(new FnItem { Label = c, Insert = c, C = CodeEditor.CContext, Doc = c switch { "self" => Loc.En("realm_creator.self_what_this_script_is_on"), "actor" => Loc.En("realm_creator.actor_who_did_it"), "target" => "target: what it was used on / thrown at", _ => c } });
            var mine = UserFunctions();
            if (mine.Count > 0)
            {
                l.Add(new FnItem { Header = true, Label = Loc.En("realm_creator.your_functions") });
                foreach (var f in mine) l.Add(new FnItem { Label = f + "(...)", Insert = f + "(", C = CodeEditor.CUserFn, Doc = Loc.En("realm_creator.a_function_written_in_this_script") });
            }
            string group = null;
            foreach (var b in LumenBuiltins.All)
            {
                string g = b.Name is "min" or "max" or "abs" or "len" or "str" or "random" ? Loc.En("realm_creator.maths_and_text")
                         : b.Name is "type" or "get" or "fields" or "find" or "place" or "locations" or "locationat" or "people" or "person" or "items" or "item" ? Loc.En("realm_creator.reading_the_realm")
                         : b.Name is "spawn" or "create" or "set" or "move" or "destroy" ? Loc.En("realm_creator.creating_changing_removing")
                         : b.Effect ? Loc.En("realm_creator.effects") : Loc.En("realm_creator.looking_things_up");
                if (g != group)
                {
                    l.Add(new FnItem { Header = true, Label = g });
                    group = g;
                }
                l.Add(new FnItem { Label = b.Name, Insert = b.Name + "(", C = CodeEditor.CBuiltin, Doc = b.Doc + (b.Effect ? ("  " + Loc.En("realm_creator.an_effect_not_allowed_in_conditions")) : "") });
            }
            l.Add(new FnItem { Header = true, Label = Loc.En("realm_creator.syntax") });
            foreach (var (k, d) in new[] { ("var / int / string / bool / entity", Loc.En("realm_creator.declare_a_variable_var_x_1")), ("if (...) { } else { }", Loc.En("realm_creator.if_else_if_else_braces_optional")),
                ("for (int i = 0; i < n; i++) { }", Loc.En("realm_creator.c_loops_also_foreach_var_i")), ("int name(int a) { return a; }", Loc.En("realm_creator.your_own_functions_at_the_top")),
                ("&& || ! ? :", Loc.En("realm_creator.and_or_not_the_words_work")), ("// and /* */", Loc.En("realm_creator.comments")) })
                l.Add(new FnItem { Label = k, Doc = d, C = CodeEditor.CKeyword });
            return l;
        }

        static List<string> UserFunctions()
        {
            var names = new List<string>();
            foreach (var line in _code.Lines)
            {
                var m = System.Text.RegularExpressions.Regex.Match(line, @"^\s*(?:void|function|var|int|string|bool|entity)\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(");
                if (m.Success)
                {
                    names.Add(m.Groups[1].Value);
                }
            }
            return names;
        }

        static void DrawScripts(SpriteBatch sb)
        {
            var all = AllScripts();
            var cur = SelectedScript(all);
            ScreenKit.Button(sb, NewScriptRect, Loc.En("realm_creator.new_script"));
            UITheme.Panel(sb, new Rectangle(ScriptList.X - 10, ScriptList.Y - 10, ScriptList.Width + 20, ScriptList.Height + 20), null);
            if (all.Count == 0)
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, Loc.En("realm_creator.no_scripts_yet_press_new_script"), new Rectangle(ScriptList.X + 20, ScriptList.Y + 20, ScriptList.Width - 40, 200), UITheme.TextMuted);
            }
            int rows = ScriptList.Height / 60;
            for (int i = 0; i < rows && i + _scriptScroll < all.Count; i++)
            {
                var s = all[i + _scriptScroll]; var r = new Rectangle(ScriptList.X, ScriptList.Y + i * 60, ScriptList.Width, 54);
                bool sel = i + _scriptScroll == _scriptSel;
                UITheme.Fill(sb, r, sel ? UITheme.TabFill : UITheme.PanelFill * (ScreenKit.Hover(r) ? 0.95f : 0.6f));
                if (sel)
                {
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, 6, r.Height), Teal);
                }
                ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(s.Owner, r.Width - 30), new Vector2(r.X + 16, r.Y + 4), UITheme.Text);
                var first = (s.Get() ?? "").Split('\n').FirstOrDefault(x => x.Trim().Length > 0 && !x.TrimStart().StartsWith("//")) ?? "";
                ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(s.Hook + ":  " + first.Trim(), r.Width - 30), new Vector2(r.X + 16, r.Y + 28), UITheme.TextMuted);
            }
            if (cur != null)
            {
                ScreenKit.Button(sb, HookRect, (Loc.En("realm_creator.when") + " ") + cur.Hook, cur.Script != null);
                ScreenKit.Button(sb, OwnerRect, Loc.En("realm_creator.open_its_owner"));
                ScreenKit.Button(sb, DeleteScriptRect, Loc.En("realm_creator.delete_script"), cur.Script != null);
                _code.Draw(sb, CodeRect, ErrorLine, UserFunctions(), ContextOf(cur));
                var ok = string.IsNullOrEmpty(Problem) || Problem.StartsWith("Luminous OK");
                UITheme.Fill(sb, ProblemRect, UITheme.PanelFill * 0.8f);
                UITheme.Fill(sb, new Rectangle(ProblemRect.X, ProblemRect.Y, 8, ProblemRect.Height), ok ? UITheme.Success : UITheme.Danger);
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, string.IsNullOrEmpty(Problem) ? "Empty." : Problem + (ErrorLine >= 0 ? ("   " + Loc.En("realm_creator.click_to_go_to_the_line")) : ""),
                    new Rectangle(ProblemRect.X + 24, ProblemRect.Y + 10, ProblemRect.Width - 40, ProblemRect.Height - 20), ok ? UITheme.TextMuted : UITheme.Danger);
            }
            else
            {
                ScreenKit.Wrapped(sb, Game1.Shibafont, Loc.En("realm_creator.pick_a_script_on_the_left"), new Rectangle(CodeRect.X + 40, CodeRect.Y + 40, CodeRect.Width - 80, 200), UITheme.TextMuted);
            }
            // functions
            UITheme.Panel(sb, FnRect, Loc.En("realm_creator.luminous"));
            var fns = FunctionList(cur);
            int frows = (FnRect.Height - 220) / 40;
            for (int i = 0; i < frows && i + _fnScroll < fns.Count; i++)
            {
                var it = fns[i + _fnScroll]; var r = new Rectangle(FnRect.X + 10, FnRect.Y + 60 + i * 40, FnRect.Width - 20, 38);
                if (it.Header)
                {
                    ScreenKit.Draw(sb, Game1.BabyShibafont, it.Label, new Vector2(r.X + 4, r.Y + 8), Teal);
                    continue;
                }
                if (ScreenKit.Hover(r))
                {
                    UITheme.Fill(sb, r, UITheme.PanelFill);
                }
                ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(it.Label, r.Width - 20), new Vector2(r.X + 16, r.Y + 6), it.C);
            }
            ScreenKit.Wrapped(sb, Game1.BabyShibafont, string.IsNullOrEmpty(_fnHover) ? Loc.En("realm_creator.hover_a_function_to_read_about") : _fnHover,
                new Rectangle(FnRect.X + 16, FnRect.Bottom - 150, FnRect.Width - 32, 140), UITheme.TextMuted);
        }

        // Textures tab

        static Rectangle TexAdd(int i) => new(Left.X + (i % 3) * 210, Left.Y + (i / 3) * 64, 200, 56);
        static Rectangle TexRow(int i) => new(Left.X, Left.Y + 150 + i * 58, Left.Width, 52);

        static void UpdateTextures()
        {
            var kinds = Enum.GetValues<TextureKind>();
            for (int i = 0; i < kinds.Length; i++)
            {
                if (ScreenKit.Pressed(TexAdd(i)))
                {
                    Changing();
                    Select(CreatorModel.AddTexture(R, kinds[i]));
                }
            }
            for (int i = 0; i < R.Textures.Count && i < 15; i++)
            {
                if (ScreenKit.Pressed(TexRow(i)))
                {
                    PixelEditor.Flush();
                    Select(R.Textures[i]);
                }
            }
            if (Sel is RealmTextureData t)
            {
                PixelEditor.Update(Center, t, Changing, s => Status(s));
            }
        }

        static void DrawTextures(SpriteBatch sb)
        {
            UITheme.Panel(sb, new Rectangle(Left.X - 10, Left.Y - 10, Left.Width + 20, Left.Height + 20), null);
            var kinds = Enum.GetValues<TextureKind>();
            for (int i = 0; i < kinds.Length; i++) { var (w, h) = RgbaTexture.SizeFor(kinds[i]); ScreenKit.Button(sb, TexAdd(i), $"+ {kinds[i]} {w}x{h}"); }
            for (int i = 0; i < R.Textures.Count && i < 15; i++)
            {
                var t = R.Textures[i]; var r = TexRow(i);
                ScreenKit.Button(sb, r, $"      {t.Id} ({t.Kind})", true, t == Sel, Teal);
                sb.Draw(RealmTextures.Get(PixelEditor.Cached(t), UITheme.Pixel.GraphicsDevice), new Rectangle(r.X + 10, r.Y + 6, 40, 40), Color.White);
            }
            if (Sel is RealmTextureData td)
            {
                PixelEditor.Draw(sb, Center, td);
            }
            else
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, Loc.En("realm_creator.add_or_select_a_texture_to"), new Rectangle(Center.X + 40, Center.Y + 40, Center.Width - 80, 300), UITheme.TextMuted);
            }
        }

        // Validate tab

        static int _repScroll;
        static Rectangle RepRow(int i) => new(80, 210 + i * 50, 2400, 46);

        public static RealmReport RunValidate()
        {
            RealmValidator.CanDraw ??= ch => Game1.Shibafont.Characters.Contains(ch);
            PixelEditor.Flush();
            _report = RealmValidator.Validate(R);
            int e = _report.Errors.Count(), w = _report.Issues.Count(i => i.Severity == Severity.Warning), f = _report.Issues.Count(i => i.Severity == Severity.Flag);
            Status(e == 0 ? Loc.En("realm_creator.no_errors_warnings_flagged_for_moderators", ("w", w), ("f", f)) : Loc.En("realm_creator.errors_warnings", ("e", e), ("w", w)), e == 0 ? UITheme.Success : UITheme.Danger);
            return _report;
        }

        static List<RealmIssue> Sorted() => _report == null ? new() : _report.Issues.OrderByDescending(i => i.Severity == Severity.Error ? 3 : i.Severity == Severity.Flag ? 2 : i.Severity == Severity.Warning ? 1 : 0).ToList();

        static void UpdateValidate()
        {
            var list = Sorted();
            if (ScreenKit.Scroll != 0)
            {
                _repScroll = Math.Clamp(_repScroll + ScreenKit.Scroll * 3, 0, Math.Max(0, list.Count - 20));
            }
            for (int i = 0; i < 21 && i + _repScroll < list.Count; i++)
                if (ScreenKit.Pressed(RepRow(i)))
                {
                    Jump(list[i + _repScroll].Where);
                }
        }

        // From a report line to the thing it is about
        static void Jump(string where)
        {
            var parts = (where ?? "").Split(' ');
            if (parts.Length < 2)
            {
                return;
            }
            string id = parts[1];
            var arch = CreatorModel.Architects(R).FirstOrDefault(x => x.a.Id == id).a;
            if (arch != null)
            {
                Tab = 4;
                Select(arch);
                return;
            }
            var obj = CreatorModel.Objects(R).FirstOrDefault(x => x.o.Id == id).o;
            if (obj != null)
            {
                Tab = 5;
                Select(obj);
                return;
            }
            var loc = R.Locations.FirstOrDefault(l => l.Id == id);
            if (loc != null)
            {
                Tab = 1;
                Select(loc);
                return;
            }
            var st = CreatorModel.Structures(R).FirstOrDefault(x => x.s.Id == id).s;
            if (st != null)
            {
                Tab = 3;
                Select(st);
                return;
            }
            object story = (object)R.Quests.FirstOrDefault(q => q.Id == id) ?? (object)R.Dialogues.FirstOrDefault(d => d.Id == id) ?? (object)R.Books.FirstOrDefault(b => b.Id == id)
                ?? (object)R.Cutscenes.FirstOrDefault(c => c.Id == id) ?? R.Sounds.FirstOrDefault(s => s.Id == id);
            if (story != null)
            {
                Tab = 7;
                Select(story);
                return;
            }
            object content = (object)R.Civilizations.FirstOrDefault(c => c.Id == id) ?? (object)R.Races.FirstOrDefault(c => c.Id == id) ?? (object)R.Materials.FirstOrDefault(c => c.Id == id) ?? (object)R.Factions.FirstOrDefault(c => c.Id == id) ?? R.Groups.FirstOrDefault(c => c.Id == id);
            if (content != null)
            {
                Tab = 6;
                Select(content);
                return;
            }
            var tex = R.Textures.FirstOrDefault(t => t.Id == id);
            if (tex != null)
            {
                Tab = 8;
                Select(tex);
                return;
            }
            if (where.StartsWith("realm") || where.StartsWith("map"))
            {
                Tab = 0;
            }
        }

        static void DrawValidate(SpriteBatch sb)
        {
            var list = Sorted();
            if (_report == null)
            {
                return;
            }
            if (list.Count == 0)
            {
                ScreenKit.Label(sb, Loc.En("realm_creator.nothing_to_report"), 80, 220, UITheme.Success);
            }
            for (int i = 0; i < 21 && i + _repScroll < list.Count; i++)
            {
                var it = list[i + _repScroll]; var r = RepRow(i);
                var c = it.Severity switch { Severity.Error => UITheme.Danger, Severity.Warning => UITheme.Notice, Severity.Flag => new Color(214, 120, 255), _ => UITheme.TextMuted };
                UITheme.Fill(sb, r, UITheme.PanelFill * (ScreenKit.Hover(r) ? 1f : 0.55f));
                UITheme.Fill(sb, new Rectangle(r.X, r.Y, 8, r.Height), c);
                ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip($"{it.Severity.ToString().ToUpperInvariant(),-8} {it.Where}: {it.Message}", r.Width - 40), new Vector2(r.X + 24, r.Y + 8), UITheme.Text);
            }
        }

        // Test play

        public static void TestPlay()
        {
            PixelEditor.Flush();
            CreatorUi.Unfocus();
            var rep = RunValidate();
            if (!rep.Ok)
            {
                Tab = 9;
                Status(Loc.En("realm_creator.fix_the_errors_before_testing"), UITheme.Danger);
                return;
            }
            Save();
            try { StartTest(R); }
            catch (Exception ex) { Status((Loc.En("realm_creator.couldn_t_start_the_test") + " ") + ex.Message, UITheme.Danger); Game1.SwitchState(Edit, false); }
        }

        public static void StartTest(RealmBlueprint bp, bool enterPlay = true)
        {
            var c = new Campaign { TestPlay = true, TestRealmPath = CreatorModel.PathFor(bp) };
            c.Realms.Add(CampaignRealm.From(bp));
            Game1.PrepareNewGame();
            Realmwalker.BuildFirstRealm(c, 0, bp);
            var party = Realmwalker.MakeCharacters(c, new List<CharacterSpec> { new() { Name = Loc.En("realm_creator.tester"), Race = "luminarch", WeaponType = "shortsword" } });
            foreach (var a in party) { a.Level = Math.Max(1, bp.Level); a.UpdateProficienciesToCurrentLevel(); }
            Realmwalker.SetUpPartyAtGateway(party);
            if (enterPlay)
            {
                Realmwalker.EnterPlayNow();
            }
        }

        public static void BackFromTest(Campaign c)
        {
            RealmBlueprint bp = null;
            try
            {
                if (c?.TestRealmPath != null)
                {
                    bp = RealmPackage.Load(c.TestRealmPath);
                }
            }
            catch { }
            Game1.PrepareNewGame();
            if (bp != null)
            {
                Open(bp);
                Status(Loc.En("realm_creator.back_from_the_test"));
            }
            else
            {
                OpenHome();
            }
        }

        // inspectors

        static IEnumerable<string> LocationIds => R.Locations.Select(l => l.Id);
        static IEnumerable<string> ObjectIds => CreatorModel.Objects(R).Select(x => x.o.Id);
        static IEnumerable<string> StructureIds => CreatorModel.Structures(R).Select(x => x.s.Id);
        static HashSet<string> PlacedIds => new(ArchitectIds.Concat(LocationIds).Concat(ObjectIds).Concat(StructureIds));
        // the realm's own kinds, then every shared quest module (Quests/)
        static IEnumerable<string> ObjectiveKinds => new[] { "kill", "reach", "collect", "talk", "flag" }.Concat(Quests.QuestModules.Objectives.Keys.Where(k => !Quests.RealmQuestBridge.RealmKinds.Contains(k)));
        static Quests.StepCtx EmptyCtx(string kind) => new Quests.StepCtx { W = Game1.GameWorld, Step = new Quests.QuestStep { Objective = kind }, Party = new List<Architect>() };
        static string ObstacleLabel(RealmObstacle o, string kind) =>
            o.Module + (o.Params.Count > 0 ? " (" + string.Join(", ", o.Params.Select(kv => kv.Key + " " + kv.Value)) + ")" : "") + (Quests.QuestModules.Obstacle(o.Module)?.Fits(kind, EmptyCtx(kind)) == false ? (" " + Loc.En("realm_creator.doesn_t_fit")) : "");

        static Field ParamField(Quests.ParamDef pd, Dictionary<string, string> vals)
        {
            string label = pd.Name + (pd.Required ? "" : (" " + Loc.En("realm_creator.optional"))) + ": " + pd.Doc;
            string Get() => vals.TryGetValue(pd.Name, out var v) ? v : "";
            void Set(string v)
            {
                if (string.IsNullOrEmpty(v))
                {
                    vals.Remove(pd.Name);
                }
                else
                {
                    vals[pd.Name] = v;
                }
            }
            IEnumerable<string> Opt(IEnumerable<string> xs) => new[] { "" }.Concat(xs);
            return pd.Kind switch
            {
                "architect" => Field.Choice(label, Get, Set, () => Opt(ArchitectIds)),
                "location" => Field.Choice(label, Get, Set, () => Opt(LocationIds)),
                "object" => Field.Choice(label, Get, Set, () => Opt(ObjectIds)),
                "structure" => Field.Choice(label, Get, Set, () => Opt(StructureIds)),
                "bool" => Field.Choice(label, Get, Set, () => new[] { "", "true", "false" }),
                "int" => Field.Int(label, () => int.TryParse(Get(), out int n) ? n : 0, n => Set(n <= 0 ? "" : n.ToString()), 0, 9999),
                "type" => Field.Choice(label, Get, Set, () => Opt(RealmValidator.KnownObjectTypes.OrderBy(x => x))),
                _ when pd.Name == "ask" => Field.Choice(label, Get, Set, () => Opt(Persuasion.Asks.Keys)),
                _ when pd.Name == "demand" && Persuasion.Demands.Contains(Get()) || pd.Doc.Contains("item, pay") => Field.Choice(label, Get, Set, () => Opt(Persuasion.Demands)),
                _ when pd.Name == "kind" => Field.Choice(label, Get, Set, () => Opt(Lightrealm.Traps.Kinds)),
                _ when pd.Name == "demand" => Field.Choice(label, Get, Set, () => Opt(Quests.Gatekeeper.DemandKinds)),
                _ => Field.Text(label, Get, Set),
            };
        }
        static IEnumerable<string> ArchitectIds => CreatorModel.Architects(R).Select(x => x.a.Id);
        static IEnumerable<string> Textures(params TextureKind[] kinds) => new[] { "" }.Concat(R.Textures.Where(t => kinds.Contains(t.Kind)).Select(t => t.Id));
        static IEnumerable<string> RaceChoices => RealmValidator.KnownRaces.OrderBy(x => x).Concat(R.Races.Select(r => r.Id));
        static IEnumerable<string> MaterialChoices => CreatorModel.BuildingMaterials.Concat(RealmValidator.KnownMaterials.Except(CreatorModel.BuildingMaterials).OrderBy(x => x)).Concat(R.Materials.Select(m => m.Id));
        static List<string> Csv(string s) => (s ?? "").Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        static Field Scripts(Func<List<RealmScript>> list, string defaultHook) =>
            Field.List(Loc.En("realm_creator.scripts"), () => list(), o => { var s = (RealmScript)o; var first = (s.Source ?? "").Split('\n')[0]; return $"{s.Hook}: {first}"; },
                () => new RealmScript { Hook = defaultHook, Source = Loc.En("realm_creator.say_something_happens_2") });

        // people: preview and outfit

        static readonly Dictionary<string, int> _rerolls = new();
        static readonly HashSet<string> _autoDressed = new();

        // A realm race id -> the game race it's drawn and built as
        static string GameRace(string race) => R.Races.FirstOrDefault(r => r.Id == race)?.Base ?? race;

        static Architect PreviewOf(RealmArchitect a, bool asGameDresses = false) =>
            CharacterPreview.ForNpc(GameRace(a.Race), a.Sex, a.Age, a.Role, a.Level,
                asGameDresses ? null : a.Clothing.Select(c => (c.Type, c.Dye)).ToList(),
                (a.Id ?? "").GetHashCode() ^ (_rerolls.TryGetValue(a.Id ?? "", out int n) ? n * 7919 : 0));

        static void RollOutfit(RealmArchitect a)
        {
            var p = PreviewOf(a, asGameDresses: true);
            if (p == null)
            {
                Status(Loc.En("realm_creator.no_outfit_for_that_race_it"), UITheme.Notice);
                return;
            }
            a.Clothing = CharacterPreview.InNpcWorld(() => p.Clothing.Where(o => o != null).Select(o => new RealmAttire { Type = o.Type, Dye = string.IsNullOrEmpty(o.DyedColor) ? "none" : o.DyedColor }).ToList()) ?? new List<RealmAttire>();
        }

        static IEnumerable<Field> PersonLook(RealmArchitect a)
        {
            // a person starts with an outfit rolled by the game's clothing system; it's theirs to change
            if (a.Clothing.Count == 0 && _autoDressed.Add(a.Id ?? ""))   // (once per person a session: emptied on purpose stays empty)
            {
                var p = PreviewOf(a, asGameDresses: true);
                if (p != null && CharacterPreview.InNpcWorld(() => p.Clothing.Count) > 0)
                {
                    Changing();
                    RollOutfit(a);
                }
            }
            yield return Field.Custom(430, (sb, row) =>
            {
                var npc = PreviewOf(a);
                var box = new Rectangle(row.X, row.Y, 300, row.Height);
                UITheme.Fill(sb, box, UITheme.PanelFillSolid);
                UITheme.Outline(sb, box, UITheme.EdgeDim, 2);
                if (npc == null || RealmwalkerScreens.DrawPortrait == null)
                {
                    ScreenKit.Label(sb, Loc.En("realm_creator.no_preview_for_this_race"), row.X + 20, row.Y + 20, UITheme.TextMuted, small: true);
                    return;
                }
                const double scale = 0.36;
                CharacterPreview.InNpcWorld(() => { RealmwalkerScreens.DrawPortrait(npc, box.Center.X - (int)(150 * scale), box.Bottom - (int)(1000 * scale) - 12, scale); return 0; });
                int ty = row.Y + 10;
                ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("character_preview.preview"), new Vector2(box.Right + 24, ty), ScreenKit.CreatorColor);
                ty += 40;
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, a.Clothing.Count == 0 ? Loc.En("realm_creator.wearing_what_the_game_gives_them")
                    : (Loc.En("realm_creator.wearing") + " ") + string.Join(", ", a.Clothing.Select(c => c.Type + (c.Dye is "none" or "" ? "" : $" ({c.Dye})"))) + Loc.En("realm_creator.change_it_in_clothing_below"),
                    new Rectangle(box.Right + 24, ty, row.Width - 340, row.Height - 60), UITheme.TextMuted);
            });
            yield return Field.Button(a.Clothing.Count == 0 ? Loc.En("realm_creator.roll_an_outfit") : Loc.En("realm_creator.re_roll_the_outfit"), () =>
            {
                Changing();
                _rerolls[a.Id ?? ""] = (_rerolls.TryGetValue(a.Id ?? "", out int n) ? n : 0) + 1;
                RollOutfit(a);
            });
            yield return Field.List(Loc.En("realm_creator.clothing_what_they_wear"), () => a.Clothing, x => $"{((RealmAttire)x).Type}{(((RealmAttire)x).Dye is "none" or "" ? "" : " (" + ((RealmAttire)x).Dye + ")")}",
                () => new RealmAttire { Type = CharacterCreator.ChoosableClothing.FirstOrDefault(t => !a.Clothing.Any(c => c.Type == t)) ?? "robe" });
        }

        static void DrawRacePreview(SpriteBatch sb, Rectangle row, RealmRace rc)
        {
            var box = new Rectangle(row.X, row.Y, Math.Min(row.Width, 560), row.Height);
            UITheme.Fill(sb, box, UITheme.PanelFillSolid);
            UITheme.Outline(sb, box, UITheme.EdgeDim, 2);
            if (rc.Parts.Count == 0)
            {
                ScreenKit.Label(sb, Loc.En("realm_creator.give_it_some_body_parts"), box.X + 20, box.Y + 20, UITheme.TextMuted, small: true);
                return;
            }
            string name = string.IsNullOrWhiteSpace(rc.Name) ? rc.Id : rc.Name;
            var tex = CreatureArt.GetForMatrix(UITheme.Pixel.GraphicsDevice, name, string.IsNullOrEmpty(rc.Size) ? "average" : rc.Size, rc.Body == "construct", rc.Parts.Distinct().ToList(), 3);
            if (tex == null)
            {
                ScreenKit.Label(sb, Loc.En("realm_creator.these_parts_can_t_be_drawn"), box.X + 20, box.Y + 20, UITheme.Notice, small: true);
                return;
            }
            Color[] tints = { Color.White, rc.Body == "construct" ? new Color(150, 190, 255) : new Color(230, 170, 110) };
            int half = box.Width / 2;
            for (int i = 0; i < 2; i++)
            {
                float k = Math.Min(1f, Math.Min((half - 20f) / tex.Width, (box.Height - 20f) / tex.Height));
                int w = (int)(tex.Width * k), h = (int)(tex.Height * k);
                sb.Draw(tex, new Rectangle(box.X + i * half + (half - w) / 2, box.Bottom - 10 - h, w, h), tints[i]);
            }
            ScreenKit.Draw(sb, Game1.BabyShibafont, $"{rc.Parts.Count} parts, {rc.Size}", new Vector2(box.Right + 20, box.Y + 10), UITheme.TextMuted);
        }

        // items: placement preview and advanced settings

        sealed class AdvancedItem { public RealmObject Ob; }

        static void DrawPlacement(SpriteBatch sb, Rectangle row, RealmObject ob)
        {
            var box = new Rectangle(row.X, row.Y, Math.Min(row.Width, 420), row.Height);
            UITheme.Fill(sb, box, UITheme.PanelFillSolid);
            UITheme.Outline(sb, box, UITheme.EdgeDim, 2);
            var c = new Vector2(box.Center.X, box.Center.Y + 8);
            float rx = box.Width * 0.42f, ry = box.Height * 0.36f;
            // the block's floor, as the game's isometric diamond
            var n = c + new Vector2(0, -ry); var e = c + new Vector2(rx, 0); var s = c + new Vector2(0, ry); var w = c + new Vector2(-rx, 0);
            UITheme.Line(sb, n, e, UITheme.EdgeDim, 2); UITheme.Line(sb, e, s, UITheme.EdgeDim, 2); UITheme.Line(sb, s, w, UITheme.EdgeDim, 2); UITheme.Line(sb, w, n, UITheme.EdgeDim, 2);
            UITheme.Diamond(sb, c, 10, UITheme.TextMuted);
            // distance 0..400 spans the diamond; rotation turns clockwise from "north" (up)
            float t = MathHelper.Clamp(ob.Distance / 400f, 0, 1);
            float ang = MathHelper.ToRadians(ob.Rotation);
            var p = c + new Vector2(MathF.Sin(ang) * rx * t, -MathF.Cos(ang) * ry * t);
            UITheme.Line(sb, c, p, ScreenKit.CreatorColor * 0.6f, 2);
            UITheme.Diamond(sb, p, 26, ScreenKit.CreatorColor);
            var head = p + new Vector2(MathF.Sin(ang), -MathF.Cos(ang)) * 22;   // which way it faces
            UITheme.Line(sb, p, head, Color.White, 3);
            ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realm_creator.deg_from_the_block_s_centre", ("rotation", (int)ob.Rotation), ("distance", (int)ob.Distance)), new Vector2(box.Right + 20, box.Y + 10), UITheme.TextMuted);
            ScreenKit.Draw(sb, Game1.BabyShibafont, CreatorUi.Clip(CreatorModel.Label(ob), row.Width - box.Width - 40), new Vector2(box.Right + 20, box.Y + 50), UITheme.Text);
        }

        static IEnumerable<Field> AdvancedFields(RealmObject ob)
        {
            yield return Field.Note(Loc.En("realm_creator.advanced_settings_of_the_game_s", ("label", CreatorModel.Label(ob))));
            foreach (var opt in ObjectOptions.All)
            {
                var o = opt;
                string Get() => ob.Advanced.TryGetValue(o.Name, out var v) ? v : "";
                void Set(string v)
                {
                    if (string.IsNullOrEmpty(v) || v == "(default)")
                    {
                        ob.Advanced.Remove(o.Name);
                        return;
                    }
                    var bad = ObjectOptions.Problem(o.Name, v);
                    if (bad != null)
                    {
                        Status(bad, UITheme.Danger);
                        return;
                    }
                    ob.Advanced[o.Name] = v;
                }
                string label = o.Name + ": " + o.Doc;
                yield return o.Kind switch
                {
                    "bool" => Field.Choice(label, Get, Set, () => new[] { "(default)", "true", "false" }),
                    "choice" => Field.Choice(label, Get, Set, () => new[] { "(default)" }.Concat(o.Choices)),
                    _ when o.Name == "DyedColor" => Field.Choice(label, Get, Set, () => new[] { "(default)", "none" }.Concat(Game1.Colors)),
                    "int" or "number" => Field.Text(label, Get, Set, Loc.En("realm_creator.to_empty_default", ("min", o.Min), ("max", o.Max))),
                    _ => Field.Text(label, Get, Set, "(default)"),
                };
            }
        }

        const string NewTexture = "+ New texture";

        static Field TextureField(string label, Func<string> get, Action<string> set, params TextureKind[] kinds) =>
            Field.Choice(label, get, v =>
            {
                if (v != NewTexture)
                {
                    set(v);
                    return;
                }
                var t = CreatorModel.AddTexture(R, kinds[0]);
                set(t.Id);
                DrillTab(8, t);
                Status(Loc.En("realm_creator.new_texture_paint_it_then_press", ("kinds", kinds[0]), ("id", t.Id)));
            }, () => new[] { NewTexture }.Concat(Textures(kinds.Distinct().ToArray())));

        static Field Delete(object o) => Field.Button(Loc.EnLabel("button.delete"), () =>
            CreatorUi.Confirm($"Delete {Describe(o)}?", () => { Changing(); if (CreatorModel.Remove(R, o)) { Sel = null; Status("Deleted."); } else Status(Loc.En("realm_creator.that_can_t_be_deleted_the"), UITheme.Notice); }));

        static readonly Dictionary<string, List<string>> _scriptCheck = new();
        static string ScriptStatus(string source, string hook, bool expression = false)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return "";
            }
            string key = hook + (expression ? "e" : "s") + source;
            if (!_scriptCheck.TryGetValue(key, out var p))
            {
                if (_scriptCheck.Count > 200)
                {
                    _scriptCheck.Clear();
                }
                _scriptCheck[key] = p = LumenCheck.Check(source, hook, expression, CreatorModel.AllIds(R).ToList());
            }
            return p.Count == 0 ? Loc.En("realm_creator.luminous_ok_compiles_within_budget_deterministic") : (Loc.En("realm_creator.problem") + " ") + string.Join("; ", p);
        }

        public static List<Field> Fields(object o)
        {
            var f = new List<Field>();
            // nested: Done goes back to what this was opened from
            if (_trail.Count > 0 && o == Sel)
            {
                f.Add(Field.Button((Loc.En("realm_creator.done_back_to") + " ") + Where(_trail[^1].Sel) + ")", Back));
            }
            switch (o)
            {
                case RealmBlueprint r:
                    f.Add(Field.Text("Name", () => r.Name, v => r.Name = v));
                    f.Add(Field.Multi("Description", () => r.Description, v => r.Description = v, Loc.En("realm_creator.what_players_read_in_the_realm")));
                    f.Add(Field.Int("Level", () => r.Level, v => { r.Level = v; CreatorModel.Normalize(r); }, 1, 30));
                    f.Add(Field.Note(Loc.En("realm_creator.a_level_realm_is_for_level", ("level", r.Level), ("levelB", r.Level), ("levelC", r.Level + 1), ("levelD", r.Level + 1))));
                    f.Add(Field.Choice("Difficulty", () => r.Difficulty, v => r.Difficulty = v, () => CreatorModel.Difficulties));
                    f.Add(Field.Int(Loc.En("realm_creator.power_level"), () => r.PowerLevel, v => r.PowerLevel = v, 1, 11));
                    f.Add(Field.Text("Tags", () => string.Join(", ", r.Tags), v => r.Tags = Csv(v), Loc.En("realm_creator.dark_horror_mystery_comma_separated")));
                    f.Add(Field.Text("Author", () => r.Author, v => r.Author = v));
                    f.Add(Field.Choice("Gateway", () => r.Gateway, v => r.Gateway = v, () => LocationIds));
                    f.Add(Field.Int(Loc.En("realm_creator.map_width"), () => r.Map.Width, v => CreatorModel.Resize(r, v, r.Map.Length), 16, 128, 4));
                    f.Add(Field.Int(Loc.En("realm_creator.map_length"), () => r.Map.Length, v => CreatorModel.Resize(r, r.Map.Width, v), 16, 128, 4));
                    f.Add(Field.Choice(Loc.En("realm_creator.default_biome"), () => r.Map.DefaultBiome, v => r.Map.DefaultBiome = v, () => CreatorModel.Biomes));
                    f.Add(Field.Int("Seed", () => r.Seed, v => r.Seed = v, 1, int.MaxValue));
                    f.Add(Field.Note(Loc.En("realm_creator.id_version_made_for_the_seed", ("id", r.Id), ("version", r.Version), ("gameVersion", r.GameVersion))));
                    break;
                case RealmLocation l:
                    f.Add(Field.Note(Loc.En("realm_creator.location_at", ("id", l.Id), ("X", l.X), ("Z", l.Z)) + (l.Id == R.Gateway ? (" " + Loc.En("realm_creator.the_gateway_the_realm_s_entrance")) : "")));
                    f.Add(Field.Text("Name", () => l.Name, v => l.Name = v));
                    f.Add(Field.Choice("Type", () => l.Type, v => l.Type = v, () => CreatorModel.LocationTypes));
                    f.Add(Field.Choice("Biome", () => l.Biome, v => l.Biome = v, () => new[] { "" }.Concat(CreatorModel.Biomes.Where(b => b != "ocean"))));
                    f.Add(Field.Choice("Civilization", () => l.Civilization, v => l.Civilization = v, () => R.Civilizations.Select(c => c.Id)));
                    if (l.Id != R.Gateway)
                    {
                        f.Add(Field.Button(Loc.En("realm_creator.make_this_the_gateway"), () => { Changing(); R.Gateway = l.Id; }));
                    }
                    f.Add(Field.List("Districts", () => l.Districts, x => ((RealmDistrict)x).Id, () => new RealmDistrict { Id = CreatorModel.NewId(R, l.Id + "-d") }, removable: l.Districts.Count > 1));
                    f.Add(Field.Button(Loc.En("realm_creator.edit_its_first_district"), () => { _district = l.Districts.FirstOrDefault(); DrillTab(2, _district); }));
                    if (l.Id != R.Gateway)
                    {
                        f.Add(Field.Button(Loc.En("realm_creator.auto_populate_its_districts"), () =>
                        {
                            Changing();
                            int n = l.Districts.Sum(d => CreatorModel.Populate(R, d));
                            Status(Loc.En("realm_creator.auto_populate_added_things_to", ("n", n), ("label", CreatorModel.Label(l))));
                        }));
                    }
                    f.Add(Scripts(() => l.Scripts, "enter"));
                    if (l.Id != R.Gateway)
                    {
                        f.Add(Delete(l));
                    }
                    break;
                case RealmDistrict d:
                    f.Add(Field.Note(Loc.En("realm_creator.district_structures_people_items_7_x", ("id", d.Id), ("structures", d.Structures.Count), ("architects", d.Architects.Count), ("objects", d.Objects.Count))));
                    f.Add(Field.Text("Name", () => d.Name, v => d.Name = v));
                    if (Tab != 2)
                    {
                        f.Add(Field.Button(Loc.En("realm_creator.edit_on_the_district_tab"), () => { _district = d; DrillTab(2, d); }));
                    }
                    break;
                case RealmStructure s:
                    f.Add(Field.Text("Name", () => s.Name, v => s.Name = v));
                    f.Add(Field.Choice("Type", () => s.Type, v => s.Type = v, () => CreatorModel.StructureTypes));
                    f.Add(Field.Choice("Material", () => s.Material, v => s.Material = v, () => MaterialChoices));
                    f.Add(Field.Int(Loc.En("realm_creator.light_0_5"), () => s.LightLevel, v => s.LightLevel = v, 0, 5));
                    f.Add(Field.Int("Windows", () => s.Windows, v => s.Windows = v, 0, 12));
                    f.Add(Field.Text("Lighting", () => string.Join(", ", s.Lighting), v => s.Lighting = Csv(v), Loc.En("realm_creator.candles_torches")));
                    f.Add(Field.Text("Smells", () => string.Join(", ", s.Smells), v => s.Smells = Csv(v)));
                    f.Add(Field.Int(Loc.En("realm_creator.block_x"), () => s.X, v => s.X = v, 0, 6));
                    f.Add(Field.Int(Loc.En("realm_creator.block_z"), () => s.Z, v => s.Z = v, 0, 6));
                    f.Add(TextureField(Loc.En("realm_creator.texture_80x80"), () => s.Texture, v => s.Texture = v, TextureKind.Structure));
                    f.Add(Field.List(Loc.En("realm_creator.rooms_the_first_holds_the_exit"), () => s.Rooms, x => ((RealmRoom)x).Id, () => { var room = new RealmRoom { Id = CreatorModel.NewId(R, s.Id + "-room") }; s.Rooms[^1].Doors.Add(new RealmDoor { To = room.Id }); return room; }, removable: false));
                    if (Tab != 3)
                    {
                        f.Add(Field.Button(Loc.En("realm_creator.show_its_rooms"), () => { _structure = s; DrillTab(3, s); }));
                    }
                    f.Add(Scripts(() => s.Scripts, "enter"));
                    f.Add(Delete(s));
                    break;
                case RealmRoom room:
                {
                    var owner = CreatorModel.Structures(R).FirstOrDefault(x => x.s.Rooms.Contains(room)).s;
                    f.Add(Field.Note($"Room {room.Id}" + (owner != null ? " in " + CreatorModel.Label(owner) : "")));
                    f.Add(Field.List(Loc.En("realm_creator.doors_two_way"), () => room.Doors, x => $"{((RealmDoor)x).Direction} to {((RealmDoor)x).To}",
                        () => owner == null ? null : new RealmDoor { To = owner.Rooms.FirstOrDefault(rr => rr != room)?.Id ?? "", Direction = "north" }));
                    f.Add(Field.List("People", () => room.Architects, x => CreatorModel.Label((RealmArchitect)x), () => CreatorModel.NewArchitect(R)));
                    f.Add(Field.List(Loc.En("realm_creator.items_and_furniture"), () => room.Objects, x => CreatorModel.Label((RealmObject)x), () => CreatorModel.NewObject(R, "table")));
                    if (owner != null && owner.Rooms.Count > 1)
                    {
                        f.Add(Delete(room));
                    }
                    break;
                }
                case RealmDoor door:
                {
                    var owner = CreatorModel.Structures(R).FirstOrDefault(x => x.s.Rooms.Any(rr => rr.Doors.Contains(door))).s;
                    f.Add(Field.Choice(Loc.En("realm_creator.leads_to"), () => door.To, v => door.To = v, () => owner?.Rooms.Select(rr => rr.Id) ?? Enumerable.Empty<string>()));
                    f.Add(Field.Choice("Direction", () => door.Direction, v => door.Direction = v, () => new[] { "north", "south", "east", "west" }));
                    f.Add(Field.Choice("Material", () => door.Material, v => door.Material = v, () => new[] { "" }.Concat(MaterialChoices)));
                    break;
                }
                case RealmArchitect a:
                    f.Add(Field.Note($"Architect {a.Id}"));
                    f.Add(Field.Text("Name", () => a.Name, v => a.Name = v, Loc.En("realm_creator.empty_the_game_names_them")));
                    f.AddRange(PersonLook(a));
                    f.Add(Field.Choice("Race", () => a.Race, v => a.Race = v, () => RaceChoices));
                    f.Add(Field.Choice("Sex", () => a.Sex, v => a.Sex = v, () => new[] { "male", "female" }));
                    f.Add(Field.Int("Age", () => a.Age, v => a.Age = v, 1, 10000));
                    f.Add(Field.Choice("Role", () => a.Role, v => a.Role = v, () => CreatorModel.Roles));
                    f.Add(Field.Int("Level", () => a.Level, v => { a.Level = v; a.Boss = v > R.Level; }, 1, 30)
                        .WithSkull(() => { a.Level = R.Level + 1; a.Boss = true; }, Loc.En("realm_creator.boss_level_one_above_the_realm", ("level", R.Level + 1))));
                    f.Add(Field.Note(a.Boss ? Loc.En("realm_creator.a_boss_above_the_realm_s", ("level", R.Level)) : Loc.En("realm_creator.the_skull_makes_them_a_boss", ("level", R.Level + 1), ("levelB", R.Level))));
                    f.Add(Field.Choice(Loc.En("realm_creator.simulation"), () => a.Control.ToString(), v => a.Control = Enum.Parse<ControlMode>(v), () => Enum.GetNames<ControlMode>()));
                    f.Add(Field.Note(Loc.En("realm_creator.free_simulated_like_the_generated_world")));
                    f.Add(Field.Bool("Hostile", () => a.Hostile, v => a.Hostile = v));
                    f.Add(Field.Choice(Loc.En("realm_creator.conversation"), () => a.Dialogue, v => a.Dialogue = v, () => new[] { "" }.Concat(R.Dialogues.Select(d => d.Id))));
                    f.Add(TextureField("Texture", () => a.Texture, v => a.Texture = v, TextureKind.Architect, TextureKind.Race));
                    f.Add(Field.List("Inventory", () => a.Inventory, x => CreatorModel.Label((RealmObject)x), () => CreatorModel.NewObject(R, "shortsword")));
                    f.Add(Field.Choice(Loc.En("realm_creator.holding"), () => a.Held, v => a.Held = v, () => new[] { "" }.Concat(a.Inventory.Select(x => x.Id))));
                    if (CreatorModel.Architects(R).FirstOrDefault(x => x.a == a).room == null)
                    {
                        f.Add(Field.Int(Loc.En("realm_creator.block_x"), () => a.X, v => a.X = v, 0, 6));
                        f.Add(Field.Int(Loc.En("realm_creator.block_z"), () => a.Z, v => a.Z = v, 0, 6));
                    }
                    f.Add(Scripts(() => a.Scripts, "talk"));
                    f.Add(Delete(a));
                    break;
                case RealmObject ob:
                {
                    bool loose = R.Locations.SelectMany(l => l.Districts).Any(d => d.Objects.Contains(ob));
                    f.Add(Field.Note($"Item {ob.Id}"));
                    f.Add(Field.Text("Name", () => ob.Name, v => ob.Name = v, Loc.En("realm_creator.empty_named_by_its_type")));
                    f.Add(Field.Choice("Type", () => ob.Type, v => ob.Type = v, () => RealmValidator.KnownObjectTypes.OrderBy(x => x)));
                    f.Add(Field.Text("Materials", () => string.Join(", ", ob.Materials), v => ob.Materials = Csv(v), Loc.En("realm_creator.granite_copper_comma_separated")));
                    f.Add(Field.Int("Count", () => ob.Count, v => ob.Count = v, 1, 999));
                    f.Add(Field.Int(Loc.En("realm_creator.rotation_degrees"), () => (int)ob.Rotation, v => ob.Rotation = v, 0, 359, 15));
                    f.Add(Field.Int(Loc.En("realm_creator.distance_from_block"), () => (int)ob.Distance, v => ob.Distance = v, 0, 400, 10));
                    f.Add(Field.Custom(250, (sb, row) => DrawPlacement(sb, row, ob)));
                    if (loose)
                    {
                        f.Add(Field.Int(Loc.En("realm_creator.block_x"), () => ob.X, v => ob.X = v, 0, 6));
                        f.Add(Field.Int(Loc.En("realm_creator.block_z"), () => ob.Z, v => ob.Z = v, 0, 6));
                    }
                    f.Add(TextureField("Texture", () => ob.Texture, v => ob.Texture = v, CreatorModel.IsFurniture(ob.Type) ? TextureKind.Furniture : TextureKind.Item, TextureKind.Item, TextureKind.Furniture));
                    f.Add(Field.Choice("Book", () => ob.Book, v => ob.Book = v, () => new[] { "" }.Concat(R.Books.Select(b => b.Id))));
                    f.Add(Field.Button(Loc.En("realm_creator.advanced_settings_set", ("advanced", ob.Advanced.Count)), () => Drill(new AdvancedItem { Ob = ob })));
                    f.Add(Scripts(() => ob.Scripts, "use"));
                    f.Add(Delete(ob));
                    break;
                }
                case AdvancedItem ai:
                    f.AddRange(AdvancedFields(ai.Ob));
                    break;
                case RealmScript sc:
                    f.Add(Field.Choice("When", () => sc.Hook, v => sc.Hook = v, () => LumenCheck.Hooks));
                    f.Add(Field.Multi(Loc.En("realm_creator.luminous_script"), () => sc.Source, v => sc.Source = v, "say(\"Hello\");"));
                    f.Add(Field.Note(ScriptStatus(sc.Source, sc.Hook)));
                    f.Add(Field.Button(Loc.En("realm_creator.open_in_the_scripts_tab_the"), () => { _scriptSel = AllScripts().FindIndex(x => x.Script == sc); DrillTab(ScriptsTab, Sel); }));
                    f.Add(Field.Note(Loc.En("realm_creator.variables_self_what_it_is_on")));
                    break;
                case RealmCivilization c:
                    f.Add(Field.Text("Name", () => c.Name, v => c.Name = v, Loc.En("realm_creator.empty_the_game_names_it")));
                    f.Add(Field.Choice("Race", () => c.Race, v => c.Race = v, () => RealmValidator.PlayerRaces.Concat(R.Races.Where(x => RealmValidator.PlayerRaces.Contains(x.Base)).Select(x => x.Id))));
                    f.Add(Field.Multi("Description", () => c.Description, v => c.Description = v));
                    f.Add(Field.List(Loc.En("realm_creator.attire_what_its_people_wear"), () => c.Attire, x => $"{((RealmAttire)x).Type} ({((RealmAttire)x).Dye})", () => new RealmAttire()));
                    f.Add(Delete(c));
                    break;
                case RealmAttire at:
                    f.Add(Field.Choice(Loc.En("character_transplant.clothing"), () => at.Type, v => at.Type = v, () => RealmValidator.ClothingTypes.OrderBy(x => x)));
                    f.Add(Field.Choice("Dye", () => at.Dye, v => at.Dye = v, () => new[] { "none" }.Concat(Game1.Colors)));
                    break;
                case RealmRace rc:
                {
                    f.Add(Field.Note(Loc.En("realm_creator.custom_races_are_for_non_player")));
                    f.Add(Field.Text("Name", () => rc.Name, v => rc.Name = v));
                    string[] bodies = { Loc.En("realm_creator.body_parts_of_its_own_a"), Loc.En("realm_creator.body_parts_of_its_own_a_2"), Loc.En("realm_creator.the_body_and_abilities_of_another") };
                    f.Add(Field.Choice("Body", () => rc.Body == "construct" ? bodies[1] : rc.Body == "base" ? bodies[2] : bodies[0],
                        v => { rc.Body = v == bodies[1] ? "construct" : v == bodies[2] ? "base" : "beast"; if (rc.Body != "base" && rc.Parts.Count == 0) rc.Parts = new List<string> { "head", "body", "left leg", "right leg", Loc.En("object.left_eye"), Loc.En("object.right_eye") }; },
                        () => bodies));
                    if (rc.Body == "base")
                    {
                        f.Add(Field.Choice(Loc.En("realm_creator.body_and_abilities_of"), () => rc.Base, v => rc.Base = v, () => RealmValidator.KnownRaces.OrderBy(x => x)));
                        f.Add(Field.Multi("Description", () => rc.Description, v => rc.Description = v));
                        f.Add(TextureField(Loc.En("realm_creator.texture_55x55"), () => rc.Texture, v => rc.Texture = v, TextureKind.Race));
                    }
                    else
                    {
                        bool construct = rc.Body == "construct";
                        f.Add(Field.Choice(Loc.En("realm_creator.drawn"), () => rc.Drawing == "texture" ? Loc.En("realm_creator.with_a_texture_of_my_own") : Loc.En("realm_creator.by_the_game_s_creature_art"),
                            v => rc.Drawing = v.StartsWith("With") ? "texture" : "procgen", () => new[] { Loc.En("realm_creator.by_the_game_s_creature_art"), Loc.En("realm_creator.with_a_texture_of_my_own") }));
                        if (rc.Drawing == "texture")
                        {
                            f.Add(TextureField(Loc.En("realm_creator.texture_55x55"), () => rc.Texture, v => rc.Texture = v, TextureKind.Race));
                        }
                        else
                        {
                            f.Add(Field.Custom(300, (sb, row) => DrawRacePreview(sb, row, rc)));
                        }
                        f.Add(Field.Choice("Size", () => rc.Size, v => rc.Size = v, () => RealmValidator.BodySizes));
                        f.Add(Field.Ids(Loc.En("realm_creator.body_parts_head_and_body_are"), () => rc.Parts, () => RealmValidator.BodyPartChoices));
                        if (construct)
                        {
                            f.Add(Field.Ids("Powers", () => rc.Powers, () => RealmValidator.ConstructPowers));
                        }
                        f.Add(Field.Note(construct ? Loc.En("realm_creator.constructs_are_drawn_plated_and_symmetric") : Loc.En("realm_creator.beasts_are_drawn_from_the_side")));
                        f.Add(Field.Multi("Description", () => rc.Description, v => rc.Description = v));
                    }
                    f.Add(Delete(rc));
                    break;
                }
                case RealmMaterial m:
                    f.Add(Field.Text("Name", () => m.Name, v => m.Name = v));
                    f.Add(Field.Choice(Loc.En("realm_creator.based_on"), () => m.Base, v => m.Base = v, () => MaterialChoices.Where(x => x != m.Id)));
                    f.Add(Field.Int(Loc.En("realm_creator.toughness_1_keeps_base"), () => m.Toughness ?? -1, v => m.Toughness = v < 0 ? null : v, -1, 20));
                    f.Add(Field.Int(Loc.En("realm_creator.rarity_1_keeps_base"), () => m.Rarity ?? -1, v => m.Rarity = v < 0 ? null : v, -1, 100));
                    f.Add(Field.Choice(Loc.En("realm_creator.colour"), () => m.Color, v => m.Color = v, () => new[] { "" }.Concat(Game1.Colors)));
                    f.Add(Delete(m));
                    break;
                case RealmFaction fa:
                    f.Add(Field.Text("Name", () => fa.Name, v => fa.Name = v));
                    f.Add(Field.Choice("Civilization", () => fa.Civilization, v => fa.Civilization = v, () => new[] { "" }.Concat(R.Civilizations.Select(c => c.Id))));
                    f.Add(Field.Bool(Loc.En("realm_creator.organized"), () => fa.Organized, v => fa.Organized = v));
                    f.Add(Field.Multi("Plan", () => fa.Plan, v => fa.Plan = v, Loc.En("realm_creator.what_it_is_trying_to_do")));
                    f.Add(Field.Ids(Loc.En("realm_creator.members_the_first_leads"), () => fa.Members, () => ArchitectIds));
                    f.Add(Delete(fa));
                    break;
                case RealmGroup g:
                    f.Add(Field.Text("Name", () => g.Name, v => g.Name = v));
                    f.Add(Field.Ids(Loc.En("realm_creator.members"), () => g.Members, () => ArchitectIds));
                    f.Add(Delete(g));
                    break;
                case RealmQuest q:
                    f.Add(Field.Text("Name", () => q.Name, v => q.Name = v));
                    f.Add(Field.Multi("Description", () => q.Description, v => q.Description = v));
                    f.Add(Field.Choice(Loc.En("realm_creator.given_by"), () => q.Giver, v => q.Giver = v, () => new[] { "" }.Concat(ArchitectIds)));
                    f.Add(Field.Note(string.IsNullOrEmpty(q.Giver) ? Loc.En("realm_creator.no_giver_the_quest_starts_when") : Loc.En("realm_creator.talking_to_the_giver_starts_the")));
                    f.Add(Field.List(Loc.En("realm_creator.objectives"), () => q.Objectives, x => $"{((RealmObjective)x).Kind} {((RealmObjective)x).Target}", () => new RealmObjective { Id = "o" + (q.Objectives.Count + 1), Kind = "reach", Target = R.Locations.FirstOrDefault(l => l.Id != R.Gateway)?.Id ?? "" }));
                    f.Add(Field.List(Loc.En("realm_creator.rewards"), () => q.Rewards, x => CreatorModel.Label((RealmObject)x), () => CreatorModel.NewObject(R, "vial")));
                    f.Add(Scripts(() => q.Scripts, "complete"));
                    f.Add(Delete(q));
                    break;
                case RealmObjective ob when Quests.RealmQuestBridge.IsModule(ob.Kind):
                {
                    // a shared quest module (Quests/): its parameters and obstacles, drawn from its schema
                    var mod = Quests.QuestModules.Objective(ob.Kind);
                    f.Add(Field.Choice("Kind", () => ob.Kind, v => { ob.Kind = v; ob.Params.Clear(); }, () => ObjectiveKinds));
                    f.Add(Field.Note(mod.Doc));
                    foreach (var pd in mod.Params) f.Add(ParamField(pd, ob.Params));
                    f.Add(Field.Text("Text", () => ob.Text, v => ob.Text = v, Loc.En("realm_creator.the_journal_line_and_what_s")));
                    f.Add(Field.List(Loc.En("realm_creator.obstacles_what_guards_it_as_many"), () => ob.Obstacles, x => ObstacleLabel((RealmObstacle)x, ob.Kind), () => new RealmObstacle { Module = Quests.QuestModules.Obstacles.Values.FirstOrDefault(m => m.Fits(ob.Kind, EmptyCtx(ob.Kind)))?.Id ?? "knowingguards" }));
                    var bad = Quests.RealmQuestBridge.Check(ob, id => PlacedIds.Contains(id));
                    f.Add(Field.Note(bad.Count == 0 ? Loc.En("realm_creator.this_objective_checks_out") : (Loc.En("realm_creator.problems") + " ") + string.Join("; ", bad)));
                    break;
                }
                case RealmObstacle ro:
                {
                    var owner = R.Quests.SelectMany(q => q.Objectives).FirstOrDefault(o => o.Obstacles.Contains(ro));
                    var om = Quests.QuestModules.Obstacle(ro.Module);
                    f.Add(Field.Choice(Loc.En("realm_creator.obstacle_2"), () => ro.Module, v => { ro.Module = v; ro.Params.Clear(); }, () => Quests.QuestModules.Obstacles.Keys));
                    if (om != null)
                    {
                        f.Add(Field.Note(om.Doc));
                        if (owner != null && !om.Fits(owner.Kind, EmptyCtx(owner.Kind)))
                        {
                            f.Add(Field.Note(Loc.En("realm_creator.it_doesn_t_make_sense_around", ("kind", owner.Kind))));
                        }
                        foreach (var pd in om.Params) f.Add(ParamField(pd, ro.Params));
                    }
                    break;
                }
                case RealmObjective ob:
                    f.Add(Field.Choice("Kind", () => ob.Kind, v => ob.Kind = v, () => ObjectiveKinds));
                    f.Add(Field.Choice("Target", () => ob.Target, v => ob.Target = v, () => ob.Kind switch
                    {
                        "kill" or "talk" => ArchitectIds,
                        "reach" => LocationIds,
                        "collect" => RealmValidator.KnownObjectTypes.OrderBy(x => x),
                        _ => CreatorModel.Architects(R).SelectMany(x => x.a.Scripts).Select(s => s.Source).Concat(R.Dialogues.SelectMany(d => d.Nodes).SelectMany(n => n.Choices).Select(c => c.Effect))
                                .SelectMany(src => System.Text.RegularExpressions.Regex.Matches(src ?? "", "setflag\\(\"([^\"]+)\"").Select(m => m.Groups[1].Value)).Distinct(),
                    }));
                    if (ob.Kind == "flag")
                    {
                        f.Add(Field.Text(Loc.En("realm_creator.flag_name"), () => ob.Target, v => ob.Target = v));
                    }
                    if (ob.Kind == "collect")
                    {
                        f.Add(Field.Int(Loc.En("summon_screen.how_many"), () => ob.Count, v => ob.Count = v, 1, 999));
                    }
                    f.Add(Field.Text("Text", () => ob.Text, v => ob.Text = v, Loc.En("realm_creator.shown_when_it_s_done")));
                    if (Quests.QuestModules.Objective(ob.Kind) != null)
                    {
                        f.Add(Field.List(Loc.En("realm_creator.obstacles_what_guards_it_as_many"), () => ob.Obstacles, x => ObstacleLabel((RealmObstacle)x, ob.Kind), () => new RealmObstacle { Module = Quests.QuestModules.Obstacles.Values.FirstOrDefault(m => m.Fits(ob.Kind, EmptyCtx(ob.Kind)))?.Id ?? "knowingguards" }));
                    }
                    break;
                case RealmDialogue d:
                    f.Add(Field.Note(Loc.En("realm_creator.conversation_give_it_to_someone_with", ("id", d.Id))));
                    f.Add(Field.Choice(Loc.En("realm_creator.first_line"), () => d.Start, v => d.Start = v, () => d.Nodes.Select(n => n.Id)));
                    f.Add(Field.List(Loc.En("realm_creator.lines"), () => d.Nodes, x => $"{((RealmDialogueNode)x).Id}: {((RealmDialogueNode)x).Text}", () => new RealmDialogueNode { Id = "n" + (d.Nodes.Count + 1) }));
                    f.Add(Delete(d));
                    break;
                case RealmDialogueNode n:
                {
                    var owner = R.Dialogues.FirstOrDefault(d => d.Nodes.Contains(n));
                    f.Add(Field.Note($"Line {n.Id}" + (owner != null && owner.Start == n.Id ? (" " + Loc.En("realm_creator.the_first_line")) : "")));
                    f.Add(Field.Multi(Loc.En("realm_creator.they_say"), () => n.Text, v => n.Text = v));
                    f.Add(Field.List(Loc.En("realm_creator.replies_none_the_conversation_ends"), () => n.Choices, x => $"{((RealmDialogueChoice)x).Text} -> {(string.IsNullOrEmpty(((RealmDialogueChoice)x).Next) ? "end" : ((RealmDialogueChoice)x).Next)}", () => new RealmDialogueChoice { Text = "Goodbye." }));
                    break;
                }
                case RealmDialogueChoice ch:
                {
                    var owner = R.Dialogues.FirstOrDefault(d => d.Nodes.Any(n => n.Choices.Contains(ch)));
                    f.Add(Field.Text("Reply", () => ch.Text, v => ch.Text = v));
                    f.Add(Field.Choice("Then", () => ch.Next, v => ch.Next = v, () => new[] { "" }.Concat(owner?.Nodes.Select(n => n.Id) ?? Enumerable.Empty<string>())));
                    f.Add(Field.Text(Loc.En("realm_creator.only_if_luminous"), () => ch.Condition, v => ch.Condition = v, Loc.En("realm_creator.e_g_quest_q1_complete")));
                    f.Add(Field.Note(ScriptStatus(ch.Condition, "condition", true)));
                    f.Add(Field.Multi(Loc.En("realm_creator.effect_luminous"), () => ch.Effect, v => ch.Effect = v, Loc.En("realm_creator.e_g_setflag_told_true")));
                    f.Add(Field.Note(ScriptStatus(ch.Effect, "choice")));
                    break;
                }
                case RealmBook b:
                    f.Add(Field.Text("Title", () => b.Title, v => b.Title = v));
                    f.Add(Field.Multi("Text", () => b.Text, v => b.Text = v));
                    f.Add(Field.Note(Loc.En("realm_creator.give_an_item_book_scroll_wax")));
                    f.Add(Delete(b));
                    break;
                case RealmCutscene cs:
                    f.Add(Field.Note(Loc.En("realm_creator.cutscene_play_it_from_a_script", ("id", cs.Id), ("idB", cs.Id))));
                    f.Add(Field.Text("Name", () => cs.Name, v => cs.Name = v));
                    f.Add(Field.Button(Loc.En("realm_creator.play_it"), () => CutscenePlayer.Play(cs, id => R.Textures.FirstOrDefault(t => t.Id == id), id => R.Sounds.FirstOrDefault(s => s.Id == id))));
                    f.Add(Field.List(Loc.En("realm_creator.frames_in_order"), () => cs.Frames, x => { var fr = (RealmCutsceneFrame)x; return $"{(string.IsNullOrEmpty(fr.Texture) ? Loc.En("realm_creator.no_picture") : fr.Texture)}, {fr.Tenths / 10.0:0.0}s, {fr.Transition}, {fr.Motion}{(string.IsNullOrWhiteSpace(fr.Caption) ? "" : ": " + fr.Caption)}"; },
                        () => new RealmCutsceneFrame { Texture = cs.Frames.LastOrDefault()?.Texture ?? "", Transition = "crossfade" }));
                    f.Add(Delete(cs));
                    break;
                case RealmCutsceneFrame fr:
                {
                    var owner = R.Cutscenes.FirstOrDefault(c => c.Frames.Contains(fr));
                    f.Add(Field.Note(Loc.En("realm_creator.a_picture_import_a_png_into")));
                    f.Add(TextureField("Picture", () => fr.Texture, v => fr.Texture = v, TextureKind.Cutscene, TextureKind.Structure, TextureKind.Race, TextureKind.Architect, TextureKind.Furniture, TextureKind.Item));
                    f.Add(Field.Int(Loc.En("realm_creator.shows_for_tenths_of_a_second"), () => fr.Tenths, v => fr.Tenths = v, 1, 600, 5));
                    f.Add(Field.Multi(Loc.En("realm_creator.caption"), () => fr.Caption, v => fr.Caption = v, Loc.En("realm_creator.typed_out_under_the_picture")));
                    f.Add(Field.Choice(Loc.En("realm_creator.transition_in"), () => fr.Transition, v => fr.Transition = v, () => new[] { "fade", "crossfade", "flash", "cut" }));
                    f.Add(Field.Choice("Motion", () => fr.Motion, v => fr.Motion = v, () => new[] { "still", "pan left", "pan right", "pan up", "pan down", "zoom in", "zoom out", "shake" }));
                    f.Add(Field.Choice(Loc.En("realm_creator.sound_as_it_starts"), () => fr.Sound, v => fr.Sound = v, () => new[] { "" }.Concat(R.Sounds.Select(s => s.Id))));
                    if (owner != null)
                    {
                        f.Add(Field.Button(Loc.En("realm_creator.play_from_this_frame"), () => { var from = new RealmCutscene { Id = owner.Id, Frames = owner.Frames.Skip(owner.Frames.IndexOf(fr)).ToList() }; CutscenePlayer.Play(from, id => R.Textures.FirstOrDefault(t => t.Id == id), id => R.Sounds.FirstOrDefault(s => s.Id == id)); }));
                        int i = owner.Frames.IndexOf(fr);
                        if (i > 0)
                        {
                            f.Add(Field.Button(Loc.En("realm_creator.move_earlier"), () => { Changing(); owner.Frames.RemoveAt(i); owner.Frames.Insert(i - 1, fr); }));
                        }
                        if (i < owner.Frames.Count - 1)
                        {
                            f.Add(Field.Button(Loc.En("realm_creator.move_later"), () => { Changing(); owner.Frames.RemoveAt(i); owner.Frames.Insert(i + 1, fr); }));
                        }
                    }
                    break;
                }
                case RealmSound snd:
                    f.Add(Field.Text("Name", () => snd.Name, v => snd.Name = v));
                    f.Add(Field.Note(string.IsNullOrEmpty(snd.Data) ? Loc.En("realm_creator.empty_import_a_wav_file_only") : Loc.En("realm_creator.kb_of_sound", ("data", snd.Data.Length * 3 / 4 / 1024))));
                    f.Add(Field.Text(Loc.En("realm_creator.import_a_wav_file"), () => "", v =>
                    {
                        string path = (v ?? "").Trim().Trim('"');
                        try
                        {
                            var bytes = System.IO.File.ReadAllBytes(path);
                            if (bytes.Length < 12 || bytes[0] != 'R' || bytes[1] != 'I' || bytes[2] != 'F' || bytes[3] != 'F')
                            {
                                Status(Loc.En("realm_creator.that_isn_t_a_wav_file"), UITheme.Danger);
                                return;
                            }
                            if (bytes.Length > 2_000_000)
                            {
                                Status(Loc.En("realm_creator.too_long_sounds_are_at_most"), UITheme.Danger);
                                return;
                            }
                            snd.Data = Convert.ToBase64String(bytes);
                            if (string.IsNullOrWhiteSpace(snd.Name) || snd.Name == Loc.En("realm_creator.new_sound"))
                            {
                                snd.Name = System.IO.Path.GetFileNameWithoutExtension(path);
                            }
                            Status($"Imported {System.IO.Path.GetFileName(path)}.", UITheme.Success);
                        }
                        catch (Exception ex) { Status((Loc.En("realm_creator.couldn_t_read_it") + " ") + ex.Message, UITheme.Danger); }
                    }, "C:\\path\\sound.wav  (press Enter)"));
                    if (!string.IsNullOrEmpty(snd.Data))
                    {
                        f.Add(Field.Button(Loc.En("realm_creator.play_it"), () => CutscenePlayer.PlaySound(snd)));
                    }
                    f.Add(Delete(snd));
                    break;
                case RealmTextureData t:
                    f.Add(Field.Note($"Texture {t.Id}: {t.Kind}, {t.Width} x {t.Height}"));
                    f.AddRange(PixelEditor.ToolFields(t, Changing, s => Status(s)));
                    f.Add(Delete(t));
                    break;
            }
            return f;
        }
    }
}
