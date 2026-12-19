"""
The phase 5 gate as a script: a private beta of creators uploads, rates and moderates realms on a real server.
Starts LightrealmServer (dev sign-in, a fresh data folder), plays the scenario over HTTP, prints PASS/FAIL lines.
    python Tools/betatest.py [path to LightrealmServer.dll]
"""
import json, os, shutil, subprocess, sys, tempfile, time, urllib.request, urllib.error

HERE = os.path.dirname(os.path.abspath(__file__))
SERVER_DIR = os.path.dirname(HERE)
GAME_REALMS = os.path.join(SERVER_DIR, "..", "Lightrealm", "Content", "realms")
DLL = sys.argv[1] if len(sys.argv) > 1 else os.path.join(SERVER_DIR, "bin", "Debug", "net8.0", "LightrealmServer.dll")
PORT = 5091
BASE = f"http://localhost:{PORT}"
ADMIN = "76561190000000001"
passed = failed = 0


def check(name, ok, detail=""):
    global passed, failed
    if ok: passed += 1
    else: failed += 1
    print(("PASS " if ok else "FAIL ") + name + (f"  ({detail})" if detail and not ok else ""))


def call(method, path, body=None, token=None, raw=None):
    data = raw.encode() if raw is not None else (json.dumps(body).encode() if body is not None else None)
    req = urllib.request.Request(BASE + path, data=data, method=method)
    req.add_header("Content-Type", "application/json")
    if token: req.add_header("Authorization", "Bearer " + token)
    try:
        with urllib.request.urlopen(req, timeout=30) as r:
            text = r.read().decode()
            return r.status, (json.loads(text) if text and text[0] in "[{" else text)
    except urllib.error.HTTPError as e:
        text = e.read().decode()
        try: return e.code, json.loads(text)
        except Exception: return e.code, text


def realm(name):
    with open(os.path.join(GAME_REALMS, name), encoding="utf-8") as f:
        return json.load(f)


def main():
    data = tempfile.mkdtemp(prefix="lrserver_")
    env = dict(os.environ, LR_URLS=BASE, LR_DATA=data, LR_AUTH="dev", LR_ADMIN_STEAMID=ADMIN, LR_UPLOADS_PER_DAY="5", LR_BACKUP_HOURS="0")
    proc = subprocess.Popen(["dotnet", DLL], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.PIPE)
    try:
        for _ in range(100):
            try:
                if call("GET", "/api/health")[0] == 200: break
            except Exception: pass
            time.sleep(0.2)
        s, h = call("GET", "/api/health")
        check("server is up", s == 200 and h["ok"], str(h))
        run()
    finally:
        proc.terminate()
        try: proc.wait(10)
        except Exception: proc.kill()
        shutil.rmtree(data, ignore_errors=True)
    print(f"\nbetatest: {passed} passed, {failed} failed")
    sys.exit(0 if failed == 0 else 1)


def sign_in(steam):
    s, r = call("POST", "/api/auth", {"ticket": "dev:" + steam})
    return r["token"] if s == 200 else None


