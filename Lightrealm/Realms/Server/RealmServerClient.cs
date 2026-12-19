using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightrealm.Realms.Server
{
    // A realm as the server lists it
    public sealed class ServerRealm
    {
        public string Id, Name, Description, Author, List, Status;
        public int Level; public int? Version;
        public List<string> Tags = new();
        public double? Gameplay, Lore, LevelAccuracy; public int RatingCount;
    }

    public static class RealmServerClient
    {
        public static string BaseUrl = Environment.GetEnvironmentVariable("LIGHTREALM_SERVER") ?? "http://localhost:5080";
        static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
        static string _token;
        public static string Name, Role, LastError = "";
        public static bool SignedIn => _token != null;
        public static bool IsAdmin => Role == "admin";

        public static string Ticket = Environment.GetEnvironmentVariable("LIGHTREALM_STEAM_TICKET") ?? "dev:" + (765611980000000000L + Math.Abs((long)StableHash(Environment.MachineName + Environment.UserName)) % 100000000L);

        static int StableHash(string s) { unchecked { int h = 17; foreach (char c in s) h = h * 31 + c; return h; } }

        // http
        static (int status, JToken body) Send(HttpMethod m, string path, object body = null, string raw = null)
        {
            try
            {
                var req = new HttpRequestMessage(m, BaseUrl.TrimEnd('/') + path);
                if (_token != null)
                {
                    req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _token);
                }
                if (raw != null || body != null)
                {
                    req.Content = new StringContent(raw ?? JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json");
                }
                var resp = Http.Send(req);
                string text = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                JToken j = null;
                try
                {
                    if (text.Length > 0 && (text[0] == '{' || text[0] == '['))
                    {
                        j = JToken.Parse(text);
                    }
                    else
                    {
                        j = new JValue(text);
                    }
                }
                catch
                {
                    j = new JValue(text);
                }
                if (!resp.IsSuccessStatusCode)
                {
                    LastError = (string)j?["error"] ?? $"The server said {(int)resp.StatusCode}.";
                }
                return ((int)resp.StatusCode, j);
            }
            catch (Exception ex) { LastError = "Can't reach the realm server (" + ex.GetType().Name + "). It may be down."; return (0, null); }
        }

        static bool Ok(int s) => s >= 200 && s < 300;

        // account
        public static bool SignIn()
        {
            var (s, b) = Send(HttpMethod.Post, "/api/auth", new { ticket = Ticket });
            if (!Ok(s))
            {
                _token = null;
                return false;
            }
            _token = (string)b["token"]; Name = (string)b["name"]; Role = (string)b["role"];
            return true;
        }

        public static void SignOut() { _token = null; Name = Role = null; }

        public static bool EnsureSignedIn() => SignedIn || SignIn();

        public static bool SetName(string name)
        {
            if (!EnsureSignedIn())
            {
                return false;
            }
            var (s, _) = Send(HttpMethod.Put, "/api/me/name", new { name });
            if (Ok(s))
            {
                Name = name.Trim();
            }
            return Ok(s);
        }

        // uploading
        public sealed class UploadResult { public bool Ok; public string Message = ""; public string List; public bool Rereview; public List<string> Issues = new(); }

        public static UploadResult Upload(RealmBlueprint bp, bool official = false)
        {
            var r = new UploadResult();
            if (!EnsureSignedIn())
            {
                r.Message = LastError;
                return r;
            }
            var (s, b) = Send(HttpMethod.Post, "/api/realms" + (official ? "?official=true" : ""), raw: RealmPackage.ToJson(bp, indented: false));
            // a busy server queues the upload for a validation worker
            if (s == 202 && (string)b?["ticket"] is { } ticket)
            {
                var until = DateTime.UtcNow.AddSeconds(60);
                while (s == 202 && DateTime.UtcNow < until)
                {
                    System.Threading.Thread.Sleep(300);
                    (s, b) = Send(HttpMethod.Get, "/api/uploads/" + Uri.EscapeDataString(ticket));
                }
                if (s == 202)
                {
                    r.Message = "The server is still checking the realm; look for it in your list later.";
                    return r;
                }
            }
            r.Ok = Ok(s);
            if (b?["issues"] is JArray issues)
            {
                r.Issues = issues.Select(i => $"{(string)i["severity"]} {(string)i["where"]}: {(string)i["message"]}").ToList();
            }
            if (r.Ok)
            {
                r.List = (string)b["list"]; r.Rereview = (bool?)b["rereview"] ?? false;
                r.Message = r.Rereview ? $"Uploaded version {bp.Version}. It was Published, so it waits for re-review; players get the published version meanwhile."
                                       : $"Uploaded version {bp.Version} to {(r.List == "official" ? "Official" : "Unrated")}.";
                _uploaded[bp.Id] = r.List + " v" + bp.Version;
            }
            else
            {
                r.Message = LastError + (r.Issues.Count > 0 ? " " + string.Join("; ", r.Issues.Where(i => i.StartsWith("Error")).Take(3)) : "");
            }
            return r;
        }

        static readonly Dictionary<string, string> _uploaded = new();
        public static string UploadStatus(string id) => _uploaded.TryGetValue(id ?? "", out var s) ? "on the server: " + s : "";

        public static bool DeleteOnServer(string id)
        {
            if (!EnsureSignedIn())
            {
                return false;
            }
            return Ok(Send(HttpMethod.Delete, "/api/realms/" + Uri.EscapeDataString(id)).status);
        }

        // browsing and downloading
        public static List<ServerRealm> List(RealmList list, string search = "")
        {
            string l = list switch { RealmList.Published => "published", RealmList.Unrated => "unrated", RealmList.Official => "official", _ => "mine" };
            if (l == "mine")
            {
                EnsureSignedIn();
            }
            var (s, b) = Send(HttpMethod.Get, $"/api/realms?list={l}&gameVersion={Uri.EscapeDataString(Game1.Version)}&q={Uri.EscapeDataString(search ?? "")}");
            if (!Ok(s))
            {
                return null;
            }
            return ((JArray)b["realms"]).Select(x => new ServerRealm
            {
                Id = (string)x["id"], Name = (string)x["name"], Description = (string)x["description"], Author = (string)x["author"], List = (string)x["list"],
                Status = (string)x["status"], Level = (int?)x["level"] ?? 1, Version = (int?)x["version"], Tags = x["tags"]?.ToObject<List<string>>() ?? new(),
                Gameplay = (double?)(x["ratings"] as JObject)?["gameplay"], Lore = (double?)(x["ratings"] as JObject)?["lore"], LevelAccuracy = (double?)(x["ratings"] as JObject)?["levelAccuracy"], RatingCount = (int?)(x["ratings"] as JObject)?["count"] ?? 0,
            }).ToList();
        }

        static string CacheFolder(RealmList list) => list == RealmList.Official ? Path.Combine(RealmLibrary.DataFolder, "cache", "official") : RealmLibrary.Folder(list);

        public static bool Download(ServerRealm r, RealmList list)
        {
            var (s, b) = Send(HttpMethod.Get, $"/api/realms/{Uri.EscapeDataString(r.Id)}/package?gameVersion={Uri.EscapeDataString(Game1.Version)}");
            if (!Ok(s))
            {
                if (s == 410)
                {
                    RemoveFromCache(r.Id);
                }
                return false;
            }
            try
            {
                var bp = RealmPackage.Parse(b.ToString(Formatting.None));
                if (bp.Id != r.Id)
                {
                    LastError = "The server sent a different realm.";
                    return false;
                }
                foreach (var other in new[] { RealmList.Published, RealmList.Unrated, RealmList.Official }.Where(x => x != list)) DeleteCached(other, r.Id);
                RealmPackage.Save(bp, Path.Combine(CacheFolder(list), Safe(r.Id) + ".json"));
                return true;
            }
            catch (Exception ex) { LastError = "The downloaded realm isn't valid: " + ex.Message; return false; }
        }

        public static int Refresh(RealmList list)
        {
            var remote = List(list);
            if (remote == null)
            {
                return -1;
            }
            int got = 0;
            var local = RealmLibrary.List(list).Where(e => e.Path.StartsWith(CacheFolder(list))).ToDictionary(e => e.Id, e => e);
            foreach (var r in remote)
            {
                if (local.TryGetValue(r.Id, out var e) && e.Version == r.Version && e.Playable)
                {
                    local.Remove(r.Id);
                    continue;
                }
                if (Download(r, list))
                {
                    got++;
                }
                local.Remove(r.Id);
            }
            foreach (var gone in local.Keys) DeleteCached(list, gone);   // not on the server any more
            return got;
        }

        static string Safe(string id) => new string((id ?? "").Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_').ToArray());
        static void DeleteCached(RealmList list, string id)
        {
            var f = Path.Combine(CacheFolder(list), Safe(id) + ".json");
            if (File.Exists(f))
            {
                File.Delete(f);
            }
        }
        static void RemoveFromCache(string id) { foreach (var l in new[] { RealmList.Published, RealmList.Unrated, RealmList.Official }) DeleteCached(l, id); }

        public static bool IsFromServer(string realmId) =>
            new[] { RealmList.Published, RealmList.Unrated, RealmList.Official }.Any(l => File.Exists(Path.Combine(CacheFolder(l), Safe(realmId) + ".json")));

        // playing
        public static bool Complete(string realmId, int version) => EnsureSignedIn() && Ok(Send(HttpMethod.Post, $"/api/realms/{Uri.EscapeDataString(realmId)}/complete", new { version }).status);

        public static bool Rate(string realmId, int gameplay, int lore, int levelAccuracy) =>
            EnsureSignedIn() && Ok(Send(HttpMethod.Post, $"/api/realms/{Uri.EscapeDataString(realmId)}/rating", new { gameplay, lore, levelAccuracy }).status);

        public static bool Report(string realmId, string reason) => EnsureSignedIn() && Ok(Send(HttpMethod.Post, "/api/reports", new { realmId, reason }).status);

        public static ServerRealm Meta(string id)
        {
            var (s, x) = Send(HttpMethod.Get, "/api/realms/" + Uri.EscapeDataString(id));
            if (!Ok(s))
            {
                return null;
            }
            return new ServerRealm { Id = (string)x["id"], Name = (string)x["name"], List = (string)x["list"], Level = (int?)x["level"] ?? 1, Version = (int?)x["version"], RatingCount = (int?)(x["ratings"] as JObject)?["count"] ?? 0, Gameplay = (double?)(x["ratings"] as JObject)?["gameplay"] };
        }

        // settings
        static string SettingsFile => Path.Combine(RealmLibrary.DataFolder, "server.json");
        static bool? _showUnrated;
        // Unrated realms are opt-in, after the disclaimer
        public static bool ShowUnrated
        {
            get
            {
                if (_showUnrated == null)
                {
                    try { _showUnrated = File.Exists(SettingsFile) && (bool?)JObject.Parse(File.ReadAllText(SettingsFile))["showUnrated"] == true; } catch { _showUnrated = false; }
                }
                return _showUnrated.Value;
            }
            set { _showUnrated = value; try { Directory.CreateDirectory(RealmLibrary.DataFolder); File.WriteAllText(SettingsFile, new JObject { ["showUnrated"] = value }.ToString()); } catch { } }
        }
        public static string UnratedDisclaimer => Loc.En("realm_server_client.unrated_disclaimer");
    }
}
