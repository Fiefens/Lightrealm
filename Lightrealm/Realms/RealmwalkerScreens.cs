using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using K = Microsoft.Xna.Framework.Input.Keys;

namespace Lightrealm.Realms
{
    public static class RealmwalkerScreens
    {
        public const string NewGame = "rwnewgame", Setup = "rwsetup", Browser = "rwbrowser", Creator = "rwcreator", Outfit = "rwoutfit";

        static readonly HashSet<string> Mine = new() { NewGame, Setup, Browser, Creator, Outfit, Realmwalker.StateRealmEnd, Realmwalker.StateCampaignOver };
        public static bool Owns(string state) => Mine.Contains(state) || Lightrealm.Realms.Creator.RealmCreator.Owns(state);

        static Color Gold => ScreenKit.RealmwalkerColor;

        // state
        static bool _multiplayer;
        static bool _realmwalker = false;   // New Game opens on Uncharted, singleplayer
        static Campaign _draft;
        enum Purpose { First, Queue, Next, Replace }
        static Purpose _purpose;
        static int _replaceIndex;
        static RealmList _tab = RealmList.Official;
        static string _search = "";
        static bool _searchFocus;
        static int _levelFilter;          // 0 = any
        static int _scroll, _selected = -1;
        static List<RealmEntry> _shown = new();
        static CharacterSpec _spec = new();
        static bool _nameFocus;
        static string _error = "";

        // update

        public static bool Update(Game1 game)
        {
            ScreenKit.Begin(game);
            string s = Game1.GameState;
            if (s == "mainscreen")
            {
                MainMenuHook(game);
                return false;
            }
            if (s == "partyturn" || s == "travelmenu")
            {
                UpdateOverlay(game);
                return false;
            }
            if (!Owns(s))
            {
                return false;
            }
            if (Lightrealm.Realms.Creator.RealmCreator.Owns(s))
            {
                Lightrealm.Realms.Creator.RealmCreator.Update(game);
                ScreenKit.Consume(game);
                return true;
            }

            switch (s)
            {
                case NewGame: UpdateNewGame(game); break;
                case Setup: UpdateSetup(game); break;
                case Browser: UpdateBrowser(game); break;
                case Creator: UpdateCreator(game); break;
                case Outfit: UpdateOutfit(game); break;
                case Realmwalker.StateRealmEnd: UpdateRealmEnd(game); break;
                case Realmwalker.StateCampaignOver: UpdateOver(game); break;
            }
            ScreenKit.Consume(game);   // these screens own the keyboard
            return true;
        }

        static void MainMenuHook(Game1 game)
        {
            // Play (New Game / Join Game / Load Game) and Create (the Realm Creator)
            if (Lightrealm.Realms.Creator.RealmCreator.MainMenu(game))
            {
                return;
            }
            if (ScreenKit.Key(K.C))
            {
                OpenNewGame();
                ScreenKit.Consume(game);
            }
        }

        // opens New Game with the default picked: Uncharted, singleplayer
        public static void OpenNewGame() { _error = ""; _realmwalker = false; _multiplayer = false; Game1.SwitchState(NewGame, false); }

        static void Go(string state) { _error = ""; Game1.SwitchState(state, false); }

        // New Game: Singleplayer / Multiplayer, Uncharted / Realmwalker
        static Rectangle ModeCard(int i) => new Rectangle(1280 - 640 + i * 660, 360, 620, 640);
        static Rectangle PlayerToggle(int i) => new Rectangle(1280 - 440 + i * 450, 1080, 430, 80);
        static Rectangle StartRect => new Rectangle(2560 - 400, 1300, 320, 72);
        static Rectangle WorldSettingsBox => new Rectangle(ModeCard(0).X, ModeCard(0).Bottom + 12, ModeCard(0).Width, 56);
        static Rectangle ConsoleBox => new Rectangle(ModeCard(1).X, ModeCard(1).Bottom + 12, ModeCard(1).Width, 56);   // under the Realmwalker card, mirroring Custom world settings

        static void UpdateNewGame(Game1 game)
        {
            if (ScreenKit.Pressed(ModeCard(0)))
            {
                _realmwalker = false;
            }
            if (ScreenKit.Pressed(ModeCard(1)))
            {
                _realmwalker = true;
            }
            if (ScreenKit.Pressed(PlayerToggle(0)))
            {
                _multiplayer = false;
            }
            if (ScreenKit.Pressed(PlayerToggle(1)))
            {
                _multiplayer = true;
            }
            if (ScreenKit.Pressed(WorldSettingsBox))
            {
                _realmwalker = false;
                Game1.CustomWorldSettings = !Game1.CustomWorldSettings;
                game.SaveSettingsPublic();
            }
            if (ScreenKit.Pressed(ConsoleBox))
            {
                ConsoleCommands.Chosen = !ConsoleCommands.Chosen;
            }
            if (ScreenKit.Pressed(ScreenKit.BackRect) || ScreenKit.Key(K.Escape))
            {
                Go(Lightrealm.Realms.Creator.RealmCreator.PlayMenu);
                return;
            }
            if (ScreenKit.Pressed(StartRect) || ScreenKit.Key(K.Enter))
            {
                if (!_realmwalker)
                {
                    // uncharted
                    Game1.SwitchState(Game1.TutorialDone || _multiplayer ? (game.SpeechToText ? "loadinglibraries" : "worldgenscreen") : "tutorialask", false);
                    Game1.PrepareNewGame();
                    Multiplayer.ModeSelected = _multiplayer;
                    return;
                }
                // one realm at a time: pick the first now, and the next one each time a realm ends
                _draft = new Campaign { Multiplayer = _multiplayer, Mode = CampaignMode.Stepwise, CarryLimit = _carryLimit, ConsoleEnabled = ConsoleCommands.Chosen && !_multiplayer };
                OpenBrowser(Purpose.First);
            }
        }
        static int _carryLimit;   // 0 = no limit

        // Campaign setup: in steps or prequeue
        static Rectangle SetupCard(int i) => new Rectangle(1280 - 640 + i * 660, 300, 620, 760);

        static void UpdateSetup(Game1 game)
        {
            if (ScreenKit.Pressed(SetupCard(0)))
            {
                _draft.Mode = CampaignMode.Stepwise;
                OpenBrowser(Purpose.First);
            }
            else if (ScreenKit.Pressed(SetupCard(1)))
            {
                _draft.Mode = CampaignMode.Prequeue;
                OpenBrowser(Purpose.Queue);
            }
            else if (ScreenKit.Pressed(ScreenKit.BackRect) || ScreenKit.Key(K.Escape))
            {
                Go(NewGame);
            }
        }

        // Realm browser
        static readonly Rectangle TabStrip = new Rectangle(80, 150, 1300, 70);
        static readonly Rectangle SearchBox = new Rectangle(80, 240, 820, 64);
        static Rectangle LevelMinus => new Rectangle(920, 240, 64, 64);
        static Rectangle LevelPlus => new Rectangle(1316, 240, 64, 64);
        static readonly Rectangle ListArea = new Rectangle(80, 330, 1300, 940);
        static readonly Rectangle Detail = new Rectangle(1440, 150, 1040, 1120);
        static Rectangle PickRect => new Rectangle(Detail.X + 40, Detail.Bottom - 110, 460, 72);
        static Rectangle DoneRect => new Rectangle(Detail.Right - 500, Detail.Bottom - 110, 460, 72);
        static Rectangle QueueRow(int i) => new Rectangle(Detail.X + 40, Detail.Y + 560 + i * 56, Detail.Width - 80, 50);

        static string _serverMsg = "";
        static Rectangle ServerRect => new(Detail.X + 40, Detail.Y + 440, 560, 64);
        static bool HideUnrated => _tab == RealmList.Unrated && !Server.RealmServerClient.ShowUnrated;

        static void OpenBrowser(Purpose p, int replaceIndex = -1)
        {
            _purpose = p; _replaceIndex = replaceIndex; _selected = -1; _scroll = 0;
            RefreshList();
            SyncOfficial();
            Go(Browser);
        }

