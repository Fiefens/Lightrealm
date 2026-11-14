using Lightrealm;
using System;
using System.Collections.Generic;
using System.Linq;

public static class HashSetExtensions
{
    public static T GetRandomItem<T>(this HashSet<T> set)
    {
        if (set == null || set.Count == 0)
            throw new InvalidOperationException("Cannot select a random item from an empty or null HashSet.");

        int index = Game1.GameWorld.rnd.Next(set.Count);
        return set.ElementAt(index);
    }
}
