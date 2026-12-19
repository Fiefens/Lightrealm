namespace LightrealmServer;

/// <summary>
/// Where realm packages live. Start: files on disk. Scale: an object store (S3-compatible) behind a CDN; implement
/// this interface and set Storage=objectstore in configuration. Paths never come from the client: they are built
/// from validated IDs.
/// </summary>
public interface IRealmStorage
{
    void Put(string realmId, string gameVersion, int version, string json);
    string Get(string realmId, string gameVersion, int version);
    /// <summary>A creator deleted their realm: move every version to the administrator-only private area.</summary>
    void MoveToPrivate(string realmId);
    string GetPrivate(string realmId, string gameVersion, int version);
    void CopyAllTo(string folder);
}

public sealed class FileStorage : IRealmStorage
{
    readonly string _root, _private;
    public FileStorage(string dataDir)
    {
        _root = Path.Combine(dataDir, "packages");
        _private = Path.Combine(dataDir, "private");
        Directory.CreateDirectory(_root); Directory.CreateDirectory(_private);
    }

    static string Safe(string s) => new string((s ?? "").Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_').ToArray());
    string Dir(string root, string id, string gv) => Path.Combine(root, Safe(id), Safe(gv));

    public void Put(string id, string gv, int v, string json)
    {
        var d = Dir(_root, id, gv); Directory.CreateDirectory(d);
        var f = Path.Combine(d, v + ".json");
        File.WriteAllText(f + ".tmp", json);
        File.Move(f + ".tmp", f, true);
    }

    public string Get(string id, string gv, int v) { var f = Path.Combine(Dir(_root, id, gv), v + ".json"); return File.Exists(f) ? File.ReadAllText(f) : null; }
    public string GetPrivate(string id, string gv, int v) { var f = Path.Combine(Dir(_private, id, gv), v + ".json"); return File.Exists(f) ? File.ReadAllText(f) : null; }

    public void MoveToPrivate(string id)
    {
        var src = Path.Combine(_root, Safe(id));
        if (!Directory.Exists(src)) return;
        var dst = Path.Combine(_private, Safe(id));
        if (Directory.Exists(dst)) Directory.Delete(dst, true);
        Directory.Move(src, dst);
    }

    public void CopyAllTo(string folder)
    {
        foreach (var (from, name) in new[] { (_root, "packages"), (_private, "private") })
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                var to = Path.Combine(folder, name, Path.GetRelativePath(from, f));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(f, to, true);
            }
    }
}
