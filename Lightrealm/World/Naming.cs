using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm
{
    public static class Naming
    {
        public enum Kind { Place, District, Building, Faction, Plan, Squad, Realm, Item, Port, Thing }

        // the root
        static readonly string[] Onsets = { "b", "d", "k", "t", "v", "m", "n", "l", "r", "s", "g", "h", "f", "c", "p", "w", Loc.En("war_sim.th"), "sh", "br", "dr", "kr", "tr", "gr", "st", "sk", "v", "m", "l", "k", "t" };
        static readonly string[] SingleOnsets = { "b", "d", "k", "t", "v", "m", "n", "l", "r", "s", "g", "h", "f", "c", "p", "w", "z" };
        static readonly string[] Nuclei = { "a", "a", "a", "e", "e", "e", "i", "i", "o", "o", "o", "u", "ae", "ai", "ei", "ou", "y" };
        static readonly string[] MidCodas = { "", "", "", "", "n", "r", "l", "s", "m", "r", "n" };
        static readonly string[] FinalCodas = { "", "", "n", "r", "l", "s", Loc.En("war_sim.th"), "k", "sh", "x", "rn", "nd", "ll", "ss", "m", "rk", "st", "n", "r" };

        // A made-up word of
        public static string Root(SerializableRandom r, int syllables)
        {
            for (int tries = 0; ; tries++)
            {
                string w = "";
                bool lastVowel = false;
                for (int i = 0; i < syllables; i++)
                {
                    bool last = i == syllables - 1;
                    string onset;
                    if (i == 0)
                    {
                        onset = r.Next(7) == 0 ? "" : Onsets[r.Next(Onsets.Length)];
                    }
                    else
                    {
                        onset = lastVowel ? SingleOnsets[r.Next(SingleOnsets.Length)] : (r.Next(3) == 0 ? "" : SingleOnsets[r.Next(SingleOnsets.Length)]);
                    }
                    string nucleus = Nuclei[r.Next(Nuclei.Length)];
                    if (onset == "" && i > 0 && nucleus.Length > 1)
                    {
                        nucleus = nucleus.Substring(0, 1);
                    }
                    string coda = last ? FinalCodas[r.Next(FinalCodas.Length)] : MidCodas[r.Next(MidCodas.Length)];
                    w += onset + nucleus + coda;
                    lastVowel = coda == "";
                }
                if ((w.Length >= 3 && w.Length <= 9) || tries > 20)
                {
                    return w.Length == 0 ? w : char.ToUpper(w[0]) + w.Substring(1);
                }
            }
        }
        static T Pick<T>(SerializableRandom r, T[] a) => a[r.Next(a.Length)];

        static string Join(string root, string suffix)
        {
            if (root.Length > 0 && suffix.Length > 0 && char.ToLower(root[^1]) == suffix[0])
            {
                return root + suffix.Substring(1);
            }
            if (root.Length > 0 && "aeiouy".IndexOf(char.ToLower(root[^1])) >= 0 && "aeiouy".IndexOf(suffix[0]) >= 0)
            {
                return root + suffix.Substring(1);
            }
            return root + suffix;
        }

        // word lists
        static readonly string[] PlaceSuffix = { "mere", "vale", "wick", "ford", "holt", "moor", "stead", "barrow", "fell", "crest", "reach", "gate", "march", "mouth", "ton", "by", "thorpe", "wyn", "dale", "mark", "hollow", "well", "ridge", "haven" };
        static readonly string[] Landform = { Loc.En("naming.hollow"), "Reach", Loc.En("naming.crossing"), "Rise", Loc.En("naming.fells"), Loc.En("naming.mire"), "Downs", Loc.En("naming.steps"), Loc.En("naming.weald"), Loc.En("naming.narrows"), "Heath", "Rest" };
        static readonly string[] PlacePrefix = { "Upper", "Lower", "Old", "Far", "High", "Little", Loc.En("naming.lesser"), Loc.En("naming.greater"), "North", "South", "East", "West" };
        static readonly string[] PlaceOdd = { Loc.En("naming.unwatched"), "Below", "Twice", "Asleep", "Again", Loc.En("naming.remembered"), Loc.En("naming.unburied"), "Beyond", Loc.En("naming.adrift") };
        static readonly string[] BuildingSuffix = { "hold", "hall", "keep", "garth", "rest", "cote", "stead", "house", "gard", "spire", "court", "ward", "lodge" };
        static readonly string[] DistrictSuffix = { "gate", "row", "side", "field", "end", "cross", "yard", "walk", "steps", "green" };
        static readonly string[] RealmEnd = { "ia", "ar", "eth", "ond", "an", "ora", "is", "ae", "um" };
        static readonly string[] GroupNoun = { Loc.En("naming.wardens"), Loc.En("naming.covenant"), Loc.En("naming.lanterns"), "Hand", Loc.En("naming.thorns"), "Circle", "Company", "Watch", Loc.En("naming.oath"), "Chain", Loc.En("naming.crows"), Loc.En("naming.hounds"), Loc.En("naming.knives"), Loc.En("naming.veil"), "Banner", Loc.En("naming.choir"), Loc.En("naming.ledger"), Loc.En("naming.compact"), Loc.En("naming.lodge"), Loc.En("naming.kin"), Loc.En("naming.pact"), Loc.En("naming.keepers"), Loc.En("naming.wolves"), Loc.En("naming.candle"), "Spear", Loc.En("naming.lamp"), "Bell" };
        static readonly string[] GroupAdj = { Loc.En("naming.ashen"), "Quiet", Loc.En("naming.gilded"), Loc.En("naming.ninth"), "Broken", Loc.En("naming.hollow"), "Pale", "Crimson", "Iron", "Silent", "Last", Loc.En("naming.sworn"), Loc.En("naming.unbowed"), Loc.En("naming.weeping"), Loc.En("naming.drowned"), Loc.En("naming.seventh"), Loc.En("naming.bitter"), "Grey", "Salt", "Bright", "Black", "Third", "Lean", "Patient", "Hungry", Loc.En("naming.thrice") };
        static readonly string[] GroupOf = { "Order", Loc.En("naming.wardens"), Loc.En("naming.sons"), Loc.En("naming.daughters"), Loc.En("naming.keepers"), Loc.En("naming.children"), "Brothers", Loc.En("naming.sisters"), Loc.En("naming.hands"), Loc.En("naming.friends"), Loc.En("naming.debtors"), Loc.En("naming.heirs") };
        static readonly string[] Those = { "Wait", "Remain", Loc.En("naming.remember"), Loc.En("naming.keep_the_lamp"), Loc.En("naming.kept_the_oath"), "Count", Loc.En("naming.stay_awake"), Loc.En("naming.owe_nothing"), Loc.En("naming.came_back"), "Listen", Loc.En("naming.do_not_kneel") };
        static readonly string[] CompoundA = { "Thorn", "Ash", "Salt", "Glass", "Iron", "Crow", "Frost", Loc.En("game1.ember"), "Still", Loc.En("naming.lantern"), Loc.En("naming.hollow"), Loc.En("naming.bitter"), "Grey", "Night", "Stone", "Rust", Loc.En("naming.moth"), Loc.En("naming.cinder"), "Black", "Low" };
        static readonly string[] CompoundB = { "fall", "tide", "wake", "mark", "song", "break", "fast", "gate", "bell", "root", "veil", "hook", "step", "turn", "march", "knot", "light", "water" };
        static readonly string[] PlanAdj = { "Quiet", "Black", "Long", "Red", "Patient", "Last", Loc.En("naming.hollow"), "Second", "Low", "Pale", "Open", Loc.En("naming.bitter") };
        static readonly string[] PlanNoun = { Loc.En("naming.ledger"), Loc.En("naming.tide"), Loc.En("naming.lantern"), Loc.En("naming.harvest"), Loc.En("naming.knot"), "Hand", "Bell", "Winter", Loc.En("naming.thread"), "Door", "Debt", "Mirror", "Key", Loc.En("naming.coin") };
        static readonly string[] ItemSuffix = { "bane", "fang", "song", "light", "ward", "thorn", "heart", "call", "brand", "mourn", "bite", "wake" };

        // one name of a kind
        static int Syl(SerializableRandom r, int lo, int hi) => r.Next(lo, hi + 1);

        public static string Compose(Kind kind, SerializableRandom r)
        {
            int roll = r.Next(100);
            switch (kind)
            {
                case Kind.Place:
                    if (roll < 45)
                    {
                        return Join(Root(r, Syl(r, 1, 2)), Pick(r, PlaceSuffix));
                    }
                    if (roll < 75)
                    {
                        return Root(r, Syl(r, 2, 3));
                    }
                    if (roll < 85)
                    {
                        return Root(r, 2) + " " + Pick(r, Landform);
                    }
                    if (roll < 95)
                    {
                        return Pick(r, PlacePrefix) + " " + Root(r, Syl(r, 1, 2));
                    }
                    return Root(r, Syl(r, 1, 2)) + " " + Pick(r, PlaceOdd);
                case Kind.District:
                    if (roll < 55)
                    {
                        return Root(r, 2);
                    }
                    return Join(Root(r, 1), Pick(r, DistrictSuffix));
                case Kind.Building:
                    if (roll < 60)
                    {
                        return Join(Root(r, Syl(r, 1, 2)), Pick(r, BuildingSuffix));
                    }
                    if (roll < 90)
                    {
                        return Root(r, 2);
                    }
                    return Pick(r, CompoundA) + Pick(r, BuildingSuffix);
                case Kind.Faction:
                    if (roll < 30)
                    {
                        return Root(r, Syl(r, 1, 2)) + " " + Pick(r, GroupNoun);
                    }
                    if (roll < 55)
                    {
                        return Pick(r, GroupAdj) + " " + Pick(r, GroupNoun);
                    }
                    if (roll < 75)
                    {
                        return Pick(r, GroupOf) + " of " + Root(r, Syl(r, 1, 2));
                    }
                    if (roll < 90)
                    {
                        return Pick(r, GroupOf) + (" " + Loc.En("naming.of_the") + " ") + Pick(r, GroupAdj) + " " + Pick(r, GroupNoun.Where(g => !g.EndsWith("s")).ToArray());
                    }
                    return (Loc.En("naming.those_who") + " ") + Pick(r, Those);
                case Kind.Plan:
                    {
                        string head = Plan.PlanNames[r.Next(Plan.PlanNames.Count)];
                        if (roll < 45)
                        {
                            return head + " " + Pick(r, CompoundA) + Pick(r, CompoundB);
                        }
                        if (roll < 80)
                        {
                            return head + " " + Pick(r, PlanAdj) + " " + Pick(r, PlanNoun);
                        }
                        return head + " " + Root(r, 2);
                    }
                case Kind.Squad:
                    if (roll < 60)
                    {
                        return Pick(r, GroupAdj) + " " + Pick(r, GroupNoun.Where(g => g.EndsWith("s")).ToArray());
                    }
                    return Root(r, Syl(r, 1, 2)) + " " + Pick(r, GroupNoun.Where(g => g.EndsWith("s")).ToArray());
                case Kind.Realm:
                    return Join(Root(r, Syl(r, 1, 2)), Pick(r, RealmEnd));
                case Kind.Item:
                    if (roll < 55)
                    {
                        return Join(Root(r, Syl(r, 1, 2)), Pick(r, ItemSuffix));
                    }
                    if (roll < 80)
                    {
                        return Root(r, Syl(r, 2, 3));
                    }
                    return Pick(r, CompoundA) + Pick(r, ItemSuffix);
                case Kind.Port:
                    return Join(Root(r, Syl(r, 1, 2)), r.Next(2) == 0 ? "port" : "haven");
                default:
                    return Root(r, Syl(r, 2, 3));
            }
        }

        static readonly string[] RudeStarts = { "ass", "arse", "butt", "cum", "tit", "piss", "shit", "crap", "fag", "anal", "anus", "slut", "wank", "poo", "nob", "dik", "cok", "kok", "fuk", "twat", "hore", "whor", "nig", "sux", "suk" };

        // A new, unique name of this kind for
        public static string Unique(World w, Kind kind, Entity e, SerializableRandom r)
        {
            string name;
            int attempts = 0;
            do
            {
                name = Compose(kind, r);
                // a crowded kind falls back to a plain three-syllable root, then a numbered one
                if (++attempts > 200)
                {
                    name = Root(r, 3);
                }
                if (attempts > 400)
                {
                    name += " " + attempts;
                }
            }
            while (w.UniqueNameCatalogue.ContainsKey(name) || Game1.PlsDontNameYourKidThis.Any(bad => name.Contains(bad, StringComparison.OrdinalIgnoreCase)) || name.Split(' ').Any(word => RudeStarts.Any(r => word.StartsWith(r, StringComparison.OrdinalIgnoreCase))));
            if (!(e is World))
            {
                w.UniqueNameCatalogue.Add(name, e);
            }
            if (e is Object o)
            {
                o.UpdateNames(true, null, false);
            }
            return name;
        }
    }
}
