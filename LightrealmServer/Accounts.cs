using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace LightrealmServer;

public sealed class Account
{
    public long Id; public string SteamId, Name, Role; public bool Banned;
    public bool IsMod => Role == "moderator" || Role == "admin";
    public bool IsAdmin => Role == "admin";
}

/// <summary>Verifies a Steam session ticket; the server never trusts a Steam ID the client merely claims.</summary>
public interface ISteamTicketVerifier { Task<string> VerifyAsync(string ticket); }

/// <summary>Steam's Web API: ISteamUserAuth/AuthenticateUserTicket with the publisher key.</summary>
public sealed class SteamWebApiVerifier : ISteamTicketVerifier
{
    readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    readonly string _key, _appId;
    public SteamWebApiVerifier(string key, string appId) { _key = key; _appId = appId; }
    public async Task<string> VerifyAsync(string ticket)
    {
        if (string.IsNullOrEmpty(_key) || string.IsNullOrEmpty(ticket) || !Regex.IsMatch(ticket, "^[0-9A-Fa-f]{16,4096}$")) return null;
        var url = $"https://partner.steam-api.com/ISteamUserAuth/AuthenticateUserTicket/v1/?key={Uri.EscapeDataString(_key)}&appid={Uri.EscapeDataString(_appId)}&ticket={ticket}";
        try
        {
            var doc = await _http.GetFromJsonAsync<System.Text.Json.JsonElement>(url);
            var p = doc.GetProperty("response").GetProperty("params");
            return p.GetProperty("result").GetString() == "OK" && !p.GetProperty("vacbanned").GetBoolean() ? p.GetProperty("steamid").GetString() : null;
        }
        catch { return null; }
    }
}

/// <summary>Development and the private beta's test harness only (AuthMode=dev): a ticket "dev:STEAMID" is accepted
/// as that Steam ID. Never enabled in production configuration.</summary>
public sealed class DevVerifier : ISteamTicketVerifier
{
    public Task<string> VerifyAsync(string ticket) =>
        Task.FromResult(ticket != null && Regex.IsMatch(ticket, "^dev:[0-9]{5,20}$") ? ticket.Substring(4) : null);
}

/// <summary>Sign-in, sessions and Lightrealm names.</summary>
public sealed class Accounts
{
    readonly Db _db;
    readonly string _adminSteamId;
    public Accounts(Db db, string adminSteamId) { _db = db; _adminSteamId = adminSteamId; }

    public static readonly string[] DefaultReserved = { "fiefens", "fefene", "revenantentertainment", "admin", "administrator", "moderator", "staff", "official" };

    static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public string StartSession(string steamId)
    {
        using var c = _db.Open();
        var id = Db.Scalar(c, "SELECT id FROM accounts WHERE steam_id=$s", ("$s", steamId));
        if (id == null)
        {
            Db.Exec(c, "INSERT INTO accounts (steam_id, role, created_at) VALUES ($s, $r, $t)", ("$s", steamId), ("$r", steamId == _adminSteamId ? "admin" : "player"), ("$t", Db.Now()));
            id = Db.Scalar(c, "SELECT id FROM accounts WHERE steam_id=$s", ("$s", steamId));
        }
        else if (steamId == _adminSteamId) Db.Exec(c, "UPDATE accounts SET role='admin' WHERE id=$i", ("$i", id));
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        Db.Exec(c, "INSERT INTO sessions (token_hash, account_id, expires_at) VALUES ($h, $a, $e)", ("$h", Hash(token)), ("$a", id), ("$e", DateTime.UtcNow.AddDays(30).ToString("o")));
        Db.Exec(c, "DELETE FROM sessions WHERE expires_at < $n", ("$n", Db.Now()));
        return token;
    }

    public Account FromToken(string token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        using var c = _db.Open();
        var rows = Db.Rows(c, "SELECT a.* FROM sessions s JOIN accounts a ON a.id=s.account_id WHERE s.token_hash=$h AND s.expires_at > $n", ("$h", Hash(token)), ("$n", Db.Now()));
        return rows.Count == 0 ? null : Map(rows[0]);
    }

