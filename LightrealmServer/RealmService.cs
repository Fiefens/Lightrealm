using Lightrealm.Realms;
using Microsoft.Data.Sqlite;

namespace LightrealmServer;

public sealed class UploadResult { public int Status; public object Body; }

/// <summary>Realm lists, uploads, versions, ratings, reports and moderation.</summary>
public sealed class RealmService
{
    readonly Db _db; readonly IRealmStorage _storage; readonly ServerConfig _cfg;
    public RealmService(Db db, IRealmStorage storage, ServerConfig cfg) { _db = db; _storage = storage; _cfg = cfg; }

    public const string UnratedDisclaimer = "Unrated realms are a free-for-all: nobody has checked them for the content rules, quality or anything else. Check the tags before you download.";
    public const string RemovedMessage = "This realm was removed, please replace it.";

    static readonly object _uploadLock = new();

    // ------------------------------------------------------------------ upload
    public UploadResult Upload(Account a, string json, bool official)
    {
        if (string.IsNullOrEmpty(a.Name)) return new() { Status = 400, Body = new { error = "Choose your Lightrealm name before uploading." } };
        if (a.Banned) return new() { Status = 403, Body = new { error = "This account may not post realms." } };
        if (official && !a.IsAdmin) return new() { Status = 403, Body = new { error = "Only the administrator publishes Official realms." } };

        RealmBlueprint bp;
        try { bp = RealmPackage.Parse(json); }
        catch (RealmFormatException ex) { return new() { Status = 400, Body = new { error = ex.Message } }; }
        if (!_cfg.Versions.Contains(bp.GameVersion)) return new() { Status = 400, Body = new { error = $"This server doesn't take realms for game version {bp.GameVersion}." } };
        if (!System.Text.RegularExpressions.Regex.IsMatch(bp.Id ?? "", "^[a-z0-9][a-z0-9_-]{2,63}$")) return new() { Status = 400, Body = new { error = "Realm IDs are 3-64 lowercase letters, digits, - and _." } };

        // Validate runs again here: the same code the editor ran
        var report = RealmValidator.Validate(bp, bp.GameVersion);
        var issues = report.Issues.Select(i => new { severity = i.Severity.ToString(), code = i.Code, where = i.Where, message = i.Message }).ToList();
        if (!report.Ok) return new() { Status = 422, Body = new { error = "The realm has errors.", issues } };

        lock (_uploadLock)
        {
            using var c = _db.Open();
            int today = Convert.ToInt32(Db.Scalar(c, "SELECT COUNT(*) FROM uploads WHERE account_id=$a AND at > $t", ("$a", a.Id), ("$t", DateTime.UtcNow.AddDays(-1).ToString("o"))));
            if (today >= _cfg.UploadsPerDay && !a.IsAdmin) return new() { Status = 429, Body = new { error = $"At most {_cfg.UploadsPerDay} uploads a day." } };

            var existing = Db.Rows(c, "SELECT * FROM realms WHERE id=$i", ("$i", bp.Id)).FirstOrDefault();
            if (existing != null && (long)existing["owner_id"] != a.Id && !a.IsAdmin) return new() { Status = 409, Body = new { error = "That realm ID belongs to someone else's realm." } };
            if (existing != null && (string)existing["status"] == "removed" && !a.IsAdmin) return new() { Status = 403, Body = new { error = "A moderator removed this realm; it can't be updated until it is reinstated." } };
            var maxV = Db.Scalar(c, "SELECT MAX(version) FROM realm_versions WHERE realm_id=$i AND game_version=$g", ("$i", bp.Id), ("$g", bp.GameVersion));
            if (maxV != null && bp.Version <= Convert.ToInt32(maxV)) return new() { Status = 409, Body = new { error = $"Version {bp.Version} is already on the server; raise the realm's version (the latest is {maxV})." } };

            bp.Author = a.Name;
            string canonical = RealmPackage.ToJson(bp);
            string hash = RealmPackage.ContentHash(bp);
            int flags = report.Issues.Count(i => i.Severity == Severity.Flag);
            double quality = Quality(bp, 0);
            string now = Db.Now();
            string list; bool rereview = false;
            if (existing == null)
            {
                list = official ? "official" : "unrated";
                Db.Exec(c, @"INSERT INTO realms (id, owner_id, list, status, auto_flags, name, description, level, tags, author, quality, created_at, updated_at)
                             VALUES ($i, $o, $l, 'active', $f, $n, $d, $lv, $t, $au, $q, $now, $now)",
                    ("$i", bp.Id), ("$o", a.Id), ("$l", list), ("$f", flags), ("$n", bp.Name), ("$d", bp.Description), ("$lv", bp.Level), ("$t", string.Join(",", bp.Tags ?? new())), ("$au", a.Name), ("$q", quality), ("$now", now));
            }
            else
            {
                list = official ? "official" : (string)existing["list"];
                // updating a Published realm takes away its featured status until the administrator re-reviews it;
                // players keep getting the version that was published
                if (list == "published")
                {
                    rereview = true;
                    if (existing["published_version"] == null) Db.Exec(c, "UPDATE realms SET published_version=$v WHERE id=$i", ("$v", maxV == null ? null : Convert.ToInt32(maxV)), ("$i", bp.Id));
                }
                Db.Exec(c, @"UPDATE realms SET list=$l, status='active', rereview=$r, auto_flags=$f, name=$n, description=$d, level=$lv, tags=$t, quality=$q, updated_at=$now WHERE id=$i",
                    ("$l", list), ("$r", rereview ? 1 : 0), ("$f", flags), ("$n", bp.Name), ("$d", bp.Description), ("$lv", bp.Level), ("$t", string.Join(",", bp.Tags ?? new())), ("$q", quality), ("$now", now), ("$i", bp.Id));
            }
            _storage.Put(bp.Id, bp.GameVersion, bp.Version, canonical);
            Db.Exec(c, "INSERT INTO realm_versions (realm_id, version, game_version, content_hash, size, report, uploaded_at) VALUES ($i, $v, $g, $h, $s, $r, $now)",
                ("$i", bp.Id), ("$v", bp.Version), ("$g", bp.GameVersion), ("$h", hash), ("$s", canonical.Length), ("$r", report.ToString()), ("$now", now));
            Db.Exec(c, "INSERT INTO uploads (account_id, at) VALUES ($a, $t)", ("$a", a.Id), ("$t", now));
            if (official) LogAct(c, a, "official upload", bp.Id, $"v{bp.Version}");
            return new() { Status = 200, Body = new { id = bp.Id, version = bp.Version, list, rereview, contentHash = hash, flags, issues } };
        }
    }

