using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;

namespace Lightrealm.Realms
{
    public static class CharacterTransplant
    {
        public sealed class Result
        {
            // Source architect → its copy in the destination world
            public Dictionary<Architect, Architect> Characters = new();
            public int EntitiesCopied;
        }

        public static Result Move(World from, World to, IList<Architect> characters)
        {
            var job = new Job(from, to, characters);
            return job.Run();
        }

        sealed class Job
        {
            readonly World _from, _to;
            readonly IList<Architect> _roots;
            readonly HashSet<Entity> _owned = new(ReferenceEqualityComparer.Instance);
            readonly Dictionary<object, object> _memo = new(ReferenceEqualityComparer.Instance);
            readonly Dictionary<string, Race> _races = new();
            readonly Dictionary<string, Material> _materials = new();
            readonly Dictionary<string, Entity> _tokens = new();

            public Job(World from, World to, IList<Architect> roots)
            {
                _from = from; _to = to; _roots = roots;
                foreach (var r in to.Races)
                {
                    if (r != null && r.Name != null)
                    {
                        _races.TryAdd(r.Name, r);
                    }
                }
                foreach (var e in to.EntityLedger.OrderBy(k => k.Key).Select(k => k.Value))
                {
                    if (e is Material m && m.Name != null)
                    {
                        _materials.TryAdd(m.Name, m);
                    }
                    else if (e != null && e.GetType() == typeof(Entity) && e.Metadata != null)
                    {
                        _tokens.TryAdd(e.Metadata, e);
                    }
                }
            }

            public Result Run()
            {
                // 1. find everything the characters own
                FindPossessions();
                foreach (var a in _roots) Discover(a, new HashSet<object>(ReferenceEqualityComparer.Instance));

                // 2. new IDs, in source-ID order (deterministic)
                var ordered = _owned.OrderBy(e => e.ID).ToList();
                foreach (var src in ordered)
                {
                    var copy = (Entity)FormatterServices.GetUninitializedObject(src.GetType());
                    copy.ID = _to.NextUniqueID++;
                    _to.EntityLedger.Add(copy.ID, copy);
                    _memo[src] = copy;
                }

                // 3. copy fields
                foreach (var src in ordered)
                {
                    var copy = (Entity)_memo[src];
                    int newId = copy.ID;
                    CopyFields(src, copy);
                    copy.ID = newId;
                    // names list the ID as a way to refer to it
                    if (copy._referredToNames != null)
                    {
                        string oldId = src.ID.ToString(), newIdText = newId.ToString();
                        for (int i = 0; i < copy._referredToNames.Count; i++)
                            if (copy._referredToNames[i] == oldId)
                            {
                                copy._referredToNames[i] = newIdText;
                            }
                    }
                }

                var result = new Result { EntitiesCopied = ordered.Count };
                foreach (var a in _roots) result.Characters[a] = (Architect)_memo[a];
                return result;
            }

            // ownership

            static readonly string[] PossessionFields =
                { "Inventory", Loc.En("character_transplant.clothing"), "BodyParts", "MainHeldObject", "OffHeldObject", "Sparks", "MainInteractionAppendage", "OffInteractionAppendage" };

            readonly HashSet<Object> _possessions = new(ReferenceEqualityComparer.Instance);

            void FindPossessions()
            {
                var queue = new Queue<object>();
                foreach (var a in _roots)
                    foreach (var name in PossessionFields)
                    {
                        var v = FieldOrProperty(a, name);
                        if (v != null)
                        {
                            queue.Enqueue(v);
                        }
                    }
                var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
                while (queue.Count > 0)
                {
                    var node = queue.Dequeue();
                    if (node == null || node is string || node.GetType().IsPrimitive || node.GetType().IsEnum || !seen.Add(node))
                    {
                        continue;
                    }
                    if (node is Entity e)
                    {
                        if (e is not Object o || o is Door || !_possessions.Add(o))
                        {
                            continue;
                        }
                    }
                    foreach (var child in Children(node))
                        if (child is Object || !(child is Entity))
                        {
                            queue.Enqueue(child);
                        }
                }
            }

            static object FieldOrProperty(object o, string name)
            {
                var t = o.GetType();
                var p = t.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null && p.GetIndexParameters().Length == 0)
                {
                    return p.GetValue(o);
                }
                return t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(o);
            }

