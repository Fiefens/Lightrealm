"""Build 16x16 item-grid weapon icons from the rig lab's WART pixel dump.
usage: make_icons.py wart.json itemgrid_in.png itemgrid_out.png [preview.png]
Each held weapon is turned 45 deg clockwise (tip to the upper right, like the old icons), scaled to fit the cell,
shaded with WSH and given the 1px dark outline the held art has. Every other cell of the sheet is copied unchanged."""
import json, math, sys
from collections import Counter
from PIL import Image

CELL = 16
NAME_TO_ITEM = {"battleaxe": "battle axe", "warhammer": "war hammer"}
GRID = {  # ItemIndex in Game1.cs (column, row)
 "battle axe": (5,0), "chain": (6,2), "dagger": (3,3), "flail": (6,3), "greataxe": (2,4), "knife": (0,5),
 "longsword": (3,6), "mace": (4,6), "pickaxe": (2,7), "pike": (3,7), "rapier": (6,7), "scourge": (2,9),
 "scythe": (4,9), "shield": (6,9), "shortsword": (2,10), "shovel": (3,10), "spear": (7,11), "staff": (1,12),
 "war hammer": (2,13), "whip": (5,13)}
UPRIGHT = {"shield"}          # drawn as-is, not turned
MAXK = math.sqrt(2)           # one source pixel -> one diagonal step at most

def shear(pts):
    """Pixel-art 45 deg turn: (x,y)->(x-y, x+y). 1px lines stay 1px; the checkerboard gaps are filled after."""
    cells = {(q["x"] - q["y"], q["x"] + q["y"]): (q["s"], q["ol"]) for q in pts}
    xs = [p[0] for p in cells]; ys = [p[1] for p in cells]
    for X in range(min(xs), max(xs) + 1):
        for Y in range(min(ys), max(ys) + 1):
            if (X + Y) % 2 == 0 or (X, Y) in cells: continue
            for a, b in (((X-1, Y), (X+1, Y)), ((X, Y-1), (X, Y+1))):
                if a in cells and b in cells:
                    (sa, oa), (sb, ob) = cells[a], cells[b]
                    cells[(X, Y)] = (max(sa, sb) if abs(sa - sb) <= 1 else min(sa, sb), oa or ob); break
    return cells

def compress(pts, keep):
    """Drop rows from runs of one-pixel rows (bare haft, lash, chain), keeping `keep` of each run.
    Kept lash pixels may shift at most 1px sideways per row so the line stays connected."""
    rows = {}
    for q in pts: rows.setdefault(q["y"], []).append(q)
    ys = sorted(rows); thin = lambda y: len(rows[y]) == 1
    out, ny, i = [], 0, 0
    while i < len(ys):
        if not thin(ys[i]):
            out += [dict(q, y=ny) for q in rows[ys[i]]]; ny += 1; i += 1; continue
        j = i
        while j < len(ys) and thin(ys[j]): j += 1
        run = ys[i:j]; n = max(1, round(len(run) * keep)); px = None
        pick = sorted({0, len(run) - 1} | {int(t * len(run) / n) for t in range(n)}) if n > 1 else [len(run) - 1]
        for r in pick:
            q = rows[run[r]][0]; x = q["x"] if px is None else max(px - 1, min(px + 1, q["x"]))
            out.append(dict(q, x=x, y=ny)); ny += 1; px = x
        i = j
    return out

def downscale(pts, s):
    """Nearest resample of the upright art by s (<1); column 0 (the shaft) always survives."""
    src = {(q["x"], q["y"]): q for q in pts}; xs = [q["x"] for q in pts]; ys = [q["y"] for q in pts]
    out = []
    for ty in range(math.floor(min(ys) * s), math.ceil(max(ys) * s) + 1):
        for tx in range(math.floor(min(xs) * s), math.ceil(max(xs) * s) + 1):
            q = src.get((round(tx / s), round(ty / s)))
            if q: out.append(dict(q, x=tx, y=ty))
    return out

def outline(cells):
    out = dict(cells)
    for (X, Y), (s, ol) in cells.items():
        if not ol: continue
        for dx, dy in ((1,0),(-1,0),(0,1),(0,-1)):
            if (X+dx, Y+dy) not in out: out[(X+dx, Y+dy)] = (1, False)
    return out

def fits(c):
    xs = [p[0] for p in c]; ys = [p[1] for p in c]
    return max(xs) - min(xs) < CELL and max(ys) - min(ys) < CELL

def build(pts, rot):
    note = "upright"
    if not rot: c = outline({(q["x"], q["y"]): (q["s"], q["ol"]) for q in pts})
    else:
        # shorten hafts a little first, then shrink a little, then shorten hard, then shrink as needed
        plan = [(k / 20, 1.0) for k in range(20, 4, -1)] + [(0.25, s / 20) for s in range(19, 13, -1)]
        plan += [(k / 20, 0.7) for k in range(4, 0, -1)] + [(0.05, s / 20) for s in range(13, 5, -1)]
        for keep, s in plan:
            p = compress(pts, keep)
            if s < 1: p = downscale(p, s)
            c = outline(shear(p))
            if fits(c): break
        note = f"haft kept {keep:.2f}, scale {s:.2f}"
    xs = [p[0] for p in c]; ys = [p[1] for p in c]
    ox = (CELL - 1 - (max(xs) + min(xs))) // 2; oy = (CELL - (max(ys) + min(ys))) // 2
    oy = min(oy, CELL - 1 - max(ys)); ox = max(ox, -min(xs))
    return {(X + ox, Y + oy): s for (X, Y), (s, _) in c.items()}, note

def main():
    d = json.load(open(sys.argv[1])); wsh = d["WSH"]
    sheet = Image.open(sys.argv[2]).convert("RGBA")
    for name, pts in d["weapons"].items():
        item = NAME_TO_ITEM.get(name, name); cx, cy = GRID[item]
        px, note = build(pts, name not in UPRIGHT)
        icon = Image.new("RGBA", (CELL, CELL), (0,0,0,0))
        for (X, Y), s in px.items():
            assert 0 <= X < CELL and 0 <= Y < CELL, (name, X, Y)
            icon.putpixel((X, Y), (wsh[s],)*3 + (255,))
        sheet.paste(icon, (cx*CELL, cy*CELL))
        print(f"{name:11s} -> {item:11s} cell ({cx},{cy}) {note}")
    sheet.save(sys.argv[3])

if __name__ == "__main__": main()
