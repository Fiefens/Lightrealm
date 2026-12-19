"""Compares the world fingerprints each multiplayer copy logged after every action ("PRINT seq value" lines).
Usage: python mpcompare.py OUT_DIR   (reads host.txt and join*.txt)"""
import glob, os, re, sys

out = sys.argv[1]
files = [os.path.join(out, "host.txt")] + sorted([f for f in glob.glob(os.path.join(out, "join*.txt")) if re.search(r"join[0-9]+[.]txt$", f)])
prints = {}
for f in files:
    if not os.path.exists(f):
        continue
    d = {}
    for line in open(f, encoding="utf-8", errors="replace"):
        m = re.search(r"PRINT (\d+) (\S+)", line)
        if m:
            d[int(m.group(1))] = m.group(2)
    prints[os.path.basename(f)] = d

if not prints:
    print("no logs"); sys.exit(1)
names = list(prints)
all_seqs = sorted(set().union(*[set(d) for d in prints.values()]))
bad = 0
for s in all_seqs:
    vals = {n: prints[n].get(s) for n in names}
    present = {n: v for n, v in vals.items() if v is not None}
    if len(set(present.values())) > 1:
        bad += 1
        if bad <= 10:
            print(f"MISMATCH after action #{s}: " + ", ".join(f"{n}={v}" for n, v in vals.items()))
    missing = [n for n, v in vals.items() if v is None]
    if missing and bad <= 10:
        print(f"  (#{s} not reported by {', '.join(missing)})")
print(f"{len(all_seqs)} actions compared across {len(names)} copies: " + ("ALL IDENTICAL" if bad == 0 else f"{bad} MISMATCHED"))
