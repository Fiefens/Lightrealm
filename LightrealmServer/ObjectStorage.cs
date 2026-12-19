using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace LightrealmServer;

/// <summary>
/// Realm packages in an S3-compatible object store (AWS S3, Cloudflare R2, MinIO, ...), for when one disk isn't
/// enough. LR_STORAGE=s3 with LR_S3_ENDPOINT, LR_S3_BUCKET, LR_S3_REGION, LR_S3_KEY, LR_S3_SECRET. Requests are
/// signed with AWS Signature Version 4; path-style addressing ({endpoint}/{bucket}/{key}).
///
/// Keys mirror FileStorage's layout: packages/{id}/{gameVersion}/{version}.json and private/... . Package keys are
/// immutable (a version is never rewritten), so a CDN in front of the bucket can cache them forever; set
/// LR_PACKAGE_BASE_URL to the CDN's address and the API redirects package downloads there.
/// </summary>
public sealed class S3Storage : IRealmStorage
{
    readonly HttpClient _http;
    readonly Uri _endpoint;
    readonly string _bucket, _region, _key, _secret;

    public S3Storage(string endpoint, string bucket, string region, string accessKey, string secret, HttpMessageHandler handler = null)
    {
        _endpoint = new Uri(endpoint.TrimEnd('/') + "/");
        _bucket = bucket; _region = string.IsNullOrEmpty(region) ? "us-east-1" : region; _key = accessKey; _secret = secret;
        _http = handler == null ? new HttpClient() : new HttpClient(handler);
        _http.Timeout = TimeSpan.FromSeconds(30);
    }

    static string Safe(string s) => new string((s ?? "").Select(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '_').ToArray());
    static string Key(string area, string id, string gv, int v) => $"{area}/{Safe(id)}/{Safe(gv)}/{v}.json";

    public void Put(string id, string gv, int v, string json) => Send(HttpMethod.Put, Key("packages", id, gv, v), Encoding.UTF8.GetBytes(json)).EnsureOk("PUT");
    public string Get(string id, string gv, int v) => GetText(Key("packages", id, gv, v));
    public string GetPrivate(string id, string gv, int v) => GetText(Key("private", id, gv, v));

    public void MoveToPrivate(string id)
    {
        foreach (var key in List($"packages/{Safe(id)}/"))
        {
            var body = Send(HttpMethod.Get, key);
            if (body.Status != HttpStatusCode.OK) continue;
            Send(HttpMethod.Put, "private/" + key.Substring("packages/".Length), body.Bytes).EnsureOk("PUT");
            Send(HttpMethod.Delete, key);
        }
    }

    public void CopyAllTo(string folder)
    {
        foreach (var key in List("packages/").Concat(List("private/")))
        {
            var body = Send(HttpMethod.Get, key);
            if (body.Status != HttpStatusCode.OK) continue;
            var to = Path.Combine(folder, key.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.WriteAllBytes(to, body.Bytes);
        }
    }

    string GetText(string key)
    {
        var r = Send(HttpMethod.Get, key);
        if (r.Status == HttpStatusCode.NotFound) return null;
        r.EnsureOk("GET");
        return Encoding.UTF8.GetString(r.Bytes);
    }

    /// <summary>ListObjectsV2, following continuation tokens.</summary>
    List<string> List(string prefix)
    {
        var keys = new List<string>();
        string token = null;
        do
        {
            var q = new SortedDictionary<string, string>(StringComparer.Ordinal) { ["list-type"] = "2", ["prefix"] = prefix };
            if (token != null) q["continuation-token"] = token;
            var r = Send(HttpMethod.Get, "", null, q);
            r.EnsureOk("LIST");
            var x = XDocument.Parse(Encoding.UTF8.GetString(r.Bytes));
            XNamespace ns = x.Root.Name.Namespace;
            keys.AddRange(x.Root.Elements(ns + "Contents").Select(c => (string)c.Element(ns + "Key")));
            token = (string)x.Root.Element(ns + "IsTruncated") == "true" ? (string)x.Root.Element(ns + "NextContinuationToken") : null;
        } while (token != null);
        return keys;
    }

    // ------------------------------------------------------------------ SigV4

    sealed record Reply(HttpStatusCode Status, byte[] Bytes)
    {
        public void EnsureOk(string what) { if ((int)Status < 200 || (int)Status > 299) throw new IOException($"Object store {what} failed: {(int)Status}"); }
    }

    Reply Send(HttpMethod method, string key, byte[] body = null, SortedDictionary<string, string> query = null, DateTime? now = null)
    {
        var req = Sign(method, key, body, query, now ?? DateTime.UtcNow);
        var resp = _http.Send(req);
        return new Reply(resp.StatusCode, resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult());
    }

    static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();
    static byte[] Hmac(byte[] key, string data) => HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(data));
    static string Sha256Hex(byte[] data) => Hex(SHA256.HashData(data));

