using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Lightrealm;

namespace Lightrealm
{
    [Serializable]
    public class EntityList<T> : IList<T> where T : Entity
    {
        public List<int> _entityIds = new List<int>();

        // bumped on every mutation made through this class
        [NonSerialized]
        private int _version;
        public int Version => _version;

        [NonSerialized]
        private Type _entityType = typeof(T);

        private string _entityTypeString;

        public EntityList()
        {
            _entityType = typeof(T);
            _entityTypeString = _entityType.AssemblyQualifiedName;
        }

        public EntityList(IEnumerable<T> items) : this()
        {
            _entityIds = items.Select(item => item.ID).ToList();
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            if (!string.IsNullOrEmpty(_entityTypeString))
            {
                var resolved = Type.GetType(_entityTypeString);
                if (resolved != null)
                {
                    _entityType = resolved;
                }
            }
        }

        public Type EntityType
        {
            get => _entityType;
            set
            {
                _entityType = value;
                _entityTypeString = value?.AssemblyQualifiedName;
            }
        }

        public string EntityTypeString
        {
            get => _entityTypeString;
            set
            {
                _entityTypeString = value;
                _entityType = Type.GetType(value);
            }
        }

        public int RemoveMissing()
        {
            int removed = _entityIds.RemoveAll(id => !Game1.GameWorld.EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id));
            if (removed > 0)
            {
                _version++;
            }
            return removed;
        }

        public int RemoveDuplicates()
        {
            var seen = new HashSet<int>();
            int removed = _entityIds.RemoveAll(id => !seen.Add(id));
            if (removed > 0)
            {
                _version++;
            }
            return removed;
        }

        public int Count => _entityIds.Count;
        public bool IsReadOnly => false;


        public T this[int index]
        {
            get
            {
                if (index < 0 || index >= _entityIds.Count)
                {
                    throw new IndexOutOfRangeException($"Index {index} is out of range for entity IDs list.");
                }

                int entityId = _entityIds[index];
                return EntityGet<T>(entityId);
            }
            set
            {
                if (index < 0 || index >= _entityIds.Count)
                {
                    throw new IndexOutOfRangeException($"Index {index} is out of range for entity IDs list.");
                }

                _entityIds[index] = value.ID; _version++;
            }
        }

        public void Add(T item)
        {
            _entityIds.Add(item.ID); _version++;
        }

        public EntityList<T> Distinct()
        {
            var distinctEntityList = new EntityList<T>();
            var seen = new HashSet<int>();

            foreach (int id in _entityIds)
            {
                if (seen.Add(id) && TryEntityGet(id, out T e))
                {
                    distinctEntityList.Add(e);
                }
            }

            return distinctEntityList;
        }

        public EntityList<T> Take(int count)
        {
            var takenEntityList = new EntityList<T>();

            int limit = Math.Min(count, _entityIds.Count); // Avoid out-of-range
            for (int i = 0; i < limit; i++)
            {
                takenEntityList.Add(EntityGet<T>(_entityIds[i]));
            }

            return takenEntityList;
        }



        public bool SequenceEqual(EntityList<T> other)
        {
            return _entityIds.SequenceEqual(other._entityIds);
        }

        public void Clear()
        {
            _entityIds.Clear(); _version++;
        }

        public void Shuffle()
        {
            int n = _entityIds.Count;
            while (n > 1)
            {
                n--;
                int k = Game1.GameWorld.rnd.Next(n + 1);
                int value = _entityIds[k];
                _entityIds[k] = _entityIds[n];
                _entityIds[n] = value; _version++;
            }
        }

        public EntityList<T> ShuffleNew()
        {
            var shuffledIds = new List<int>(_entityIds);

            int n = shuffledIds.Count;
            while (n > 1)
            {
                n--;
                int k = Game1.GameWorld.rnd.Next(n + 1);
                (shuffledIds[k], shuffledIds[n]) = (shuffledIds[n], shuffledIds[k]);
            }

            var list = new EntityList<T> { _entityIds = shuffledIds }; // Reuse IDs directly
            return list;
        }


        public bool Contains(T item)
        {
            if (item == null)
            {
                return false;
            }
            return _entityIds.Contains(item.ID);
        }

        public EntityList<TResult> Select<TResult>(Func<T, TResult> selector) where TResult : Entity
        {
            var selectedEntityList = new EntityList<TResult>();

            foreach (int id in _entityIds)
            {
                if (!TryEntityGet(id, out T entity))
                {
                    NoteDangling(id);
                    continue;
                } // like GetEnumerator
                TResult result = selector(entity);
                if (result != null)
                {
                    selectedEntityList.Add(result);
                }
            }

            return selectedEntityList;
        }



