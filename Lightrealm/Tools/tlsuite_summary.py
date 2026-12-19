"""Summary for Tools/tlsuite.sh: per run identical / failures / crashes / screens, and screens no run reached."""
import glob, os, re, sys

out = sys.argv[1]
names = sys.argv[2:]

# the screens a multiplayer game can be on (Game1 states players can reach in a session)
EXPECTED = [
    "partyturn", "otherturn", "reaction", "messagereply", "trypickup", "trydrop", "trytake", "tryplace",
    "tradegui", "crafting", "charedit", "partymanagement", "imbuementmanage", "triggerrupture",
    "travelmenu", "gathering", "exposition", "optionsmenu", "dead",
]

allscreens = set()
bad = 0
for n in names:
    d = os.path.join(out, n)
    log = os.path.join(out, n + ".log")
    text = open(log, encoding="utf-8", errors="replace").read() if os.path.exists(log) else ""
    m = re.search(r"(\d+) actions compared across (\d+) copies: (.*)", text)
    same = m.group(0) if m else "no comparison (did it run?)"
    fails, screens, timeline = {}, set(), 0
    for f in glob.glob(os.path.join(d, "*.txt")):
        for line in open(f, encoding="utf-8", errors="replace"):
            if " FAIL " in line or "] FAIL" in line:
                k = re.sub(r"^\[[^]]*\] FAIL (\(again\) )?", "", line.strip())[:140]
                fails[k] = fails.get(k, 0) + 1
            for s in re.findall(r"screen ([a-z]+) \d+", line):
                screens.add(s)
            if "TIMELINE" in line:
                timeline += 1
    crashes = glob.glob(os.path.join(d, "*.crash.txt"))
    allscreens |= screens
    ok = m is not None and "ALL IDENTICAL" in same and not fails and not crashes
    if not ok:
        bad += 1
    print(f"=== {n}: {'PASS' if ok else 'FAIL'}")
    print(f"  {same}")
    print(f"  timeline events {timeline}; screens: {', '.join(sorted(screens))}")
    for k, v in sorted(fails.items(), key=lambda kv: -kv[1])[:8]:
        print(f"  FAIL x{v}: {k}")
    for c in crashes:
        print(f"  CRASH {os.path.basename(c)}")

missing = [s for s in EXPECTED if s not in allscreens]
print()
print(f"suite: {len(names) - bad}/{len(names)} runs passed")
print("screens never reached: " + (", ".join(missing) if missing else "none"))