            // Is this entity part of what a character owns (copied with them)?
            bool Owns(Entity e) => e switch
            {
                null => false,
                Architect a => _roots.Contains(a),
                Object o => _possessions.Contains(o),
                Composition => true,                     // books, songs and lore the character carries or knows
                Material m => !_materials.ContainsKey(m.Name ?? ""),   // only materials the next realm doesn't have
                _ => false,
            };

            void Discover(object node, HashSet<object> seen)
            {
                if (node == null || node is string || node.GetType().IsPrimitive || node.GetType().IsEnum)
                {
                    return;
                }
                if (!node.GetType().IsValueType && !seen.Add(node))
                {
                    return;
                }

                if (node is Entity e)
                {
                    if (!_owned.Contains(e))
                    {
                        if (!Owns(e))
                        {
                            return;
                        }
                        _owned.Add(e);
                    }
                }

                foreach (var child in Children(node)) Discover(child, seen);
            }

            IEnumerable<object> Children(object node)
            {
                var t = node.GetType();
                if (IsIdContainer(t))
                {
                    foreach (int id in Ids(node))
                        if (_from.EntityLedger.TryGetValue(id, out var ent) && ent != null)
                        {
                            yield return ent;
                        }
                    yield break;
                }
                if (node is Array arr)
                {
                    foreach (var x in arr)
                    {
                        if (x != null)
                        {
                            yield return x;
                        }
                    }
                    yield break;
                }
                if (node is IDictionary dict)
                {
                    foreach (DictionaryEntry kv in dict)
                    {
                        yield return kv.Key;
                        if (kv.Value != null)
                        {
                            yield return kv.Value;
                        }
                    }
                    yield break;
                }
                if (node is IEnumerable en && IsCollection(t))
                {
                    foreach (var x in en)
                    {
                        if (x != null)
                        {
                            yield return x;
                        }
                    }
                    yield break;
                }
                foreach (var fi in Fields(t))
                {
                    object v;
                    try { v = fi.GetValue(node); } catch { continue; }
                    if (v != null)
                    {
                        yield return v;
                    }
                }
            }

            // copying

            void CopyFields(object src, object dst)
            {
                foreach (var fi in Fields(src.GetType()))
                {
                    object v;
                    try { v = fi.GetValue(src); } catch { continue; }
                    fi.SetValue(dst, Map(v, fi.FieldType));
                }
            }

            object Map(object v, Type declared)
            {
                if (v == null)
                {
                    return null;
                }
                var t = v.GetType();
                if (t.IsPrimitive || t.IsEnum || v is string || v is decimal || v is DateTime || v is TimeSpan || v is Guid)
                {
                    return v;
                }
                if (typeof(Delegate).IsAssignableFrom(t))
                {
                    return null;
                }

                if (v is Entity e)
                {
                    return MapEntity(e);
                }

                if (t.IsValueType)
                {
                    // structs (tuples like (string, Material), vectors, colours): copy, remapping fields
                    object boxed = v;
                    foreach (var fi in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        var fv = fi.GetValue(boxed);
                        if (fv == null || fi.FieldType.IsPrimitive || fi.FieldType.IsEnum || fv is string)
                        {
                            continue;
                        }
                        fi.SetValue(boxed, Map(fv, fi.FieldType));
                    }
                    return boxed;
                }

                if (_memo.TryGetValue(v, out var done))
                {
                    return done;
                }

                if (IsIdContainer(t))
                {
                    return MapIdContainer(v, t);
                }

                if (v is Array arr)
                {
                    var copy = Array.CreateInstance(t.GetElementType()!, arr.Length);
                    _memo[v] = copy;
                    for (int i = 0; i < arr.Length; i++) copy.SetValue(Map(arr.GetValue(i), t.GetElementType()), i);
                    return copy;
                }

                if (t.IsGenericType && IsCollection(t))
                {
                    var def = t.GetGenericTypeDefinition();
                    var args = t.GetGenericArguments();
                    if (def == typeof(List<>) || def == typeof(HashSet<>) || def == typeof(Queue<>) || def == typeof(LinkedList<>))
                    {
                        var copy = Activator.CreateInstance(t)!;
                        _memo[v] = copy;
                        var add = t.GetMethod(def == typeof(Queue<>) ? Loc.En("character_transplant.enqueue") : def == typeof(LinkedList<>) ? "AddLast" : "Add", new[] { args[0] })!;
                        bool entityElems = typeof(Entity).IsAssignableFrom(args[0]);
                        foreach (var x in (IEnumerable)v)
                        {
                            var m = Map(x, args[0]);
                            if (m == null && entityElems)
                            {
                                continue; // dropped reference
                            }
                            add.Invoke(copy, new[] { m });
                        }
                        return copy;
                    }
                    if (def == typeof(Dictionary<,>) || def == typeof(SortedDictionary<,>))
                    {
                        var copy = (IDictionary)Activator.CreateInstance(t)!;
                        _memo[v] = copy;
                        foreach (DictionaryEntry kv in (IDictionary)v)
                        {
                            var k = Map(kv.Key, args[0]);
                            if (k == null)
                            {
                                continue;
                            }
                            var val = Map(kv.Value, args[1]);
                            if (val == null && kv.Value is Entity)
                            {
                                continue;
                            }
                            copy[k] = val;
                        }
                        return copy;
                    }
                }

