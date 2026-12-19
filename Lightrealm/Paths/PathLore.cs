using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Lightrealm
{
    public static class PathLore
    {
        public const int Prism = 1, Photonexus = 2, Wyrm = 3, Shiba = 4, Debtshiba = 5, Serpent = 6, Shade = 7, Nightfell = 8,
            Guardian = 9, Isofractal = 10, Quetzal = 11, Cnidriarch = 12, Moari = 13, Cassartrae = 14, Felae = 15, Luminarch = 16,
            Archaix = 17, Archancient = 18, Shobe = 19, Resistant = 20, Calamity = 21, Lair = 22, Day = 23, Night = 24;

        public const int Count = 24, DrawSize = 4, PicksPerDraw = 2;
        public static readonly int[] DrawLevels = { 2, 4, 6, 8 };
        public static readonly Color LoreBlue = new(120, 120, 230), LoreGold = new(255, 214, 120);

        public static readonly (string Name, string Effect)[] Table =
        {
            (Loc.En("path_lore.the_prism"), Loc.En("path_lore.5_max_energy")),
            (Loc.En("path_lore.the_photonexus"), Loc.En("path_lore.20_less_body_part_integrity_damage")),
            (Loc.En("path_lore.the_wyrm"), Loc.En("path_lore.15_damage_against_creatures_larger_than")),
            (Loc.En("path_lore.the_shiba"), Loc.En("path_lore.hostiles_won_t_attack_you_35")),
            (Loc.En("path_lore.the_debtshiba"), Loc.En("path_lore.half_price_at_markets_and_chromaweavers")),
            (Loc.En("path_lore.the_serpent"), Loc.En("path_lore.bleeding_drains_30_less_energy_from")),
            (Loc.En("path_lore.the_shade"), Loc.En("path_lore.15_reaction_chance_in_low_light")),
            (Loc.En("path_lore.the_nightfell"), Loc.En("path_lore.blindness_on_you_lasts_half_as")),
            (Loc.En("path_lore.the_guardian"), Loc.En("path_lore.constructs_and_their_abilities_hit_you")),
            (Loc.En("path_lore.the_isofractal"), Loc.En("path_lore.channel_one_more_imbuement_at_a")),
            (Loc.En("path_lore.the_quetzal"), Loc.En("path_lore.5_speed_and_twice_as_fast")),
            (Loc.En("path_lore.the_cnidriarch"), Loc.En("path_lore.melee_attackers_have_a_5_chance")),
            (Loc.En("path_lore.the_moari"), Loc.En("path_lore.you_need_only_half_the_leg")),
            (Loc.En("path_lore.the_cassartrae"), Loc.En("path_lore.you_need_only_half_the_arm")),
            (Loc.En("path_lore.the_felae"), Loc.En("path_lore.5_roll_and_duck_chance")),
            (Loc.En("path_lore.the_luminarch"), Loc.En("path_lore.healing_items_are_30_more_effective")),
            (Loc.En("path_lore.the_archaix"), Loc.En("path_lore.examining_someone_shows_all_their_stats")),
            (Loc.En("path_lore.the_archancient"), Loc.En("path_lore.path_abilities_that_cost_energy_cost")),
            (Loc.En("path_lore.the_shobe"), Loc.En("path_lore.regenerate_3_energy_every_2_seconds")),
            (Loc.En("path_lore.the_resistant"), Loc.En("path_lore.5_damage_for_each_ally_in")),
            (Loc.En("path_lore.the_calamity"), Loc.En("path_lore.10_damage_while_below_half_energy")),
            (Loc.En("path_lore.the_lair"), Loc.En("path_lore.1_5x_proficiency_experience")),
            (Loc.En("path_lore.the_day"), Loc.En("path_lore.5_max_energy_1_speed")),
            (Loc.En("path_lore.the_night"), Loc.En("path_lore.6_attack_power_2_max_energy")),
        };

        public static string Name(int id) => id >= 1 && id <= Count ? Table[id - 1].Name : Loc.En("path_lore.an_unknown_constellation");
        public static string Effect(int id) => id >= 1 && id <= Count ? Table[id - 1].Effect : "";

        static World W => Game1.GameWorld;
        static bool Has(Architect a, int id) => a != null && a.HasLore(id);

        // draws and picks
        // PathScreen.Channel: Lore reached
        public static void OnLevel(Architect a, int level)
        {
            if (a == null || Array.IndexOf(DrawLevels, level) < 0)
            {
                return;
            }
            a.PendingLoreDraw ??= new List<int>();
            if (a.PendingLoreDraw.Count > 0 && a.LorePicksLeft > 0)
            {
                a.LoreDrawsOwed++;
                return;
            }
            Draw(a);
        }

        public static List<int> Draw(Architect a)
        {
            a.LoreConstellations ??= new List<int>();
            a.PendingLoreDraw ??= new List<int>();
            var pool = Enumerable.Range(1, Count).Where(id => !a.LoreConstellations.Contains(id)).ToList();
            var offer = new List<int>();
            while (offer.Count < DrawSize && pool.Count > 0)
            {
                int i = W.rnd.Next(pool.Count);
                offer.Add(pool[i]); pool.RemoveAt(i);
            }
            a.PendingLoreDraw.Clear();
            a.PendingLoreDraw.AddRange(offer);
            a.LorePicksLeft = Math.Min(PicksPerDraw, offer.Count);
            if (offer.Count > 0)
            {
                PathUtil.Tell(a, Loc.S("path_lore.the_stars_turn_above_constellations_are", ("value", PathUtil.N(a)), ("offer_count", offer.Count), ("lore_picks_left", a.LorePicksLeft)), LoreBlue, a);
            }
            return offer;
        }

        public static bool Pick(Architect a, int id)
        {
            if (a == null || a.PendingLoreDraw == null || !a.PendingLoreDraw.Contains(id) || a.HasLore(id) || a.LorePicksLeft <= 0)
            {
                return false;
            }
            a.LoreConstellations ??= new List<int>();
            a.LoreConstellations.Add(id);
            a.PendingLoreDraw.Remove(id);
            a.LorePicksLeft--;
            if (id == Debtshiba)
            {
                a.Charisma += 3;
                a.NoteLevelStat("CHA", 3);
            } // a static stat gift, kept like any other stat point
            PathUtil.Tell(a, Loc.S("path_lore.settles_into_s_mind", ("name", Name(id)), ("value", PathUtil.N(a)), ("effect", Effect(id))), LoreGold, a);
            Fx.DiamondFx.Passive("lorepick", a);
            if (PathUtil.InParty(a))
            {
                a.TryComment("uselore", 75);
            }
            if (_chartIds.TryGetValue(id, out var at) && a == Viewer)
            {
                Fx.DiamondFx.LoreChartBurst(at, 60);
            }
            if (a.LorePicksLeft <= 0 || a.PendingLoreDraw.Count == 0)
            {
                a.PendingLoreDraw.Clear();
                a.LorePicksLeft = 0;
                if (a.LoreDrawsOwed > 0)
                {
                    a.LoreDrawsOwed--;
                    Draw(a);
                }
            }
            a.ApplyImbuementCap();   // The Isofractal: the cap moves at once
            return true;
        }

        static Architect Viewer => MultiplayerGame.ViewCharacter() ?? Game1.MostRecentPartyTurnArchitect;

        // effects, by hook
        // Architect.MaxEnergy: The Prism +5%, The Day +5%, The Night -2%
        public static double MaxEnergyMult(Architect a)
        {
            if (a?.LoreConstellations == null || a.LoreConstellations.Count == 0)
            {
                return 1;
            }
            return 1 + (Has(a, Prism) ? .05 : 0) + (Has(a, Day) ? .05 : 0) - (Has(a, Night) ? .02 : 0);
        }

        // Architect.GetSpeed: The Quetzal x1.05, The Day x0.99
        public static double SpeedMult(Architect a) => (Has(a, Quetzal) ? 1.05 : 1) * (Has(a, Day) ? 0.99 : 1);

        // Game1.TravelStep (Travel Mode): The Quetzal travels twice as fast
        public static double TravelMult(Architect a) => Has(a, Quetzal) ? 2 : 1;

        public static double AttackPowerMult(Architect a) => Has(a, Night) ? 1.06 : 1;

        static bool Larger(Architect target, Architect than)
        {
            try { return target?.Race?.Size != null && than?.Race?.Size != null && Game1.SizeDifference(target.Race.Size, than.Race.Size) > 0; }
            catch { return false; }
        }

        // the Resistant: allies of
        public static int AlliesHere(Architect a)
        {
            if (a == null)
            {
                return 0;
            }
            bool party = PathUtil.InParty(a);
            return Math.Min(3, PathUtil.Area(a).Count(x => x != a && x.IsAlive && !x.IsIllusion && (party ? PathUtil.InParty(x)
                : !PathUtil.InParty(x) && ((a.Group != null && x.Group == a.Group) || x.SummonerId == a.ID || a.SummonerId == x.ID
                    || (a.TargetArchitect != null && x.TargetArchitect == a.TargetArchitect && x.TargetArchitect != x)))));
        }

        public static double DealtMult(Architect attacker, Architect target)
        {
            if (attacker?.LoreConstellations == null || attacker.LoreConstellations.Count == 0)
            {
                return 1;
            }
            double m = 1;
            if (Has(attacker, Wyrm) && Larger(target, attacker))
            {
                m *= 1.15;
            }
            if (Has(attacker, Resistant))
            {
                m *= 1 + .05 * AlliesHere(attacker);
            }
            if (Has(attacker, Calamity) && attacker.Energy < attacker.MaxEnergy / 2m)
            {
                m *= 1.10;
            }
            return m;
        }

        public static double TakenPowerMult(Architect victim, Architect attacker, Object weapon)
        {
            if (!Has(victim, Guardian))
            {
                return 1;
            }
            bool construct = (attacker?.Race != null && W.ConstructRaces.Contains(attacker.Race)) || weapon?.IsConstructBolt == true
                             || (weapon?.Owner is Architect wo && wo.Race != null && W.ConstructRaces.Contains(wo.Race));
            return construct ? 0.85 : 1;
        }

        // Body-part integrity damage taken: The Photonexus x0.8
        public static int IntegrityTaken(Architect victim, int damage) => Has(victim, Photonexus) ? (int)(damage * 0.8) : damage;

        public static bool LowLight(Architect a)
            => a?.Room != null ? a.Room.Structure != null && a.Room.Structure.LightLevelOf5 <= 3 : W != null && W.IsNightTime();

        public static float ReactionMult(Architect a) => Has(a, Shade) && LowLight(a) ? 1.15f : 1f;

        // the Felae: +5 percentage points to roll and duck
        public static int FelaeBonus(Architect a) => Has(a, Felae) ? 5 : 0;

        public static decimal BleedDrain(Architect a, decimal bleeding) => Has(a, Serpent) ? bleeding * 0.7m : bleeding;

        // Architect.InflictBlind: The Nightfell halves blindness (rounded up)
        public static int BlindLength(Architect a, int cycles) => Has(a, Nightfell) && cycles > 0 ? (cycles + 1) / 2 : cycles;

        public static int StandIntegrity(Architect a) => Has(a, Moari) ? 15 : 30;

        public static double HoldThresholdMult(Architect a) => Has(a, Cassartrae) ? 0.5 : 1;

        // Healing items (salve, bandage, vial): The Luminarch x1.3
        public static decimal HealMult(Architect a) => Has(a, Luminarch) ? 1.3m : 1m;

        public static int ShobeRegen(Architect a) => Has(a, Shobe) && ((ulong)Math.Round(Game1.GameWorld.Cycle)) % 20 == 0 ? 3 : 0;

        // the Lair: proficiency XP x1.5
        public static int XpGain(Architect a, int xp) => xp > 0 && Has(a, Lair) ? (int)Math.Round(xp * 1.5, MidpointRounding.AwayFromZero) : xp;

        public static int BuyPrice(Architect a, int value) => value;

        // the chromaweaver's fragment price (showing / hiding clothing)
        public static int ChromaFragments(Architect a) => 10;

        public static bool OnMeleeHitTaken(Architect victim, Architect attacker, List<TextStorage> said)
        {
            if (!Has(victim, Cnidriarch) || attacker == null || attacker == victim || !attacker.IsAlive || attacker.IsIllusion)
            {
                return false;
            }
            if (W.rnd.Next(100) >= 5)
            {
                return false;
            }
            attacker.UnconsciousCycles = Math.Max(attacker.UnconsciousCycles, 15);
            said?.Add(new TextStorage(Loc.S("path_lore.is_stung_by_a_cold_starlight", ("value", Game1.Capitalize(PathUtil.N(attacker)))), LoreBlue, new EntityList<Entity>() { attacker, victim }));
            Fx.DiamondFx.Passive("lorestun", attacker, victim);
            return true;
        }

        // the Shiba
        public static bool ShibaCalms(Architect hostile, Architect target, bool firstOpinion)
        {
            if (hostile == null || target == null)
            {
                return false;
            }
            if (hostile.LoreCalmedToward?.Contains(target.ID) == true)
            {
                return true;
            }
            if (!firstOpinion || !Has(target, Shiba))
            {
                return false;
            }
            if (W.rnd.Next(100) >= 35)
            {
                return false;
            }
            (hostile.LoreCalmedToward ??= new HashSet<int>()).Add(target.ID);
            Fx.DiamondFx.Passive("loreshiba", hostile, target);
            return true;
        }

        public static IEnumerable<string> ArchaixLines(Architect examiner, Architect a)
        {
            if (!Has(examiner, Archaix) || a == null)
            {
                yield break;
            }
            yield return Loc.En("path_lore.the_archaix_level_str_dex_agl", ("level", a.Level), ("race", a.Race?.Name), ("profession", a.Profession), ("strength", a.Strength), ("dexterity", a.Dexterity), ("agility", a.Agility), ("endurance", a.Endurance), ("focus", a.Focus), ("creativity", a.Creativity), ("charisma", a.Charisma));
            yield return Loc.En("path_lore.the_archaix_energy_bleeding_pain", ("energy", $"{a.Energy:0}"), ("maxEnergy", a.MaxEnergy), ("bleeding", $"{a.Bleeding:0}"), ("pain", $"{a.Pain:0}"), ("getNonZeroPathLevels", a.GetNonZeroPathLevels()));
            yield return Loc.En("path_lore.the_archaix_opinion_of", ("N", PathUtil.N(examiner)), ("getOpinion", a.GetOpinion(examiner)), ("T", (a.LoreConstellations?.Count > 0 ? (" " + Loc.En("path_lore.constellations") + " ") + string.Join(", ", a.LoreConstellations.Select(Name)) + "." : "")));
        }

        // the star chart
        class Shape { public Vector2[] Stars; public (int, int)[] Lines; public float[] Twinkle; }

        static Shape[] _shapes;
        static (Vector2 Pos, float Size, float Phase, float Speed)[] _field;
        static int _hover = -1;
        static readonly Dictionary<int, Vector2> _chartIds = new();
        public static int DebugHover;

        static Shape[] Shapes()
        {
            if (_shapes != null)
            {
                return _shapes;
            }
            var r = new Random(0x5EA7);
            var list = new Shape[Count];
            for (int c = 0; c < Count; c++)
            {
                int n = 4 + r.Next(4);
                var stars = new List<Vector2> { new Vector2((float)(r.NextDouble() * 40 - 20), (float)(r.NextDouble() * 30 - 15)) };
                var lines = new List<(int, int)>();
                int guard = 0;
                while (stars.Count < n && guard++ < 400)
                {
                    // branch mostly from the newest star (a chain), sometimes from an older one (a limb)
                    int from = r.NextDouble() < .65 ? stars.Count - 1 : r.Next(stars.Count);
                    float ang = (float)(r.NextDouble() * Math.PI * 2), len = 22 + (float)r.NextDouble() * 34;
                    var p = stars[from] + new Vector2(MathF.Cos(ang), MathF.Sin(ang) * .8f) * len;
                    if (Math.Abs(p.X) > 88 || Math.Abs(p.Y) > 50 || stars.Any(s => Vector2.Distance(s, p) < 18))
                    {
                        continue;
                    }
                    stars.Add(p); lines.Add((from, stars.Count - 1));
                }
                if (stars.Count > 4 && r.NextDouble() < .4)
                {
                    // close a loop between the two nearest stars that aren't joined yet
                    var best = (-1, -1); float bd = float.MaxValue;
                    for (int i = 0; i < stars.Count; i++)
                        for (int j = i + 1; j < stars.Count; j++)
                            if (!lines.Contains((i, j)) && !lines.Contains((j, i)) && Vector2.Distance(stars[i], stars[j]) is float d && d < bd)
                            {
                                bd = d;
                                best = (i, j);
                            }
                    if (best.Item1 >= 0 && bd < 70)
                    {
                        lines.Add(best);
                    }
                }
                // centre the shape in its cell
                var mid = new Vector2(stars.Average(s => s.X), stars.Average(s => s.Y));
                list[c] = new Shape
                {
                    Stars = stars.Select(s => s - mid).ToArray(), Lines = lines.ToArray(),
                    Twinkle = stars.Select(_ => (float)(r.NextDouble() * Math.PI * 2)).ToArray(),
                };
            }
            var field = new (Vector2, float, float, float)[110];
            for (int i = 0; i < field.Length; i++) field[i] = (new Vector2((float)r.NextDouble(), (float)r.NextDouble()), 2 + (float)r.NextDouble() * 4, (float)(r.NextDouble() * Math.PI * 2), .6f + (float)r.NextDouble() * 2.2f);
            _field = field;
            return _shapes = list;
        }

        public static Rectangle ChartArea(Rectangle detail) => new Rectangle(detail.X + 24, detail.Y + 140, detail.Width - 48, detail.Height - 140 - 120);

        static Rectangle Cell(Rectangle area, int id)
        {
            int col = (id - 1) % 4, row = (id - 1) / 4;
            int w = area.Width / 4, h = area.Height / 6;
            return new Rectangle(area.X + col * w, area.Y + row * h, w, h);
        }

        static Vector2 Star(Rectangle cell, Shape s, int i)
            => new Vector2(cell.Center.X, cell.Center.Y - 8) + s.Stars[i] * new Vector2(cell.Width / 200f, (cell.Height - 22) / 120f);

        public static void UpdateChart(Architect me, Rectangle detail, Point m, bool click)
        {
            var area = ChartArea(detail);
            _hover = -1;
            if (area.Contains(m))
            {
                for (int id = 1; id <= Count; id++)
                    if (Cell(area, id).Contains(m))
                    {
                        _hover = id;
                        break;
                    }
            }
            if (!click || _hover < 0 || me?.PendingLoreDraw == null || !me.PendingLoreDraw.Contains(_hover) || me.LorePicksLeft <= 0)
            {
                return;
            }
            if (!TurnActions.InterceptOp("lorepick", new { Id = _hover }))
            {
                Pick(me, _hover);
            }
        }

        public static void DrawChart(SpriteBatch sb, Architect me, Rectangle detail, float t)
        {
            var shapes = Shapes();
            var font = UITheme.Small; var big = UITheme.Large;
            var area = ChartArea(detail);
            int lv = me.PathOfLoreLevel;
            var owned = me.LoreConstellations ?? new List<int>();
            var offered = me.LorePicksLeft > 0 ? me.PendingLoreDraw ?? new List<int>() : new List<int>();

            string title = Loc.T("path_lore.path_of_lore");
            var ts = big.MeasureString(Loc.Show(title));
            sb.DrawString(big, Loc.Show(title), new Vector2(detail.Center.X - ts.X / 2, detail.Y + 30), LoreBlue);
            int next = DrawLevels.FirstOrDefault(l => l > lv);
            string sub = (offered.Count > 0 ? Loc.T("path_lore.the_stars_offer_claim_of_the", ("offered_count", offered.Count), ("lore_picks_left", me.LorePicksLeft)) : Loc.T("path_lore.of_constellations_claimed", ("owned_count", owned.Count), ("count", Count), ("choice", (lv <= 0 ? Loc.T("path_lore.channel_a_soul_to_begin") : (next > 0 ? Loc.T("path_lore.next_draw_at_lvl", ("next", next)) : Loc.T("path_lore.every_draw_is_taken_lvl_9"))))));
            var ss = font.MeasureString(Loc.Show(sub));
            sb.DrawString(font, Loc.Show(sub), new Vector2(detail.Center.X - ss.X / 2, detail.Y + 30 + ts.Y + 6), offered.Count > 0 ? UITheme.Text : UITheme.TextMuted);
            string sub2 = Loc.T("path_lore.level_1_foc_on_odd_levels", ("choice", (lv > 0 ? lv.ToString() : "-")));
            var s2 = font.MeasureString(Loc.Show(sub2));
            sb.DrawString(font, Loc.Show(sub2), new Vector2(detail.Center.X - s2.X / 2, detail.Y + 30 + ts.Y + 6 + font.LineSpacing + 2), UITheme.TextFaint);

            // the sky: a dark field with faint twinkling stars
            UITheme.Fill(sb, area, new Color(5, 5, 16, 255));
            foreach (var (p, size, ph, sp) in _field)
            {
                float tw = .18f + .22f * (0.5f + 0.5f * MathF.Sin(t * sp + ph));
                UITheme.Diamond(sb, new Vector2(area.X + p.X * area.Width, area.Y + p.Y * area.Height), size, LoreIce * tw);
            }

            _chartIds.Clear();
            for (int id = 1; id <= Count; id++)
            {
                var s = shapes[id - 1];
                var cell = Cell(area, id);
                bool own = owned.Contains(id), offer = offered.Contains(id), hov = id == _hover || id == DebugHover;
                float pulse = 0.5f + 0.5f * MathF.Sin(t * 3.2f + id * 0.9f);
                Color line = own ? LoreGold * 0.85f : offer ? Color.Lerp(LoreBlue, Color.White, pulse * 0.6f) * (0.55f + 0.4f * pulse) : UITheme.EdgeDim * (hov ? 0.7f : 0.38f);
                float thick = own ? 2.5f : offer ? 2f + pulse : 1.5f;
                var centre = new Vector2(cell.Center.X, cell.Center.Y - 8);
                _chartIds[id] = centre;
                if (offer)
                {
                    UITheme.Ring(sb, centre, 120 + 14 * pulse, 84 + 10 * pulse, LoreBlue * (0.25f + 0.35f * pulse));
                }
                if (hov)
                {
                    UITheme.Ring(sb, centre, 150, 104, (own ? LoreGold : UITheme.Accent) * 0.55f);
                }
                foreach (var (i, j) in s.Lines) UITheme.Line(sb, Star(cell, s, i), Star(cell, s, j), line, thick);
                for (int i = 0; i < s.Stars.Length; i++)
                {
                    float tw = 0.5f + 0.5f * MathF.Sin(t * 2.1f + s.Twinkle[i]);
                    var at = Star(cell, s, i);
                    if (own)
                    {
                        UITheme.Diamond(sb, at, 14 + 3 * tw, LoreGold * 0.35f);
                        UITheme.Diamond(sb, at, 9 + 2 * tw, LoreGold);
                        UITheme.Diamond(sb, at, 4, Color.White);
                    }
                    else if (offer)
                    {
                        UITheme.Diamond(sb, at, 16 + 8 * pulse, LoreBlue * (0.3f * pulse));
                        UITheme.Diamond(sb, at, 9 + 4 * pulse, Color.Lerp(LoreIce, Color.White, pulse));
                    }
                    else
                    {
                        UITheme.Diamond(sb, at, 5 + 2 * tw, LoreIce * (0.25f + 0.2f * tw));
                    }
                }
                if (own || offer)
                {
                    string nm = Name(id);
                    var ns = font.MeasureString(Loc.Show(nm));
                    sb.DrawString(font, Loc.Show(nm), new Vector2(cell.Center.X - ns.X / 2, cell.Bottom - ns.Y - 2), own ? LoreGold : UITheme.Text * (0.7f + 0.3f * pulse));
                }
            }

            // hover card: name, effect, and what clicking does
            int h = DebugHover > 0 ? DebugHover : _hover;
            if (h > 0)
            {
                var cell = Cell(area, h);
                bool own = owned.Contains(h), offer = offered.Contains(h);
                string state = own ? "Claimed." : offer ? Loc.En("path_lore.offered_click_to_claim") : Loc.En("path_lore.not_offered");
                var lines = new List<string> { Name(h) };
                lines.AddRange(UITheme.Wrap(font, Effect(h), 380));
                lines.Add(state);
                float w = Math.Max(240, lines.Max(l => font.MeasureString(Loc.Show(l)).X)) + 28, hh = lines.Count * (font.LineSpacing + 2) + 18;
                var box = new Rectangle((int)Math.Clamp(cell.Center.X - w / 2, detail.X + 8, detail.Right - w - 8), cell.Y - (int)hh - 4 < area.Y ? cell.Bottom + 4 : cell.Y - (int)hh - 4, (int)w, (int)hh);
                UITheme.Panel(sb, box, null, false, own ? LoreGold : LoreBlue, new Color(10, 10, 22, 250));
                float y = box.Y + 9;
                for (int i = 0; i < lines.Count; i++)
                {
                    var c = i == 0 ? (own ? LoreGold : UITheme.Text) : i == lines.Count - 1 ? (offer ? LoreBlue : UITheme.TextMuted) : UITheme.TextMuted;
                    sb.DrawString(font, Loc.Show(lines[i]), new Vector2(box.X + 14, y), c);
                    y += font.LineSpacing + 2;
                }
            }
        }

        static readonly Color LoreIce = new(200, 215, 255);
    }
}
