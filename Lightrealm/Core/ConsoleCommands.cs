using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class ConsoleCommands
    {
        public static bool Chosen;

        public static bool Enabled
        {
            get
            {
                var w = Game1.GameWorld;
                return w != null && (w.ConsoleEnabled || (w.Campaign != null && w.Campaign.ConsoleEnabled));
            }
        }

        // Game start (every copy, inside the start action in multiplayer)
        public static void Begin(World w, bool on)
        {
            if (w == null)
            {
                return;
            }
            w.ConsoleEnabled = on;
            if (w.Campaign != null)
            {
                w.Campaign.ConsoleEnabled = on;
            }
        }

        public static readonly string[] Explanation =
        {
            "Console commands: type a line starting with / into the prompt.",
            "  /item <type> <material> [count]",
            "  /learn path <name> [level]      /learn spell|skill|invocation <name|all>",
            "  /unlearn path|spell|skill|invocation <name|all>",
            "  /invincible [on|off]",
            "  /spawn <race> [male|female] [age] [level] [role]",
            "Fixed when the game starts. Every player can use them.",
        };

        public static bool TryHandle(Architect me, string prompt)
        {
            if (me == null || prompt == null)
            {
                return false;
            }
            string text = prompt.Trim();
            if (!text.StartsWith("/") || !Enabled)
            {
                return false;
            }
            text = text.Substring(1).Trim().ToLowerInvariant();
            if (text.Length == 0)
            {
                return true;
            }
            // multiplayer
            if (TurnActions.InterceptOp("console", new { Text = text }))
            {
                return true;
            }
            Run(me, text);
            return true;
        }

        public static void Run(Architect me, string text)
        {
            // test aid
            if (text == "testleg" && me != null && Environment.GetEnvironmentVariable("LIGHTREALM_UITEST") is "mphost" or "mpjoin")
            {
                Quests.QuestRuntime.ForceStep(DriftDirector.ActiveQuest, me);
                return;
            }
            if (me == null || string.IsNullOrWhiteSpace(text) || !Enabled)
            {
                return;
            }
            try
            {
                var words = text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                if (words.Count == 0)
                {
                    return;
                }
                string cmd = words[0];
                words.RemoveAt(0);
                switch (cmd)
                {
                    case "item": case "give": SpawnItem(me, words); break;
                    case "learn": Learn(me, words, true); break;
                    case "unlearn": case "forget": Learn(me, words, false); break;
                    case "invincible": case "god":
                        me.Invincible = words.Count == 0 ? !me.Invincible : words[0] == "on" || words[0] == "true" || words[0] == "1";
                        if (me.Invincible)
                        {
                            KeepUp(me);
                        }
                        break;
                    case "spawn": SpawnArchitect(me, words); break;
                }
                me.UpdateNames();
            }
            catch (Exception ex)
            {
                Crumbs.Mark("console '" + text + "' threw " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        // invincible
        public static void KeepUp(Architect a)
        {
            if (a == null || !a.Invincible || !a.IsAlive)
            {
                return;
            }
            if (a.Energy < a.MaxEnergy)
            {
                a.Energy = a.MaxEnergy;
            }
            a.Pain = 0;
            a.Bleeding = 0;
            a.UnconsciousCycles = 0;
            foreach (var bp in a.BodyParts)
            {
                if (bp == null)
                {
                    continue;
                }
                bp.Integrity = 100;
                bp.MajorArteryIsSevered = false;
            }
        }

        // items
        static World W => Game1.GameWorld;

        static IEnumerable<Material> AllMaterials() =>
            W.Materials.Values.Concat(W.CoreMaterials).Concat(W.Woods).Concat(W.Stones).Concat(W.Metals).Concat(W.Cloths).Concat(W.Sheets)
             .Concat(W.Gemstones).Concat(W.Sands).Concat(W.Ices).Concat(W.Fibers).Where(m => m != null && m.Name != null).Distinct().OrderBy(m => m.ID);

        static Material FindMaterial(string name) => AllMaterials().FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));

        static bool KnownItemType(string type) =>
            Game1.ItemIndex.ContainsKey(type) || Game1.FurnitureItems.Contains(type) || Game1.PossibleMagicalItems.Contains(type)
            || Game1.ClothItemTypes.Contains(type) || Game1.MetalItemTypes.Contains(type) || Game1.GlassItemTypes.Contains(type) || Game1.StoneWoodItemTypes.Contains(type);

        static void SpawnItem(Architect me, List<string> words)
        {
            // a void is never an item
            if (words.Count >= 1 && words[0] == "void")
            {
                PathVoid.Give(me);
                return;
            }
            int count = 1;
            if (words.Count > 2 && int.TryParse(words[^1], out int n))
            {
                count = Math.Clamp(n, 1, 100);
                words.RemoveAt(words.Count - 1);
            }
            if (words.Count < 2)
            {
                return;
            }
            string type = null; Material mat = null;
            for (int k = 1; k < words.Count && mat == null; k++)
            {
                var m = FindMaterial(string.Join(" ", words.Skip(k)));
                string t = string.Join(" ", words.Take(k));
                if (m != null && KnownItemType(t))
                {
                    mat = m;
                    type = t;
                }
            }
            if (mat == null)
            {
                return;
            }
            for (int i = 0; i < count; i++)
            {
                var o = new Object(null, type, new EntityList<Material> { mat }, null);
                o.Owner = null;
                o.Creator = null;
                me.Inventory.Add(o);
            }
        }

        // learning
        public static readonly string[] Invocations = { "abjuration", "alacrity", "blight", "detection", "lightning", "mindreaving", "shadows", "siphoning", "slashing", "swiftness", "telepathy", "transformation", "wind" };

        static void Learn(Architect me, List<string> words, bool learn)
        {
            if (words.Count < 2)
            {
                return;
            }
            string kind = words[0].TrimEnd('s');   // "spells" = "spell"
            var rest = words.Skip(1).ToList();
            switch (kind)
            {
                case "path":
                {
                    int level = 1;
                    if (learn && rest.Count > 1 && int.TryParse(rest[^1], out int lv))
                    {
                        level = Math.Clamp(lv, 0, 8);
                        rest.RemoveAt(rest.Count - 1);
                    }
                    string name = string.Join(" ", rest);
                    if (name.StartsWith("path of "))
                    {
                        name = name.Substring(8);
                    }
                    var paths = name == "all" ? PathScreen.Paths.ToList() : PathScreen.Paths.Where(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToList();
                    foreach (var p in paths) p.Set(me, learn ? level : 0);
                    break;
                }
                case "spell": Toggle(me.SpellsKnown, W.AllSpells, string.Join(" ", rest), learn); break;
                case "skill": Toggle(me.SkillsKnown, W.AllSkills, string.Join(" ", rest), learn); break;
                case "invocation":
                {
                    string name = string.Join(" ", rest);
                    var picks = name == "all" ? Invocations.ToList() : Invocations.Where(i => i == name || i == name + "ing").ToList();   // "siphon" = "siphoning"
                    foreach (var inv in picks)
                    {
                        if (learn && !me.Invocations.Contains(inv))
                        {
                            me.Invocations.Add(inv);
                        }
                        if (!learn)
                        {
                            me.Invocations.Remove(inv);
                        }
                    }
                    break;
                }
            }
        }

        static void Toggle(EntityList<Entity> known, EntityList<Entity> all, string name, bool learn)
        {
            var picks = name == "all" ? all.ToList() : all.Where(e => string.Equals(e.Metadata, name, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (var e in picks)
            {
                bool has = known.Any(k => string.Equals(k.Metadata, e.Metadata, StringComparison.OrdinalIgnoreCase));
                if (learn && !has)
                {
                    known.Add(e);
                }
                if (!learn)
                {
                    foreach (var k in known.Where(k => string.Equals(k.Metadata, e.Metadata, StringComparison.OrdinalIgnoreCase)).ToList()) known.Remove(k);
                }
            }
        }

        // spawning people
        static IEnumerable<Race> AllRaces() =>
            W.Races.Concat(W.HumanoidRaces).Concat(W.ExtraRaces).Concat(W.ConstructRaces).Concat(W.WildRaces).Where(r => r != null && r.Name != null).Distinct().OrderBy(r => r.ID);

        static void SpawnArchitect(Architect me, List<string> words)
        {
            if (words.Count == 0 || me.Location == null || me.District == null || me.Block == null)
            {
                return;
            }
            // the race may be several words: the longest leading run that names one
            Race race = null; int used = 0;
            for (int k = words.Count; k >= 1 && race == null; k--)
            {
                string name = string.Join(" ", words.Take(k));
                race = AllRaces().FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
                if (race != null)
                {
                    used = k;
                }
            }
            if (race == null)
            {
                return;
            }
            string sex = null; int? age = null, level = null; var roleWords = new List<string>();
            foreach (var w in words.Skip(used))
            {
                if (w == "male" || w == "female")
                {
                    sex = w;
                }
                else if (int.TryParse(w, out int n))
                {
                    if (age == null)
                    {
                        age = n;
                    }
                    else if (level == null)
                    {
                        level = n;
                    }
                }
                else
                {
                    roleWords.Add(w);
                }
            }
            bool humanoid = W.HumanoidRaces.Contains(race) || W.ExtraRaces.Contains(race);
            sex ??= Game1.Sexes[W.rnd.Next(2)];
            string role = roleWords.Count > 0 ? string.Join(" ", roleWords) : humanoid ? "peasant" : "beast";
            var a = new Architect(null, sex, race, Math.Clamp(age ?? (humanoid ? W.rnd.Next(18, 60) : 10), 1, 10000), role,
                                  new EntityList<Object>(), me.Location, me.District, me.Block, "", Math.Clamp(level ?? 1, 1, 30), false);
            a.Name = W.GenerateUniqueArchitectName(a);
            a.PopulateSelf(humanoid);
            a.Block = me.Block;
            a.Room = me.Room;
            me.District.DistrictArchitects.Add(a);
            W.AddHistorical(a);
            if (a.Room != null)
            {
                a.Room.Architects.Add(a);
            }
            else
            {
                a.Block.Architects.Add(a);
            }
            if (!Game1.LoadedArchitects.Contains(a))
            {
                Game1.LoadedArchitects.Add(a);
            }
            a.UpdateNames();
        }
    }
}