        public EntityList<TResult> SelectMany<TResult>(Func<T, IEnumerable<TResult>> selector) where TResult : Entity
        {
            var selectedEntityList = new EntityList<TResult>();

            foreach (int id in _entityIds)
            {
                if (!TryEntityGet(id, out T entity))
                {
                    NoteDangling(id);
                    continue;
                } // like GetEnumerator
                IEnumerable<TResult> results = selector(entity);
                if (results == null)
                {
                    continue;
                }

                foreach (TResult result in results)
                {
                    if (result != null)
                    {
                        selectedEntityList.Add(result);
                    }
                }
            }

            return selectedEntityList;
        }



        public void CopyTo(T[] array, int arrayIndex)
        {
            for (int i = 0; i < _entityIds.Count; i++)
            {
                array[arrayIndex + i] = this[i];
            }
        }

        public EntityList<TResult> Cast<TResult>() where TResult : Entity
        {
            var castedEntityList = new EntityList<TResult>();

            foreach (int id in _entityIds)
            {
                Entity entity = EntityGet<Entity>(id);
                if (entity is TResult result)
                {
                    castedEntityList.Add(result);
                }
            }

            return castedEntityList;
        }


        public EntityList<T> GetRange(int index, int count)
        {
            var rangeEntityList = new EntityList<T>();

            int limit = Math.Min(index + count, _entityIds.Count);
            for (int i = index; i < limit; i++)
            {
                rangeEntityList.Add(EntityGet<T>(_entityIds[i]));
            }

            return rangeEntityList;
        }


        public EntityList<U> ConvertAll<U>(Func<T, U> converter) where U : Entity
        {
            var convertedEntityList = new EntityList<U>();
            foreach (var id in _entityIds)
            {
                var entity = EntityGet<T>(id);
                var convertedEntity = converter(entity);
                convertedEntityList.Add(convertedEntity);
            }
            return convertedEntityList;
        }

        // ordering
        // OrderBy before it made
        [NonSerialized] Comparison<T> _ordering;

        List<T> Resolved()
        {
            var entities = new List<T>(_entityIds.Count);
            foreach (int id in _entityIds) entities.Add(EntityGet<T>(id));
            return entities;
        }

        static void StableSort(List<T> items, Comparison<T> cmp)
        {
            var tagged = new List<(T item, int i)>(items.Count);
            for (int i = 0; i < items.Count; i++) tagged.Add((items[i], i));
            tagged.Sort((x, y) => { int c = cmp(x.item, y.item); return c != 0 ? c : x.i.CompareTo(y.i); });
            for (int i = 0; i < items.Count; i++) items[i] = tagged[i].item;
        }

        static int Compare<TKey>(TKey a, TKey b) where TKey : IComparable<TKey> =>
            a == null ? (b == null ? 0 : -1) : b == null ? 1 : a.CompareTo(b);

        EntityList<T> Ordered(Comparison<T> cmp)
        {
            var entities = Resolved();
            StableSort(entities, cmp);
            var ordered = new EntityList<T>();
            ordered.AddRange(entities);
            ordered._ordering = cmp;
            return ordered;
        }

        public EntityList<T> OrderBy<TKey>(Func<T, TKey> keySelector) where TKey : IComparable<TKey> =>
            Ordered((a, b) => Compare(keySelector(a), keySelector(b)));

        public EntityList<T> OrderByDescending<TKey>(Func<T, TKey> keySelector) where TKey : IComparable<TKey> =>
            Ordered((a, b) => Compare(keySelector(b), keySelector(a)));



        public static int DanglingSkipped;

        public IEnumerator<T> GetEnumerator()
        {
            foreach (var id in _entityIds)
            {
                if (!TryEntityGet(id, out T e))
                {
                    DanglingSkipped++;
                    continue;
                }
                yield return e;
            }
        }

        static void NoteDangling(int id)
        {
            DanglingSkipped++;
            var caller = new System.Diagnostics.StackTrace(2, false).GetFrame(0)?.GetMethod();
            WorldWatch.Note($"EntityList<{typeof(T).Name}> skipped dangling id {id} (in {caller?.DeclaringType?.Name}.{caller?.Name})");
        }

