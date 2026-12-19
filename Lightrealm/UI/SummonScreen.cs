using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Lightrealm
{
    public static class SummonScreen
    {
        static readonly Color Accent = new Color(255, 120, 200);

        // the custom architect being built (shown in the preview)
        public static Architect Arch;
        public static readonly Point PreviewAt = new Point(1933, 326);   // centred in the preview panel
        public const double PreviewScale = 0.55;
        public static bool PreviewShown => _tab == 0;   // only the custom tab has a preview

        static int _tab;                 // 0 custom, 1 squad, 2 duel, 3 basic enemy
        static readonly int[] TabOrder = { 3, 0, 1, 2 };   // shown as: basic enemy, custom, squad, duel
        static bool _hunt = true;        // summoned enemies come straight for you (every summoning tab)
        static string _basicRace = "luminarch";
        static int _page;                // custom: 0 outfit, 1 weapons, 2 magic, 3 stats
        static int _raceScroll, _matScroll, _spellScroll;
        static Material _mat;            // the material new outfit pieces / weapons are made of
        static bool _offHand;            // weapons page: choosing the off hand
        static int _profLevel = 2;
        static int _squadCount = 3, _squadLevel = 2;
        static string _duelA = "shortsword", _duelB = "spear"; static int _duelCount = 1;

        static readonly string[] Wearables =
        {
            "small hat", "large hat", "hood", "helmet", "cape", "robe", "amulet", "flair",
            "shortsleeve shirt", "longsleeve shirt", "uppershirt", "chestplate", "straps", "wraps",
            "left glove", "right glove", "left wristwrap", "right wristwrap", "left gauntlet", "right gauntlet",
            "pants", "shorts", "skirt", "kilt", "leggings",   // (no underwear items: it's drawn on)
            "left boot", "right boot", "left shoe", "right shoe",
        };
        static readonly string[] ArmorSet = { "helmet", "chestplate", "left gauntlet", "right gauntlet", "leggings", "left boot", "right boot" };
        public static readonly string[] HeldTypes =
        {
            "shortsword", "knife", "dagger", "longsword", "battle axe", "work axe", "greataxe",
            "rapier", "spear", "pike", "mace", "war hammer", "staff", "shield",
            "whip", "scourge", "flail", "chain", "pickaxe", "shovel", "scythe"
        };
        static readonly string[] Tags = { "humanoids", "alllife", "allsentient", "allunalike", "allevil", "allunalikeignoreconstructs", "intruders", "indebted" };
        static readonly string[] StatNames = { "Strength", "Agility", "Dexterity", "Endurance", "Creativity", "Charisma", "Focus" };

        static World W => Game1.GameWorld;

        public static void DebugPage(int p)
        {
            if (p == 6)
            {
                _tab = 3;
            }
            else if (p >= 4)
            {
                _tab = p - 3;
            }
            else
            {
                _tab = 0;
                _page = p;
            }
        }
        public static void DebugRacesToEnd() => _raceScroll = Math.Max(0, Races.Count - RaceList.Height / RowH);

        // open
        public static void Open()
        {
            _tab = 3; _page = 0; _raceScroll = _matScroll = _spellScroll = 0; _offHand = false;
            _mat ??= W.Metals.FirstOrDefault();
            if (_mat != null && !W.Materials.ContainsValue(_mat))
            {
                _mat = W.Metals.FirstOrDefault();
            }
            var race = W.HumanoidRaces.Count > 1 ? W.HumanoidRaces[1] : W.Races.First(r => !string.IsNullOrEmpty(r.Name));
            Arch = NewArchitect(race, null);
            Game1.SwitchState("craftingarchitect", true);
        }

        // A fresh level-2 mercenary of this race in a plain outfit, keeping what
        static Architect NewArchitect(Race race, Architect keep)
        {
            var a = new Architect("", keep?.Sex ?? "male", race, 20, "mercenary", new EntityList<Object>(), Game1.CombatLocation, Game1.CombatDistrict, null, "", 1, false);
            a.Name = W.GenerateUniqueArchitectName(a);
            a.Level = 2;
            a.PopulateSelf(false);
            a.Clothing.Clear();
            if (keep != null)
            {
                foreach (var o in keep.Clothing) a.Clothing.Add(o);
                a.MainHeldObject = keep.MainHeldObject; a.OffHeldObject = keep.OffHeldObject;
                foreach (var s in keep.SpellsKnown) a.SpellsKnown.Add(s);
                // keep only powers the user picked, not the old race's innate ones
                foreach (var p in keep.Powers)
                {
                    if (!(keep.Race?.Powers?.Contains(p) ?? false) && !a.Powers.Contains(p))
                    {
                        a.Powers.Add(p);
                    }
                }
                a.Strength = keep.Strength; a.Agility = keep.Agility; a.Dexterity = keep.Dexterity; a.Endurance = keep.Endurance;
                a.Creativity = keep.Creativity; a.Charisma = keep.Charisma; a.Focus = keep.Focus;
                a.NaturalArmor = keep.NaturalArmor;
                a.OppositionTags.Clear(); a.OppositionTags.AddRange(keep.OppositionTags);
            }
            else
            {
                var cloth = new EntityList<Material> { W.Cloths[0] };
                foreach (var t in new[] { "shortsleeve shirt", "pants", "left boot", "right boot" }) a.Clothing.Add(new Object(null, t, cloth, null));
            }
            return a;
        }

        static int Stat(int i) => i switch { 0 => Arch.Strength, 1 => Arch.Agility, 2 => Arch.Dexterity, 3 => Arch.Endurance, 4 => Arch.Creativity, 5 => Arch.Charisma, _ => Arch.Focus };
        static void SetStat(int i, int v)
        {
            v = Math.Clamp(v, 0, 20);
            switch (i) { case 0: Arch.Strength = v; break; case 1: Arch.Agility = v; break; case 2: Arch.Dexterity = v; break; case 3: Arch.Endurance = v; break; case 4: Arch.Creativity = v; break; case 5: Arch.Charisma = v; break; default: Arch.Focus = v; break; }
        }

        static List<Race> Races => W.Races.Where(r => !string.IsNullOrEmpty(r.Name)).ToList();
        static List<Material> Mats => W.Materials.Values.Where(m => m != null).OrderBy(m => m.Type).ThenBy(m => m.Name).ToList();

        // layout
        static readonly Rectangle TabStrip = new Rectangle(80, 120, 1500, 70);
        static readonly Rectangle SummonRect = new Rectangle(2160, 1300, 320, 72);
        static readonly Rectangle RaceList = new Rectangle(80, 230, 420, 860);
        static readonly Rectangle SexMale = new Rectangle(80, 1130, 205, 64), SexFemale = new Rectangle(295, 1130, 205, 64);
        static readonly Rectangle PageStrip = new Rectangle(540, 230, 1080, 62);
        static readonly Rectangle Body = new Rectangle(540, 310, 1080, 960);
        static readonly Rectangle Info = new Rectangle(1660, 1000, 820, 270);
        const int RowH = 48;

        static Rectangle Grid(Rectangle area, int i, int cols, int h = 52, int gap = 8)
        {
            int w = (area.Width - (cols - 1) * gap) / cols;
            return new Rectangle(area.X + (i % cols) * (w + gap), area.Y + (i / cols) * (h + gap), w, h);
        }

        static Rectangle Minus(Rectangle row) => new Rectangle(row.Right - 220, row.Y, 60, row.Height);
        static Rectangle Plus(Rectangle row) => new Rectangle(row.Right - 60, row.Y, 60, row.Height);

        // material picker (outfit and weapons pages): a scrolling list on the right of the page
        static readonly Rectangle MatList = new Rectangle(1300, 360, 320, 900);
        static readonly Rectangle PieceArea = new Rectangle(540, 360, 730, 900);

        // update
        public static void Update(Game1 game)
        {
            ScreenKit.Begin(game);
            if (Arch == null)
            {
                return; // just summoned / cancelled: the screen is fading out
            }
            var m = ScreenKit.Mouse;

            if (ScreenKit.Key(Keys.Escape) || ScreenKit.Pressed(ScreenKit.BackRect))
            {
                Close();
                ScreenKit.Consume(game);
                return;
            }
            for (int i = 0; i < TabOrder.Length; i++)
            {
                if (ScreenKit.Pressed(ScreenKit.Tab(TabStrip, i, TabOrder.Length)))
                {
                    _tab = TabOrder[i];
                }
            }
            if (_tab != 2 && ScreenKit.Pressed(HuntRect))
            {
                _hunt = !_hunt;
            }

            if (_tab == 3)
            {
                UpdateBasic();
            }
            else if (_tab == 0)
            {
                UpdateCustom(m);
            }
            else if (_tab == 1)
            {
                UpdateSquad();
            }
            else
            {
                UpdateDuel();
            }
            ScreenKit.Consume(game);
        }

        static void Close() { Arch = null; Game1.SwitchState("partyturn", true); }

        static void UpdateCustom(Point m)
        {
            // race list
            var races = Races;
            if (RaceList.Contains(m))
            {
                _raceScroll = Math.Clamp(_raceScroll + ScreenKit.Scroll, 0, Math.Max(0, races.Count - RaceList.Height / RowH));
            }
            for (int i = 0; i < RaceList.Height / RowH && i + _raceScroll < races.Count; i++)
                if (ScreenKit.Pressed(ScreenKit.Row(RaceList, i, RowH)) && races[i + _raceScroll] != Arch.Race)
                {
                    Arch = NewArchitect(races[i + _raceScroll], Arch);
                }
            if (ScreenKit.Pressed(SexMale))
            {
                Arch.Sex = "male";
            }
            if (ScreenKit.Pressed(SexFemale))
            {
                Arch.Sex = "female";
            }

            for (int i = 0; i < 4; i++)
            {
                if (ScreenKit.Pressed(ScreenKit.Tab(PageStrip, i, 4)))
                {
                    _page = i;
                }
            }

            if (_page == 0 || _page == 1)
            {
                var mats = Mats;
                if (MatList.Contains(m))
                {
                    _matScroll = Math.Clamp(_matScroll + ScreenKit.Scroll * 3, 0, Math.Max(0, mats.Count - MatList.Height / 44));
                }
                for (int i = 0; i < MatList.Height / 44 && i + _matScroll < mats.Count; i++)
                    if (ScreenKit.Pressed(ScreenKit.Row(MatList, i, 44)))
                    {
                        _mat = mats[i + _matScroll];
                    }
            }

            if (_page == 0)
            {
                for (int i = 0; i < Wearables.Length; i++)
                {
                    if (!ScreenKit.Pressed(Grid(PieceArea, i, 3)))
                    {
                        continue;
                    }
                    string t = Wearables[i];
                    var worn = Arch.Clothing.FirstOrDefault(o => o.Type == t);
                    Arch.Clothing.RemoveAll(o => o.Type == t);
                    // click a worn piece in the same material to take it off
                    if (worn == null || worn.Materials.FirstOrDefault() != _mat)
                    {
                        Arch.Clothing.Add(new Object(null, t, new EntityList<Material> { _mat }, null));
                    }
                }
                int rows = (Wearables.Length + 2) / 3;
                var set = new Rectangle(PieceArea.X, PieceArea.Y + rows * 60 + 20, 360, 60);
                var clear = new Rectangle(PieceArea.X + 370, set.Y, 360, 60);
                if (ScreenKit.Pressed(set))
                {
                    foreach (var t in ArmorSet) { Arch.Clothing.RemoveAll(o => o.Type == t); Arch.Clothing.Add(new Object(null, t, new EntityList<Material> { _mat }, null)); }
                }
                if (ScreenKit.Pressed(clear))
                {
                    Arch.Clothing.Clear();
                }
            }
            else if (_page == 1)
            {
                var hands = HandButtons();
                if (ScreenKit.Pressed(hands.main))
                {
                    _offHand = false;
                }
                if (ScreenKit.Pressed(hands.off))
                {
                    _offHand = true;
                }
                var area = new Rectangle(PieceArea.X, PieceArea.Y + 80, PieceArea.Width, PieceArea.Height - 80);
                for (int i = 0; i <= HeldTypes.Length; i++)
                {
                    if (!ScreenKit.Pressed(Grid(area, i, 3)))
                    {
                        continue;
                    }
                    Object o = i == HeldTypes.Length ? null : new Object(null, HeldTypes[i], new EntityList<Material> { _mat }, null);
                    if (o != null && o.IsTwoHanded)
                    {
                        Arch.MainHeldObject = o;
                        Arch.OffHeldObject = null;
                    }
                    else if (_offHand)
                    {
                        Arch.OffHeldObject = o;
                        if (o != null && Arch.MainHeldObject?.IsTwoHanded == true)
                        {
                            Arch.MainHeldObject = null;
                        }
                    }
                    else
                    {
                        Arch.MainHeldObject = o;
                    }
                }
            }
            else if (_page == 2)
            {
                var spells = W.AllSpells.Where(s => s?.Metadata != null).ToList();
                var area = SpellArea;
                int perPage = (area.Height / 52) * 3;
                if (area.Contains(m))
                {
                    _spellScroll = Math.Clamp(_spellScroll + ScreenKit.Scroll * 3, 0, Math.Max(0, ((spells.Count - perPage + 2) / 3) * 3));
                }
                for (int i = 0; i < perPage && i + _spellScroll < spells.Count; i++)
                    if (ScreenKit.Pressed(Grid(area, i, 3, 44)))
                    {
                        var s = spells[i + _spellScroll];
                        if (Arch.SpellsKnown.Contains(s))
                        {
                            Arch.SpellsKnown.Remove(s);
                        }
                        else
                        {
                            Arch.SpellsKnown.Add(s);
                        }
                    }
                for (int i = 0; i < W.ValidPowers.Count; i++)
                    if (ScreenKit.Pressed(Grid(PowerArea, i, 4)))
                    {
                        string p = W.ValidPowers[i];
                        if (Arch.Powers.Contains(p))
                        {
                            Arch.Powers.Remove(p);
                        }
                        else
                        {
                            Arch.Powers.Add(p);
                        }
                    }
            }
            else
            {
                for (int i = 0; i < 7; i++)
                {
                    var row = StatRow(i);
                    if (ScreenKit.Pressed(Minus(row)))
                    {
                        SetStat(i, Stat(i) - 1);
                    }
                    if (ScreenKit.Pressed(Plus(row)))
                    {
                        SetStat(i, Stat(i) + 1);
                    }
                }
                var ar = StatRow(8);
                if (ScreenKit.Pressed(Minus(ar)))
                {
                    Arch.NaturalArmor = Math.Max(0, Arch.NaturalArmor - 1);
                }
                if (ScreenKit.Pressed(Plus(ar)))
                {
                    Arch.NaturalArmor++;
                }
                var pr = StatRow(9);
                if (ScreenKit.Pressed(Minus(pr)))
                {
                    _profLevel = Math.Max(0, _profLevel - 1);
                }
                if (ScreenKit.Pressed(Plus(pr)))
                {
                    _profLevel = Math.Min(20, _profLevel + 1);
                }
                for (int i = 0; i < Tags.Length; i++)
                    if (ScreenKit.Pressed(Grid(TagArea, i, 1, 48)))
                    {
                        if (Arch.OppositionTags.Contains(Tags[i]))
                        {
                            Arch.OppositionTags.Remove(Tags[i]);
                        }
                        else
                        {
                            Arch.OppositionTags.Add(Tags[i]);
                        }
                    }
            }

            if (ScreenKit.Pressed(SummonRect))
            {
                SummonCustom(Arch, _profLevel, _hunt);
                Arch = null;
                Game1.SwitchState("partyturn", true);
            }
        }

        static (Rectangle main, Rectangle off) HandButtons() => (new Rectangle(PieceArea.X, PieceArea.Y, 360, 60), new Rectangle(PieceArea.X + 370, PieceArea.Y, 360, 60));
        static readonly Rectangle SpellArea = new Rectangle(540, 400, 1080, 560);
        static readonly Rectangle PowerArea = new Rectangle(540, 1040, 1080, 230);
        static Rectangle StatRow(int i) => new Rectangle(540, 330 + i * 64, 640, 56);
        static readonly Rectangle TagArea = new Rectangle(1220, 380, 400, 600);

        // basic enemy: a race, then a tier (armour metal + skill); the tier click summons
        static readonly string[] BasicRaces = { "luminarch", "nightfell", "archaix" };
        static readonly Rectangle HuntRect = new Rectangle(1660, 1300, 480, 72);
        static Rectangle BasicRace(int i) => new Rectangle(540 + i * 360, 330, 340, 90);
        static Rectangle BasicTier(int i) => new Rectangle(540 + (i % 4) * 270, 560 + (i / 4) * 110, 250, 90);
        const int Tiers = 7;

        static void UpdateBasic()
        {
            for (int i = 0; i < BasicRaces.Length; i++)
                if (ScreenKit.Pressed(BasicRace(i)))
                {
                    _basicRace = BasicRaces[i];
                }
            for (int t = 1; t <= Tiers; t++)
                if (ScreenKit.Pressed(BasicTier(t - 1)))
                {
                    SummonBasic(_basicRace, t, _hunt);
                    Close();
                    return;
                }
        }

        static void DrawBasic(SpriteBatch sb)
        {
            Section(sb, Loc.En("summon_screen.basic_race"), 540, 290);
            for (int i = 0; i < BasicRaces.Length; i++) Toggle(sb, BasicRace(i), Game1.Capitalize(BasicRaces[i]), BasicRaces[i] == _basicRace);
            Section(sb, Loc.En("summon_screen.basic_tier"), 540, 520);
            for (int t = 1; t <= Tiers; t++)
            {
                var mats = TierMetals(t);
                Toggle(sb, BasicTier(t - 1), Loc.En("summon_screen.tier_n", ("n", t)) + (mats.Count > 0 ? " - " + mats[0].Name : ""), false, mats.Count > 0 ? MatColor(mats[0]) : null);
            }
        }

        // the arena's armour tiers: metals two by two, prismite/shadesteel at 7
        static List<Material> TierMetals(int tier)
        {
            if (tier >= 7)
            {
                return new[] { W.Prismite, W.Shadesteel }.Where(m => m != null).ToList();
            }
            return W.Metals.Skip((tier - 1) * 2).Take(2).Where(m => m != null).ToList();
        }

        public static Architect SummonBasic(string race, int tier, bool hunt)
        {
            var me = Game1.MostRecentPartyTurnArchitect;
            var b = EdgeBlock();
            var a = new Architect("", Game1.Sexes[Game1.r.Next(2)], W.GetRace(race), 20, "mercenary", new EntityList<Object>(), Game1.CombatLocation, Game1.CombatDistrict, b, "", tier, false);
            a.PopulateSelf(true);
            a.Clothing.Clear();
            var metals = TierMetals(tier);
            var metal = metals.Count > 0 ? metals[Game1.r.Next(metals.Count)] : W.Metals.FirstOrDefault();
            foreach (var t in new[] { "shortsleeve shirt", "pants" }) a.Clothing.Add(new Object(null, t, new EntityList<Material> { W.Cloths[0] }, null));
            foreach (var t in ArmorSet) a.Clothing.Add(new Object(null, t, new EntityList<Material> { metal }, null));
            string[] weapons = { "shortsword", "longsword", "battle axe", "spear", "mace", "war hammer", "rapier", "greataxe" };
            a.MainHeldObject = new Object(null, weapons[Game1.r.Next(weapons.Length)], new EntityList<Material> { metal }, null);
            a.OffHeldObject = null;
            foreach (string name in a.Proficiencies.Select(p => p.Item1).ToList()) a.SetProficiencyLevel(name, tier * 2);
            Arrive(a, b, me, hunt);
            return a;
        }

        // put a summoned enemy in the arena; hunting ones come straight for you
        static void Arrive(Architect a, Block b, Architect me, bool hunt)
        {
            if (hunt && me != null)
            {
                a.Task = "killtarget";
                a.TargetArchitect = me;
                a.Target = (me.Location, me.District, me.Block, me.Room);
                a.CyclesLeftInTask = 10000;
            }
            a.HomeLocation = Game1.CombatLocation;
            a.OppositionTags.Add("intruders");
            a.Block = b;
            if (!b.Architects.Contains(a))
            {
                b.Architects.Add(a);
            }
            Game1.LoadedArchitects.Add(a);
        }

        // squad / duel
        static Rectangle FormRow(int i) => new Rectangle(540, 300 + i * 80, 760, 64);
        static void UpdateSquad()
        {
            var c = FormRow(0);
            if (ScreenKit.Pressed(Minus(c)))
            {
                _squadCount = Math.Max(1, _squadCount - 1);
            }
            if (ScreenKit.Pressed(Plus(c)))
            {
                _squadCount = Math.Min(30, _squadCount + 1);
            }
            var l = FormRow(1);
            if (ScreenKit.Pressed(Minus(l)))
            {
                _squadLevel = Math.Max(1, _squadLevel - 1);
            }
            if (ScreenKit.Pressed(Plus(l)))
            {
                _squadLevel = Math.Min(10, _squadLevel + 1);
            }
            if (ScreenKit.Pressed(SummonRect))
            {
                SummonSquad(_squadCount, _squadLevel, _hunt);
                Close();
            }
        }

        static readonly Rectangle DuelA = new Rectangle(540, 400, 860, 480), DuelB = new Rectangle(1480, 400, 860, 480);
        static void UpdateDuel()
        {
            for (int i = 0; i < HeldTypes.Length; i++)
            {
                if (ScreenKit.Pressed(Grid(DuelA, i, 3)))
                {
                    _duelA = HeldTypes[i];
                }
                if (ScreenKit.Pressed(Grid(DuelB, i, 3)))
                {
                    _duelB = HeldTypes[i];
                }
            }
            var c = FormRow(8);
            if (ScreenKit.Pressed(Minus(c)))
            {
                _duelCount = Math.Max(1, _duelCount - 1);
            }
            if (ScreenKit.Pressed(Plus(c)))
            {
                _duelCount = Math.Min(20, _duelCount + 1);
            }
            if (ScreenKit.Pressed(SummonRect))
            {
                SimulateDuels(_duelA, _duelB, _duelCount);
                Close();
            }
        }

        // draw
        public static void Draw(SpriteBatch sb)
        {
            if (Arch == null)
            {
                return;
            }
            ScreenKit.Background(sb);
            ScreenKit.Breadcrumb(sb, Accent, Loc.EnLabel("button.combat_arena"), Loc.EnLabel("button.summon_architect"));
            ScreenKit.Tabs(sb, TabStrip, new[] { Loc.En("summon_screen.basic_enemy"), Loc.En("summon_screen.custom_architect"), Loc.En("summon_screen.enemy_squad"), Loc.En("summon_screen.weapon_duel") }, Array.IndexOf(TabOrder, _tab), Accent);
            ScreenKit.Button(sb, ScreenKit.BackRect, Loc.EnLabel("button.cancel"));
            if (_tab != 3)
            {
                ScreenKit.Button(sb, SummonRect, _tab == 2 ? Loc.En("summon_screen.start_duel") : Loc.En("summon_screen.summon"), true, false, Accent);
            }
            if (_tab != 2)
            {
                Toggle(sb, HuntRect, _hunt ? Loc.En("summon_screen.x_they_hunt_you_down") : Loc.En("summon_screen.they_hunt_you_down"), _hunt);
            }

            if (_tab == 3)
            {
                DrawBasic(sb);
            }
            else if (_tab == 0)
            {
                DrawCustom(sb);
            }
            else if (_tab == 1)
            {
                Section(sb, Loc.En("summon_screen.summon_a_squad_of_kitted_architects"), 540, 260);
                Stepper(sb, FormRow(0), Loc.En("summon_screen.how_many"), _squadCount.ToString());
                Stepper(sb, FormRow(1), "Level", _squadLevel.ToString());
            }
            else
            {
                Section(sb, Loc.En("summon_screen.pairs_of_mercenaries_fight_each_other"), 540, 260);
                Section(sb, Loc.En("summon_screen.first_fighter_s_weapon"), DuelA.X, DuelA.Y - 30);
                Section(sb, Loc.En("summon_screen.second_fighter_s_weapon"), DuelB.X, DuelB.Y - 30);
                for (int i = 0; i < HeldTypes.Length; i++)
                {
                    Toggle(sb, Grid(DuelA, i, 3), HeldTypes[i], HeldTypes[i] == _duelA);
                    Toggle(sb, Grid(DuelB, i, 3), HeldTypes[i], HeldTypes[i] == _duelB);
                }
                Stepper(sb, FormRow(8), Loc.En("summon_screen.duels"), _duelCount.ToString());
            }
        }

        static void Section(SpriteBatch sb, string title, int x, int y) => ScreenKit.Label(sb, title, x, y, UITheme.TextMuted, small: true);

        static void Toggle(SpriteBatch sb, Rectangle r, string text, bool on, Color? tint = null)
        {
            bool hov = r.Contains(ScreenKit.Mouse);
            UITheme.Fill(sb, r, on ? new Color(60, 34, 60, 240) : hov ? new Color(30, 28, 42, 240) : new Color(14, 14, 20, 230));
            UITheme.Outline(sb, r, on ? Accent : hov ? UITheme.Edge : UITheme.EdgeDim, on ? 3 : 1);
            if (tint is Color t)
            {
                UITheme.Fill(sb, new Rectangle(r.X + 8, r.Center.Y - 8, 16, 16), t);
            }
            var f = UITheme.Small; var s = ScreenKit.Measure(f, text);
            float x = tint != null ? r.X + 32 : r.Center.X - s.X / 2;
            ScreenKit.Draw(sb, f, text, new Vector2(x, r.Center.Y - s.Y / 2), on ? UITheme.Text : UITheme.TextMuted);
        }

        static Color MatColor(Material m) => m != null && Game1.ColorConverter.TryGetValue(m.Color ?? "", out var c) ? c : Color.Gray;

        static void Stepper(SpriteBatch sb, Rectangle row, string label, string value)
        {
            UITheme.Fill(sb, row, new Color(14, 14, 20, 220));
            ScreenKit.Draw(sb, Game1.Shibafont, label, new Vector2(row.X + 16, row.Y + (row.Height - Game1.Shibafont.LineSpacing) / 2), UITheme.Text);
            ScreenKit.Button(sb, Minus(row), "-"); ScreenKit.Button(sb, Plus(row), "+");
            var s = ScreenKit.Measure(Game1.Shibafont, value);
            ScreenKit.Draw(sb, Game1.Shibafont, value, new Vector2(row.Right - 130 - s.X / 2, row.Y + (row.Height - s.Y) / 2), Accent);
        }

        static void DrawCustom(SpriteBatch sb)
        {
            // race
            Section(sb, "RACE", RaceList.X, RaceList.Y - 30);
            var races = Races;
            for (int i = 0; i < RaceList.Height / RowH && i + _raceScroll < races.Count; i++)
            {
                var r = races[i + _raceScroll];
                Toggle(sb, ScreenKit.Row(RaceList, i, RowH), Game1.Capitalize(r.Name), r == Arch.Race);
            }
            Section(sb, "SEX", SexMale.X, SexMale.Y - 30);
            Toggle(sb, SexMale, "Male", Arch.Sex == "male"); Toggle(sb, SexFemale, "Female", Arch.Sex == "female");

            ScreenKit.Tabs(sb, PageStrip, new[] { Loc.En("summon_screen.outfit"), Loc.En("game1.weapons"), Loc.En("summon_screen.magic"), Loc.En("summon_screen.stats") }, _page, Accent);

            if (_page == 0 || _page == 1)
            {
                Section(sb, "MATERIAL", MatList.X, MatList.Y - 30);
                var mats = Mats;
                for (int i = 0; i < MatList.Height / 44 && i + _matScroll < mats.Count; i++)
                {
                    var mt = mats[i + _matScroll];
                    Toggle(sb, ScreenKit.Row(MatList, i, 44), $"{mt.Name} ({mt.Type})", mt == _mat, MatColor(mt));
                }
            }

            if (_page == 0)
            {
                Section(sb, Loc.En("summon_screen.click_to_wear_in_the_chosen"), PieceArea.X, PieceArea.Y - 30);
                for (int i = 0; i < Wearables.Length; i++)
                {
                    var worn = Arch.Clothing.FirstOrDefault(o => o.Type == Wearables[i]);
                    string label = worn != null ? $"{Wearables[i]}: {worn.Materials.FirstOrDefault()?.Name}" : Wearables[i];
                    Toggle(sb, Grid(PieceArea, i, 3), label, worn != null, worn != null ? MatColor(worn.Materials.FirstOrDefault()) : null);
                }
                int rows = (Wearables.Length + 2) / 3;
                ScreenKit.Button(sb, new Rectangle(PieceArea.X, PieceArea.Y + rows * 60 + 20, 360, 60), Loc.En("summon_screen.full_armor_set"));
                ScreenKit.Button(sb, new Rectangle(PieceArea.X + 370, PieceArea.Y + rows * 60 + 20, 360, 60), Loc.En("summon_screen.clear_outfit"));
            }
            else if (_page == 1)
            {
                var hands = HandButtons();
                Toggle(sb, hands.main, (Loc.En("summon_screen.main_hand") + " ") + (Arch.MainHeldObject != null ? $"{Arch.MainHeldObject.Materials.FirstOrDefault()?.Name} {Arch.MainHeldObject.Type}" : "empty"), !_offHand);
                Toggle(sb, hands.off, (Loc.En("summon_screen.off_hand") + " ") + (Arch.OffHeldObject != null ? $"{Arch.OffHeldObject.Materials.FirstOrDefault()?.Name} {Arch.OffHeldObject.Type}" : "empty"), _offHand);
                var area = new Rectangle(PieceArea.X, PieceArea.Y + 80, PieceArea.Width, PieceArea.Height - 80);
                var held = _offHand ? Arch.OffHeldObject : Arch.MainHeldObject;
                for (int i = 0; i <= HeldTypes.Length; i++)
                {
                    string t = i == HeldTypes.Length ? Loc.En("summon_screen.empty_hand") : HeldTypes[i];
                    bool on = i == HeldTypes.Length ? held == null : held?.Type == t;
                    Toggle(sb, Grid(area, i, 3), t, on);
                }
            }
            else if (_page == 2)
            {
                Section(sb, Loc.En("summon_screen.spells_scroll_for_more"), SpellArea.X, SpellArea.Y - 30);
                var spells = W.AllSpells.Where(s => s?.Metadata != null).ToList();
                int perPage = (SpellArea.Height / 52) * 3;
                for (int i = 0; i < perPage && i + _spellScroll < spells.Count; i++)
                {
                    var s = spells[i + _spellScroll];
                    Toggle(sb, Grid(SpellArea, i, 3, 44), s.Metadata, Arch.SpellsKnown.Contains(s));
                }
                Section(sb, "POWERS", PowerArea.X, PowerArea.Y - 30);
                for (int i = 0; i < W.ValidPowers.Count; i++)
                    Toggle(sb, Grid(PowerArea, i, 4), W.ValidPowers[i], Arch.Powers.Contains(W.ValidPowers[i]));
            }
            else
            {
                for (int i = 0; i < 7; i++) Stepper(sb, StatRow(i), StatNames[i], Stat(i).ToString());
                Stepper(sb, StatRow(8), Loc.En("summon_screen.natural_armor"), Arch.NaturalArmor.ToString());
                Stepper(sb, StatRow(9), Loc.En("summon_screen.proficiency_level"), _profLevel.ToString());
                Section(sb, Loc.En("summon_screen.opposition_tags_who_they_fight"), TagArea.X, TagArea.Y - 30);
                for (int i = 0; i < Tags.Length; i++) Toggle(sb, Grid(TagArea, i, 1, 48), Tags[i], Arch.OppositionTags.Contains(Tags[i]));
            }

            // preview frame + summary (the character itself is drawn by Game1 at PreviewAt)
            UITheme.Panel(sb, new Rectangle(1660, 230, 820, 740), null, false, UITheme.EdgeDim, new Color(10, 10, 16, 200));
            UITheme.Panel(sb, Info, null, false, UITheme.EdgeDim, new Color(10, 10, 16, 220));
            string summary = $"{Arch.Name}, a {Arch.Sex} {Arch.Race?.Name}\n" +
                             (Loc.En("summon_screen.pieces_worn_spells_powers", ("clothing", Arch.Clothing.Count), ("spellsKnown", Arch.SpellsKnown.Count), ("powers", Arch.Powers.Count)) + "\n") +
                             (Loc.En("summon_screen.str_agl_dex_end_cre_cha", ("strength", Arch.Strength), ("agility", Arch.Agility), ("dexterity", Arch.Dexterity), ("endurance", Arch.Endurance), ("creativity", Arch.Creativity), ("charisma", Arch.Charisma), ("focus", Arch.Focus)) + "\n") +
                             Loc.En("summon_screen.natural_armor_proficiencies_at_level", ("naturalArmor", Arch.NaturalArmor), ("profLevel", _profLevel)) +
                             (Arch.OppositionTags.Count > 0 ? $"\nFights: {string.Join(", ", Arch.OppositionTags)}" : "");
            ScreenKit.Wrapped(sb, UITheme.Small, summary, new Rectangle(Info.X + 24, Info.Y + 20, Info.Width - 48, Info.Height - 30), UITheme.Text);
        }

        // summoning (the old typed wizard's results)
        static readonly int[] Outskirts = { 0, 1, 2, 3, 4, 5, 6, 42, 43, 44, 45, 46, 47, 48, 7, 14, 21, 28, 35, 13, 20, 27, 34, 41 };
        static Block EdgeBlock() => Game1.CombatDistrict.DistrictMap[Outskirts[Game1.r.Next(Outskirts.Length)]];

        public static void SummonCustom(Architect a, int profLevel, bool hunt = false)
        {
            foreach (string name in a.Proficiencies.Select(p => p.Item1).ToList()) a.SetProficiencyLevel(name, profLevel);
            var b = EdgeBlock();
            if (hunt && Game1.MostRecentPartyTurnArchitect is Architect me)
            {
                a.Task = "killtarget";
                a.TargetArchitect = me;
                a.Target = (me.Location, me.District, me.Block, me.Room);
                a.CyclesLeftInTask = 10000;
            }
            a.Block = b;
            b.Architects.Add(a);
            Game1.LoadedArchitects.Add(a);
        }

        public static void SummonSquad(int count, int level, bool hostile)
        {
            var me = Game1.MostRecentPartyTurnArchitect;
            for (int i = 0; i < count; i++)
            {
                var b = EdgeBlock();
                var a = new Architect("", Game1.Sexes[Game1.r.Next(2)], W.HumanoidRaces[Game1.r.Next(3)], 20, "mercenary", new EntityList<Object>(), Game1.CombatLocation, Game1.CombatDistrict, b, "", level, false);
                a.PopulateSelf(true);
                a.KitOutArchitect("generic" + level);
                Arrive(a, b, me, hostile);
            }
        }

        public static void SimulateDuels(string weapon1, string weapon2, int count)
        {
            var metal = W.Metals.FirstOrDefault();
            if (metal == null)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                Block b1 = EdgeBlock(), b2 = EdgeBlock();
                var a1 = new Architect("", "male", W.HumanoidRaces[2], 20, "mercenary", new EntityList<Object>(), Game1.CombatLocation, Game1.CombatDistrict, b1, "", 1, false);
                var a2 = new Architect("", "female", W.HumanoidRaces[2], 20, "mercenary", new EntityList<Object>(), Game1.CombatLocation, Game1.CombatDistrict, b2, "", 1, false);
                a1.MainHeldObject = new Object(null, weapon1, new EntityList<Material> { metal }, null);
                a2.MainHeldObject = new Object(null, weapon2, new EntityList<Material> { metal }, null);
                a1.TargetArchitect = a2; a2.TargetArchitect = a1;
                a1.Task = a2.Task = "killtarget";
                a1.PopulateSelf(false); a2.PopulateSelf(false);
                foreach (var a in new[] { a1, a2 })
                    foreach (var t in new[] { "shortsleeve shirt", "pants", "left boot", "right boot" })
                        a.Clothing.Add(new Object(null, t, new EntityList<Material>() { W.Cloths[0] }, null));
                a1.Target = (Game1.CombatLocation, Game1.CombatDistrict, b2, null);
                a2.Target = (Game1.CombatLocation, Game1.CombatDistrict, b1, null);
                a1.CyclesLeftInTask = a2.CyclesLeftInTask = 10000;
                a1.HomeLocation = a2.HomeLocation = Game1.CombatLocation;
                b1.Architects.Add(a1); b2.Architects.Add(a2);
                foreach (var a in new[] { a1, a2 }) { a.Strength = a.Endurance = a.Agility = a.Focus = a.Dexterity = a.Charisma = a.Creativity = 7; }
                a1.CombatTag = weapon1 + " " + weapon2;
                a2.CombatTag = weapon2 + " " + weapon1;
                Game1.LoadedArchitects.Add(a1); Game1.LoadedArchitects.Add(a2);
            }
        }
    }
}