    /// <summary>Signals for the Unrated list's order (so moderators see the promising ones first): how much was made,
    /// how much story there is, and how many players finished it.</summary>
    public static double Quality(RealmBlueprint bp, int completions)
    {
        double text = (bp.Description?.Length ?? 0) + bp.Books.Sum(b => b.Text?.Length ?? 0) + bp.Dialogues.Sum(d => d.Nodes.Sum(n => (n.Text?.Length ?? 0) + n.Choices.Count * 20));
        int dialogue = bp.Dialogues.Sum(d => d.Nodes.Count + d.Nodes.Sum(n => n.Choices.Count));
        int content = bp.Locations.Sum(l => l.Districts.Sum(d => d.Structures.Count * 3 + d.Architects.Count + d.Objects.Count + d.Structures.Sum(s => s.Rooms.Sum(r => r.Objects.Count + r.Architects.Count))));
        int scripts = bp.Quests.Count * 5 + bp.Quests.Sum(q => q.Objectives.Count);
        return Math.Round(Math.Log(1 + text) * 2 + Math.Log(1 + dialogue) * 3 + Math.Log(1 + content) * 2 + Math.Log(1 + scripts) * 3 + bp.Textures.Count * 0.5 + Math.Log(1 + completions) * 4, 3);
    }

    // ------------------------------------------------------------------ reading
    static readonly string ListSql = @"SELECT r.*, (SELECT MAX(version) FROM realm_versions v WHERE v.realm_id=r.id AND v.game_version=$g) AS latest,
        (SELECT AVG(gameplay) FROM ratings x WHERE x.realm_id=r.id AND x.removed=0) AS gp, (SELECT AVG(lore) FROM ratings x WHERE x.realm_id=r.id AND x.removed=0) AS lo,
        (SELECT AVG(level_accuracy) FROM ratings x WHERE x.realm_id=r.id AND x.removed=0) AS la, (SELECT COUNT(*) FROM ratings x WHERE x.realm_id=r.id AND x.removed=0) AS rc
        FROM realms r";

