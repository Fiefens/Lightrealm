using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Realms
{
    public enum Eligibility { Ok, AboveLevel, Removed, WrongGameVersion }

    public static class RealmRules
    {
        public const int LevelCap = 11;

        // the highest level a character can reach inside a realm of this level
        public static int MaxLevelIn(int realmLevel) => realmLevel + 1;

        public static bool MayLevelUp(Architect a)
        {
            var realm = Game1.GameWorld?.Realm;
            if (realm == null || a == null)
            {
                return true;
            }
            return a.Level < MaxLevelIn(realm.Level);
        }

        public static int HighestPlayableLevel(IEnumerable<int> characterLevels)
        {
            var levels = characterLevels.ToList();
            return levels.Count == 0 ? 0 : levels.Min();
        }

        public static Eligibility Check(int realmLevel, string realmGameVersion, bool stillAvailable, IEnumerable<int> characterLevels)
        {
            if (!stillAvailable)
            {
                return Eligibility.Removed;
            }
            if (realmGameVersion != Game1.Version)
            {
                return Eligibility.WrongGameVersion;
            }
            if (realmLevel > HighestPlayableLevel(characterLevels))
            {
                return Eligibility.AboveLevel;
            }
            return Eligibility.Ok;
        }

        public static string Explain(Eligibility e, int realmLevel, int partyLevel) => e switch
        {
            Eligibility.Ok => "",
            Eligibility.AboveLevel => Loc.En("realm_rules.level_is_above_your_party_level", ("realmLevel", realmLevel), ("partyLevel", partyLevel)),
            Eligibility.Removed => Loc.En("realm_rules.this_realm_was_removed_please_replace"),
            Eligibility.WrongGameVersion => Loc.En("realm_rules.this_realm_was_made_for_a"),
            _ => "",
        };
    }

    public enum ControlMode
    {
        Free = 0,
        Scripted = 1,
        Authored = 2,
    }
}
