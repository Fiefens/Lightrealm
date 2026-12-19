using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightrealm.Quests
{
    public static class QuestLocate
    {
        static World W => Game1.GameWorld;

        // the entity with this id, if it still exists (null if deleted)
        public static Entity Live(int id)
        {
            if (id == 0 || W == null)
            {
                return null;
            }
            if (W.EntityLedger.TryGetValue(id, out var e))
            {
                return e;
            }
            if (Game1.TemporaryEntityLedger != null && Game1.TemporaryEntityLedger.TryGetValue(id, out var t))
            {
                return t;
            }
            return null;
        }

        public static bool Holds(Architect a, Object o) =>
            a != null && o != null && (a.MainHeldObject == o || a.OffHeldObject == o || a.Inventory.Contains(o) || a.Clothing.Contains(o));

        public static Architect Holder(Object o)
        {
            if (o == null)
            {
                return null;
            }
            foreach (var a in Game1.LoadedArchitects)
            {
                if (Holds(a, o))
                {
                    return a;
                }
            }
            foreach (var a in W.AllHistoricalArchitects)
            {
                if (a != null && Holds(a, o))
                {
                    return a;
                }
            }
            foreach (var l in W.AllLocations)
                if (l?.Districts != null)
                {
                    foreach (var d in l.Districts)
                        foreach (var a in d.DistrictArchitects)
                        {
                            if (a != null && Holds(a, o))
                            {
                                return a;
                            }
                        }
                }
            return null;
        }

        public static (Architect Holder, Structure Kept, Location At) Item(Object o)
        {
            long t0 = GenProfile.Stamp();
            try { return ItemCore(o); } finally { GenProfile.Detail("QuestLocate.Item", t0); }
        }
        // batch lookups
        // from an index built once by the same search in the same order
        static int _batch;
        static Dictionary<int, Architect> _heldBy;
        static Dictionary<int, (Structure Kept, Location At, Block On)> _placedAt;
        // where each item was last found lying
        static readonly Dictionary<int, (Structure Kept, Location At, Block On)> _lastPlace = new();

        sealed class BatchScope : IDisposable
        {
            bool _done;
            public void Dispose()
            {
                if (_done)
                {
                    return;
                }
                _done = true;
                if (--_batch == 0)
                {
                    Invalidate();
                }
            }
        }

        public static IDisposable Batch() { _batch++; return new BatchScope(); }

        // something moved: the next Item in a batch rebuilds the index
        public static void Invalidate() { _heldBy = null; _placedAt = null; _directScans = 0; }

        static int _directScans;

        static void BuildHolders()
        {
            long t0 = GenProfile.Stamp();
            _heldBy = new Dictionary<int, Architect>();
            void Held(Architect a)
            {
                if (a == null)
                {
                    return;
                }
                if (a.MainHeldObject != null)
                {
                    _heldBy.TryAdd(a.MainHeldObject.ID, a);
                }
                if (a.OffHeldObject != null)
                {
                    _heldBy.TryAdd(a.OffHeldObject.ID, a);
                }
                foreach (int id in a.Inventory._entityIds) _heldBy.TryAdd(id, a);
                foreach (int id in a.Clothing._entityIds) _heldBy.TryAdd(id, a);
            }
            foreach (var a in Game1.LoadedArchitects) Held(a);
            foreach (var a in W.AllHistoricalArchitects) Held(a);
            foreach (var l in W.AllLocations)
                if (l?.Districts != null)
                {
                    foreach (var d in l.Districts)
                        foreach (var a in d.DistrictArchitects) Held(a);
                }
            GenProfile.Detail("QuestLocate index: holders", t0);
        }

        static void BuildPlaces()
        {
            long t0 = GenProfile.Stamp();
            _placedAt = new Dictionary<int, (Structure, Location, Block)>();
            foreach (var l in W.AllLocations)
            {
                if (l?.AllStructures == null)
                {
                    continue;
                }
                foreach (var s in l.AllStructures)
                {
                    if (s == null)
                    {
                        continue;
                    }
                    foreach (int id in s.HistoricalObjects._entityIds) _placedAt.TryAdd(id, (s, l, null));
                    foreach (var r in s.Rooms) foreach (int id in r.Objects._entityIds) _placedAt.TryAdd(id, (s, l, null));
                }
                if (l.Districts == null)
                {
                    continue;
                }
                foreach (var d in l.Districts)
                    foreach (var b in d.DistrictMap)
                        if (b != null)
                        {
                            foreach (int id in b.Objects._entityIds) _placedAt.TryAdd(id, (null, l, b));
                            foreach (int id in b.BuriedObjects._entityIds) _placedAt.TryAdd(id, (null, l, b));
                        }
            }
            GenProfile.Detail("QuestLocate index: places", t0);
        }

        static (Architect Holder, Structure Kept, Location At) ItemCore(Object o)
        {
            if (o == null || Live(o.ID) == null)
            {
                return (null, null, null);
            }
            if (_batch > 0)
            {
                // held is answered first
                if (_heldBy == null)
                {
                    BuildHolders();
                }
                if (_heldBy.TryGetValue(o.ID, out var hb))
                {
                    return (hb, null, hb.Location);
                }
                if (_lastPlace.TryGetValue(o.ID, out var lp) && StillThere(o, lp))
                {
                    return (null, lp.Kept, lp.At);
                }
                (Structure Kept, Location At, Block On) found;
                if (_placedAt == null && _directScans < 2)
                {
                    _directScans++;
                    found = PlaceOf(o);
                }
                else
                {
                    if (_placedAt == null)
                    {
                        BuildPlaces();
                    }
                    found = _placedAt.TryGetValue(o.ID, out var pa) ? pa : (null, null, null);
                }
                if (found.At != null)
                {
                    _lastPlace[o.ID] = found;
                }
                else
                {
                    _lastPlace.Remove(o.ID);
                }
                return (null, found.Kept, found.At);
            }
            var h = Holder(o);
            if (h != null)
            {
                return (h, null, h.Location);
            }
            var p = PlaceOf(o);
            return (null, p.Kept, p.At);
        }

        static bool StillThere(Object o, (Structure Kept, Location At, Block On) p)
        {
            var l = p.At;
            if (l == null || l.AllStructures == null || !W.AllLocations.Contains(l))
            {
                return false;
            }
            if (p.Kept != null)
            {
                return l.AllStructures.Contains(p.Kept) && (p.Kept.HistoricalObjects.Contains(o) || p.Kept.Rooms.Any(r => r.Objects.Contains(o)));
            }
            var b = p.On;
            return b != null && b.District != null && l.Districts != null && l.Districts.Contains(b.District) && b.District.DistrictMap.Contains(b)
                   && (b.Objects.Contains(o) || b.BuriedObjects.Contains(o));
        }

        // the stash, room or ground an item (held by no one) lies in
        static (Structure Kept, Location At, Block On) PlaceOf(Object o)
        {
            foreach (var l in W.AllLocations)
            {
                if (l?.AllStructures == null)
                {
                    continue;
                }
                foreach (var s in l.AllStructures)
                {
                    if (s == null)
                    {
                        continue;
                    }
                    if (s.HistoricalObjects.Contains(o))
                    {
                        return (s, l, null);
                    }
                    foreach (var r in s.Rooms)
                    {
                        if (r.Objects.Contains(o))
                        {
                            return (s, l, null);
                        }
                    }
                }
                if (l.Districts == null)
                {
                    continue;
                }
                foreach (var d in l.Districts)
                    foreach (var b in d.DistrictMap)
                        if (b != null && (b.Objects.Contains(o) || b.BuriedObjects.Contains(o)))
                        {
                            return (null, l, b);
                        }
            }
            return (null, null, null);
        }

        // history events by kind
        // the index grows with it
        static List<Event> _evList;
        static int _evSeen;
        static readonly Dictionary<string, List<(int At, Event E)>> _evByKind = new();

        // the history events of these kinds, in history order
        public static IEnumerable<Event> EventsOfKind(params string[] kinds)
        {
            var list = W.HistoricalEvents;
            if (!ReferenceEquals(list, _evList) || list.Count < _evSeen)
            {
                _evList = list;
                _evSeen = 0;
                _evByKind.Clear();
            }
            for (; _evSeen < list.Count; _evSeen++)
            {
                var e = list[_evSeen];
                if (e?.Kind == null)
                {
                    continue;
                }
                if (!_evByKind.TryGetValue(e.Kind, out var l))
                {
                    _evByKind[e.Kind] = l = new();
                }
                l.Add((_evSeen, e));
            }
            if (kinds.Length == 1)
            {
                return _evByKind.TryGetValue(kinds[0], out var one) ? one.Select(x => x.E).ToList() : new List<Event>();
            }
            return kinds.Distinct().SelectMany(k => _evByKind.TryGetValue(k, out var l) ? l : Enumerable.Empty<(int At, Event E)>()).OrderBy(x => x.At).Select(x => x.E).ToList();
        }

        public static string Where(Object o)
        {
            var (h, s, l) = Item(o);
            if (l == null)
            {
                return Loc.En("quest_locate.somewhere_nobody_knows");
            }
            if (h != null)
            {
                return Loc.En("quest_locate.has_it_in", ("h", h.Name), ("l", l.Name));
            }
            if (s != null)
            {
                return Loc.En("quest_locate.it_s_kept_at_in", ("called", s.Called()), ("l", l.Name));
            }
            return Loc.En("quest_locate.it_s_somewhere_in", ("l", l.Name));
        }

        // Is this architect alive and placed somewhere a party could reach?
        public static bool Reachable(Architect a) =>
            a != null && a.IsAlive && a.Location != null && a.Location.Districts != null && a.Location.Districts.Count > 0
            // really there
            && ((a.District != null && a.District.Location == a.Location && a.District.DistrictArchitects.Contains(a)) || (Game1.LoadedArchitects.Contains(a) && a.Block != null));

        public static bool Findable(Architect a) => Reachable(a) || OnTheRoad(a);

        public static Location Heading(Architect a) =>
            a?.NextMigrationLocation ?? (a?.Location == null && a?.Unit != null ? a.Unit.TargetLocation : null);

        public static Location WhereIs(Architect a) =>
            a == null ? null : (!Reachable(a) && Heading(a) != null ? Heading(a) : a.Location);

        public static bool OnTheRoad(Architect a) => a != null && a.IsAlive && !Reachable(a) && Heading(a)?.Districts?.Count > 0;

        // the structure (if any) a person or thing is in right now
        public static Structure StructureOf(Entity e) => e switch
        {
            Architect a => a.Room?.Structure,
            Object o => o.Room?.Structure,
            _ => null,
        };

        // Who stands in the same block and room as a
        public static bool Together(Architect a, Entity e) => e switch
        {
            Architect b => a != null && b != null && a.Block != null && a.Block == b.Block && a.Room == b.Room,
            Object o => a != null && a.Block != null && ((a.Room != null && a.Room.Objects.Contains(o)) || (a.Room == null && a.Block.Objects.Contains(o))),
            _ => false,
        };
    }
}