        static bool TryEntityGet(int entityId, out T entity)
        {
            entity = null;
            if (Game1.GameWorld != null && Game1.GameWorld.EntityLedger.TryGetValue(entityId, out var e1))
            {
                entity = e1 as T;
                return entity != null;
            }
            if (Game1.TemporaryEntityLedger.TryGetValue(entityId, out var e2))
            {
                entity = e2 as T;
                return entity != null;
            }
            if (entityId < 0 && Entity.Transients.TryGetValue(entityId, out var e3))
            {
                entity = e3 as T;
                return entity != null;
            }
            return false;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public int IndexOf(T item)
        {
            return _entityIds.IndexOf(item.ID);
        }

        public void Insert(int index, T item)
        {
            _entityIds.Insert(index, item.ID); _version++;
        }

        public bool Remove(T item)
        {
            bool removed = _entityIds.Remove(item.ID);
            if (removed)
            {
                _version++;
            }
            return removed;
        }

        public void RemoveAt(int index)
        {
            _entityIds.RemoveAt(index); _version++;
        }

        public void AddRange(IEnumerable<T> items)
        {
            if (items == null)
            {
                throw new ArgumentNullException(nameof(items), "Items collection cannot be null.");
            }

            foreach (var item in items)
            {
                if (item == null)
                {
                    throw new ArgumentException("Cannot add null item to the entity list.");
                }
                _entityIds.Add(item.ID); _version++;
            }
        }

        public void RemoveAll(Predicate<T> match)
        {
            for (int i = _entityIds.Count - 1; i >= 0; i--)
            {
                int id = _entityIds[i];
                T entity = EntityGet<T>(id);
                if (match(entity))
                {
                    _entityIds.RemoveAt(i); _version++;
                }
            }
        }

        public void Sort(Comparison<T> comparison)
        {
            var entities = new List<T>(_entityIds.Count);
            foreach (int id in _entityIds)
            {
                entities.Add(EntityGet<T>(id));
            }

            StableSort(entities, comparison);

            _entityIds.Clear(); _version++;
            foreach (T entity in entities)
            {
                _entityIds.Add(entity.ID);
            }
        }



        public void ForEach(Action<T> action)
        {
            foreach (var item in this)
            {
                action(item);
            }
        }

        public static EntityList<T> FromDictionary<TKey>(Dictionary<TKey, IEnumerable<T>> dictionary)
        {
            var entityList = new EntityList<T>();
            foreach (var kvp in dictionary)
            {
                entityList.AddRange(kvp.Value);
            }
            return entityList;
        }

        public Dictionary<string, EntityList<T>> ToDictionary<TKey>(Func<T, TKey> keySelector)
        {
            return this.GroupBy(keySelector)
                       .ToDictionary(g => g.Key.ToString(), g => new EntityList<T>(g));
        }

        public List<T> ToList()
        {
            var list = new List<T>(_entityIds.Count);
            foreach (int id in _entityIds)
            {
                if (TryEntityGet(id, out T e))
                {
                    list.Add(e);
                }
                else
                {
                    DanglingSkipped++;
                }
            }
            return list;
        }



        public void RemoveRange(int index, int count)
        {
            if (index < 0 || count < 0 || index + count > _entityIds.Count)
            {
                throw new ArgumentOutOfRangeException();
            }

            _entityIds.RemoveRange(index, count); _version++;
        }

        private TE EntityGet<TE>(int entityId) where TE : Entity
        {
            if (Game1.GameWorld != null && Game1.GameWorld.EntityLedger.TryGetValue(entityId, out var entity))
            {
                return (TE)entity;
            }

            if (Game1.TemporaryEntityLedger.TryGetValue(entityId, out entity))
            {
                return (TE)entity;
            }

            // screen helpers
            if (entityId < 0 && Entity.Transients.TryGetValue(entityId, out var transient))
            {
                return (TE)transient;
            }
            throw new KeyNotFoundException("Entity ID not found in either EntityLedger or TemporaryEntityLedger.");
        }


        public void UnionWith(EntityList<T> other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other), "The other EntityList cannot be null.");
            }

            foreach (var id in other._entityIds)
            {
                if (!_entityIds.Contains(id))
                {
                    _entityIds.Add(id); _version++;
                }
            }
        }


        public EntityList<T> ThenBy<TKey>(Func<T, TKey> keySelector) where TKey : IComparable<TKey>
        {
            var first = _ordering;
            Comparison<T> then = (a, b) => Compare(keySelector(a), keySelector(b));
            return Ordered(first == null ? then : (a, b) => { int c = first(a, b); return c != 0 ? c : then(a, b); });
        }

        public EntityList<T> ThenByDescending<TKey>(Func<T, TKey> keySelector) where TKey : IComparable<TKey>
        {
            var first = _ordering;
            Comparison<T> then = (a, b) => Compare(keySelector(b), keySelector(a));
            return Ordered(first == null ? then : (a, b) => { int c = first(a, b); return c != 0 ? c : then(a, b); });
        }


        public EntityList<T> Union(IEnumerable<T> other)
        {
            var unionEntityList = new EntityList<T>(this);

            var existingIds = new HashSet<int>(_entityIds);

            foreach (var item in other)
            {
                if (item != null && existingIds.Add(item.ID))
                {
                    unionEntityList._entityIds.Add(item.ID);
                }
            }

            return unionEntityList;
        }

        public EntityList<T> Except(EntityList<T> other)
        {
            var resultEntityList = new EntityList<T>(); // Preallocate capacity

            var otherIds = new HashSet<int>(other._entityIds);

            foreach (var id in _entityIds)
            {
                if (!otherIds.Contains(id) && TryEntityGet(id, out T e))
                {
                    resultEntityList.Add(e);
                }
            }

            return resultEntityList;
        }


        public EntityList<T> Reverse()
        {
            var reversedEntityList = new EntityList<T>();
            for (int i = _entityIds.Count - 1; i >= 0; i--)
            {
                reversedEntityList.Add(EntityGet<T>(_entityIds[i]));
            }
            return reversedEntityList;
        }


        public void RemoveWhere(Predicate<T> match)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match), "Predicate cannot be null.");
            }

            // Single linear pass
            _entityIds.RemoveAll(id => match(EntityGet<T>(id))); _version++;
        }

        public EntityList<T> Where(Func<T, bool> predicate)
        {
            var filteredEntityList = new EntityList<T>();
            foreach (var id in _entityIds)
            {
                // a deleted entity still listed
                if (!TryEntityGet(id, out T entity))
                {
                    DanglingSkipped++;
                    continue;
                }
                if (predicate(entity))
                {
                    filteredEntityList.Add(entity);
                }
            }
            return filteredEntityList;
        }

        public bool Exists(Predicate<T> match)
        {
            if (match == null)
            {
                throw new ArgumentNullException(nameof(match), "Predicate cannot be null.");
            }

            foreach (var id in _entityIds)
            {
                if (TryEntityGet(id, out T e) && match(e))
                {
                    return true;
                }
            }

            return false;
        }


    }

    [Serializable]
    public class EntityArray<T> : IList<T> where T : Entity
    {
        public int[] _entityIds;

        [NonSerialized]
        private Type _entityType = typeof(T);

        // Property to store the EntityType as a string for serialization
        public string EntityTypeString
        {
            get => _entityType.AssemblyQualifiedName;
            set => _entityType = Type.GetType(value);
        }

        public Type EntityType
        {
            get => _entityType;
            set => _entityType = value;
        }

        public int Count => _entityIds.Length;

        public bool IsReadOnly => false;

        public EntityArray(int length)
        {
            _entityIds = new int[length];
        }

        public EntityArray(IEnumerable<T> items)
        {
            _entityIds = items.Select(item => item.ID).ToArray();
        }

        public T this[int index]
        {
            get
            {
                if (index < 0 || index >= _entityIds.Length)
                {
                    throw new IndexOutOfRangeException($"Index {index} is out of range for entity IDs array.");
                }

                int entityId = _entityIds[index];
                return EntityGet<T>(entityId);
            }
            set
            {
                if (index < 0 || index >= _entityIds.Length)
                {
                    throw new IndexOutOfRangeException($"Index {index} is out of range for entity IDs array.");
                }

                _entityIds[index] = value.ID;
            }
        }

        public void Add(T item)
        {
            throw new NotSupportedException("Cannot add items to a fixed-length array.");
        }

        public void Clear()
        {
            _entityIds = new int[0];
        }

        public bool Contains(T item)
        {
            return _entityIds.Contains(item.ID);
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            for (int i = 0; i < _entityIds.Length; i++)
            {
                array[arrayIndex + i] = this[i];
            }
        }

        public IEnumerator<T> GetEnumerator()
        {
            foreach (var id in _entityIds)
            {
                yield return EntityGet<T>(id);
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public int IndexOf(T item)
        {
            return Array.IndexOf(_entityIds, item.ID);
        }

        public void Insert(int index, T item)
        {
            throw new NotSupportedException("Cannot insert items into a fixed-length array.");
        }

        public bool Remove(T item)
        {
            throw new NotSupportedException("Cannot remove items from a fixed-length array.");
        }

        public void RemoveAt(int index)
        {
            throw new NotSupportedException("Cannot remove items from a fixed-length array.");
        }

        private TE EntityGet<TE>(int entityId) where TE : Entity
        {
            if (Game1.GameWorld != null && Game1.GameWorld.EntityLedger != null && Game1.GameWorld.EntityLedger.ContainsKey(entityId))
            {
                return (TE)Game1.GameWorld.EntityLedger[entityId];
            }
            if (Game1.TemporaryEntityLedger.ContainsKey(entityId))
            {
                return (TE)Game1.TemporaryEntityLedger[entityId];
            }
            // screen helpers
            if (entityId < 0 && Entity.Transients.TryGetValue(entityId, out var transient))
            {
                return (TE)transient;
            }
            throw new KeyNotFoundException("Entity ID not found in either AllEntities or TemporaryEntities.");
        }
    }

    [Serializable]
    public class EntityHashSet<T> : ICollection<T> where T : Entity
    {
        public HashSet<int> _entityIds = new HashSet<int>();

        [NonSerialized]
        private Type _entityType = typeof(T);

        // This will be serialized and used to restore the Type
        private string _entityTypeString;

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            if (!string.IsNullOrEmpty(_entityTypeString))
            {
                var resolved = Type.GetType(_entityTypeString);
                if (resolved != null)
                {
                    _entityType = resolved;
                }
            }
        }

        // Expose the type string via a property (optional, for external use)
        public string EntityTypeString
        {
            get => _entityTypeString;
            set
            {
                _entityTypeString = value;
                _entityType = Type.GetType(value);
            }
        }

        public Type EntityType
        {
            get => _entityType;
            set
            {
                _entityType = value;
                _entityTypeString = value?.AssemblyQualifiedName;
            }
        }

        // Ensure the constructor initializes the type string correctly
        public EntityHashSet()
        {
            _entityType = typeof(T);
            _entityTypeString = _entityType.AssemblyQualifiedName;
        }

        public EntityHashSet(IEnumerable<T> items) : this()
        {
            _entityIds = new HashSet<int>(items.Select(item => item.ID));
        }

        public int Count => _entityIds.Count;

        public bool IsReadOnly => false;

        [NonSerialized] private int _cleanCount = -1;
        void Compact()
        {
            if (_entityIds.Count == _cleanCount)
            {
                return;
            }
            if (_entityIds.Count == 0)
            {
                _entityIds.Clear(); // emptied by removals: Clear forgets the holes too
            }
            else
            {
                _entityIds = new HashSet<int>(_entityIds.ToArray());
            }
        }

        public void Add(T item)
        {
            Compact();
            _entityIds.Add(item.ID);
            _cleanCount = _entityIds.Count;
        }

        public void Clear()
        {
            _entityIds.Clear();
        }

        public bool Contains(T item)
        {
            return _entityIds.Contains(item.ID);
        }

        public void CopyTo(T[] array, int arrayIndex)
        {
            foreach (var id in _entityIds)
            {
                array[arrayIndex++] = TryEntityGet(id, out var e) ? e : null;
            }
        }

        public bool Remove(T item)
        {
            return _entityIds.Remove(item.ID);
        }

        public IEnumerator<T> GetEnumerator()
        {
            foreach (var id in _entityIds)
            {
                if (!TryEntityGet(id, out T e))
                {
                    EntityList<T>.DanglingSkipped++;
                    continue;
                }
                yield return e;
            }
        }

        public int RemoveMissing()
        {
            if (Game1.GameWorld == null)
            {
                return 0;
            }
            int removed = _entityIds.RemoveWhere(id => !Game1.GameWorld.EntityLedger.ContainsKey(id) && !Game1.TemporaryEntityLedger.ContainsKey(id)
                                                       && !(id < 0 && Entity.Transients.ContainsKey(id)));
            return removed;
        }

        static bool TryEntityGet(int entityId, out T entity)
        {
            entity = null;
            Entity e;
            if (Game1.GameWorld != null && Game1.GameWorld.EntityLedger.TryGetValue(entityId, out e))
            {
                entity = e as T;
                return entity != null;
            }
            if (Game1.TemporaryEntityLedger.TryGetValue(entityId, out e))
            {
                entity = e as T;
                return entity != null;
            }
            if (entityId < 0 && Entity.Transients.TryGetValue(entityId, out var t))
            {
                entity = t as T;
                return entity != null;
            }
            return false;
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        public EntityHashSet<T> Distinct()
        {
            return new EntityHashSet<T>(this);
        }

        public EntityHashSet<T> Union(IEnumerable<T> other)
        {
            var unionSet = new EntityHashSet<T>(this);
            foreach (var item in other)
            {
                unionSet.Add(item);
            }
            return unionSet;
        }

        public EntityHashSet<TResult> Select<TResult>(Func<T, TResult> selector) where TResult : Entity
        {
            var selectedSet = new EntityHashSet<TResult>();
            foreach (var id in _entityIds)
            {
                if (!TryEntityGet(id, out var entity))
                {
                    continue;
                }
                selectedSet.Add(selector(entity));
            }
            return selectedSet;
        }

        public EntityHashSet<TResult> SelectMany<TResult>(Func<T, IEnumerable<TResult>> selector) where TResult : Entity
        {
            var selectedSet = new EntityHashSet<TResult>();
            foreach (var id in _entityIds)
            {
                if (!TryEntityGet(id, out var entity))
                {
                    continue;
                }
                foreach (var result in selector(entity))
                {
                    selectedSet.Add(result);
                }
            }
            return selectedSet;
        }

        public void ForEach(Action<T> action)
        {
            foreach (var item in this)
            {
                action(item);
            }
        }

        public EntityHashSet<T> Where(Func<T, bool> predicate)
        {
            var filteredSet = new EntityHashSet<T>();
            foreach (var id in _entityIds)
            {
                if (!TryEntityGet(id, out var entity))
                {
                    continue;
                }
                if (predicate(entity))
                {
                    filteredSet.Add(entity);
                }
            }
            return filteredSet;
        }

        public T GetRandomItem()
        {
            if (_entityIds.Count == 0)
            {
                throw new InvalidOperationException("Cannot select a random item from an empty EntityHashSet.");
            }

            int randomIndex = Game1.GameWorld.rnd.Next(_entityIds.Count);
            int currentIndex = 0;

            foreach (int id in _entityIds)
            {
                if (currentIndex == randomIndex)
                {
                    return EntityGet(id);
                }
                currentIndex++;
            }

            throw new InvalidOperationException("Random index out of bounds.");
        }

        public void AddRange(IEnumerable<T> items)
        {
            foreach (var item in items)
            {
                Add(item); // Reuse the existing Add method
            }
        }

        public void RemoveAll(Func<T, bool> predicate)
        {
            var itemsToRemove = _entityIds.Where(id => TryEntityGet(id, out var e) && predicate(e)).ToList();
            foreach (var id in itemsToRemove)
            {
                _entityIds.Remove(id);
            }
        }

        private T EntityGet(int entityId)
        {
            if (Game1.GameWorld != null && Game1.GameWorld.EntityLedger.TryGetValue(entityId, out var entity))
            {
                return (T)entity;
            }

            if (Game1.TemporaryEntityLedger.TryGetValue(entityId, out entity))
            {
                return (T)entity;
            }

            // screen helpers
            if (entityId < 0 && Entity.Transients.TryGetValue(entityId, out var transient))
            {
                return (T)transient;
            }
            throw new KeyNotFoundException("Entity ID not found");
        }

        public void UnionWith(IEnumerable<T> other)
        {
            Compact();
            foreach (var item in other)
            {
                _entityIds.Add(item.ID);
            }
            _cleanCount = _entityIds.Count;
        }

        public void RemoveWhere(Predicate<T> match)
        {
            var itemsToRemove = _entityIds.Where(id => TryEntityGet(id, out var e) && match(e)).ToList();
            foreach (var id in itemsToRemove)
            {
                _entityIds.Remove(id);
            }
        }

        // ToEntityList method to convert the EntityHashSet to EntityList
        public EntityList<T> ToEntityList()
        {
            var entityList = new EntityList<T>();
            foreach (var id in _entityIds)
            {
                if (TryEntityGet(id, out var e))
                {
                    entityList.Add(e);
                }
            }
            return entityList;
        }
    }

}


public static class HashSetExtensions
{
    public static T GetRandomItem<T>(this HashSet<T> set)
    {
        if (set == null || set.Count == 0)
        {
            throw new InvalidOperationException("Cannot select a random item from an empty or null HashSet.");
        }

        int index = Game1.GameWorld.rnd.Next(set.Count);
        return set.ElementAt(index);
    }
}
