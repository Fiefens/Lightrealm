using System.Text.Json;
using System.Threading.RateLimiting;
using Lightrealm.Realms;
using LightrealmServer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.Sqlite;

// ======================================================================================================================
// The Lightrealm content server. One global server, run by the developer: realms, accounts (Steam), ratings and
// moderation. Multiplayer sessions never touch it (they are hosted through Steam and the host sends realms to
// joiners). A stateless HTTP API over SQLite and file storage; see README.md for configuration and scaling.
// ======================================================================================================================

var cfg = new ServerConfig();
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(cfg.Urls);
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 16 * 1024 * 1024);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    // per client address, so one client can't flood the server
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "?", _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = cfg.RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

Directory.CreateDirectory(cfg.DataDir);
var db = new Db(Path.Combine(cfg.DataDir, "lightrealm.db"), cfg.ReadReplicas);
IRealmStorage storage = cfg.Storage == "s3"
    ? new S3Storage(cfg.S3Endpoint, cfg.S3Bucket, cfg.S3Region, cfg.S3Key, cfg.S3Secret)
    : new FileStorage(cfg.DataDir);
var accounts = new Accounts(db, cfg.AdminSteamId);
ISteamTicketVerifier verifier = cfg.AuthMode == "dev" ? new DevVerifier() : new SteamWebApiVerifier(cfg.SteamKey, cfg.SteamAppId);
var realms = new RealmService(db, storage, cfg);
builder.Services.AddSingleton(realms);
// roles: "all" (one process does everything), "api" (HTTP only; uploads are queued for workers), "worker" (validation
// workers and upkeep; HTTP serves only /api/health). Run several api processes behind a load balancer: sessions are in
// the database, so any process can serve any request.
if (cfg.Role != "api") builder.Services.AddHostedService(_ => new Upkeep(realms, db, storage, cfg));
if (cfg.Role == "worker" || (cfg.Role == "all" && cfg.ValidateWorkers > 0)) builder.Services.AddHostedService(_ => new ValidationWorkers(realms, accounts, Math.Max(1, cfg.ValidateWorkers)));
bool queueUploads = cfg.Role == "api" || cfg.ValidateWorkers > 0;

var app = builder.Build();
app.UseRateLimiter();

Account Who(HttpContext ctx)
{
    var h = ctx.Request.Headers.Authorization.ToString();
    return h.StartsWith("Bearer ") ? accounts.FromToken(h.Substring(7)) : null;
}
IResult Err(int code, string message) => Results.Json(new { error = message }, statusCode: code);
async Task<JsonElement> Body(HttpRequest r)
{
    try { return await JsonSerializer.DeserializeAsync<JsonElement>(r.Body); } catch { return default; }
}
static string Str(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
static int Int(JsonElement e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) && v.TryGetInt32(out var i) ? i : 0;

app.MapGet("/api/health", () => Results.Json(new { ok = true, versions = cfg.Versions, auth = cfg.AuthMode, role = cfg.Role, storage = cfg.Storage, replicas = db.Replicas, queueUploads, cdn = cfg.PackageBaseUrl != "" }));
if (cfg.Role == "worker") { app.Run(); return; }

// ------------------------------------------------------------------ accounts
app.MapPost("/api/auth", async (HttpContext ctx) =>
{
    var b = await Body(ctx.Request);
    var steamId = await verifier.VerifyAsync(Str(b, "ticket"));
    if (steamId == null) return Err(401, "Steam didn't confirm that ticket.");
    var token = accounts.StartSession(steamId);
    var a = accounts.FromToken(token);
    return Results.Json(new { token, name = a.Name, role = a.Role, needsName = a.Name == null });
});
app.MapGet("/api/me", (HttpContext ctx) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    return Results.Json(new { name = a.Name, role = a.Role, bannedFromPosting = a.Banned });   // never the Steam ID
});
app.MapPut("/api/me/name", async (HttpContext ctx) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    var problem = accounts.SetName(a, Str(await Body(ctx.Request), "name"));
    return problem == null ? Results.Json(new { ok = true }) : Err(400, problem);
});