def run():
    # ---- accounts and names
    check("a forged ticket is refused (Steam IDs are never taken on trust)", call("POST", "/api/auth", {"ticket": "76561190000000002"})[0] == 401)
    admin, alice, bram, moddy, pip, nameless = (sign_in(x) for x in [ADMIN, "76561190000000101", "76561190000000102", "76561190000000103", "76561190000000104", "76561190000000105"])
    s, me = call("GET", "/api/me", token=admin)
    check("the administrator's Steam account signs in as admin", me.get("role") == "admin")
    check("the Steam ID is never shown", "76561190000000001" not in json.dumps(me))
    check("names: set", call("PUT", "/api/me/name", {"name": "Alice"}, alice)[0] == 200)
    check("names: unique ignoring lookalikes (Al1ce)", call("PUT", "/api/me/name", {"name": "AL1CE"}, bram)[0] == 400)
    check("names: reserved words refused (Fi3fens)", call("PUT", "/api/me/name", {"name": "Fi3fens Fan"}, bram)[0] == 400)
    check("names: staff words refused", call("PUT", "/api/me/name", {"name": "Moderator Bob"}, moddy)[0] == 400)
    check("names: 3-20 characters", call("PUT", "/api/me/name", {"name": "Bo"}, bram)[0] == 400)
    check("names: allowed characters only", call("PUT", "/api/me/name", {"name": "Bram!!"}, bram)[0] == 400)
    for t, n in [(bram, "Bramble"), (moddy, "Moddy"), (pip, "Pip"), (admin, "TheDev")]:
        check(f"names: {n}", call("PUT", "/api/me/name", {"name": n}, t)[0] == 200)
    check("names: one change per 30 days", call("PUT", "/api/me/name", {"name": "Alicia"}, alice)[0] == 400)

    # ---- uploads
    valley = realm("test_valley.json"); ridge = realm("test-ridge.json"); hollow = realm("test-hollow.json")
    check("upload needs a Lightrealm name", call("POST", "/api/realms", raw=json.dumps(valley), token=nameless)[0] == 400)
    broken = dict(valley); broken["gateway"] = "nowhere"; broken["id"] = "broken-realm"
    s, r = call("POST", "/api/realms", raw=json.dumps(broken), token=alice)
    check("server-side Validate refuses a broken realm, with the report", s == 422 and any(i["code"] == "gateway" for i in r.get("issues", [])), str(r)[:200])
    check("bad JSON is refused", call("POST", "/api/realms", raw="{not json", token=alice)[0] == 400)
    typed = dict(valley); typed["$type"] = "System.Diagnostics.Process"; typed["id"] = "typed-realm"
    check("automatic type names in a file are refused", call("POST", "/api/realms", raw=json.dumps(typed), token=alice)[0] == 400)
    s, r = call("POST", "/api/realms", raw=json.dumps(valley), token=alice)
    check("Alice uploads The Test Valley to Unrated", s == 200 and r["list"] == "unrated", str(r)[:200])
    check("the same version can't be uploaded twice", call("POST", "/api/realms", raw=json.dumps(valley), token=alice)[0] == 409)
    check("someone else can't overwrite Alice's realm", call("POST", "/api/realms", raw=json.dumps(dict(valley, version=9)), token=bram)[0] == 409)
    ridge_flag = dict(ridge, description=ridge["description"] + " Visit www.example.com for more!")
    s, r = call("POST", "/api/realms", raw=json.dumps(ridge_flag), token=bram)
    check("Bramble's realm uploads, with a link flagged for moderators", s == 200 and r["flags"] > 0, str(r)[:200])
    check("only the administrator can publish Official", call("POST", "/api/realms?official=true", raw=json.dumps(hollow), token=alice)[0] == 403)

    s, r = call("GET", "/api/realms?list=unrated")
    ids = [x["id"] for x in r["realms"]]
    check("the Unrated list has both, with the disclaimer", "test-valley" in ids and "test-ridge" in ids and r["disclaimer"], str(ids))
    check("Unrated is sorted by quality signals", [x["quality"] for x in r["realms"]] == sorted([x["quality"] for x in r["realms"]], reverse=True))
    check("search by level", [x["id"] for x in call("GET", "/api/realms?list=unrated&level=2")[1]["realms"]] == ["test-ridge"])
    check("search by creator", [x["id"] for x in call("GET", "/api/realms?list=unrated&creator=alice")[1]["realms"]] == ["test-valley"])
    s, pkg = call("GET", "/api/realms/test-valley/package?gameVersion=alpha3")
    check("a player downloads the package (author filled in by the server)", s == 200 and pkg["id"] == "test-valley" and pkg["author"] == "Alice")
    check("other game versions get a clear answer", call("GET", "/api/realms/test-valley/package?gameVersion=alpha9")[0] == 404)

    # ---- ratings
    check("rating needs a completion", call("POST", "/api/realms/test-valley/rating", {"gameplay": 5, "lore": 4, "levelAccuracy": 3}, pip)[0] == 400)
    check("completing a realm is recorded", call("POST", "/api/realms/test-valley/complete", {"version": 1}, pip)[0] == 200)
    check("Pip rates it", call("POST", "/api/realms/test-valley/rating", {"gameplay": 5, "lore": 4, "levelAccuracy": 3}, pip)[0] == 200)
    check("rating again replaces the rating (one per account)", call("POST", "/api/realms/test-valley/rating", {"gameplay": 3, "lore": 3, "levelAccuracy": 3}, pip)[0] == 200)
    meta = call("GET", "/api/realms/test-valley")[1]
    check("averages and count", meta["ratings"]["count"] == 1 and meta["ratings"]["gameplay"] == 3, str(meta["ratings"]))
    check("stars are 1 to 5", call("POST", "/api/realms/test-valley/rating", {"gameplay": 6, "lore": 3, "levelAccuracy": 3}, pip)[0] == 400)
    call("POST", "/api/realms/test-valley/complete", {"version": 1}, alice)
    check("creators can't rate their own realm", call("POST", "/api/realms/test-valley/rating", {"gameplay": 5, "lore": 5, "levelAccuracy": 5}, alice)[0] == 400)
    check("reporting a realm", call("POST", "/api/reports", {"realmId": "test-ridge", "reason": "Link to an outside site."}, pip)[0] == 200)

    # ---- moderators
    check("players aren't moderators", call("GET", "/api/mod/queue", token=moddy)[0] == 403)
    check("the administrator elevates a moderator", call("PUT", "/api/admin/accounts/Moddy/role", {"role": "moderator"}, admin)[0] == 200)
    s, q = call("GET", "/api/mod/queue", token=moddy)
    check("the queue shows content flags and reports first", s == 200 and any(x["id"] == "test-ridge" for x in q["contentFlags"]) and len(q["reports"]) == 1)
    check("a moderator sends a realm to the administrator", call("POST", "/api/mod/realms/test-ridge/send", token=moddy)[0] == 200)
    check("a moderator changes a realm's level", call("PUT", "/api/mod/realms/test-valley/level", {"level": 1}, moddy)[0] == 200)
    check("a moderator edits tags", call("PUT", "/api/mod/realms/test-valley/tags", {"tags": "test, starter"}, moddy)[0] == 200 and "starter" in call("GET", "/api/realms/test-valley")[1]["tags"])
    check("a moderator bans Bramble from posting", call("POST", "/api/mod/accounts/Bramble/ban", token=moddy)[0] == 200)
    check("a banned account can't post", call("POST", "/api/realms", raw=json.dumps(dict(ridge, version=2)), token=bram)[0] == 403)
    check("...but can still play (download)", call("GET", "/api/realms/test-valley/package", token=bram)[0] == 200)
    check("a moderator pardons", call("POST", "/api/mod/accounts/Bramble/pardon", token=moddy)[0] == 200 and call("POST", "/api/realms", raw=json.dumps(dict(ridge, version=2)), token=bram)[0] == 200)
    check("moderators can't ban the administrator", call("POST", "/api/mod/accounts/TheDev/ban", token=moddy)[0] == 400)
    rid = [x for x in call("GET", "/api/admin/flagged", token=admin)[1]]
    check("the administrator sees every flagged realm", any(x["id"] == "test-ridge" for x in rid))

    # ---- publishing and re-review
    check("only the administrator publishes", call("POST", "/api/admin/realms/test-valley/publish", token=moddy)[0] == 403)
    check("the administrator publishes The Test Valley", call("POST", "/api/admin/realms/test-valley/publish", token=admin)[0] == 200)
    pub = call("GET", "/api/realms?list=published")[1]["realms"]
    check("it is in Published with its ratings", [x["id"] for x in pub] == ["test-valley"] and pub[0]["ratings"]["count"] == 1)
    v2 = dict(valley, version=2, description=valley["description"] + " Now with more.")
    s, r = call("POST", "/api/realms", raw=json.dumps(v2), token=alice)
    check("updating a Published realm sends it to re-review", s == 200 and r["rereview"], str(r)[:200])
    s, pkg = call("GET", "/api/realms/test-valley/package")
    check("players keep getting the published version meanwhile", pkg["version"] == 1)
    check("re-review is first in the moderators' queue", any(x["id"] == "test-valley" for x in call("GET", "/api/mod/queue", token=moddy)[1]["rereview"]))
    call("POST", "/api/admin/realms/test-valley/publish", token=admin)
    check("republished: the new version is served", call("GET", "/api/realms/test-valley/package")[1]["version"] == 2)
    s, r = call("POST", "/api/realms", raw=json.dumps(dict(valley, version=3)), token=alice)
    check("updating an Unrated realm needs no review", call("POST", "/api/realms", raw=json.dumps(dict(ridge, version=3)), token=bram)[1].get("rereview") is False)

    # ---- removal, reinstatement, deletion
    check("a moderator removes a realm", call("POST", "/api/mod/realms/test-ridge/remove", token=moddy)[0] == 200)
    s, r = call("GET", "/api/realms/test-ridge/package")
    check("a removed realm reads 'this realm was removed, please replace it'", s == 410 and "removed, please replace it" in r["error"])
    check("the administrator reinstates it", call("POST", "/api/admin/realms/test-ridge/reinstate", token=admin)[0] == 200 and call("GET", "/api/realms/test-ridge/package")[0] == 200)
    check("only the creator deletes their realm", call("DELETE", "/api/realms/test-ridge", token=alice)[0] == 403)
    check("Bramble deletes his realm", call("DELETE", "/api/realms/test-ridge", token=bram)[0] == 200 and call("GET", "/api/realms/test-ridge/package")[0] == 410)
    s, copy = call("GET", "/api/admin/deleted/test-ridge?gameVersion=alpha3&version=3", token=admin)
    check("the server keeps a private copy for the administrator", s == 200 and "test-ridge" in json.dumps(copy))
    check("...that nobody else can see", call("GET", "/api/admin/deleted/test-ridge?gameVersion=alpha3&version=3", token=moddy)[0] == 403)

    # ---- official, removing ratings, limits, log, backup
    s, r = call("POST", "/api/realms?official=true", raw=json.dumps(hollow), token=admin)
    check("the administrator publishes an Official realm", s == 200 and r["list"] == "official")
    call("POST", "/api/realms/test-hollow/complete", {"version": 1}, pip)
    check("Official realms aren't rated", call("POST", "/api/realms/test-hollow/rating", {"gameplay": 5, "lore": 5, "levelAccuracy": 5}, pip)[0] == 400)
    rating_id = 1
    check("a moderator removes an abusive rating", call("DELETE", f"/api/mod/ratings/{rating_id}", token=moddy)[0] == 200 and call("GET", "/api/realms/test-valley")[1]["ratings"]["count"] == 0)
    codes = [call("POST", "/api/realms", raw=json.dumps(dict(valley, id=f"spam-{i}", name=f"Spam {i}")), token=pip)[0] for i in range(7)]
    check("per-account upload limit (5 a day)", codes[:5] == [200] * 5 and codes[5] == 429, str(codes))
    log = call("GET", "/api/admin/log", token=admin)[1]
    check("moderation actions are logged", {"ban from posting", "pardon", "remove", "publish", "send"} <= {x["action"] for x in log})
    s, b = call("POST", "/api/admin/backup", token=admin)
    check("backups: database and packages", s == 200 and os.path.exists(os.path.join(b["path"], "lightrealm.db")) and os.path.isdir(os.path.join(b["path"], "packages")))
    check("the administrator edits the reserved words", call("PUT", "/api/admin/reserved", {"words": "fiefens, fefene, revenantentertainment, admin, moderator, staff, official, tilde"}, admin)[0] == 200
          and call("PUT", "/api/me/name", {"name": "Tilde Fan"}, nameless)[0] == 400)


if __name__ == "__main__":
    main()
