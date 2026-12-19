using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Lightrealm
{
    public static class StaleRefs
    {
        static readonly Dictionary<Type, FieldInfo[]> SetFields = new Dictionary<Type, FieldInfo[]>();

        static FieldInfo[] FieldsOf(Type t)
        {
            if (SetFields.TryGetValue(t, out var f))
            {
                return f;
            }
            var list = new List<FieldInfo>();
            for (var cur = t; cur != null && cur != typeof(object); cur = cur.BaseType)
                foreach (var fi in cur.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (fi.FieldType.IsGenericType && fi.FieldType.GetGenericTypeDefinition() == typeof(EntityHashSet<>))
                    {
                        list.Add(fi);
                    }
            f = list.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
            SetFields[t] = f;
            return f;
        }

        // Drops missing ids from every EntityHashSet field of
        public static int Scrub(Entity e)
        {
            if (e == null || Game1.GameWorld == null)
            {
                return 0;
            }
            int removed = 0;
            foreach (var fi in FieldsOf(e.GetType()))
            {
                var set = fi.GetValue(e);
                if (set == null)
                {
                    continue;
                }
                var m = fi.FieldType.GetMethod("RemoveMissing");
                removed += (int)m.Invoke(set, null);
            }
            return removed;
        }

        public static int ScrubSurvivors(IEnumerable<Architect> loaded)
        {
            int removed = 0;
            var party = Game1.GameWorld?.GamePlayerAssociation?.ActiveParty?.Architects;
            var seen = new HashSet<int>();
            foreach (var a in (party ?? Enumerable.Empty<Architect>()).Concat(loaded ?? Enumerable.Empty<Architect>()))
            {
                if (a == null || !seen.Add(a.ID))
                {
                    continue;
                }
                if (!Game1.GameWorld.EntityLedger.ContainsKey(a.ID))
                {
                    continue; // deleted itself
                }
                removed += Scrub(a);
            }
            return removed;
        }
    }
}
