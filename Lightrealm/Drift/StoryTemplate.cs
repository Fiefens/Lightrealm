using System;
using System.Collections.Generic;
using System.Linq;
using Lightrealm.Quests;

namespace Lightrealm
{
    public abstract class StoryTemplate
    {
        // stable id (saves, tests, the rested list): "dead_letter"
        public abstract string Id { get; }
        // the template's number in the design doc
        public abstract int Number { get; }
        public abstract string Roles { get; }
        // Allowed in the first journeys (low stakes, not nothing happening)
        public virtual bool Gentle => false;

        // which templates may come up at all
        // Not before this many journeys are done
        public virtual int MinJourney => 0;
        public virtual int MinTrust => 0;
        public virtual int Weight(StoryCtx c) => 10;
        public virtual bool Allowed(StoryCtx c) => true;

        public abstract Leg Bind(StoryCtx c, string role);

        public virtual bool Prepare(StoryCtx c, Leg leg, Quest q, Architect by) => true;

        public abstract IEnumerable<string> Rewards(Leg leg, string way);

        public virtual void Done(StoryCtx c, Leg leg, Architect by) { }

        public virtual LocString Home(DriftState d, Leg leg, Architect by) => null;

        public static readonly string[] RewardKinds = { "gear", "soul", "potion", "buried", "skill", "spell", "crystal", "imbued", "store", "greater", "stacked", "person" };

        public abstract string History(Leg leg);

        public virtual Location Lead(StoryCtx c, Leg leg) => Entity.EntityGetOrNull<Location>(leg.PlaceId);

        // helpers for templates

        protected static string First(Architect a) => a?.Name?.Split(' ')[0] ?? "them";
        protected static QuestStep Step(string objective, string way, string journal, string done) =>
            new QuestStep { Objective = objective, Way = way, Journal = journal, DoneLine = done };
        // A twist from those that are true, by the world's dice
        protected static string Pick(StoryCtx c, params (string Id, bool True)[] twists)
        {
            var ok = twists.Where(t => t.True).Select(t => t.Id).ToList();
            return ok.Count == 0 ? null : ok[c.W.rnd.Next(ok.Count)];
        }
        protected static Leg Reveal(Leg leg, string trigger, string slot, string line, string speaker = null, string effect = null)
        {
            leg.Reveals.Add(new Reveal { Trigger = trigger, Slot = slot ?? "", Line = line, Speaker = speaker ?? "", Effect = effect ?? "" });
            return leg;
        }
        // A way that stays closed until a reveal opens it ("way:<its name>")
        protected static QuestStep Hidden(QuestStep way) => way.Val("hidden", "1");
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class NotInGameAttribute : Attribute { }

    public sealed class StoryCtx
    {
        public World W;
        public DriftState D;
        public Journey J;
        public Faction F, Rival;
        public Architect Giver;
        public Location Core;
        public Location Anchor;
        // Journeys done before this one
        public int Number;
        // the furthest a leg's place may be from the anchor (world tiles)
        public int MaxTiles;
        public bool Gentle;
        public int PartyLevel;
        public List<Architect> Party = new List<Architect>();
        public HashSet<int> MemberIds = new HashSet<int>();

        public static StoryCtx For(DriftState d, Journey j, Location anchor, int maxTiles)
        {
            var w = Game1.GameWorld;
            var party = w.GamePlayerAssociation?.ActiveParty?.Architects?.Where(a => a != null).ToList() ?? new List<Architect>();
            var f = d.Faction;
            return new StoryCtx
            {
                W = w, D = d, J = j, F = f, Rival = FactionLife.Rival(f), Giver = d.Giver, Core = d.Core, Anchor = anchor ?? d.Core,
                Number = j?.Number ?? d.JourneysDone, MaxTiles = maxTiles, Gentle = Journeys.IsGentle(j?.Number ?? d.JourneysDone),
                Party = party, PartyLevel = party.Count == 0 ? 1 : party.Max(a => a.Level),
                MemberIds = new HashSet<int>(FactionLife.Members(f).Select(m => m.ID)),
            };
        }

        public int Tiles(Location l) => FactionLife.Tiles(Anchor, l);
        public bool Near(Location l) => l != null && Tiles(l) <= MaxTiles && (J == null || !J.Visited.Contains(l.ID)) && l != Core;
        // early journeys keep out of calamity lairs and clearings
        public bool SafeAt(Location l) => !Gentle || (l != null && !W.CalamityStructures.Contains(l.Type) && !Clearings.Is(l));
        public bool Fair(Architect t) => !Gentle || t.Level <= Math.Max(4, PartyLevel + 2);
        public bool Open(Architect t) => t != null && t.IsAlive && !t.Bound && !t.IsCalamity && !t.Transient && !MemberIds.Contains(t.ID) && !Party.Contains(t)
                                          && (J == null || !J.Used.Contains(t.ID)) && D?.RecentPeople?.Contains(t.ID) != true && QuestGen.Free(t) && QuestLocate.Reachable(t)
                                          && Near(QuestLocate.WhereIs(t)) && SafeAt(QuestLocate.WhereIs(t));
        public bool Humanoid(Architect a) => a != null && W.HumanoidRaces.Contains(a.Race);

        public IEnumerable<Location> PlacesNear(Location near = null, int within = -1)
        {
            near ??= Anchor;
            if (within < 0)
            {
                within = MaxTiles;
            }
            var at = near;
            return W.AllLocations.Where(l => l != null && l.Districts != null && l.Districts.Count > 0 && FactionLife.Tiles(at, l) <= within)
                                 .OrderBy(l => FactionLife.Tiles(at, l)).ThenBy(l => l.ID);
        }

        public IEnumerable<Architect> PeopleNear(Location near = null, int within = -1)
        {
            var seen = new HashSet<int>();
            foreach (var l in PlacesNear(near, within))
                foreach (var a in l.Districts.SelectMany(d => d.DistrictArchitects).Where(a => a != null).OrderBy(a => a.ID))
                    if (seen.Add(a.ID) && Open(a))
                    {
                        yield return a;
                    }
        }
        public bool Outlaw(Architect a) => a != null && (a.Reputation < -40 || (a.OppositionTags?.Contains("bandit") ?? false));
    }

    public static class StoryTemplates
    {
        static List<StoryTemplate> _all, _game;
        static bool? _fixtures;
        public static bool Fixtures
        {
            get => _fixtures ??= Environment.GetEnvironmentVariable("LIGHTREALM_JOURNEY_FIXTURES") == "1";
            set => _fixtures = value;
        }
        static List<StoryTemplate> Discover() => typeof(StoryTemplate).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(StoryTemplate).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (StoryTemplate)Activator.CreateInstance(t))
            .OrderBy(t => t.Number).ThenBy(t => t.Id, StringComparer.Ordinal).ToList();
        // the templates in play now (fixtures only while Fixtures is on)
        public static IReadOnlyList<StoryTemplate> All
        {
            get
            {
                _all ??= Discover();
                return Fixtures ? _all : (_game ??= _all.Where(t => !(t.GetType().GetCustomAttributes(typeof(NotInGameAttribute), true).Length > 0)).ToList());
            }
        }
        public static StoryTemplate Get(string id) => All.FirstOrDefault(t => t.Id == id);
        public static IEnumerable<StoryTemplate> Eligible(StoryCtx c, string role) => All.Where(t => t.Roles.Contains(role)
            && (!c.Gentle || t.Gentle || role == "F") && c.Number >= t.MinJourney && (c.D?.Trust ?? 0) >= t.MinTrust && t.Allowed(c));
    }
}
