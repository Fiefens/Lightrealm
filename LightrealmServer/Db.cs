using Microsoft.Data.Sqlite;

namespace LightrealmServer;

/// <summary>
/// The relational side: accounts, names, sessions, realms and their versions, completions, ratings, reports and the
/// moderation log, in SQLite (one file, easy to back up; swap for a server database when load needs it).
/// </summary>
public sealed class Db
{
    readonly string _cs;
    readonly string[] _readCs;
    int _nextRead;
    public string Path { get; }
    /// <summary>Read replicas in use (LR_DB_READ).</summary>
    public int Replicas => _readCs.Length;

    /// <param name="readReplicas">Read-only copies kept up to date by replication (e.g. LiteFS or Litestream read
    /// replicas). Lists, realm pages and package lookups read from them, round robin; everything that writes, and
    /// everything that must see its own write (sign-in, uploads, moderation, your own list), uses the primary.</param>
    public Db(string path, IEnumerable<string> readReplicas = null)
    {
        Path = path;
        _cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Cache = SqliteCacheMode.Shared }.ToString();
        _readCs = (readReplicas ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => new SqliteConnectionStringBuilder { DataSource = p.Trim(), Mode = SqliteOpenMode.ReadOnly }.ToString()).ToArray();
        using var c = Open();
        Exec(c, Schema);
    }

    /// <summary>A connection for reads that may lag the primary slightly (a replica if there are any).</summary>
    public SqliteConnection OpenRead()
    {
        if (_readCs.Length == 0) return Open();
        var c = new SqliteConnection(_readCs[(int)((uint)Interlocked.Increment(ref _nextRead) % (uint)_readCs.Length)]);
        c.Open();
        return c;
    }

    public SqliteConnection Open()
    {
        var c = new SqliteConnection(_cs);
        c.Open();
        using var p = c.CreateCommand(); p.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;"; p.ExecuteNonQuery();
        return c;
    }

    const string Schema = @"
PRAGMA journal_mode = WAL;
CREATE TABLE IF NOT EXISTS accounts (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  steam_id TEXT NOT NULL UNIQUE,              -- never shown publicly
  name TEXT, name_key TEXT UNIQUE,            -- display name, and its lookalike-folded key (unique)
  name_changed_at TEXT,
  role TEXT NOT NULL DEFAULT 'player',        -- player, moderator, admin
  banned_from_posting INTEGER NOT NULL DEFAULT 0,
  created_at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS name_history (account_id INTEGER NOT NULL, name TEXT NOT NULL, at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS sessions (token_hash TEXT PRIMARY KEY, account_id INTEGER NOT NULL, expires_at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS realms (
  id TEXT PRIMARY KEY,                        -- the realm's own ID
  owner_id INTEGER NOT NULL,
  list TEXT NOT NULL DEFAULT 'unrated',       -- unrated, published, official
  status TEXT NOT NULL DEFAULT 'active',      -- active, removed (moderator), deleted (creator)
  flagged INTEGER NOT NULL DEFAULT 0,         -- sent to the administrator for review
  auto_flags INTEGER NOT NULL DEFAULT 0,      -- content-rule hits from Validate
  rereview INTEGER NOT NULL DEFAULT 0,        -- a published realm was updated: waiting in the re-review folder
  published_version INTEGER,                  -- what players get while a published realm is in re-review
  name TEXT, description TEXT, level INTEGER, tags TEXT, author TEXT,
  quality REAL NOT NULL DEFAULT 0,
  created_at TEXT NOT NULL, updated_at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS realm_versions (
  realm_id TEXT NOT NULL, version INTEGER NOT NULL, game_version TEXT NOT NULL,
  content_hash TEXT NOT NULL, size INTEGER NOT NULL, report TEXT, uploaded_at TEXT NOT NULL,
  PRIMARY KEY (realm_id, game_version, version));
CREATE TABLE IF NOT EXISTS completions (account_id INTEGER NOT NULL, realm_id TEXT NOT NULL, version INTEGER NOT NULL, at TEXT NOT NULL, PRIMARY KEY (account_id, realm_id));
CREATE TABLE IF NOT EXISTS ratings (
  id INTEGER PRIMARY KEY AUTOINCREMENT, account_id INTEGER NOT NULL, realm_id TEXT NOT NULL,
  gameplay INTEGER NOT NULL, lore INTEGER NOT NULL, level_accuracy INTEGER NOT NULL, at TEXT NOT NULL,
  removed INTEGER NOT NULL DEFAULT 0, UNIQUE (account_id, realm_id));
CREATE TABLE IF NOT EXISTS reports (id INTEGER PRIMARY KEY AUTOINCREMENT, account_id INTEGER NOT NULL, realm_id TEXT, rating_id INTEGER, reason TEXT NOT NULL, at TEXT NOT NULL, handled INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS mod_log (id INTEGER PRIMARY KEY AUTOINCREMENT, actor_id INTEGER NOT NULL, action TEXT NOT NULL, target TEXT NOT NULL, detail TEXT, at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS uploads (account_id INTEGER NOT NULL, at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS reserved_words (word TEXT PRIMARY KEY);
-- background validation: uploads wait here for a worker (any server process); any API process answers the poll
CREATE TABLE IF NOT EXISTS upload_jobs (
  id TEXT PRIMARY KEY, account_id INTEGER NOT NULL, official INTEGER NOT NULL, body TEXT NOT NULL,
  status TEXT NOT NULL DEFAULT 'queued',      -- queued, working, done
  worker TEXT, result_status INTEGER, result TEXT, created_at TEXT NOT NULL, finished_at TEXT);
";

    public static string Now() => DateTime.UtcNow.ToString("o");

    public static int Exec(SqliteConnection c, string sql, params (string, object)[] args)
    {
        using var cmd = Cmd(c, sql, args);
        return cmd.ExecuteNonQuery();
    }

    public static object Scalar(SqliteConnection c, string sql, params (string, object)[] args)
    {
        using var cmd = Cmd(c, sql, args);
        var v = cmd.ExecuteScalar();
        return v is DBNull ? null : v;
    }

    public static List<Dictionary<string, object>> Rows(SqliteConnection c, string sql, params (string, object)[] args)
    {
        using var cmd = Cmd(c, sql, args);
        using var r = cmd.ExecuteReader();
        var list = new List<Dictionary<string, object>>();
        while (r.Read())
        {
            var row = new Dictionary<string, object>();
            for (int i = 0; i < r.FieldCount; i++) row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
            list.Add(row);
        }
        return list;
    }

    static SqliteCommand Cmd(SqliteConnection c, string sql, (string, object)[] args)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (k, v) in args) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return cmd;
    }

    /// <summary>A consistent copy of the database (SQLite's online backup), for the backup job.</summary>
    public void BackupTo(string file)
    {
        using var src = Open();
        using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file }.ToString());
        dst.Open();
        src.BackupDatabase(dst);
    }
}