        // Official realms live on the server
        static bool _officialSyncStarted;
        static volatile string _officialSyncDone;
        static void SyncOfficial()
        {
            if (_officialSyncStarted || Environment.GetEnvironmentVariable("LIGHTREALM_UITEST") != null)
            {
                return;
            }
            _officialSyncStarted = true;
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    int n = Server.RealmServerClient.Refresh(RealmList.Official);
                    _officialSyncDone = n > 0 ? Loc.En("realmwalker_screens.downloaded_official_realm_from_the_realm", ("n", n), ("T", (n == 1 ? "" : "s"))) : "";
                }
                catch { _officialSyncDone = ""; }
            });
        }

        static void RefreshList()
        {
            _shown = HideUnrated ? new List<RealmEntry>() : RealmLibrary.Search(RealmLibrary.List(_tab), _search, _levelFilter, _levelFilter == 0 ? int.MaxValue : _levelFilter).ToList();
            if (_selected >= _shown.Count)
            {
                _selected = -1;
            }
        }

        // the level the party will be when it reaches a realm being added now
        static int PartyLevelForPick()
        {
            if (_purpose == Purpose.Queue)
            {
                return 1 + _draft.Realms.Count; // each queued realm levels the party once
            }
            if (_purpose == Purpose.First)
            {
                return 1;
            }
            var c = Realmwalker.C;
            if (c == null)
            {
                return 1;
            }
            var levels = Realmwalker.PartyLevels(c, Game1.GameWorld);
            int now = RealmRules.HighestPlayableLevel(levels);
            if (_purpose == Purpose.Replace)
            {
                now += Math.Max(0, _replaceIndex - (c.Current + 1));
            }
            return now;
        }

        static Eligibility Eligible(RealmEntry e)
        {
            if (e.Problem != null)
            {
                return Eligibility.Removed;
            }
            return RealmRules.Check(e.Level, e.GameVersion, true, new[] { PartyLevelForPick() });
        }

        static void UpdateBrowser(Game1 game)
        {
            var lists = Enum.GetValues<RealmList>();
            for (int i = 0; i < lists.Length; i++)
                if (ScreenKit.Pressed(ScreenKit.Tab(TabStrip, i, lists.Length)))
                {
                    _tab = lists[i];
                    _selected = -1;
                    _scroll = 0;
                    RefreshList();
                }

            if (ScreenKit.Click)
            {
                _searchFocus = ScreenKit.Hover(SearchBox);
            }
            if (_searchFocus)
            {
                string before = _search;
                ScreenKit.Type(ref _search, 40);
                if (before != _search)
                {
                    RefreshList();
                }
            }
            if (ScreenKit.Pressed(LevelMinus))
            {
                _levelFilter = Math.Max(0, _levelFilter - 1);
                RefreshList();
            }
            if (ScreenKit.Pressed(LevelPlus))
            {
                _levelFilter = Math.Min(RealmRules.LevelCap, _levelFilter + 1);
                RefreshList();
            }

            int rows = ScreenKit.VisibleRows(ListArea);
            if (ScreenKit.Hover(ListArea) && ScreenKit.Scroll != 0)
            {
                _scroll = Math.Clamp(_scroll + ScreenKit.Scroll, 0, Math.Max(0, _shown.Count - rows));
            }
            for (int i = 0; i < rows && i + _scroll < _shown.Count; i++)
                if (ScreenKit.Pressed(ScreenKit.Row(ListArea, i)))
                {
                    _selected = i + _scroll;
                }

            if (_purpose == Purpose.Queue)
            {
                for (int i = 0; i < _draft.Realms.Count && i < 8; i++)
                    if (ScreenKit.Pressed(QueueRow(i)))
                    {
                        _draft.Realms.RemoveRange(i, _draft.Realms.Count - i);
                        break;
                    } // drop it and everything after
            }

            if (_officialSyncDone != null)
            {
                if (_officialSyncDone != "")
                {
                    _serverMsg = _officialSyncDone;
                }
                _officialSyncDone = null;
                RefreshList();
            }
            if (_tab != RealmList.Mine && ScreenKit.Pressed(ServerRect))
            {
                if (_tab == RealmList.Unrated && !Server.RealmServerClient.ShowUnrated)
                {
                    Server.RealmServerClient.ShowUnrated = true; // after reading the disclaimer
                }
                else
                {
                    int n = Server.RealmServerClient.Refresh(_tab);
                    _serverMsg = n < 0 ? Server.RealmServerClient.LastError : n == 0 ? Loc.En("realmwalker_screens.up_to_date_with_the_realm") : Loc.En("realmwalker_screens.downloaded_realm_from_the_realm_server", ("n", n), ("T", (n == 1 ? "" : "s")));
                    RefreshList();
                }
            }
            var sel = _selected >= 0 && _selected < _shown.Count ? _shown[_selected] : null;
            bool canPick = sel != null && Eligible(sel) == Eligibility.Ok;
            if (ScreenKit.Pressed(PickRect, canPick) || (canPick && !_searchFocus && ScreenKit.Key(K.Enter)))
            {
                Pick(sel);
            }
            if (_purpose == Purpose.Queue && ScreenKit.Pressed(DoneRect, _draft.Realms.Count > 0))
            {
                StartCharacters();
            }

            if (ScreenKit.Pressed(ScreenKit.BackRect) || (!_searchFocus && ScreenKit.Key(K.Escape)))
            {
                if (_purpose == Purpose.First || _purpose == Purpose.Queue)
                {
                    Go(NewGame);
                }
                else
                {
                    Go(Realmwalker.StateRealmEnd);
                }
            }
        }

        static void Pick(RealmEntry e)
        {
            CampaignRealm r;
            try { r = CampaignRealm.From(e.Load()); }
            catch (Exception ex) { _error = ex.Message; return; }
            switch (_purpose)
            {
                case Purpose.First:
                    _draft.Realms.Clear(); _draft.Realms.Add(r);
                    StartCharacters();
                    break;
                case Purpose.Queue:
                    _draft.Realms.Add(r);
                    _selected = -1;
                    break;
                case Purpose.Next:
                    Travel(r);
                    break;
                case Purpose.Replace:
                    Realmwalker.C.Realms[_replaceIndex] = r;
                    Go(Realmwalker.StateRealmEnd);
                    break;
            }
        }

        static void StartCharacters()
        {
            if (_draft.Multiplayer)
            {
                try { RealmwalkerNet.HostCampaign(_draft); _error = ""; }
                catch (Exception ex) { _error = ex.Message; }
                return;
            }
            _spec = NewSpec();
            Go(Creator);
        }

        public static void OpenMultiplayerCreator()
        {
            _spec = NewSpec();
            _nameFocus = false;
            _error = "";
            Game1.SwitchState(Creator, true);   // over any screen change still pending (the lobby's)
        }

        static bool MpCreator => Multiplayer.Active && Multiplayer.Phase == "rwchars";
        static bool MpOutfit => Multiplayer.Active && Multiplayer.Phase == "rwoutfit";

        // Character creator (identity), then outfit
        static readonly Rectangle CreatorPanel = new Rectangle(80, 150, 1500, 1120);
        static Rectangle NameRect => new Rectangle(CreatorPanel.X + 340, CreatorPanel.Y + 90, 760, 64);
        static Rectangle OptionRow(int i) => new Rectangle(CreatorPanel.X + 340, CreatorPanel.Y + 180 + i * 80, 760, 66);
        static Rectangle InspRow(int i) => new Rectangle(1640, 230 + i * 84, 840, 72);
        static readonly Rectangle PreviewPanel = new Rectangle(1640, 680, 840, 360);
        static readonly string[] CreatorRows = { "Race", "Sex", "Hair", "Brand", Loc.En("realmwalker_screens.brand_colour"), "Weapon", Loc.En("realmwalker_screens.weapon_metal"), Loc.En("realmwalker_screens.main_hand") };
        const int BrandColorRow = 4;
        static Rectangle StatRow(int i) => new Rectangle(CreatorPanel.Right - 380, CreatorPanel.Y + 180 + i * 80, 340, 66);

        // A character with every choice made (nothing left to chance)
        static CharacterSpec NewSpec() => new CharacterSpec
        {
            HairId = 0, Brand = Game1.BrandIDs.FirstOrDefault() ?? "", BrandColor = "white",
            StatValues = CharacterCreator.DefaultStatValues,
        };

        // the colour palette (brand colour, dyes): a grid of swatches to click
        static string _paletteFor;              // "brand", or a clothing type
        static bool _paletteNone;               // offer "none" (dyes)
        static readonly Rectangle PalettePanel = new Rectangle(1280 - 520, 380, 1040, 560);
        static List<string> PaletteColors => (_paletteNone ? new[] { "none" } : new string[0]).Concat(Game1.Colors).ToList();
        static Rectangle Swatch(int i) => new Rectangle(PalettePanel.X + 40 + (i % 6) * 162, PalettePanel.Y + 90 + (i / 6) * 132, 150, 120);
        static void OpenPalette(string forWhat, bool none) { _paletteFor = forWhat; _paletteNone = none; }

        static bool UpdatePalette(out string picked)
        {
            picked = null;
            if (_paletteFor == null)
            {
                return false;
            }
            var cols = PaletteColors;
            for (int i = 0; i < cols.Count; i++)
            {
                if (ScreenKit.Pressed(Swatch(i)))
                {
                    picked = cols[i];
                    break;
                }
            }
            if (picked != null || ScreenKit.Key(K.Escape) || (ScreenKit.Click && !PalettePanel.Contains(ScreenKit.Mouse)))
            {
                if (picked == null)
                {
                    _paletteFor = null;
                }
            }
            return true;
        }

        static void DrawPalette(SpriteBatch sb, string current)
        {
            if (_paletteFor == null)
            {
                return;
            }
            UITheme.Fill(sb, new Rectangle(0, 0, 2560, 1440), Color.Black * 0.5f);
            UITheme.Panel(sb, PalettePanel, _paletteFor == "brand" ? Loc.En("realmwalker_screens.brand_colour") : (Loc.En("realmwalker_screens.dye") + " ") + Cap(_paletteFor), true, Gold);
            var cols = PaletteColors;
            for (int i = 0; i < cols.Count; i++)
            {
                var r = Swatch(i);
                bool hover = ScreenKit.Hover(r), sel = cols[i] == current;
                UITheme.Fill(sb, r, UITheme.PanelFillSolid);
                var inner = new Rectangle(r.X + 8, r.Y + 8, r.Width - 16, r.Height - 44);
                if (cols[i] == "none")
                {
                    UITheme.Fill(sb, inner, new Color(60, 60, 66));
                    UITheme.Fill(sb, new Rectangle(inner.X, inner.Center.Y - 2, inner.Width, 4), UITheme.Danger * 0.7f);
                }
                else
                {
                    UITheme.Fill(sb, inner, Game1.ColorConverter[cols[i]]);
                }
                UITheme.Outline(sb, r, sel ? Gold : hover ? Color.White : UITheme.EdgeDim, sel ? 4 : 2);
                ScreenKit.Draw(sb, Game1.BabyShibafont, Cap(cols[i]), new Vector2(r.X + 10, r.Bottom - 32), UITheme.Text);
            }
        }

        // A button showing a colour as a swatch with its name
        static void ColorButton(SpriteBatch sb, Rectangle r, string color, bool enabled = true)
        {
            ScreenKit.Button(sb, r, "", enabled);
            if (!enabled)
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, "-", new Vector2(r.Center.X - 6, r.Y + 14), UITheme.TextFaint);
                return;
            }
            var sw = new Rectangle(r.X + 12, r.Y + 10, r.Height - 20, r.Height - 20);
            if (color == null || color == "none")
            {
                UITheme.Fill(sb, sw, new Color(60, 60, 66));
                UITheme.Fill(sb, new Rectangle(sw.X, sw.Center.Y - 2, sw.Width, 4), UITheme.Danger * 0.7f);
            }
            else
            {
                UITheme.Fill(sb, sw, Game1.ColorConverter.TryGetValue(color, out var c) ? c : Color.Gray);
            }
            UITheme.Outline(sb, sw, UITheme.EdgeDim, 1);
            ScreenKit.Draw(sb, Game1.BabyShibafont, Cap(color ?? "none"), new Vector2(sw.Right + 14, r.Y + 14), UITheme.Text);
        }

        public static Action<Architect, int, int, double> DrawPortrait;

        static void UpdateCreator(Game1 game)
        {
            if (MpCreator)
            {
                _error = RealmwalkerNet.LastRefusal;
                if (RealmwalkerNet.MyLocked)
                {
                    if (ScreenKit.Pressed(ScreenKit.BackRect))
                    {
                        LeaveSession();
                    }
                    return;
                }
            }
            if (UpdatePalette(out var pickedColor))
            {
                if (pickedColor != null)
                {
                    _spec.BrandColor = pickedColor;
                    _paletteFor = null;
                }
                return;
            }
            if (ScreenKit.Click)
            {
                _nameFocus = ScreenKit.Hover(NameRect);
            }
            if (_nameFocus)
            {
                ScreenKit.Type(ref _spec.Name, 30);
            }
            _spec.StatValues ??= CharacterCreator.DefaultStatValues;

            for (int i = 0; i < CreatorRows.Length; i++)
                if (ScreenKit.Pressed(OptionRow(i)))
                {
                    if (i == BrandColorRow)
                    {
                        OpenPalette("brand", false);
                    }
                    else
                    {
                        int dir = ScreenKit.Mouse.X < OptionRow(i).Center.X ? -1 : 1;
                        switch (i)
                        {
                            case 0: _spec.Race = Step(new[] { "luminarch", "nightfell", "archaix" }, _spec.Race, dir); break;
                            case 1: _spec.Sex = Step(new[] { "male", "female" }, _spec.Sex, dir); break;
                            case 2: _spec.HairId = Step(new[] { 0, 1, 2, 3 }, _spec.HairId, dir); break;
                            case 3: _spec.Brand = Step(Game1.BrandIDs, _spec.Brand, dir); break;
                            case 5: _spec.WeaponType = Step(CharacterCreator.StartingWeapons, _spec.WeaponType, dir); break;
                            case 6: _spec.WeaponMetal = Step(CharacterCreator.StartingMetals, _spec.WeaponMetal, dir); break;
                            case 7: _spec.LeftHanded = !_spec.LeftHanded; break;
                        }
                    }
                }
            for (int i = 0; i < 7; i++)
                if (ScreenKit.Pressed(StatRow(i)))
                {
                    CycleStat(7 - i, ScreenKit.Mouse.X < StatRow(i).Center.X ? -1 : 1);
                }

            var insp = Game1.InspirationsAvailable;
            for (int i = 0; i < insp.Count; i++)
                if (ScreenKit.Pressed(InspRow(i)))
                {
                    _spec.Inspirations = _spec.Inspirations.Contains(insp[i]) ? new List<string>() : new List<string> { insp[i] }; // one inspiration
                }

            if (MpCreator)
            {
                if (ScreenKit.Pressed(StartRect) || (!_nameFocus && ScreenKit.Key(K.Enter)))
                {
                    RealmwalkerNet.LockSpec(_spec);
                }
                if (ScreenKit.Pressed(ScreenKit.BackRect))
                {
                    LeaveSession();
                }
                return;
            }
            if (ScreenKit.Pressed(StartRect) || (!_nameFocus && ScreenKit.Key(K.Enter)))
            {
                try
                {
                    var first = _draft.Realms[0];
                    Realmwalker.Start(_draft, first, new List<CharacterSpec> { _spec }, enterPlay: false);
                    Go(Outfit);
                }
                catch (Exception ex) { _error = ex.Message; }
            }
            if (ScreenKit.Pressed(ScreenKit.BackRect) || (!_nameFocus && ScreenKit.Key(K.Escape)))
            {
                OpenBrowser(Purpose.First);
            }
        }

        static T Step<T>(IList<T> list, T current, int dir)
        {
            int i = Math.Max(0, list.IndexOf(current));
            return list[((i + dir) % list.Count + list.Count) % list.Count];
        }

        // the stat order: the row for
        static void CycleStat(int value, int dir)
        {
            var v = _spec.StatValues ??= CharacterCreator.DefaultStatValues;
            int had = Array.IndexOf(v, value);
            int next = ((had + dir) % 7 + 7) % 7;
            (v[had], v[next]) = (v[next], v[had]);
            _spec.BestStat = ""; _spec.WorstStat = "";   // the full order says it all
        }

        static string OptionValue(int row) => row switch
        {
            0 => Cap(_spec.Race),
            1 => Cap(_spec.Sex),
            2 => $"Style {Math.Max(0, _spec.HairId) + 1}",
            3 => Cap(_spec.Brand),
            4 => Cap(_spec.BrandColor),
            5 => Cap(_spec.WeaponType),
            6 => Cap(_spec.WeaponMetal),
            _ => _spec.LeftHanded ? "Left" : "Right",
        };

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        static Architect OutfitCharacter => Multiplayer.Active ? MultiplayerGame.OwnCharacter() : Game1.MostRecentPartyTurnArchitect;

        static Object Worn(Architect me, string type) => me?.Clothing.FirstOrDefault(o => o.Type == type && o.ClothingVisible);
        const int OutfitPerColumn = 16;
        static Rectangle OutfitRow(int i) => new Rectangle(160 + (i / OutfitPerColumn) * 660, 236 + (i % OutfitPerColumn) * 62, 420, 54);
        static Rectangle DyeRect(int i) => new Rectangle(OutfitRow(i).Right + 10, OutfitRow(i).Y, 210, 54);
        static string _outfitMsg = "";

        static void UpdateOutfit(Game1 game)
        {
            var me = OutfitCharacter;
            bool mp = MpOutfit;
            if (mp && RealmwalkerNet.MyReady)
            {
                if (ScreenKit.Pressed(ScreenKit.BackRect))
                {
                    LeaveSession();
                }
                return;
            }
            var types = CharacterCreator.ChoosableClothing;
            if (UpdatePalette(out var dyePicked))
            {
                if (dyePicked != null && me != null)
                {
                    string t = _paletteFor; _paletteFor = null;
                    if (mp)
                    {
                        RealmwalkerNet.Dress(me, t, true, dyePicked);
                    }
                    else
                    {
                        CharacterCreator.SetClothing(Game1.GameWorld, me, t, true, dyePicked);
                    }
                }
                return;
            }
            for (int i = 0; i < types.Length && me != null; i++)
            {
                var worn = Worn(me, types[i]);
                bool wear = worn != null;
                string dye = string.IsNullOrEmpty(worn?.DyedColor) ? "none" : worn.DyedColor;
                bool changed = false;
                if (ScreenKit.Pressed(OutfitRow(i)))
                {
                    wear = !wear;
                    changed = true;
                }
                if (worn != null && ScreenKit.Pressed(DyeRect(i)))
                {
                    OpenPalette(types[i], true);
                    return;
                }
                if (!changed)
                {
                    continue;
                }
                if (wear && worn == null && CharacterCreator.WornCount(me) >= CharacterCreator.MaxClothing)
                {
                    _outfitMsg = Loc.En("realmwalker_screens.at_most_pieces_of_clothing_take", ("maxClothing", CharacterCreator.MaxClothing));
                    continue;
                }
                _outfitMsg = "";
                // multiplayer
                if (mp)
                {
                    RealmwalkerNet.Dress(me, types[i], wear, dye);
                }
                else
                {
                    CharacterCreator.SetClothing(Game1.GameWorld, me, types[i], wear, dye);
                }
            }
            if (mp)
            {
                if (ScreenKit.Pressed(StartRect) || ScreenKit.Key(K.Enter))
                {
                    RealmwalkerNet.Ready();
                }
                if (ScreenKit.Pressed(ScreenKit.BackRect))
                {
                    LeaveSession();
                }
                return;
            }
            if (ScreenKit.Pressed(StartRect) || ScreenKit.Key(K.Enter))
            {
                Realmwalker.EnterPlayNow();
            }
        }

        // End of a realm
        static readonly Rectangle EndPanel = new Rectangle(160, 150, 2240, 1120);
        static Rectangle EndContinue => new Rectangle(2560 - 720, 1300, 640, 72);
        static Rectangle EndChoose => new Rectangle(2560 - 1400, 1300, 640, 72);
        static Rectangle PartyRow(int i) => new Rectangle(EndPanel.X + 60, EndPanel.Y + 300 + i * 80, 1000, 70);
        static Rectangle CampaignRow(int i) => new Rectangle(EndPanel.X + 1160, EndPanel.Y + 300 + i * 80, 1020, 70);

        static void UpdateRealmEnd(Game1 game)
        {
            var c = Realmwalker.C;
            if (c == null)
            {
                Go("mainscreen");
                return;
            }
            if (c.TestPlay)
            {
                if (ScreenKit.Pressed(EndContinue) || ScreenKit.Key(K.Enter) || ScreenKit.Pressed(ScreenKit.BackRect))
                {
                    Lightrealm.Realms.Creator.RealmCreator.BackFromTest(c);
                }
                return;
            }
            if (Multiplayer.Active && !Multiplayer.IsHost)
            {
                // the host chooses; everyone else waits (and may leave)
                if (ScreenKit.Pressed(ScreenKit.BackRect))
                {
                    LeaveSession();
                }
                return;
            }
            for (int i = 0; i < c.Characters.Count && i < 8; i++)
                if (ScreenKit.Pressed(PartyRow(i)) && c.Characters[i].State != CampaignCharacterState.Dead)
                {
                    c.Characters[i].TakingPart = !c.Characters[i].TakingPart;
                }

            UpdateRating(c);
            // one realm at a time: the next realm is chosen here, after each realm
            if (ScreenKit.Pressed(EndContinue) || ScreenKit.Key(K.Enter))
            {
                OpenBrowser(Purpose.Next);
            }
            if (ScreenKit.Pressed(ScreenKit.BackRect))
            {
                // save and quit: the campaign waits between realms in the save
                Game1.SaveGame(Game1.GameWorld, false);
                Go("mainscreen");
                Game1.PrepareNewGame();
            }
        }

        // rating a server realm once it's completed (level up and leave)
        static string _ratedKey = "", _completedKey = "", _rateMsg = "";
        static readonly int[] _stars = { 0, 0, 0 };
        static readonly string[] StarRows = { Loc.En("realmwalker_screens.gameplay"), Loc.En("path_screen.lore"), Loc.En("realmwalker_screens.level_accuracy") };
        static Rectangle StarRect(int row, int s) => new(EndPanel.X + 340 + s * 70, EndPanel.Bottom - 290 + row * 70, 62, 62);
        static Rectangle SendRating => new(EndPanel.X + 60, EndPanel.Bottom - 70, 300, 60);
        static Rectangle ReportRect => new(EndPanel.X + 380, EndPanel.Bottom - 70, 300, 60);
        static bool CanRate(Campaign c) => c.CurrentRealm?.State == CampaignRealmState.Completed && Server.RealmServerClient.IsFromServer(c.CurrentRealm.RealmId) && !c.TestPlay;

        static void UpdateRating(Campaign c)
        {
            if (!CanRate(c))
            {
                return;
            }
            var r = c.CurrentRealm;
            string key = c.Id + r.RealmId + c.Current;
            if (_completedKey != key)
            {
                _completedKey = key; Array.Clear(_stars); _rateMsg = "";
                // you must complete a realm before you can rate it: tell the server you did
                System.Threading.Tasks.Task.Run(() => Server.RealmServerClient.Complete(r.RealmId, r.Version));
            }
            for (int row = 0; row < 3; row++)
            {
                for (int s = 0; s < 5; s++)
                {
                    if (ScreenKit.Pressed(StarRect(row, s)))
                    {
                        _stars[row] = s + 1;
                    }
                }
            }
            if (ScreenKit.Pressed(SendRating, _stars.All(x => x > 0) && _ratedKey != key))
            {
                bool ok = Server.RealmServerClient.Rate(r.RealmId, _stars[0], _stars[1], _stars[2]);
                _rateMsg = ok ? Loc.En("realmwalker_screens.thanks_for_rating") : Server.RealmServerClient.LastError;
                if (ok)
                {
                    _ratedKey = key;
                }
            }
            if (ScreenKit.Pressed(ReportRect))
            {
                _rateMsg = Server.RealmServerClient.Report(r.RealmId, Loc.En("realmwalker_screens.reported_from_the_end_of_the")) ? Loc.En("realmwalker_screens.reported_to_the_moderators") : Server.RealmServerClient.LastError;
            }
        }

        static void DrawRating(SpriteBatch sb, Campaign c)
        {
            if (!CanRate(c))
            {
                return;
            }
            ScreenKit.Draw(sb, Game1.Shibafont, Loc.En("realmwalker_screens.rate_this_realm"), new Vector2(EndPanel.X + 60, EndPanel.Bottom - 350), UITheme.TextMuted);
            for (int row = 0; row < 3; row++)
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, StarRows[row], new Vector2(EndPanel.X + 60, StarRect(row, 0).Y + 16), UITheme.Text);
                for (int s = 0; s < 5; s++) ScreenKit.Button(sb, StarRect(row, s), (s + 1).ToString(), true, _stars[row] > s, Gold);
            }
            ScreenKit.Button(sb, SendRating, Loc.En("realmwalker_screens.send_rating"), _stars.All(x => x > 0));
            ScreenKit.Button(sb, ReportRect, "Report");
            if (_rateMsg != "")
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, _rateMsg, new Vector2(ReportRect.Right + 30, ReportRect.Y + 16), UITheme.TextMuted);
            }
        }

        static void Travel(CampaignRealm r)
        {
            try
            {
                if (Multiplayer.Active)
                {
                    RealmwalkerNet.SubmitTravel(r); // every copy travels when the action comes back
                }
                else
                {
                    Realmwalker.TravelTo(r);
                }
                _error = "";
            }
            catch (Exception ex) { _error = ex.Message; Game1.SwitchState(Realmwalker.StateRealmEnd, false); }
        }

        // Campaign over
        static void UpdateOver(Game1 game)
        {
            if ((Realmwalker.C ?? Game1.GameWorld?.Campaign)?.TestPlay == true && (ScreenKit.Pressed(StartRect) || ScreenKit.Key(K.Enter) || ScreenKit.Key(K.Escape)))
            {
                Lightrealm.Realms.Creator.RealmCreator.BackFromTest(Realmwalker.C ?? Game1.GameWorld?.Campaign);
                return;
            }
            if (ScreenKit.Pressed(StartRect) || ScreenKit.Key(K.Enter) || ScreenKit.Key(K.Escape))
            {
                Go("mainscreen");
                Game1.PrepareNewGame();   // also leaves a multiplayer session
            }
        }

        static void LeaveSession()
        {
            Multiplayer.Leave();
            Game1.GameWorld = null;
            Go("mainscreen");
        }

        // In-realm overlay: banner, and the gateway's waiting characters
        static Rectangle StepOutRect(int i) => new Rectangle(2560 - 560, 200 + i * 70, 480, 60);

        static void UpdateOverlay(Game1 game)
        {
            if (RealmRuntime.UpdateWindow(game))
            {
                return; // a conversation or book is open
            }
            if (!Realmwalker.Active || Game1.GameState != "partyturn")
            {
                return;
            }
            int i = 0;
            foreach (var a in Realmwalker.Waiting().ToList())
            {
                if (ScreenKit.Pressed(StepOutRect(i)) && (!Multiplayer.Active || MultiplayerGame.IsMine(a) || Multiplayer.IsHost))
                {
                    if (Multiplayer.Active)
                    {
                        RealmwalkerNet.StepOut(a);
                    }
                    else
                    {
                        Realmwalker.LeaveGateway(a);
                    }
                    ScreenKit.Consume(game);
                    return;
                }
                i++;
            }
        }

        // screenshot tour (test-only, LIGHTREALM_UITEST=rwshots)

        internal static Func<int, bool> TourWait;
        static int _tourMoved;

        internal static string TourStep(int i)
        {
            switch (i)
            {
                case 0: _realmwalker = true; _multiplayer = false; Go(NewGame); return "newgame";
                case 1:
                    _draft = new Campaign { Mode = CampaignMode.Stepwise }; OpenBrowser(Purpose.First);
                    _selected = _shown.FindIndex(e => e.Id == "test-valley");
                    return "browser";
                case 2:
                    _draft.Realms.Clear(); _draft.Realms.Add(CampaignRealm.From(RealmLibrary.Find("test-valley").Load()));
                    _spec = NewSpec(); _spec.Name = Loc.En("realmwalker_screens.tess"); _spec.Race = "nightfell"; _spec.Sex = "female"; _spec.HairId = 2;
                    _spec.Inspirations = new List<string> { "Gain +5 Max Energy." }; _spec.StatValues = new[] { 4, 3, 7, 6, 1, 2, 5 };
                    Go(Creator); return "creator";
                case 3:
                    Go(Creator); OpenPalette("brand", false); return "brandpalette";
                case 4:
                    _paletteFor = null;
                    Realmwalker.SkipAutosaveForTests = true;
                    Realmwalker.Start(_draft, _draft.Realms[0], new List<CharacterSpec> { _spec }, enterPlay: false);
                    var tess = Game1.MostRecentPartyTurnArchitect;
                    CharacterCreator.SetClothing(Game1.GameWorld, tess, "cape", true, "purple");
                    CharacterCreator.SetClothing(Game1.GameWorld, tess, "large hat", true, "yellow");
                    CharacterCreator.SetClothing(Game1.GameWorld, tess, "shortsleeve shirt", true, "none");
                    CharacterCreator.SetClothing(Game1.GameWorld, tess, "pants", true, "none");
                    Go(Outfit); return "outfit";
                case 5:
                    OpenPalette("cape", true); return "dyepalette";
                case 6:
                    _paletteFor = null;
                    Realmwalker.EnterPlayNow(); return "play";
                case 7:
                    // visit the gateway location from the map
                    TourWait = f =>
                    {
                        string st = Game1.GameState;
                        if (st == "travelmenu" && f % 30 == 0)
                        {
                            UIPreview.InjectKeys.Add(K.Enter);
                        }
                        else if (st == "exposition" && f % 15 == 0)
                        {
                            UIPreview.InjectKeys.Add(K.Space);
                        }
                        if (st != "partyturn" || f < 60)
                        {
                            return false;
                        }
                        // screenshot only: stand on the middle block, where the gateway structure is
                        var me = Game1.MostRecentPartyTurnArchitect;
                        var mid = me.District.DistrictMap[24];
                        if (me.Block != mid)
                        {
                            me.Block.Architects.Remove(me); me.Block = mid; mid.Architects.Add(me); _tourMoved = f;
                            // a few items on the ground, to check how item art draws at this resolution
                            var light = Game1.GameWorld.Cloths.First(m => m.Color == "white");
                            foreach (var t in new[] { "vial", "dagger", "book", "candle", "shortsword", "bandage", "chest", "table", "barrel", "orb" })
                                mid.Objects.Add(new Object(null, t, new EntityList<Material> { light }, null));
                        }
                        return f - _tourMoved > 30;
                    };
                    return "gatewaydistrict";
                case 8:
                    Realmwalker.C.CurrentRealm.LevelledUp.Add(Game1.MostRecentPartyTurnArchitect.Name);
                    Realmwalker.EndRealm();
                    Go(Realmwalker.StateRealmEnd); return "realmend";
                case 9:
                    Realmwalker.C.Over = true; Realmwalker.C.OverReason = Loc.En("realmwalker_screens.tess_died_in_the_test_ridge");
                    Go(Realmwalker.StateCampaignOver); return "over";
                default: return null;
            }
        }

        // draw

        public static void Draw(SpriteBatch sb)
        {
            if (Lightrealm.Realms.Creator.RealmCreator.Owns(Game1.GameState))
            {
                Lightrealm.Realms.Creator.RealmCreator.Draw(sb);
                return;
            }
            ScreenKit.Background(sb);
            switch (Game1.GameState)
            {
                case NewGame: DrawNewGame(sb); break;
                case Setup: DrawSetup(sb); break;
                case Browser: DrawBrowser(sb); break;
                case Creator: DrawCreator(sb); break;
                case Outfit: DrawOutfit(sb); DrawPalette(sb, Worn(OutfitCharacter, _paletteFor ?? "")?.DyedColor ?? "none"); break;
                case Realmwalker.StateRealmEnd: DrawRealmEnd(sb); break;
                case Realmwalker.StateCampaignOver: DrawOver(sb); break;
            }
            if (!string.IsNullOrEmpty(_error))
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, _error, new Rectangle(440, 1312, 1600, 60), UITheme.Danger);
            }
        }

        static void DrawNewGame(SpriteBatch sb)
        {
            ScreenKit.Breadcrumb(sb, _realmwalker ? Gold : ScreenKit.UnchartedColor, Loc.En("realmwalker_screens.new_game"));
            ScreenKit.Card(sb, ModeCard(0), Loc.En("realmwalker_screens.uncharted"), Loc.En("realmwalker_screens.a_whole_generated_world_with_its"), !_realmwalker, true, ScreenKit.UnchartedColor);
            ScreenKit.Checkbox(sb, WorldSettingsBox, Loc.En("realmwalker_screens.custom_world_settings"), Game1.CustomWorldSettings, ScreenKit.UnchartedColor);
            ScreenKit.Checkbox(sb, ConsoleBox, Loc.En("realmwalker_screens.console_commands"), ConsoleCommands.Chosen, _realmwalker ? Gold : ScreenKit.UnchartedColor);
            ScreenKit.Card(sb, ModeCard(1), Loc.En("realmwalker_screens.realmwalker"), Loc.En("realmwalker_screens.a_campaign_of_short_handmade_realms"), _realmwalker, true, Gold);
            var accent = _realmwalker ? Gold : ScreenKit.UnchartedColor;
            ScreenKit.Button(sb, PlayerToggle(0), Loc.EnLabel("button.singleplayer"), true, !_multiplayer, accent);
            ScreenKit.Button(sb, PlayerToggle(1), Loc.EnLabel("button.multiplayer"), true, _multiplayer, accent);
            string hover =
                ScreenKit.Hover(ConsoleBox) ? Loc.En("realmwalker_screens.allow_commands_typed_with_in_the") :
                ScreenKit.Hover(WorldSettingsBox) ? Loc.En("realmwalker_screens.choose_the_world_s_age_size") :
                ScreenKit.Hover(PlayerToggle(0)) ? Loc.En("realmwalker_screens.play_on_your_own") :
                ScreenKit.Hover(PlayerToggle(1)) ? (_realmwalker ? Loc.En("realmwalker_screens.host_a_campaign_for_up_to") : Loc.En("realmwalker_screens.host_a_game_for_friends_they")) :
                ScreenKit.Hover(ModeCard(0)) ? Loc.En("realmwalker_screens.uncharted_a_generated_world_with_thousands") :
                ScreenKit.Hover(ModeCard(1)) ? Loc.En("realmwalker_screens.realmwalker_level_up_through_handmade_realms") : "";
            ScreenKit.Wrapped(sb, Game1.BabyShibafont, hover, new Rectangle(640, 1190, 1280, 80), UITheme.TextMuted, center: true);
            ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
            ScreenKit.Button(sb, StartRect, Loc.EnLabel("button.continue_2"));
        }

        static void DrawSetup(SpriteBatch sb)
        {
            ScreenKit.Breadcrumb(sb, Gold, Loc.En("realmwalker_screens.new_game"), Loc.En("realmwalker_screens.realmwalker"));
            ScreenKit.Card(sb, SetupCard(0), Loc.En("realmwalker_screens.in_steps"), Loc.En("realmwalker_screens.pick_one_realm_at_a_time"), false, true, Gold);
            ScreenKit.Card(sb, SetupCard(1), Loc.En("realmwalker_screens.prequeue"), Loc.En("realmwalker_screens.choose_the_whole_chain_now_a"), false, true, Gold);
            ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
        }

        static void DrawBrowser(SpriteBatch sb)
        {
            string where = _purpose switch { Purpose.Queue => Loc.En("realmwalker_screens.prequeue"), Purpose.Next => Loc.En("realmwalker_screens.next_realm"), Purpose.Replace => Loc.En("realmwalker_screens.replace_realm"), _ => Loc.En("realmwalker_screens.first_realm") };
            if (_purpose == Purpose.First || _purpose == Purpose.Queue)
            {
                ScreenKit.Breadcrumb(sb, Gold, Loc.En("realmwalker_screens.new_game"), Loc.En("realmwalker_screens.realmwalker"), where);
            }
            else
            {
                ScreenKit.Breadcrumb(sb, Gold, Loc.En("realmwalker_screens.realmwalker"), where);
            }

            ScreenKit.Tabs(sb, TabStrip, Enum.GetNames<RealmList>(), (int)_tab, Gold);
            ScreenKit.TextBox(sb, SearchBox, _search, _searchFocus, Loc.En("realmwalker_screens.search_names_descriptions_and_tags"));
            ScreenKit.Button(sb, LevelMinus, "-");
            ScreenKit.Button(sb, LevelPlus, "+");
            var lr = new Rectangle(LevelMinus.Right + 8, LevelMinus.Y, LevelPlus.X - LevelMinus.Right - 16, 64);
            UITheme.Fill(sb, lr, UITheme.PanelFillSolid);
            var lt = _levelFilter == 0 ? Loc.En("realmwalker_screens.any_level") : $"Level {_levelFilter}";
            var lsz = ScreenKit.Measure(Game1.Shibafont, lt);
            ScreenKit.Draw(sb, Game1.Shibafont, lt, new Vector2(lr.Center.X - lsz.X / 2, lr.Center.Y - lsz.Y / 2), UITheme.Text);

            int rows = ScreenKit.VisibleRows(ListArea);
            if (_shown.Count == 0)
            {
                string empty = HideUnrated ? Server.RealmServerClient.UnratedDisclaimer + (" " + Loc.En("realmwalker_screens.showing_them_is_your_choice_press")) : _tab switch
                {
                    RealmList.Published or RealmList.Unrated => Loc.En("realmwalker_screens.published_and_unrated_realms_come_from"),
                    RealmList.Mine => Loc.En("realmwalker_screens.realms_you_make_in_the_realm"),
                    _ => Loc.En("realmwalker_screens.no_realms_match"),
                };
                ScreenKit.Wrapped(sb, Game1.Shibafont, empty, new Rectangle(ListArea.X + 20, ListArea.Y + 20, ListArea.Width - 40, 200), UITheme.TextMuted);
            }
            for (int i = 0; i < rows && i + _scroll < _shown.Count; i++)
            {
                var e = _shown[i + _scroll];
                var r = ScreenKit.Row(ListArea, i);
                bool sel = i + _scroll == _selected;
                var elig = Eligible(e);
                UITheme.Fill(sb, r, sel ? UITheme.TabFill : UITheme.PanelFill * (ScreenKit.Hover(r) ? 0.95f : 0.7f));
                if (sel)
                {
                    UITheme.Fill(sb, new Rectangle(r.X, r.Y, 6, r.Height), Gold);
                }
                UITheme.Diamond(sb, new Vector2(r.X + 56, r.Center.Y), 52, elig == Eligibility.Ok ? Gold : UITheme.TextFaint, ring: true);
                var lv = e.Level.ToString();
                var lsz2 = ScreenKit.Measure(Game1.Shibafont, lv);
                ScreenKit.Draw(sb, Game1.Shibafont, lv, new Vector2(r.X + 56 - lsz2.X / 2, r.Center.Y - lsz2.Y / 2), UITheme.Text);
                ScreenKit.Draw(sb, Game1.Shibafont, e.Name, new Vector2(r.X + 110, r.Y + 8), elig == Eligibility.Ok ? UITheme.Text : UITheme.TextMuted);
                string sub = e.Problem ?? (elig != Eligibility.Ok ? RealmRules.Explain(elig, e.Level, PartyLevelForPick()) : $"{Cap(e.Difficulty)} - {string.Join(", ", e.Tags)}");
                ScreenKit.Draw(sb, Game1.BabyShibafont, sub, new Vector2(r.X + 110, r.Y + 50), elig == Eligibility.Ok ? UITheme.TextMuted : UITheme.Notice);
                if (elig != Eligibility.Ok)
                {
                    ScreenKit.Lock(sb, new Vector2(r.Right - 40, r.Center.Y), UITheme.Notice);
                }
            }

            // detail (master-detail)
            UITheme.Panel(sb, Detail, Loc.En("realmwalker_screens.realm"));
            var sel2 = _selected >= 0 && _selected < _shown.Count ? _shown[_selected] : null;
            if (sel2 != null)
            {
                int x = Detail.X + 40, y = Detail.Y + 80;
                ScreenKit.Draw(sb, Game1.Shibafont, sel2.Name, new Vector2(x, y), Gold);
                ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realmwalker_screens.level_version_made_for", ("level", sel2.Level), ("cap", Cap(sel2.Difficulty)), ("version", sel2.Version), ("gameVersion", sel2.GameVersion)), new Vector2(x, y + 50), UITheme.TextMuted);
                if (sel2.GameVersion != Game1.Version)
                {
                    ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realmwalker_screens.different_game_version_this_is_so", ("version", Game1.Version)), new Vector2(x, y + 84), UITheme.Notice);
                }
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, sel2.Description, new Rectangle(x, y + 130, Detail.Width - 80, 220), UITheme.Text);
                if (sel2.Tags.Count > 0)
                {
                    ScreenKit.Draw(sb, Game1.BabyShibafont, (Loc.En("realmwalker_screens.tags") + " ") + string.Join(", ", sel2.Tags), new Vector2(x, y + 360), UITheme.TextMuted);
                }
            }
            if (_purpose == Purpose.Queue)
            {
                ScreenKit.Draw(sb, Game1.Shibafont, Loc.En("realmwalker_screens.your_chain_click_one_to_remove"), new Vector2(Detail.X + 40, Detail.Y + 520), UITheme.TextMuted);
                for (int i = 0; i < _draft.Realms.Count && i < 8; i++)
                {
                    var q = _draft.Realms[i];
                    var r = QueueRow(i);
                    UITheme.Fill(sb, r, UITheme.PanelFill * (ScreenKit.Hover(r) ? 1f : 0.7f));
                    ScreenKit.Draw(sb, Game1.BabyShibafont, $"{i + 1}.  Level {q.Level} - {q.Name}", new Vector2(r.X + 14, r.Y + 10), UITheme.Text);
                }
                ScreenKit.Button(sb, DoneRect, Loc.En("realmwalker_screens.make_characters"), _draft.Realms.Count > 0);
            }
            if (_tab != RealmList.Mine)
            {
                ScreenKit.Button(sb, ServerRect, HideUnrated ? Loc.En("realmwalker_screens.show_unrated_realms") : Loc.En("realmwalker_screens.refresh_from_server"));
            }
            if (!string.IsNullOrEmpty(_serverMsg) && _tab != RealmList.Mine)
            {
                ScreenKit.Wrapped(sb, Game1.BabyShibafont, _serverMsg, new Rectangle(ServerRect.X, ServerRect.Bottom + 8, Detail.Width - 80, 60), UITheme.TextMuted);
            }
            string pick = _purpose switch { Purpose.Queue => Loc.En("realmwalker_screens.add_to_chain"), Purpose.Next => Loc.En("realmwalker_screens.travel_there"), Purpose.Replace => Loc.En("realmwalker_screens.use_this_realm"), _ => "Choose" };
            ScreenKit.Button(sb, PickRect, pick, sel2 != null && Eligible(sel2) == Eligibility.Ok);
            ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
        }

        static void DrawCreator(SpriteBatch sb)
        {
            ScreenKit.Breadcrumb(sb, Gold, Multiplayer.Active ? Loc.EnLabel("button.multiplayer") : Loc.En("realmwalker_screens.new_game"), Loc.En("realmwalker_screens.realmwalker"), Loc.En("realmwalker_screens.character"));
            UITheme.Panel(sb, CreatorPanel, Loc.En("realmwalker_screens.your_character"));
            ScreenKit.Label(sb, "Name", CreatorPanel.X + 60, NameRect.Y + 12, UITheme.TextMuted);
            ScreenKit.TextBox(sb, NameRect, _spec.Name, _nameFocus, Loc.En("realmwalker_screens.leave_empty_for_a_generated_name"));
            for (int i = 0; i < CreatorRows.Length; i++)
            {
                var r = OptionRow(i);
                var rr = new Rectangle(r.X, r.Y, r.Width - 400, r.Height);   // narrower: the stat order sits to the right
                ScreenKit.Label(sb, CreatorRows[i], CreatorPanel.X + 60, r.Y + 16, UITheme.TextMuted);
                if (i == BrandColorRow)
                {
                    ColorButton(sb, rr, _spec.BrandColor);
                }
                else
                {
                    ScreenKit.Button(sb, rr, "<   " + OptionValue(i) + "   >");
                }
            }
            ScreenKit.Label(sb, Loc.En("realmwalker_screens.stat_order"), StatRow(0).X, CreatorPanel.Y + 120, UITheme.TextMuted);
            for (int i = 0; i < 7; i++)
            {
                var r = StatRow(i);
                ScreenKit.Draw(sb, Game1.Shibafont, (7 - i).ToString(), new Vector2(r.X - 44, r.Y + 12), i == 0 ? UITheme.Success : i == 6 ? UITheme.Notice : UITheme.TextMuted);
                ScreenKit.Button(sb, r, "<  " + (_spec.StatValues == null ? "" : CharacterCreator.Stats[Array.IndexOf(_spec.StatValues, (7 - i))]) + "  >");
            }
            ScreenKit.Wrapped(sb, Game1.BabyShibafont,
                Loc.En("realmwalker_screens.every_realmwalker_character_starts_at_level"),
                new Rectangle(CreatorPanel.X + 60, OptionRow(CreatorRows.Length).Y + 20, CreatorPanel.Width - 120, 200), UITheme.TextMuted);

            ScreenKit.Label(sb, Loc.En("realmwalker_screens.inspiration_pick_one"), 1640, 160, UITheme.TextMuted);
            var insp = Game1.InspirationsAvailable;
            for (int i = 0; i < insp.Count; i++)
                ScreenKit.Button(sb, InspRow(i), insp[i], true, _spec.Inspirations.Contains(insp[i]), Gold);
            DrawPreview(sb, PreviewPanel, CharacterPreview.For(_spec), true);
            DrawPalette(sb, _spec.BrandColor);

            if (MpCreator)
            {
                bool locked = RealmwalkerNet.MyLocked;
                if (locked)
                {
                    UITheme.Fill(sb, CreatorPanel, Color.Black * 0.25f);
                }
                int y = 1060;
                foreach (var p in Multiplayer.Players)
                {
                    ScreenKit.Draw(sb, Game1.BabyShibafont, p.Name + (p.PrefsLocked ? ("  " + Loc.En("realmwalker_screens.locked_in")) : ("  " + Loc.En("realmwalker_screens.choosing"))), new Vector2(1640, y), p.PrefsLocked ? UITheme.Success : p.Color);
                    y += 40;
                }
                ScreenKit.Button(sb, ScreenKit.BackRect, "Leave");
                ScreenKit.Button(sb, StartRect, locked ? Loc.EnLabel("button.locked_in") : Loc.EnLabel("button.lock_in"), !locked);
                return;
            }
            ScreenKit.Button(sb, ScreenKit.BackRect, "Back");
            ScreenKit.Button(sb, StartRect, "Create");
        }

        static void DrawPreview(SpriteBatch sb, Rectangle panel, Architect a, bool previewWorld)
        {
            UITheme.Panel(sb, panel, Loc.En("character_preview.preview"));
            if (a == null || DrawPortrait == null)
            {
                ScreenKit.Label(sb, Loc.En("realmwalker_screens.no_preview"), panel.X + 30, panel.Y + 80, UITheme.TextMuted);
                return;
            }
            const double scale = 0.28;
            int w = (int)(300 * scale), h = (int)(1000 * scale);
            int x = panel.X + 60, y = panel.Bottom - h - 24;
            if (previewWorld)
            {
                CharacterPreview.WithWorld(() => DrawPortrait(a, x, y, scale));
            }
            else
            {
                try { DrawPortrait(a, x, y, scale); } catch { }
            }
            int tx = x + w + 70, ty = panel.Y + 70;
            foreach (var st in CharacterCreator.Stats)
            {
                int v = CharacterCreator.GetStat(a, st);
                ScreenKit.Draw(sb, Game1.BabyShibafont, $"{st,-11} {v}", new Vector2(tx, ty), v == 7 ? UITheme.Success : v == 1 ? UITheme.Notice : UITheme.Text);
                ty += 36;
            }
            if (previewWorld)
            {
                ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realmwalker_screens.you_get_exactly_this_character_dress"), new Vector2(tx, panel.Bottom - 46), UITheme.TextFaint);
            }
        }

        static void DrawOutfit(SpriteBatch sb)
        {
            ScreenKit.Breadcrumb(sb, Gold, Loc.En("realmwalker_screens.new_game"), Loc.En("realmwalker_screens.realmwalker"), Loc.En("realmwalker_screens.character"), Loc.En("summon_screen.outfit"));
            var me = OutfitCharacter;
            UITheme.Panel(sb, new Rectangle(120, 150, 1360, 1120), Loc.En("realmwalker_screens.outfit_wearing_of", ("T", (me == null ? 0 : CharacterCreator.WornCount(me))), ("maxClothing", CharacterCreator.MaxClothing)));
            var types = CharacterCreator.ChoosableClothing;
            for (int i = 0; i < types.Length && me != null; i++)
            {
                var worn = Worn(me, types[i]);
                ScreenKit.Button(sb, OutfitRow(i), Cap(types[i]), true, worn != null, Gold);
                ColorButton(sb, DyeRect(i), string.IsNullOrEmpty(worn?.DyedColor) ? "none" : worn.DyedColor, worn != null);
            }
            ScreenKit.Draw(sb, Game1.BabyShibafont, string.IsNullOrEmpty(_outfitMsg) ? Loc.En("realmwalker_screens.click_a_piece_to_put_it") : _outfitMsg,
                new Vector2(160, 1232), string.IsNullOrEmpty(_outfitMsg) ? UITheme.TextMuted : UITheme.Notice);
            if (me != null)
            {
                UITheme.Panel(sb, new Rectangle(1560, 150, 920, 1120), me.Name);
                if (DrawPortrait != null)
                {
                    try { DrawPortrait(me, 1600, 230, 0.3); } catch { }
                }
                int y = 590;
                foreach (var line in new[]
                {
                    $"Level {me.Level} {me.Sex} {me.Race?.Name}",
                    me.MainHeldObject == null ? Loc.En("realmwalker_screens.holding_nothing") : $"Holding a {me.MainHeldObject.Materials.FirstOrDefault()?.Name} {me.MainHeldObject.Type}",
                    Loc.En("realmwalker_screens.str_dex_agl_end", ("strength", me.Strength), ("dexterity", me.Dexterity), ("agility", me.Agility), ("endurance", me.Endurance)),
                    Loc.En("realmwalker_screens.cha_foc_cre", ("charisma", me.Charisma), ("focus", me.Focus), ("creativity", me.Creativity)),
                    $"Spells: {string.Join(", ", me.SpellsKnown.Select(s => s.Metadata))}",
                    $"Skills: {string.Join(", ", me.SkillsKnown.Select(s => s.Metadata))}",
                    Loc.En("realmwalker_screens.starting_realm", ("currentRealm", Realmwalker.C?.CurrentRealm?.Name)),
                })
                {
                    ScreenKit.Wrapped(sb, Game1.BabyShibafont, line, new Rectangle(1600, y, 840, 90), UITheme.Text);
                    y += 80;
                }
            }
            if (MpOutfit)
            {
                int y = 1000;
                foreach (var p in Multiplayer.Players)
                {
                    ScreenKit.Draw(sb, Game1.BabyShibafont, p.Name + (p.StatsLocked ? ("  " + Loc.En("realmwalker_screens.ready")) : ("  " + Loc.En("realmwalker_screens.dressing"))), new Vector2(1600, y), p.StatsLocked ? UITheme.Success : p.Color);
                    y += 40;
                }
                ScreenKit.Button(sb, ScreenKit.BackRect, "Leave");
                ScreenKit.Button(sb, StartRect, RealmwalkerNet.MyReady ? "Waiting..." : "Ready", !RealmwalkerNet.MyReady);
                return;
            }
            ScreenKit.Button(sb, StartRect, Loc.En("realmwalker_screens.enter_the_realm"));
        }

        static void DrawRealmEnd(SpriteBatch sb)
        {
            var c = Realmwalker.C;
            if (c == null)
            {
                return;
            }
            ScreenKit.Breadcrumb(sb, Gold, Loc.En("realmwalker_screens.realmwalker"), Loc.En("realmwalker_screens.between_realms"));
            var r = c.CurrentRealm;
            UITheme.Panel(sb, EndPanel, r?.Name ?? Loc.En("realmwalker_screens.realm"));
            string outcome = r == null ? "" : r.State == CampaignRealmState.Completed
                ? Loc.En("realmwalker_screens.completed_levelled_up_here", ("T", string.Join(", ", r.LevelledUp)))
                : Loc.En("realmwalker_screens.left_before_levelling_up_the_party");
            ScreenKit.Draw(sb, Game1.Shibafont, outcome, new Vector2(EndPanel.X + 60, EndPanel.Y + 90), r?.State == CampaignRealmState.Completed ? UITheme.Success : UITheme.Notice);
            ScreenKit.Draw(sb, Game1.BabyShibafont, Loc.En("realmwalker_screens.realms_completed_in_this_campaign", ("realmsCompleted", c.RealmsCompleted)), new Vector2(EndPanel.X + 60, EndPanel.Y + 150), UITheme.TextMuted);

            ScreenKit.Draw(sb, Game1.Shibafont, Loc.En("realmwalker_screens.party_click_to_choose_who_takes"), new Vector2(EndPanel.X + 60, EndPanel.Y + 230), UITheme.TextMuted);
            for (int i = 0; i < c.Characters.Count && i < 8; i++)
            {
                var cc = c.Characters[i];
                var a = Game1.GameWorld.EntityLedger.TryGetValue(cc.EntityId, out var e) ? e as Architect : null;
                string state = cc.State switch
                {
                    CampaignCharacterState.Abandoned => (" " + Loc.En("realmwalker_screens.abandoned_rejoins_next_realm")),
                    CampaignCharacterState.Dead => (" " + Loc.En("realmwalker_screens.dead")),
                    _ => "",
                };
                ScreenKit.Button(sb, PartyRow(i), $"{(cc.TakingPart ? "[x]" : "[ ]")}  {cc.Name}, level {a?.Level ?? 0}{state}", cc.State != CampaignCharacterState.Dead, cc.TakingPart, Gold);
            }

            DrawRating(sb, c);


            if (c.TestPlay)
            {
                ScreenKit.Button(sb, EndContinue, Loc.En("realmwalker_screens.back_to_the_realm_creator"));
                return;
            }
            if (Multiplayer.Active && !Multiplayer.IsHost)
            {
                ScreenKit.Draw(sb, Game1.Shibafont, Loc.En("realmwalker_screens.the_host_chooses_the_next_realm"), new Vector2(2560 - 1400, 1312), UITheme.TextMuted);
                ScreenKit.Button(sb, ScreenKit.BackRect, "Leave");
                return;
            }
            ScreenKit.Button(sb, EndContinue, Loc.En("realmwalker_screens.choose_the_next_realm"));
            ScreenKit.Button(sb, ScreenKit.BackRect, Loc.En("realmwalker_screens.save_quit"));
        }

        static void DrawOver(SpriteBatch sb)
        {
            var c = Realmwalker.C ?? Game1.GameWorld?.Campaign;
            ScreenKit.Breadcrumb(sb, UITheme.Danger, Loc.En("realmwalker_screens.realmwalker"), Loc.En("realmwalker_screens.campaign_over"));
            var p = new Rectangle(560, 300, 1440, 760);
            UITheme.Panel(sb, p, Loc.En("realmwalker_screens.the_campaign_is_over"), true, UITheme.Danger);
            ScreenKit.Wrapped(sb, Game1.Shibafont, c?.OverReason ?? "", new Rectangle(p.X + 60, p.Y + 140, p.Width - 120, 120), UITheme.Text, center: true);
            ScreenKit.Wrapped(sb, Game1.BabyShibafont, Loc.En("realmwalker_screens.realms_completed_in_realmwalker_a_single", ("realmsCompleted", c?.RealmsCompleted ?? 0)),
                new Rectangle(p.X + 60, p.Y + 300, p.Width - 120, 200), UITheme.TextMuted, center: true);
            ScreenKit.Button(sb, StartRect, c?.TestPlay == true ? Loc.En("realmwalker_screens.back_to_creator") : Loc.En("realmwalker_screens.main_menu"));
        }

        public static void DrawOverlay(SpriteBatch sb)
        {
            if (!Realmwalker.Active || (Game1.GameState != "partyturn" && Game1.GameState != "travelmenu" && Game1.GameState != "otherturn"))
            {
                return;
            }
            var c = Realmwalker.C;

            RealmRuntime.DrawWindow(sb);
            if (Game1.GameState != "partyturn")
            {
                return;
            }
            int i = 0;
            foreach (var a in Realmwalker.Waiting())
            {
                ScreenKit.Button(sb, StepOutRect(i), Loc.En("realmwalker_screens.step_out", ("a", a.Name)), !c.RealmEndPending, false, Gold);
                i++;
            }
        }
    }
}