    object Entry(Dictionary<string, object> r)
    {
        bool rated = (string)r["list"] != "official";
        int? served = (string)r["list"] == "published" && (long)r["rereview"] != 0 && r["published_version"] != null ? Convert.ToInt32(r["published_version"]) : r["latest"] == null ? null : Convert.ToInt32(r["latest"]);
        return new
        {
            id = r["id"], name = r["name"], description = r["description"], level = r["level"], tags = ((string)r["tags"] ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries),
            author = r["author"], list = r["list"], status = r["status"], version = served, rereview = (long)r["rereview"] != 0, quality = r["quality"],
            ratings = rated ? new { gameplay = r["gp"], lore = r["lo"], levelAccuracy = r["la"], count = r["rc"] } : null,
        };
    }

    public List<object> List(string list, string q, int? level, string gameVersion, string creator, double? minStars, Account me)
    {
        using var c = list == "mine" ? _db.Open() : _db.OpenRead();   // your own uploads: read your own writes
        string gv = gameVersion ?? _cfg.Versions[^1];
        string where = list == "mine" ? " WHERE r.owner_id=$me AND r.status != 'deleted'" : " WHERE r.list=$l AND r.status='active'";
        var rows = Db.Rows(c, ListSql + where, ("$g", gv), ("$l", list), ("$me", me?.Id ?? -1)).Where(r => r["latest"] != null || list == "mine");
        if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(r => ((string)r["name"] + " " + r["description"] + " " + r["tags"]).Contains(q, StringComparison.OrdinalIgnoreCase));
        if (level != null) rows = rows.Where(r => Convert.ToInt32(r["level"]) == level);
        if (!string.IsNullOrWhiteSpace(creator)) rows = rows.Where(r => string.Equals((string)r["author"], creator, StringComparison.OrdinalIgnoreCase));
        if (minStars != null) rows = rows.Where(r => r["gp"] != null && (Convert.ToDouble(r["gp"]) + Convert.ToDouble(r["lo"]) + Convert.ToDouble(r["la"])) / 3 >= minStars);
        rows = list == "unrated" ? rows.OrderByDescending(r => Convert.ToDouble(r["quality"])) : rows.OrderBy(r => Convert.ToInt32(r["level"])).ThenBy(r => (string)r["name"]);
        return rows.Take(500).Select(Entry).ToList();
    }

    public object Meta(string id, string gameVersion)
    {
        using var c = _db.OpenRead();
        var r = Db.Rows(c, ListSql + " WHERE r.id=$i", ("$g", gameVersion ?? _cfg.Versions[^1]), ("$i", id)).FirstOrDefault();
        return r == null ? null : Entry(r);
    }

    /// <summary>The package a player gets: the latest version for their game version (the published one while a
    /// published realm waits in re-review). Removed and deleted realms are gone for new runs.</summary>
    public (string json, int status, string msg) Package(string id, string gameVersion)
    {
        var (v, status, msg, _) = PackageVersion(id, gameVersion);
        if (v == null) return (null, status, msg);
        var json = _storage.Get(id, gameVersion, v.Value);
        return json == null ? (null, 500, "The package is missing.") : (json, 200, null);
    }

    /// <summary>Which version a player gets (without reading the package): for the CDN redirect and cache headers.</summary>
    public (int? version, int status, string msg, string hash) PackageVersion(string id, string gameVersion)
    {
        using var c = _db.OpenRead();
        var r = Db.Rows(c, "SELECT * FROM realms WHERE id=$i", ("$i", id)).FirstOrDefault();
        if (r == null) return (null, 404, "No such realm.", null);
        if ((string)r["status"] != "active") return (null, 410, RemovedMessage, null);
        var latest = Db.Scalar(c, "SELECT MAX(version) FROM realm_versions WHERE realm_id=$i AND game_version=$g", ("$i", id), ("$g", gameVersion));
        if (latest == null) return (null, 404, $"This realm isn't available for game version {gameVersion}.", null);
        int v = (string)r["list"] == "published" && (long)r["rereview"] != 0 && r["published_version"] != null ? Convert.ToInt32(r["published_version"]) : Convert.ToInt32(latest);
        var hash = (string)Db.Scalar(c, "SELECT content_hash FROM realm_versions WHERE realm_id=$i AND game_version=$g AND version=$v", ("$i", id), ("$g", gameVersion), ("$v", v));
        return (v, 200, null, hash);
    }