// ------------------------------------------------------------------ realms
app.MapGet("/api/realms", (HttpContext ctx, string list, string q, int? level, string gameVersion, string creator, double? minStars) =>
{
    var a = Who(ctx);
    if (list == "mine" && a == null) return Err(401, "Sign in to see your realms.");
    return Results.Json(new
    {
        disclaimer = list == "unrated" ? RealmService.UnratedDisclaimer : null,
        realms = realms.List(list ?? "published", q, level, gameVersion, creator, minStars, a),
    });
});
app.MapGet("/api/realms/{id}", (string id, string gameVersion) => realms.Meta(id, gameVersion) is { } m ? Results.Json(m) : Err(404, "No such realm."));
app.MapGet("/api/realms/{id}/package", (HttpContext ctx, string id, string gameVersion) =>
{
    string gv = gameVersion ?? cfg.Versions[^1];
    var (v, status, msg, hash) = realms.PackageVersion(id, gv);
    if (v == null) return Err(status, msg);
    // a version's package never changes, so its URL can be cached forever by a CDN; this answer itself is short-lived
    ctx.Response.Headers.CacheControl = "public, max-age=60";
    if (cfg.PackageBaseUrl != "")
        return Results.Redirect($"{cfg.PackageBaseUrl.TrimEnd('/')}/packages/{RealmService.SafeKey(id)}/{RealmService.SafeKey(gv)}/{v}.json");
    string etag = "\"" + (hash ?? $"{id}-{gv}-{v}") + "\"";
    if (ctx.Request.Headers.IfNoneMatch.ToString() == etag) return Results.StatusCode(304);
    var (json, s2, m2) = realms.Package(id, gv);
    if (json == null) return Err(s2, m2);
    ctx.Response.Headers.ETag = etag;
    return Results.Text(json, "application/json");
});
app.MapGet("/api/uploads/{ticket}", (HttpContext ctx, string ticket) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    var j = realms.Job(a, ticket);
    return j == null ? Err(404, "No such upload.") : Results.Text(j.Value.body, "application/json", statusCode: j.Value.status);
});
app.MapPost("/api/realms", async (HttpContext ctx, bool? official) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    using var sr = new StreamReader(ctx.Request.Body);
    var json = await sr.ReadToEndAsync();
    if (queueUploads)
    {
        if (string.IsNullOrEmpty(a.Name)) return Err(400, "Choose your Lightrealm name before uploading.");
        if (json.Length > 16 * 1024 * 1024) return Err(413, "The realm is too big.");
        var ticket = realms.Enqueue(a, json, official == true);
        return Results.Json(new { status = "queued", ticket }, statusCode: 202);
    }
    var r = realms.Upload(a, json, official == true);
    return Results.Json(r.Body, statusCode: r.Status);
});
app.MapDelete("/api/realms/{id}", (HttpContext ctx, string id) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    var msg = realms.DeleteOwn(a, id);
    return msg == null ? Results.Json(new { ok = true }) : Err(403, msg);
});
app.MapPost("/api/realms/{id}/complete", async (HttpContext ctx, string id) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    var msg = realms.Complete(a, id, Int(await Body(ctx.Request), "version"));
    return msg == null ? Results.Json(new { ok = true }) : Err(400, msg);
});
app.MapPost("/api/realms/{id}/rating", async (HttpContext ctx, string id) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    var b = await Body(ctx.Request);
    var msg = realms.Rate(a, id, Int(b, "gameplay"), Int(b, "lore"), Int(b, "levelAccuracy"));
    return msg == null ? Results.Json(new { ok = true }) : Err(400, msg);
});
app.MapPost("/api/reports", async (HttpContext ctx) =>
{
    var a = Who(ctx); if (a == null) return Err(401, "Sign in first.");
    var b = await Body(ctx.Request);
    var msg = realms.Report(a, Str(b, "realmId"), Int(b, "ratingId"), Str(b, "reason"));
    return msg == null ? Results.Json(new { ok = true }) : Err(400, msg);
});

// ------------------------------------------------------------------ moderators
IResult Mod(HttpContext ctx, Func<Account, string> act)
{
    var a = Who(ctx);
    if (a == null) return Err(401, "Sign in first.");
    if (!a.IsMod) return Err(403, "Moderators only.");
    var msg = act(a);
    return msg == null ? Results.Json(new { ok = true }) : Err(400, msg);
}
app.MapGet("/api/mod/queue", (HttpContext ctx) => { var a = Who(ctx); return a?.IsMod == true ? Results.Json(realms.Queue(a)) : Err(403, "Moderators only."); });
app.MapPost("/api/mod/realms/{id}/send", (HttpContext ctx, string id) => Mod(ctx, a => realms.ModAct(a, id, "send", null)));
app.MapPost("/api/mod/realms/{id}/remove", (HttpContext ctx, string id) => Mod(ctx, a => realms.ModAct(a, id, "remove", null)));
app.MapPut("/api/mod/realms/{id}/level", async (HttpContext ctx, string id) => { var b = await Body(ctx.Request); return Mod(ctx, a => realms.ModAct(a, id, "level", Int(b, "level").ToString())); });
app.MapPut("/api/mod/realms/{id}/tags", async (HttpContext ctx, string id) => { var b = await Body(ctx.Request); return Mod(ctx, a => realms.ModAct(a, id, "tags", Str(b, "tags"))); });
app.MapPost("/api/mod/accounts/{name}/ban", (HttpContext ctx, string name) => Mod(ctx, a => realms.Ban(a, name, true)));
app.MapPost("/api/mod/accounts/{name}/pardon", (HttpContext ctx, string name) => Mod(ctx, a => realms.Ban(a, name, false)));
app.MapDelete("/api/mod/ratings/{rid}", (HttpContext ctx, long rid) => Mod(ctx, a => realms.RemoveRating(a, rid)));

