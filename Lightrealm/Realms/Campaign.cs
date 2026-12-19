using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Realms
{
    public enum CampaignMode
    {
        // freeform: pick the next realm each time a realm ends
        Stepwise,
        Prequeue,
    }

    public enum CampaignRealmState { Queued, Playing, Completed, LeftEarly }

    // One realm in a campaign: a reference, never the realm itself
    [Serializable]
    public sealed class CampaignRealm
    {
        public string RealmId = "";
        public int Version;
        public string ContentHash = "";
        public string GameVersion = "";
        public int Level;
        public string Name = "";
        public CampaignRealmState State = CampaignRealmState.Queued;
        public List<string> LevelledUp = new();

        public static CampaignRealm From(RealmBlueprint bp) => new()
        {
            RealmId = bp.Id, Version = bp.Version, ContentHash = RealmPackage.ContentHash(bp),
            GameVersion = bp.GameVersion, Level = bp.Level, Name = bp.Name,
        };
    }

    public enum CampaignCharacterState
    {
        // In the current realm (or waiting in its gateway)
        Active,
        Abandoned,
        Dead,
    }

    [Serializable]
    public sealed class CampaignCharacter
    {
        public int EntityId;
        public string Name = "";
        public string Player = "";
        public CampaignCharacterState State = CampaignCharacterState.Active;
        public bool InGateway;
        public bool Frozen;
        public bool TakingPart = true;
    }

    [Serializable]
    public sealed class Campaign
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string GameVersion = Game1.Version;
        public CampaignMode Mode = CampaignMode.Stepwise;
        public bool Multiplayer;
        [System.Runtime.Serialization.OptionalField] public double EnemyScale;
        [System.Runtime.Serialization.OptionalField] public bool ConsoleEnabled;
        public List<CampaignRealm> Realms = new();
        // Index into Realms of the realm being played, -1 before the first
        public int Current = -1;
        public List<CampaignCharacter> Characters = new();
        public bool Over;
        public string OverReason = "";
        public int RealmsCompleted;
        public bool RealmEndPending;
        public bool BetweenRealms;
        [System.Runtime.Serialization.OptionalField] public bool TestPlay;
        [System.Runtime.Serialization.OptionalField] public string TestRealmPath;
        [System.Runtime.Serialization.OptionalField] public int CarryLimit;
        public static readonly int[] CarryLimits = { 0, 20, 10, 5 };

        public CampaignRealm CurrentRealm => Current >= 0 && Current < Realms.Count ? Realms[Current] : null;

        public CampaignRealm NextQueued => Realms.Skip(Current + 1).FirstOrDefault(r => r.State == CampaignRealmState.Queued);

        public bool VersionMatches => GameVersion == Game1.Version;

        public CampaignCharacter Character(Architect a) => a == null ? null : Characters.FirstOrDefault(c => c.EntityId == a.ID);

        public IEnumerable<CampaignCharacter> Living => Characters.Where(c => c.State != CampaignCharacterState.Dead);
    }
}
