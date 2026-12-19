"""
Phase 6 server scaling, as a script. Runs, on this PC:
  - a fake S3-compatible object store that checks every request's AWS Signature V4 (an independent implementation of
    the signing rules, itself checked against AWS's published signing-key example) and serves its objects publicly
    under /cdn/ like a CDN in front of the bucket;
  - API process A (LR_ROLE=api: queues uploads) and API process B (LR_ROLE=api, reading from a read replica);
  - a worker process (LR_ROLE=worker: validates queued uploads, ranking, backups);
all sharing one database and the object store, and plays: sign in on A, use the token on B (stateless API behind a
load balancer), upload through the queue, packages land in the object store and downloads redirect to the CDN, reads
on B come from the replica, delete moves packages to the private area, backup copies the store.
    python Tools/scaletest.py [path to LightrealmServer.dll]
"""
import hashlib, hmac, json, os, shutil, sqlite3, subprocess, sys, tempfile, threading, time, urllib.parse, urllib.request, urllib.error
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = os.path.dirname(os.path.abspath(__file__))
SERVER_DIR = os.path.dirname(HERE)
GAME_REALMS = os.path.join(SERVER_DIR, "..", "Lightrealm", "Content", "realms")
DLL = sys.argv[1] if len(sys.argv) > 1 else os.path.join(SERVER_DIR, "bin", "Debug", "net8.0", "LightrealmServer.dll")
S3_PORT, A_PORT, B_PORT, W_PORT = 5195, 5196, 5197, 5198
KEY, SECRET, REGION, BUCKET = "AKIDTEST", "testsecretkeytestsecretkey", "us-east-1", "realms"
ADMIN = "76561190000000001"
passed = failed = 0


def check(name, ok, detail=""):
    global passed, failed
    if ok: passed += 1
    else: failed += 1
    print(("PASS " if ok else "FAIL ") + name + (f"  ({detail})" if detail and not ok else ""))


# ---------------------------------------------------------------- SigV4, independently
def _hmac(k, s): return hmac.new(k, s.encode(), hashlib.sha256).digest()
def signing_key(secret, date, region, service):
    k = _hmac(("AWS4" + secret).encode(), date); k = _hmac(k, region); k = _hmac(k, service); return _hmac(k, "aws4_request")
def uri_encode(s, keep_slash):
    safe = "-_.~" + ("/" if keep_slash else "")
    return urllib.parse.quote(s, safe=safe)


class FakeS3(BaseHTTPRequestHandler):
    objects = {}          # key -> bytes
    bad_signatures = 0
    signed_requests = 0

    def log_message(self, *a): pass

    def _verify(self, body):
        auth = self.headers.get("Authorization", "")
        if not auth.startswith("AWS4-HMAC-SHA256 "): return False
        parts = dict(p.strip().split("=", 1) for p in auth[len("AWS4-HMAC-SHA256 "):].split(","))
        cred = parts["Credential"].split("/")
        if cred[0] != KEY: return False
        date, region, service = cred[1], cred[2], cred[3]
        signed = parts["SignedHeaders"].split(";")
        u = urllib.parse.urlsplit(self.path)
        q = urllib.parse.parse_qsl(u.query, keep_blank_values=True)
        cq = "&".join(f"{uri_encode(k, False)}={uri_encode(v, False)}" for k, v in sorted(q))
        payload = hashlib.sha256(body).hexdigest()
        if self.headers.get("x-amz-content-sha256") != payload: return False
        ch = "".join(f"{h}:{self.headers.get(h, '').strip()}\n" for h in signed)
        cpath = uri_encode(urllib.parse.unquote(u.path), True)
        creq = f"{self.command}\n{cpath}\n{cq}\n{ch}\n{';'.join(signed)}\n{payload}"
        sts = f"AWS4-HMAC-SHA256\n{self.headers.get('x-amz-date')}\n{date}/{region}/{service}/aws4_request\n{hashlib.sha256(creq.encode()).hexdigest()}"
        sig = hmac.new(signing_key(SECRET, date, region, service), sts.encode(), hashlib.sha256).hexdigest()
        return hmac.compare_digest(sig, parts["Signature"])

    def _reply(self, code, body=b"", ctype="application/xml"):
        self.send_response(code); self.send_header("Content-Type", ctype); self.send_header("Content-Length", str(len(body))); self.end_headers()
        if self.command != "HEAD": self.wfile.write(body)

    def _handle(self):
        n = int(self.headers.get("Content-Length") or 0)
        body = self.rfile.read(n) if n else b""
        u = urllib.parse.urlsplit(self.path)
        if u.path.startswith("/cdn/"):            # the public CDN side: no signature, GET only
            key = urllib.parse.unquote(u.path[len("/cdn/"):])
            if self.command == "GET" and key in FakeS3.objects: return self._reply(200, FakeS3.objects[key], "application/json")
            return self._reply(404)
        if not self._verify(body):
            FakeS3.bad_signatures += 1
            return self._reply(403, b"<Error><Code>SignatureDoesNotMatch</Code></Error>")
        FakeS3.signed_requests += 1
        path = urllib.parse.unquote(u.path).lstrip("/")
        if not path.startswith(BUCKET): return self._reply(404)
        key = path[len(BUCKET):].lstrip("/")
        if self.command == "PUT": FakeS3.objects[key] = body; return self._reply(200)
        if self.command == "DELETE": FakeS3.objects.pop(key, None); return self._reply(204)
        if self.command == "GET" and key == "":
            prefix = dict(urllib.parse.parse_qsl(u.query)).get("prefix", "")
            items = "".join(f"<Contents><Key>{k}</Key></Contents>" for k in sorted(FakeS3.objects) if k.startswith(prefix))
            return self._reply(200, f'<?xml version="1.0"?><ListBucketResult xmlns="http://s3.amazonaws.com/doc/2006-03-01/"><IsTruncated>false</IsTruncated>{items}</ListBucketResult>'.encode())
        if self.command == "GET": return self._reply(200, FakeS3.objects[key]) if key in FakeS3.objects else self._reply(404)
        return self._reply(405)

    do_GET = do_PUT = do_DELETE = do_HEAD = _handle