// ------------------------------------------------------------------ the administrator
IResult Admin(HttpContext ctx, Func<Account, object> act)
{
    var a = Who(ctx);
    if (a == null) return Err(401, "Sign in first.");
    if (!a.IsAdmin) return Err(403, "Administrator only.");
    var r = act(a);
    return r is string s ? Err(400, s) : Results.Json(r ?? new { ok = true });
}
app.MapGet("/api/admin/flagged", (HttpContext ctx) => Admin(ctx, a => realms.Flagged()));
app.MapPost("/api/admin/realms/{id}/publish", (HttpContext ctx, string id) => Admin(ctx, a => realms.AdminAct(a, id, "publish")));
app.MapPost("/api/admin/realms/{id}/reinstate", (HttpContext ctx, string id) => Admin(ctx, a => realms.AdminAct(a, id, "reinstate")));
app.MapPost("/api/admin/realms/{id}/official", (HttpContext ctx, string id) => Admin(ctx, a => realms.AdminAct(a, id, "official")));
app.MapPut("/api/admin/accounts/{name}/role", async (HttpContext ctx, string name) => { var b = await Body(ctx.Request); return Admin(ctx, a => realms.SetRole(a, name, Str(b, "role"))); });
app.MapGet("/api/admin/log", (HttpContext ctx) => Admin(ctx, a => realms.Log()));
app.MapGet("/api/admin/deleted/{id}", (HttpContext ctx, string id, string gameVersion, int version) =>
{
    var a = Who(ctx);
    if (a?.IsAdmin != true) return Err(403, "Administrator only.");
    return realms.PrivateCopy(id, gameVersion, version) is string json ? Results.Text(json, "application/json") : Err(404, "No private copy.");
});
app.MapPut("/api/admin/reserved", async (HttpContext ctx) => { var b = await Body(ctx.Request); return Admin(ctx, a => realms.SetReserved(a, Str(b, "words"))); });
app.MapPost("/api/admin/backup", (HttpContext ctx) => Admin(ctx, a => new { path = Upkeep.Backup(db, storage, cfg) }));

app.Run();

// ======================================================================================================================

public sealed class ServerConfig
{
    static string Env(string k, string d) => Environment.GetEnvironmentVariable(k) is { Length: > 0 } v ? v : d;
    public string Urls = Env("LR_URLS", "http://localhost:5080");
    public string DataDir = Env("LR_DATA", Path.Combine(AppContext.BaseDirectory, "data"));
    /// <summary>"steam" (production) or "dev" (local testing and the scripted beta test only).</summary>
    public string AuthMode = Env("LR_AUTH", "steam");
    public string AdminSteamId = Env("LR_ADMIN_STEAMID", "");
    public string SteamKey = Env("LR_STEAM_KEY", "");
    public string SteamAppId = Env("LR_STEAM_APPID", "");
    /// <summary>Game versions this server stores realms for (each realm version is stored in its own version's format).</summary>
    public string[] Versions = Env("LR_VERSIONS", "alpha3").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public int UploadsPerDay = int.Parse(Env("LR_UPLOADS_PER_DAY", "30"));
    public int RequestsPerMinute = int.Parse(Env("LR_REQUESTS_PER_MINUTE", "600"));
    public int BackupEveryHours = int.Parse(Env("LR_BACKUP_HOURS", "24"));
    /// <summary>Public base for package downloads once a CDN fronts the object store (empty: served by this API).</summary>
    public string PackageBaseUrl = Env("LR_PACKAGE_BASE_URL", "");
    /// <summary>"file" (packages on this machine's disk) or "s3" (an S3-compatible object store).</summary>
    public string Storage = Env("LR_STORAGE", "file");
    public string S3Endpoint = Env("LR_S3_ENDPOINT", ""), S3Bucket = Env("LR_S3_BUCKET", "lightrealm"), S3Region = Env("LR_S3_REGION", "us-east-1"),
                  S3Key = Env("LR_S3_KEY", ""), S3Secret = Env("LR_S3_SECRET", "");
    /// <summary>Read-replica database files, comma-separated (reads that may lag go there).</summary>
    public string[] ReadReplicas = Env("LR_DB_READ", "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    /// <summary>all, api or worker (see Program.cs).</summary>
    public string Role = Env("LR_ROLE", "all");
    /// <summary>Validation worker threads (0 with role "all": uploads are validated inline, in the request).</summary>
    public int ValidateWorkers = int.Parse(Env("LR_VALIDATE_WORKERS", "0"));
    public int RankEveryMinutes = int.Parse(Env("LR_RANK_MINUTES", "5"));
}