    public Account ById(long id)
    {
        using var c = _db.Open();
        var rows = Db.Rows(c, "SELECT * FROM accounts WHERE id=$i", ("$i", id));
        return rows.Count == 0 ? null : Map(rows[0]);
    }

    public static Account Map(Dictionary<string, object> r) => new()
    {
        Id = (long)r["id"], SteamId = (string)r["steam_id"], Name = (string)r["name"], Role = (string)r["role"], Banned = (long)r["banned_from_posting"] != 0,
    };

    public Account ByName(SqliteConnection c, string name)
    {
        var rows = Db.Rows(c, "SELECT * FROM accounts WHERE name_key=$k", ("$k", NameKey(name ?? "")));
        return rows.Count == 0 ? null : Map(rows[0]);
    }

    // ------------------------------------------------------------------ names
    static readonly Dictionary<char, char> Lookalikes = new()
    {
        ['0'] = 'o', ['1'] = 'l', ['i'] = 'l', ['|'] = 'l', ['3'] = 'e', ['4'] = 'a', ['@'] = 'a', ['5'] = 's', ['$'] = 's', ['7'] = 't', ['8'] = 'b', ['9'] = 'g', ['2'] = 'z',
    };

    /// <summary>Folds case, lookalike characters and separators, so "Fi3fens" and "fiefens" are the same name.</summary>
    public static string NameKey(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch0 in name.ToLowerInvariant().Normalize(NormalizationForm.FormKD))
        {
            if (ch0 == ' ' || ch0 == '_' || ch0 == '-' || char.GetUnicodeCategory(ch0) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            char ch = Lookalikes.TryGetValue(ch0, out var m) ? m : ch0;
            if (ch == 'l' && sb.Length > 0 && sb[^1] == 'l') continue;   // "ll" and "l" read alike
            sb.Append(ch);
        }
        return sb.ToString();
    }

    public List<string> Reserved(SqliteConnection c)
    {
        var words = Db.Rows(c, "SELECT word FROM reserved_words").Select(r => (string)r["word"]).ToList();
        return words.Count > 0 ? words : DefaultReserved.ToList();
    }

    /// <summary>Changes an account's Lightrealm name. Returns an error message, or null when it worked.</summary>
    public string SetName(Account a, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length < 3 || name.Length > 20) return "Names are 3 to 20 characters.";
        if (!Regex.IsMatch(name, "^[A-Za-z0-9 _-]+$")) return "Names may use letters, digits, spaces, underscores and hyphens.";
        string key = NameKey(name);
        using var c = _db.Open();
        foreach (var w in Reserved(c))
            if (key.Contains(NameKey(w))) return "That name is reserved.";
        var other = ByName(c, name);
        if (other != null && other.Id != a.Id) return "That name is taken (names are unique, ignoring case and lookalike characters).";
        var row = Db.Rows(c, "SELECT name, name_changed_at FROM accounts WHERE id=$i", ("$i", a.Id))[0];
        if (row["name"] != null && row["name_changed_at"] is string at && DateTime.UtcNow - DateTime.Parse(at).ToUniversalTime() < TimeSpan.FromDays(30))
            return "You can change your name once every 30 days.";
        Db.Exec(c, "UPDATE accounts SET name=$n, name_key=$k, name_changed_at=$t WHERE id=$i", ("$n", name), ("$k", key), ("$t", Db.Now()), ("$i", a.Id));
        Db.Exec(c, "INSERT INTO name_history (account_id, name, at) VALUES ($i, $n, $t)", ("$i", a.Id), ("$n", name), ("$t", Db.Now()));
        Db.Exec(c, "UPDATE realms SET author=$n WHERE owner_id=$i", ("$n", name), ("$i", a.Id));
        return null;
    }
}
