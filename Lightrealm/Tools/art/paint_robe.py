"""Repaint the robe's lower half in character_sheet_idle.png (robe female (4,10), robe male (5,10)).
The old art was split into two trouser legs below the sash; this closes it into one A-line skirt with folds.
The upper half (bodice, sleeve) is kept. Grayscale (tinted in game). Run once on the sheet.
usage: python Tools/art/paint_robe.py [sheet.png]"""
import sys
from PIL import Image

path = sys.argv[1] if len(sys.argv) > 1 else "Content/character art/character_sheet_idle.png"
im = Image.open(path).convert("RGBA")
CW, CH = 51, 50
OL, D, M, L, H = 30, 62, 92, 120, 150

def repaint(col, row):
    ox, oy = col * CW, row * CH
    on = lambda x, y: im.getpixel((ox + x, oy + y))[3] >= 128
    rows = [y for y in range(50) if any(on(x, y) for x in range(50))]
    bottom = max(rows)
    # the sash: the first row (from the top) that spans the full width below the sleeve, found as the widest row in 33..38
    sash = max(range(33, 39), key=lambda y: sum(on(x, y) for x in range(50)))
    top = sash + 2   # the skirt starts under the sash
    xl = min(x for y in range(top, bottom + 1) for x in range(50) if on(x, y) and x < 28)
    xr = max(x for x in range(50) if on(x, top))
    # clear the old lower half
    for y in range(top, 50):
        for x in range(50): im.putpixel((ox + x, oy + y), (0, 0, 0, 0))
    n = bottom - top
    for i, y in enumerate(range(top, bottom + 1)):
        a = xl + max(0, (n - i) // 4)          # back edge flares out towards the hem
        b = xr + i // 3                         # front edge flares out
        for x in range(a, b + 1):
            if x == a or x == b or y == bottom: g = OL
            else:
                f = (x - a) / max(1, b - a)
                g = D if f < .3 else M if f < .7 else L
                if (x - a) in ((b - a) // 3, (2 * (b - a)) // 3) and i > 1: g = D   # folds
                if y == bottom - 1 and x % 2 == 0: g = H if f > .5 else M          # hem trim
                if i == 0: g = H if f > .4 else L                                    # the sash
            im.putpixel((ox + x, oy + y), (g, g, g, 255))
    print(f"robe ({col},{row}): sash {sash}, skirt {top}-{bottom}, x {xl}-{xr}")

repaint(4, 10)
repaint(5, 10)
im.save(path)
