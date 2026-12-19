"""
Puts the Official realms on the server: uploads every realm in a folder (by default the game's shipped
Content/realms) as the administrator, with official=true. Realms already on the server at the same or a newer
version are skipped; raise a realm's "version" to publish an update. The game's realm browser then downloads them
into every player's Official list (the shipped copies stay as the fallback when the server can't be reached).

    python Tools/publish_official.py --server https://realms.example.com --token <admin session token> [folder]
    python Tools/publish_official.py --server http://localhost:5080 --dev-ticket dev:<admin steam id> [folder]

--dev-ticket only works against a server in dev sign-in mode (LR_AUTH=dev). In production, sign in from the game as
the administrator and use the Realm Creator's Upload (it offers Official), or pass the session token.
"""
import argparse, glob, json, os, sys, urllib.request, urllib.error

HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT = os.path.join(HERE, "..", "..", "Lightrealm", "Content", "realms")


def call(base, method, path, token=None, body=None, raw=None):
    data = raw.encode() if raw is not None else (json.dumps(body).encode() if body is not None else None)
    req = urllib.request.Request(base.rstrip("/") + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=60) as r:
            t = r.read().decode(); return r.status, (json.loads(t) if t[:1] in "[{" else t)
    except urllib.error.HTTPError as e:
        t = e.read().decode()
        try: return e.code, json.loads(t)
        except Exception: return e.code, t


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("folder", nargs="?", default=DEFAULT)
    ap.add_argument("--server", required=True)
    ap.add_argument("--token")
    ap.add_argument("--dev-ticket")
    ap.add_argument("--name", default="TheDev", help="administrator's Lightrealm name, if not set yet")
    a = ap.parse_args()
    token = a.token
    if not token:
        if not a.dev_ticket: sys.exit("Give --token (production) or --dev-ticket (dev server).")
        s, r = call(a.server, "POST", "/api/auth", body={"ticket": a.dev_ticket})
        if s != 200: sys.exit(f"Sign-in failed: {s} {r}")
        token = r["token"]
    s, me = call(a.server, "GET", "/api/me", token)
    if s != 200 or me.get("role") != "admin": sys.exit(f"That account isn't the administrator ({s} {me}).")
    if not me.get("name"): call(a.server, "PUT", "/api/me/name", token, {"name": a.name})

    published = skipped = failed = 0
    for path in sorted(glob.glob(os.path.join(a.folder, "*.json"))):
        with open(path, encoding="utf-8") as f: text = f.read()
        rid = json.loads(text).get("id")
        s, r = call(a.server, "POST", "/api/realms?official=true", token, raw=text)
        if s == 202:   # queued for a validation worker
            import time
            for _ in range(300):
                time.sleep(0.2)
                s, r = call(a.server, "GET", f"/api/uploads/{r['ticket']}", token)
                if s != 202: break
        if s == 200: published += 1; print(f"published  {rid} v{r['version']} -> {r['list']}")
        elif s == 409: skipped += 1; print(f"up to date {rid} ({r.get('error')})")
        else: failed += 1; print(f"FAILED     {rid}: {s} {r if isinstance(r, str) else r.get('error')}")
    s, lst = call(a.server, "GET", "/api/realms?list=official")
    live = [x["id"] for x in lst.get("realms", [])] if s == 200 else []
    print(f"\n{published} published, {skipped} already up to date, {failed} failed. Official realms live on the server: {', '.join(live) or 'none'}")
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