                // any other class: copy its fields the way the save loader would
                var obj = FormatterServices.GetUninitializedObject(t);
                _memo[v] = obj;
                CopyFields(v, obj);
                return obj;
            }

            Entity MapEntity(Entity e)
            {
                if (_memo.TryGetValue(e, out var copy))
                {
                    return (Entity)copy;
                }
                switch (e)
                {
                    case Race r: return r.Name != null && _races.TryGetValue(r.Name, out var rr) ? rr : null;
                    case Material m: return m.Name != null && _materials.TryGetValue(m.Name, out var mm) ? mm : null;
                }
                if (e.GetType() == typeof(Entity) && e.Metadata != null && _tokens.TryGetValue(e.Metadata, out var tok))
                {
                    return tok;
                }
                return null;   // belongs to the realm being left
            }

            object MapIdContainer(object v, Type t)
            {
                var elem = t.GetGenericArguments()[0];
                var mapped = new List<int>();
                foreach (int id in Ids(v))
                {
                    if (!_from.EntityLedger.TryGetValue(id, out var ent) || ent == null)
                    {
                        continue;
                    }
                    var m = MapEntity(ent);
                    if (m != null)
                    {
                        mapped.Add(m.ID);
                    }
                    else if (t.GetGenericTypeDefinition() == typeof(EntityArray<>))
                    {
                        mapped.Add(0); // keep slot positions
                    }
                }
                var def = t.GetGenericTypeDefinition();
                object copy;
                if (def == typeof(EntityArray<>))
                {
                    copy = Activator.CreateInstance(t, mapped.Count)!;
                    var arr = (int[])t.GetField("_entityIds")!.GetValue(copy)!;
                    for (int i = 0; i < mapped.Count; i++) arr[i] = mapped[i];
                }
                else
                {
                    copy = Activator.CreateInstance(t)!;
                    var f = t.GetField("_entityIds")!;
                    if (def == typeof(EntityHashSet<>))
                    {
                        f.SetValue(copy, new HashSet<int>(mapped));
                    }
                    else
                    {
                        f.SetValue(copy, mapped);
                    }
                }
                _memo[v] = copy;
                return copy;
            }
        }

        // reflection helpers

        static readonly Dictionary<Type, FieldInfo[]> _fieldCache = new();

        static FieldInfo[] Fields(Type t)
        {
            lock (_fieldCache)
            {
                if (_fieldCache.TryGetValue(t, out var f))
                {
                    return f;
                }
                var list = new List<FieldInfo>();
                for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                    foreach (var fi in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (!fi.IsNotSerialized && !typeof(Delegate).IsAssignableFrom(fi.FieldType))
                        {
                            list.Add(fi);
                        }
                f = list.OrderBy(x => x.DeclaringType!.FullName, StringComparer.Ordinal).ThenBy(x => x.Name, StringComparer.Ordinal).ToArray();
                _fieldCache[t] = f;
                return f;
            }
        }

        static bool IsIdContainer(Type t) => t.IsGenericType &&
            (t.GetGenericTypeDefinition() == typeof(EntityList<>) || t.GetGenericTypeDefinition() == typeof(EntityHashSet<>) || t.GetGenericTypeDefinition() == typeof(EntityArray<>));

        static IEnumerable<int> Ids(object container) =>
            (container.GetType().GetField("_entityIds")?.GetValue(container) as IEnumerable<int>) ?? Enumerable.Empty<int>();

        static bool IsCollection(Type t)
        {
            if (!t.IsGenericType)
            {
                return false;
            }
            var d = t.GetGenericTypeDefinition();
            return d == typeof(List<>) || d == typeof(HashSet<>) || d == typeof(Queue<>) || d == typeof(LinkedList<>) || d == typeof(Dictionary<,>) || d == typeof(SortedDictionary<,>);
        }
    }
}
