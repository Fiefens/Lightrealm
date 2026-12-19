"""Compare two determinism runs (LIGHTREALM_UITEST=determinism, see Tests/DeterminismTest.cs).

Usage: python detcompare.py A B
  A, B: the LIGHTREALM_DET_OUT prefixes of the two runs (A.txt, A.0.txt, ...).

Prints each step's hash side by side, then for the first step that differs: the world line, and the entities and
fields that differ (grouped by entity type and field name, so the cause is easy to spot).
"""
import sys
from collections import Counter

a, b = sys.argv[1], sys.argv[2]


def steps(prefix):
    out = []
    for line in open(prefix + '.txt', encoding='utf-8'):
        line = line.rstrip('\n')
        if ':' in line and line.split(' ')[0].isdigit() and 'hash=' in line:
            n = int(line.split(' ')[0])
            out.append((n, line))
    return out


sa, sb = steps(a), steps(b)
first = None
for (na, la), (nb, lb) in zip(sa, sb):
    ha, hb = la.rsplit('hash=', 1)[-1], lb.rsplit('hash=', 1)[-1]
    same = ha == hb
    print(('   same  ' if same else '>> DIFF  ') + la)
    if not same:
        print('          ' + lb)
    if not same and first is None:
        first = na
if len(sa) != len(sb):
    print(f'step counts differ: {len(sa)} vs {len(sb)}')
if first is None:
    print('\nAll compared steps are identical.')
    sys.exit(0)


def load(prefix, n):
    d = {}
    head = []
    for line in open(f'{prefix}.{n}.txt', encoding='utf-8'):
        line = line.rstrip('\n')
        if line.startswith(('WORLD', 'SAID', 'PLAYER')):
            head.append(line)
            continue
        key = line.split(' ', 1)[0]
        d[key] = line
    return head, d


def fields(line):
    parts = line.split(' ')
    out = {}
    for p in parts[2:]:
        if '=' in p:
            k, v = p.split('=', 1)
            out[k] = v
    return parts[1] if len(parts) > 1 else '?', out


print(f'\n==== first difference at step {first} ====')
ha, da = load(a, first)
hb, db = load(b, first)
for x, y in zip(ha, hb):
    if x != y:
        print('A: ' + x[:400])
        print('B: ' + y[:400])
only_a = [k for k in da if k not in db]
only_b = [k for k in db if k not in da]
print(f'entities only in A: {len(only_a)}  only in B: {len(only_b)}')
for k in only_a[:5]:
    print('  A only: ' + da[k][:200])
for k in only_b[:5]:
    print('  B only: ' + db[k][:200])

by_field = Counter()
examples = {}
ndiff = 0
for k in da:
    if k in db and da[k] != db[k]:
        ndiff += 1
        ta, fa = fields(da[k])
        tb, fb = fields(db[k])
        for f in sorted(set(fa) | set(fb)):
            if fa.get(f) != fb.get(f):
                by_field[(ta, f)] += 1
                examples.setdefault((ta, f), (k, fa.get(f), fb.get(f)))
print(f'entities that differ: {ndiff}')
print('differing fields (type.field: how many entities, first example id A -> B):')
for (t, f), c in by_field.most_common(40):
    k, va, vb = examples[(t, f)]
    print(f'  {t}.{f}: {c}   e.g. #{k} {va} -> {vb}')
