using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Lightrealm.Realms
{
    public enum RealmList { Official, Published, Unrated, Mine }

    public sealed class RealmEntry
    {
        public RealmList List;
        public string Path = "";
        public string Id = "", Name = "", Description = "", Difficulty = "", GameVersion = "";
        public int Version, Level;
        public List<string> Tags = new();
        public string ContentHash = "";
        public string Problem;

        public bool Playable => Problem == null && GameVersion == Game1.Version;
        public RealmBlueprint Load() => RealmPackage.Load(Path);
    }

    public static class RealmLibrary
    {
        public static string OfficialFolder => System.IO.Path.Combine(AppContext.BaseDirectory, "Content", "realms");
        public static string DataFolder => System.IO.Path.Combine(Game1.DocumentsFolderPath, ".LightrealmData", "realms");
        public static string Folder(RealmList list) => list switch
        {
            RealmList.Official => OfficialFolder,
            RealmList.Mine => System.IO.Path.Combine(DataFolder, "mine"),
            RealmList.Published => System.IO.Path.Combine(DataFolder, "cache", "published"),
            _ => System.IO.Path.Combine(DataFolder, "cache", "unrated"),
        };

        static readonly Dictionary<string, (DateTime when, RealmEntry entry)> _cache = new();

        static readonly object _lock = new();

        public static List<RealmEntry> List(RealmList list) { lock (_lock) return ListUnlocked(list); }

        static List<RealmEntry> ListUnlocked(RealmList list)
        {
            var found = new List<RealmEntry>();
            // Official: shipped with the game, plus the ones downloaded from the server
            var dirs = list == RealmList.Official ? new[] { Folder(list), System.IO.Path.Combine(DataFolder, "cache", "official") } : new[] { Folder(list) };
            foreach (var dir in dirs.Where(Directory.Exists))
                foreach (var path in Directory.GetFiles(dir, "*.json").OrderBy(p => p, StringComparer.Ordinal))
                    found.Add(Read(path, list));
            // newest playable version of each ID
            return found.GroupBy(e => e.Id)
                        .Select(g => g.OrderByDescending(e => e.Playable).ThenByDescending(e => e.Version).First())
                        .OrderBy(e => e.Level).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static RealmEntry Find(string id) =>
            Enum.GetValues<RealmList>().SelectMany(List).Where(e => e.Id == id && e.Playable).OrderByDescending(e => e.Version).FirstOrDefault();

        static RealmEntry Read(string path, RealmList list)
        {
            var when = File.GetLastWriteTimeUtc(path);
            if (_cache.TryGetValue(path, out var c) && c.when == when)
            {
                return c.entry;
            }
            var e = new RealmEntry { List = list, Path = path, Id = System.IO.Path.GetFileNameWithoutExtension(path), Name = System.IO.Path.GetFileName(path) };
            try
            {
                var bp = RealmPackage.Load(path);
                e.Id = bp.Id; e.Name = bp.Name; e.Description = bp.Description; e.Difficulty = bp.Difficulty;
                e.GameVersion = bp.GameVersion; e.Version = bp.Version; e.Level = bp.Level; e.Tags = bp.Tags ?? new();
                e.ContentHash = RealmPackage.ContentHash(bp);
                var rep = RealmValidator.Validate(bp);
                if (!rep.Ok)
                {
                    e.Problem = (Loc.En("realm_library.has_errors") + " ") + rep.Errors.First().Message;
                }
            }
            catch (Exception ex) { e.Problem = ex.Message; }
            _cache[path] = (when, e);
            return e;
        }

        // Search: text in name/description/tags, and a level range
        public static IEnumerable<RealmEntry> Search(IEnumerable<RealmEntry> entries, string text, int minLevel = 0, int maxLevel = int.MaxValue) =>
            entries.Where(e => e.Level >= minLevel && e.Level <= maxLevel &&
                (string.IsNullOrWhiteSpace(text) ||
                 e.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                 e.Description.Contains(text, StringComparison.OrdinalIgnoreCase) ||
                 e.Tags.Any(t => t.Contains(text, StringComparison.OrdinalIgnoreCase))));
    }
}