    /// <summary>RFC 3986 encoding as SigV4 wants it (keep '/' in paths).</summary>
    static string UriEncode(string s, bool keepSlash)
    {
        var sb = new StringBuilder();
        foreach (byte b in Encoding.UTF8.GetBytes(s))
        {
            char c = (char)b;
            if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_' || c == '.' || c == '~' || (keepSlash && c == '/')) sb.Append(c);
            else sb.Append('%').Append(b.ToString("X2"));
        }
        return sb.ToString();
    }

    public static byte[] SigningKey(string secret, string date, string region, string service)
    {
        var k = Hmac(Encoding.UTF8.GetBytes("AWS4" + secret), date);
        k = Hmac(k, region);
        k = Hmac(k, service);
        return Hmac(k, "aws4_request");
    }

    HttpRequestMessage Sign(HttpMethod method, string key, byte[] body, SortedDictionary<string, string> query, DateTime now)
    {
        body ??= Array.Empty<byte>();
        string path = "/" + (_endpoint.AbsolutePath.Trim('/') is { Length: > 0 } basePath ? basePath + "/" : "") + _bucket + (key.Length > 0 ? "/" + key : "/");
        string canonicalPath = UriEncode(path, true);
        string canonicalQuery = query == null ? "" : string.Join("&", query.Select(kv => UriEncode(kv.Key, false) + "=" + UriEncode(kv.Value, false)));
        string amzDate = now.ToString("yyyyMMdd'T'HHmmss'Z'"), date = now.ToString("yyyyMMdd");
        string payloadHash = Sha256Hex(body);
        string host = _endpoint.IsDefaultPort ? _endpoint.Host : $"{_endpoint.Host}:{_endpoint.Port}";

        string canonicalHeaders = $"host:{host}\nx-amz-content-sha256:{payloadHash}\nx-amz-date:{amzDate}\n";
        const string signedHeaders = "host;x-amz-content-sha256;x-amz-date";
        string canonicalRequest = $"{method.Method}\n{canonicalPath}\n{canonicalQuery}\n{canonicalHeaders}\n{signedHeaders}\n{payloadHash}";
        string scope = $"{date}/{_region}/s3/aws4_request";
        string stringToSign = $"AWS4-HMAC-SHA256\n{amzDate}\n{scope}\n{Sha256Hex(Encoding.UTF8.GetBytes(canonicalRequest))}";
        string signature = Hex(Hmac(SigningKey(_secret, date, _region, "s3"), stringToSign));

        var uri = new Uri($"{_endpoint.Scheme}://{host}{canonicalPath}{(canonicalQuery.Length > 0 ? "?" + canonicalQuery : "")}");
        var req = new HttpRequestMessage(method, uri);
        req.Headers.Host = host;
        req.Headers.TryAddWithoutValidation("x-amz-date", amzDate);
        req.Headers.TryAddWithoutValidation("x-amz-content-sha256", payloadHash);
        req.Headers.TryAddWithoutValidation("Authorization", $"AWS4-HMAC-SHA256 Credential={_key}/{scope}, SignedHeaders={signedHeaders}, Signature={signature}");
        if (method == HttpMethod.Put) req.Content = new ByteArrayContent(body);
        return req;
    }
}