# ---------------------------------------------------------------- HTTP helpers
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *a, **k): return None
plain = urllib.request.build_opener(NoRedirect)


def call(port, method, path, body=None, token=None, raw=None, follow=True):
    data = raw.encode() if raw is not None else (json.dumps(body).encode() if body is not None else None)
    req = urllib.request.Request(f"http://localhost:{port}{path}", data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        opener = urllib.request.build_opener() if follow else plain
        with opener.open(req, timeout=30) as r:
            text = r.read().decode()
            return r.status, (json.loads(text) if text and text[0] in "[{" else text), dict(r.headers)
    except urllib.error.HTTPError as e:
        text = e.read().decode()
        try: return e.code, json.loads(text), dict(e.headers)
        except Exception: return e.code, text, dict(e.headers)


def realm(name):
    with open(os.path.join(GAME_REALMS, name), encoding="utf-8") as f: return json.load(f)


def start(port, data, extra):
    env = dict(os.environ, LR_URLS=f"http://localhost:{port}", LR_DATA=data, LR_AUTH="dev", LR_ADMIN_STEAMID=ADMIN, LR_BACKUP_HOURS="0",
               LR_STORAGE="s3", LR_S3_ENDPOINT=f"http://localhost:{S3_PORT}", LR_S3_BUCKET=BUCKET, LR_S3_REGION=REGION, LR_S3_KEY=KEY, LR_S3_SECRET=SECRET,
               LR_PACKAGE_BASE_URL=f"http://localhost:{S3_PORT}/cdn", **extra)
    p = subprocess.Popen(["dotnet", DLL], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    for _ in range(150):
        try:
            if call(port, "GET", "/api/health")[0] == 200: return p
        except Exception: pass
        time.sleep(0.2)
    return p


def wait_job(port, ticket, token):
    for _ in range(150):
        s, b, _ = call(port, "GET", f"/api/uploads/{ticket}", token=token)
        if s != 202: return s, b
        time.sleep(0.2)
    return 202, None


def main():
    # AWS's published example of the signing-key derivation (General Reference, "Signature Version 4 signing key")
    k = signing_key("wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY", "20120215", "us-east-1", "iam").hex()
    check("the test's own SigV4 matches AWS's published signing-key example", k == "f4780e2d9f65fa895f9c67b32ce1baf0b0d8a43505a000a1a9e090d414db404d", k)

    s3 = ThreadingHTTPServer(("localhost", S3_PORT), FakeS3)
    threading.Thread(target=s3.serve_forever, daemon=True).start()
    data = tempfile.mkdtemp(prefix="lrscale_")
    procs = []
    try:
        a = start(A_PORT, data, {"LR_ROLE": "api"}); procs.append(a)
        w = start(W_PORT, data, {"LR_ROLE": "worker", "LR_VALIDATE_WORKERS": "2", "LR_RANK_MINUTES": "1"}); procs.append(w)
        s, h, _ = call(A_PORT, "GET", "/api/health")
        check("API process A is up: role api, S3 storage, CDN, uploads queued", s == 200 and h["role"] == "api" and h["storage"] == "s3" and h["cdn"] and h["queueUploads"], str(h))
        s, h, _ = call(W_PORT, "GET", "/api/health")
        check("the worker process is up (health only)", s == 200 and h["role"] == "worker", str(h))
        check("the worker serves no API", call(W_PORT, "GET", "/api/realms?list=unrated")[0] == 404)

        s, r, _ = call(A_PORT, "POST", "/api/auth", {"ticket": "dev:76561190000000301"}); tok = r["token"]
        check("sign in on A", s == 200)
        call(A_PORT, "PUT", "/api/me/name", {"name": "Scaler"}, tok)
        s, t, _ = call(A_PORT, "POST", "/api/realms", raw=json.dumps(realm("test_valley.json")), token=tok)
        check("an upload on A is queued for a worker (202 + ticket)", s == 202 and t.get("ticket"), str(t))
        s, r = wait_job(A_PORT, t["ticket"], tok)
        check("a worker validates it and the poll gets the upload's answer", s == 200 and r["list"] == "unrated", f"{s} {r}")
        broken = realm("test-ridge.json"); broken["gateway"] = "nowhere"
        s, t, _ = call(A_PORT, "POST", "/api/realms", raw=json.dumps(broken), token=tok)
        s, r = wait_job(A_PORT, t["ticket"], tok)
        check("a broken realm comes back from the worker refused, with the report", s == 422 and any(i["code"] == "gateway" for i in r["issues"]), f"{s}")
        other = call(A_PORT, "POST", "/api/auth", {"ticket": "dev:76561190000000302"})[1]["token"]
        check("someone else can't read your upload ticket", call(A_PORT, "GET", f"/api/uploads/{t['ticket']}", token=other)[0] == 404)

        key = "packages/test-valley/alpha3/1.json"
        check("the package is in the object store", key in FakeS3.objects)
        check("every request to the store was signed correctly (SigV4)", FakeS3.signed_requests > 0 and FakeS3.bad_signatures == 0, f"{FakeS3.signed_requests} ok, {FakeS3.bad_signatures} bad")

        s, _, hd = call(A_PORT, "GET", "/api/realms/test-valley/package?gameVersion=alpha3", follow=False)
        loc = hd.get("Location", "")
        check("a download redirects to the CDN's immutable URL", s in (302, 307) and loc.endswith("/cdn/" + key), f"{s} {loc}")
        s, pkg, _ = call(A_PORT, "GET", "/api/realms/test-valley/package?gameVersion=alpha3")
        check("following the redirect gives the realm (author filled in)", s == 200 and pkg["id"] == "test-valley" and pkg["author"] == "Scaler")

        # ---- a read replica: a copy of the database taken now (a replica that lags), used by process B
        replica = os.path.join(data, "replica.db")
        src = sqlite3.connect(os.path.join(data, "lightrealm.db")); dst = sqlite3.connect(replica); src.backup(dst); dst.close(); src.close()
        b = start(B_PORT, data, {"LR_ROLE": "api", "LR_DB_READ": replica}); procs.append(b)
        s, h, _ = call(B_PORT, "GET", "/api/health")
        check("API process B is up with one read replica", s == 200 and h["replicas"] == 1, str(h))
        s, me, _ = call(B_PORT, "GET", "/api/me", token=tok)
        check("a token from A works on B (sessions are in the database: any process serves any request)", s == 200 and me["name"] == "Scaler", str(me))

        hollow = realm("test-hollow.json")
        s, t, _ = call(B_PORT, "POST", "/api/realms", raw=json.dumps(hollow), token=tok)
        s, r = wait_job(A_PORT, t["ticket"], tok)
        check("an upload queued on B is answered on A", s == 200, f"{s} {r}")
        ids_a = [x["id"] for x in call(A_PORT, "GET", "/api/realms?list=unrated")[1]["realms"]]
        ids_b = [x["id"] for x in call(B_PORT, "GET", "/api/realms?list=unrated")[1]["realms"]]
        check("A (primary) lists the new realm", "test-hollow" in ids_a, str(ids_a))
        check("B lists from its replica (which hasn't caught up yet)", "test-valley" in ids_b and "test-hollow" not in ids_b, str(ids_b))
        mine_b = [x["id"] for x in call(B_PORT, "GET", "/api/realms?list=mine", token=tok)[1]["realms"]]
        check("your own list reads the primary, so you always see your upload", "test-hollow" in mine_b, str(mine_b))
        src = sqlite3.connect(os.path.join(data, "lightrealm.db")); dst = sqlite3.connect(replica); src.backup(dst); dst.close(); src.close()
        ids_b = [x["id"] for x in call(B_PORT, "GET", "/api/realms?list=unrated")[1]["realms"]]
        check("once the replica catches up, B lists it too", "test-hollow" in ids_b, str(ids_b))

        # ---- many uploads at once: several workers, no job taken twice
        tickets = []
        for i in range(6):
            v = realm("test_valley.json"); v["id"] = f"burst-{i}"; v["name"] = f"Burst Realm {i}"
            tickets.append(call(A_PORT if i % 2 == 0 else B_PORT, "POST", "/api/realms", raw=json.dumps(v), token=tok)[1]["ticket"])
        results = [wait_job(A_PORT, t, tok)[0] for t in tickets]
        check("a burst of uploads through both APIs is all validated", results == [200] * 6, str(results))
        con = sqlite3.connect(os.path.join(data, "lightrealm.db"))
        workers = {r[0] for r in con.execute("SELECT worker FROM upload_jobs WHERE status='done'")}
        versions = con.execute("SELECT COUNT(*) FROM realm_versions WHERE realm_id LIKE 'burst-%'").fetchone()[0]
        con.close()
        check("each burst upload stored exactly once", versions == 6, str(versions))
        check("the work was shared by the worker threads", len(workers) >= 2, str(workers))

        # ---- delete moves packages to the private area of the store
        s, _, _ = call(A_PORT, "DELETE", "/api/realms/test-valley", token=tok)
        check("delete moves the package to the administrator's private area", s == 200 and key not in FakeS3.objects and "private/test-valley/alpha3/1.json" in FakeS3.objects, f"{s}")
        s, _, _ = call(A_PORT, "GET", "/api/realms/test-valley/package?gameVersion=alpha3", follow=False)
        check("a deleted realm's download says gone (410), not a CDN link", s == 410, str(s))

        adm = call(A_PORT, "POST", "/api/auth", {"ticket": "dev:" + ADMIN})[1]["token"]
        call(A_PORT, "PUT", "/api/me/name", {"name": "TheDev"}, adm)
        s, b2, _ = call(A_PORT, "POST", "/api/admin/backup", token=adm)
        backed = s == 200 and os.path.exists(os.path.join(b2["path"], "lightrealm.db")) and os.path.exists(os.path.join(b2["path"], "private", "test-valley", "alpha3", "1.json"))
        check("backup copies the database and the object store", backed, str(b2)[:200])
        s, priv, _ = call(A_PORT, "GET", "/api/admin/deleted/test-valley?gameVersion=alpha3&version=1", token=adm)
        check("the administrator can still read the private copy from the store", s == 200 and "test-valley" in str(priv)[:400])

        # ---- the phase 6 gate: the administrator puts the Official realms on the server
        offdir = tempfile.mkdtemp(prefix="lroff_")
        for f in ("test-ridge.json", "test-hollow.json"):
            r = realm(f); r["id"] = "official-" + r["id"]; r["version"] = 1
            with open(os.path.join(offdir, f), "w", encoding="utf-8") as fh: json.dump(r, fh)
        tool = os.path.join(HERE, "publish_official.py")
        run1 = subprocess.run([sys.executable, tool, "--server", f"http://localhost:{A_PORT}", "--dev-ticket", "dev:" + ADMIN, offdir], capture_output=True, text=True, timeout=120)
        check("publish_official.py puts the Official realms on the server (through the worker queue)", run1.returncode == 0 and "2 published" in run1.stdout, run1.stdout[-300:] + run1.stderr[-300:])
        run2 = subprocess.run([sys.executable, tool, "--server", f"http://localhost:{A_PORT}", "--dev-ticket", "dev:" + ADMIN, offdir], capture_output=True, text=True, timeout=120)
        check("running it again skips realms already up to date", "0 published, 2 already up to date" in run2.stdout, run2.stdout[-300:])
        run3 = subprocess.run([sys.executable, tool, "--server", f"http://localhost:{A_PORT}", "--dev-ticket", "dev:76561190000000301", offdir], capture_output=True, text=True, timeout=60)
        check("only the administrator can run it", run3.returncode != 0 and "administrator" in (run3.stdout + run3.stderr))
        src = sqlite3.connect(os.path.join(data, "lightrealm.db")); dst = sqlite3.connect(replica); src.backup(dst); dst.close(); src.close()   # replication catches up
        live = [x["id"] for x in call(B_PORT, "GET", "/api/realms?list=official")[1]["realms"]]
        s, pkg, _ = call(B_PORT, "GET", "/api/realms/official-test-ridge/package?gameVersion=alpha3")
        check("Official realms are live: listed and downloadable (via the CDN) from any API process", {"official-test-ridge", "official-test-hollow"} <= set(live) and s == 200 and pkg["id"] == "official-test-ridge", f"{live} {s}")
        shutil.rmtree(offdir, ignore_errors=True)
    finally:
        for p in procs:
            p.terminate()
            try: p.wait(10)
            except Exception: p.kill()
        s3.shutdown()
        shutil.rmtree(data, ignore_errors=True)
    print(f"\nscaletest: {passed} passed, {failed} failed")
    sys.exit(0 if failed == 0 else 1)


if __name__ == "__main__":
    main()