    public static string SafeKey(string s) => new string((s ?? "").Select(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_' || ch == '.' ? ch : '_').ToArray());

    // ------------------------------------------------------------------ background validation (workers)
    /// <summary>Queues an upload for a validation worker; the client polls <see cref="Job"/>.</summary>
    public string Enqueue(Account a, string json, bool official)
    {
        string id = Guid.NewGuid().ToString("N");
        using var c = _db.Open();
        Db.Exec(c, "INSERT INTO upload_jobs (id, account_id, official, body, created_at) VALUES ($i, $a, $o, $b, $t)", ("$i", id), ("$a", a.Id), ("$o", official ? 1 : 0), ("$b", json), ("$t", Db.Now()));
        return id;
    }

    /// <summary>A job's state for its owner: null if unknown; 202 while waiting; the upload's own answer when done.</summary>
    public (int status, string body)? Job(Account a, string id)
    {
        using var c = _db.Open();
        var r = Db.Rows(c, "SELECT * FROM upload_jobs WHERE id=$i AND account_id=$a", ("$i", id), ("$a", a.Id)).FirstOrDefault();
        if (r == null) return null;
        if ((string)r["status"] != "done") return (202, System.Text.Json.JsonSerializer.Serialize(new { status = (string)r["status"] == "queued" ? "queued" : "validating", ticket = id }));
        return (Convert.ToInt32(r["result_status"]), (string)r["result"]);
    }

    /// <summary>A worker claims the oldest queued job (atomically, so two workers never take the same one) and runs
    /// the normal upload path on it. Returns false when the queue is empty.</summary>
    public bool WorkOne(string worker, Accounts accounts)
    {
        Dictionary<string, object> job;
        using (var c = _db.Open())
        {
            job = Db.Rows(c, "SELECT * FROM upload_jobs WHERE status='queued' ORDER BY created_at LIMIT 1").FirstOrDefault();
            if (job == null) return false;
            if (Db.Exec(c, "UPDATE upload_jobs SET status='working', worker=$w WHERE id=$i AND status='queued'", ("$w", worker), ("$i", job["id"])) == 0) return true;   // another worker got it
        }
        UploadResult res;
        var a = accounts.ById((long)job["account_id"]);
        try { res = a == null ? new UploadResult { Status = 401, Body = new { error = "The account is gone." } } : Upload(a, (string)job["body"], (long)job["official"] != 0); }
        catch (Exception ex) { res = new UploadResult { Status = 500, Body = new { error = "Validation failed: " + ex.GetType().Name } }; }
        using (var c = _db.Open())
            Db.Exec(c, "UPDATE upload_jobs SET status='done', result_status=$s, result=$r, body='', finished_at=$t WHERE id=$i",
                ("$s", res.Status), ("$r", System.Text.Json.JsonSerializer.Serialize(res.Body)), ("$t", Db.Now()), ("$i", job["id"]));
        return true;
    }

    public void CleanJobs()
    {
        using var c = _db.Open();
        Db.Exec(c, "DELETE FROM upload_jobs WHERE status='done' AND finished_at < $t", ("$t", DateTime.UtcNow.AddDays(-1).ToString("o")));
        // a worker that died mid-job: back into the queue
        Db.Exec(c, "UPDATE upload_jobs SET status='queued', worker=NULL WHERE status='working' AND created_at < $t", ("$t", DateTime.UtcNow.AddMinutes(-10).ToString("o")));
    }

    // ------------------------------------------------------------------ players
    public string DeleteOwn(Account a, string id)
    {
        using var c = _db.Open();
        var r = Db.Rows(c, "SELECT owner_id FROM realms WHERE id=$i", ("$i", id)).FirstOrDefault();
        if (r == null) return "No such realm.";
        if ((long)r["owner_id"] != a.Id) return "You can only delete your own realms.";
        Db.Exec(c, "UPDATE realms SET status='deleted', updated_at=$t WHERE id=$i", ("$t", Db.Now()), ("$i", id));
        _storage.MoveToPrivate(id);   // a private copy stays for the administrator (moderation only)
        LogAct(c, a, "delete own", id, null);
        return null;
    }

    public string Complete(Account a, string id, int version)
    {
        using var c = _db.Open();
        if (Db.Scalar(c, "SELECT 1 FROM realms WHERE id=$i", ("$i", id)) == null) return "No such realm.";
        Db.Exec(c, "INSERT OR REPLACE INTO completions (account_id, realm_id, version, at) VALUES ($a, $i, $v, $t)", ("$a", a.Id), ("$i", id), ("$v", version), ("$t", Db.Now()));
        return null;
    }

    public string Rate(Account a, string id, int gameplay, int lore, int accuracy)
    {
        if (new[] { gameplay, lore, accuracy }.Any(x => x < 1 || x > 5)) return "Ratings are 1 to 5 stars.";
        using var c = _db.Open();
        var r = Db.Rows(c, "SELECT * FROM realms WHERE id=$i", ("$i", id)).FirstOrDefault();
        if (r == null) return "No such realm.";
        if ((string)r["list"] == "official") return "Official realms aren't rated.";
        if ((long)r["owner_id"] == a.Id) return "You can't rate your own realm.";
        if (Db.Scalar(c, "SELECT 1 FROM completions WHERE account_id=$a AND realm_id=$i", ("$a", a.Id), ("$i", id)) == null)
            return "Complete the realm (level up and leave through its gateway) before rating it.";
        // one rating per account per realm: rating again replaces it
        Db.Exec(c, @"INSERT INTO ratings (account_id, realm_id, gameplay, lore, level_accuracy, at) VALUES ($a, $i, $g, $l, $x, $t)
                     ON CONFLICT(account_id, realm_id) DO UPDATE SET gameplay=$g, lore=$l, level_accuracy=$x, at=$t, removed=0",
            ("$a", a.Id), ("$i", id), ("$g", gameplay), ("$l", lore), ("$x", accuracy), ("$t", Db.Now()));
        return null;
    }

    public string Report(Account a, string realmId, int ratingId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 1000) return "Say why (up to 1000 characters).";
        if (string.IsNullOrEmpty(realmId) && ratingId == 0) return "Report a realm or a rating.";
        using var c = _db.Open();
        Db.Exec(c, "INSERT INTO reports (account_id, realm_id, rating_id, reason, at) VALUES ($a, $r, $x, $why, $t)",
            ("$a", a.Id), ("$r", realmId), ("$x", ratingId == 0 ? null : ratingId), ("$why", reason), ("$t", Db.Now()));
        return null;
    }

    // ------------------------------------------------------------------ moderators
    static void LogAct(SqliteConnection c, Account a, string action, string target, string detail) =>
        Db.Exec(c, "INSERT INTO mod_log (actor_id, action, target, detail, at) VALUES ($a, $x, $t, $d, $now)", ("$a", a.Id), ("$x", action), ("$t", target), ("$d", detail), ("$now", Db.Now()));

    /// <summary>What moderators look at first: the re-review folder, flagged and content-flagged realms, reports,
    /// then Unrated by quality.</summary>
    public object Queue(Account me)
    {
        using var c = _db.Open();
        var rows = Db.Rows(c, ListSql + " WHERE r.status='active' AND r.owner_id != $me", ("$g", _cfg.Versions[^1]), ("$me", me.Id));
        return new
        {
            rereview = rows.Where(r => (long)r["rereview"] != 0).Select(Entry),
            contentFlags = rows.Where(r => (long)r["auto_flags"] > 0).Select(Entry),
            sent = rows.Where(r => (long)r["flagged"] != 0).Select(Entry),
            reports = Db.Rows(c, "SELECT id, realm_id, rating_id, reason, at FROM reports WHERE handled=0 ORDER BY at"),
            unrated = rows.Where(r => (string)r["list"] == "unrated").OrderByDescending(r => Convert.ToDouble(r["quality"])).Take(100).Select(Entry),
        };
    }

    public string ModAct(Account a, string id, string action, string value)
    {
        using var c = _db.Open();
        var r = Db.Rows(c, "SELECT * FROM realms WHERE id=$i", ("$i", id)).FirstOrDefault();
        if (r == null) return "No such realm.";
        if ((long)r["owner_id"] == a.Id && !a.IsAdmin) return "Moderators don't review their own realms.";
        switch (action)
        {
            case "send": Db.Exec(c, "UPDATE realms SET flagged=1 WHERE id=$i", ("$i", id)); break;
            case "remove": Db.Exec(c, "UPDATE realms SET status='removed' WHERE id=$i", ("$i", id)); break;
            case "level":
                if (!int.TryParse(value, out int lv) || lv < 1 || lv > 30) return "Level must be 1 to 30.";
                Db.Exec(c, "UPDATE realms SET level=$l WHERE id=$i", ("$l", lv), ("$i", id)); break;
            case "tags":
                var tags = (value ?? "").Split(',').Select(t => t.Trim().ToLowerInvariant()).Where(t => t.Length is > 0 and <= 24).Distinct().Take(12);
                Db.Exec(c, "UPDATE realms SET tags=$t WHERE id=$i", ("$t", string.Join(",", tags)), ("$i", id)); break;
            default: return "Unknown action.";
        }
        LogAct(c, a, action, id, value);
        return null;
    }

    public string Ban(Account a, string name, bool ban)
    {
        using var c = _db.Open();
        var target = new Accounts(_db, "").ByName(c, name);
        if (target == null) return "No such account.";
        if (target.IsAdmin) return "The administrator can't be banned.";
        if (target.IsMod && !a.IsAdmin) return "Only the administrator can ban a moderator.";
        Db.Exec(c, "UPDATE accounts SET banned_from_posting=$b WHERE id=$i", ("$b", ban ? 1 : 0), ("$i", target.Id));
        LogAct(c, a, ban ? "ban from posting" : "pardon", target.Name, null);
        return null;
    }

    public string RemoveRating(Account a, long ratingId)
    {
        using var c = _db.Open();
        if (Db.Exec(c, "UPDATE ratings SET removed=1 WHERE id=$i", ("$i", ratingId)) == 0) return "No such rating.";
        LogAct(c, a, "remove rating", ratingId.ToString(), null);
        return null;
    }

    // ------------------------------------------------------------------ the administrator
    public object Flagged()
    {
        using var c = _db.Open();
        return Db.Rows(c, ListSql + " WHERE r.flagged=1 OR r.auto_flags>0 OR r.rereview=1 OR r.status='removed'", ("$g", _cfg.Versions[^1])).Select(Entry).ToList();
    }

    public object AdminAct(Account a, string id, string action)
    {
        using var c = _db.Open();
        var r = Db.Rows(c, "SELECT * FROM realms WHERE id=$i", ("$i", id)).FirstOrDefault();
        if (r == null) return "No such realm.";
        var latest = Db.Scalar(c, "SELECT MAX(version) FROM realm_versions WHERE realm_id=$i", ("$i", id));
        switch (action)
        {
            case "publish":
                if ((string)r["status"] != "active") return "Reinstate it first.";
                Db.Exec(c, "UPDATE realms SET list='published', published_version=$v, rereview=0, flagged=0 WHERE id=$i", ("$v", latest), ("$i", id)); break;
            case "reinstate": Db.Exec(c, "UPDATE realms SET status='active' WHERE id=$i AND status='removed'", ("$i", id)); break;
            case "official": Db.Exec(c, "UPDATE realms SET list='official', rereview=0, flagged=0 WHERE id=$i", ("$i", id)); break;
            default: return "Unknown action.";
        }
        LogAct(c, a, action, id, null);
        return null;
    }

    public object SetRole(Account a, string name, string role)
    {
        if (role != "player" && role != "moderator") return "Role is player or moderator.";
        using var c = _db.Open();
        var t = new Accounts(_db, "").ByName(c, name);
        if (t == null) return "No such account.";
        if (t.IsAdmin) return "That's the administrator.";
        Db.Exec(c, "UPDATE accounts SET role=$r WHERE id=$i", ("$r", role), ("$i", t.Id));
        LogAct(c, a, "role " + role, t.Name, null);
        return null;
    }

    public object Log()
    {
        using var c = _db.Open();
        return Db.Rows(c, "SELECT l.action, l.target, l.detail, l.at, a.name AS actor FROM mod_log l JOIN accounts a ON a.id=l.actor_id ORDER BY l.id DESC LIMIT 500");
    }

    public object PrivateCopy(string id, string gv, int version) => _storage.GetPrivate(id, gv ?? _cfg.Versions[^1], version);

    public object SetReserved(Account a, string words)
    {
        var list = (words ?? "").Split(',').Select(w => w.Trim().ToLowerInvariant()).Where(w => w.Length > 1).Distinct().ToList();
        if (list.Count == 0) return "Give at least one word.";
        using var c = _db.Open();
        Db.Exec(c, "DELETE FROM reserved_words");
        foreach (var w in list) Db.Exec(c, "INSERT INTO reserved_words (word) VALUES ($w)", ("$w", w));
        LogAct(c, a, "reserved words", list.Count + " words", null);
        return null;
    }

    /// <summary>Background: refresh quality scores with completions (the Unrated list's order).</summary>
    public void RefreshQuality()
    {
        using var c = _db.Open();
        foreach (var r in Db.Rows(c, "SELECT r.id, (SELECT MAX(version) FROM realm_versions v WHERE v.realm_id=r.id AND v.game_version=$g) AS v, (SELECT COUNT(*) FROM completions x WHERE x.realm_id=r.id) AS n FROM realms r WHERE r.status='active'", ("$g", _cfg.Versions[^1])))
        {
            if (r["v"] == null) continue;
            var json = _storage.Get((string)r["id"], _cfg.Versions[^1], Convert.ToInt32(r["v"]));
            if (json == null) continue;
            try { Db.Exec(c, "UPDATE realms SET quality=$q WHERE id=$i", ("$q", Quality(RealmPackage.Parse(json), Convert.ToInt32(r["n"]))), ("$i", r["id"])); } catch { }
        }
    }
}

/// <summary>Validation workers: take queued uploads and run them through Validate and the normal upload path. Run
/// them in the API process (LR_ROLE=all) or in separate worker processes (LR_ROLE=worker) as load requires.</summary>
public sealed class ValidationWorkers : BackgroundService
{
    readonly RealmService _realms; readonly Accounts _accounts; readonly int _count;
    public ValidationWorkers(RealmService r, Accounts a, int count) { _realms = r; _accounts = a; _count = Math.Max(1, count); }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.WhenAll(Enumerable.Range(0, _count).Select(i => Task.Run(async () =>
    {
        string name = $"{Environment.MachineName}:{Environment.ProcessId}:{i}";
        while (!stop.IsCancellationRequested)
        {
            bool worked;
            try { worked = _realms.WorkOne(name, _accounts); } catch { worked = false; }
            if (!worked) { try { await Task.Delay(200, stop); } catch (TaskCanceledException) { } }
        }
    }, stop)));
}

/// <summary>Background work: quality ranking and backups (from day one).</summary>
public sealed class Upkeep : BackgroundService
{
    readonly RealmService _realms; readonly Db _db; readonly IRealmStorage _storage; readonly ServerConfig _cfg;
    public Upkeep(RealmService r, Db db, IRealmStorage s, ServerConfig cfg) { _realms = r; _db = db; _storage = s; _cfg = cfg; }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        var lastBackup = DateTime.UtcNow;
        while (!stop.IsCancellationRequested)
        {
            try { _realms.RefreshQuality(); } catch { }
            try { _realms.CleanJobs(); } catch { }
            if (_cfg.BackupEveryHours > 0 && DateTime.UtcNow - lastBackup > TimeSpan.FromHours(_cfg.BackupEveryHours)) { try { Backup(_db, _storage, _cfg); } catch { } lastBackup = DateTime.UtcNow; }
            try { await Task.Delay(TimeSpan.FromMinutes(Math.Max(1, _cfg.RankEveryMinutes)), stop); } catch (TaskCanceledException) { }
        }
    }

    public static string Backup(Db db, IRealmStorage storage, ServerConfig cfg)
    {
        string dir = Path.Combine(cfg.DataDir, "backups", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(dir);
        db.BackupTo(Path.Combine(dir, "lightrealm.db"));
        storage.CopyAllTo(dir);
        return dir;
    }
}
