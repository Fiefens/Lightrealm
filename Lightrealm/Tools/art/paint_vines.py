"""Paint the druids' vine outfit (male + female) into character_sheet_idle.png at cells (7,11) and (8,11).
Grayscale art (tinted lime green in game). Vines follow the body silhouette of the matching body cell.
usage: python Tools/art/paint_vines.py [sheet.png]"""
import sys, math
from PIL import Image

path = sys.argv[1] if len(sys.argv) > 1 else "Content/character art/character_sheet_idle.png"
im = Image.open(path).convert("RGBA")
CW, CH = 51, 50
OL, DK, MID, HI, LEAF = 38, 92, 140, 196, 170

def body_mask(col, row):
    cell = im.crop((col * CW, row * CH, col * CW + 50, row * CH + 50))
    return {(x, y) for y in range(50) for x in range(50) if cell.getpixel((x, y))[3] >= 128}

def paint(col, row, female, body):
    px = {}
    def put(x, y, g, inside=True):
        if inside and (x, y) not in body: return
        px[(x, y)] = g
    xs = lambda y: sorted(x for (x, yy) in body if yy == y)
    def band(y, wob, g=MID):
        r = xs(y)
        if not r: return
        for x in range(r[0], r[-1] + 1):
            yy = y + (1 if (x + wob) % 5 == 0 else 0)
            put(x, yy, HI if (x + wob) % 3 == 0 else g)
    # hip vine: a twisted double strand round the waist
    band(37, 0); band(38, 2, DK)
    # hanging leaves/tendrils from the hip (modest cover), alternating lengths
    r = xs(39)
    if r:
        for i, x in enumerate(range(r[0], r[-1] + 1)):
            L = 2 + (2 if i % 3 == 1 else 0)
            for d in range(L):
                g = LEAF if d < L - 1 else HI
                if (x + d) % 4 == 0: g = DK
                put(x, 39 + d, g)
    # diagonal vine over the torso: shoulder (back) to hip (front)
    top = min(y for (x, y) in body if 24 <= y <= 26 and (x, y) in body)
    r0, r1 = xs(25), xs(36)
    if r0 and r1:
        x0, y0, x1, y1 = r0[-1] - 1, 25, r1[0] + 1, 36
        n = 40
        for i in range(n + 1):
            t = i / n; x = x0 + (x1 - x0) * t + math.sin(t * 9) * 0.8; y = y0 + (y1 - y0) * t
            X, Y = int(round(x)), int(round(y))
            put(X, Y, MID); put(X + 1, Y, HI if i % 6 < 3 else MID)
        # leaves along it
        for t in (0.25, 0.55, 0.8):
            x = int(round(x0 + (x1 - x0) * t)); y = int(round(y0 + (y1 - y0) * t))
            put(x - 1, y, LEAF); put(x - 2, y - 1, LEAF); put(x - 1, y - 1, HI)
    if female:
        band(29, 1); band(30, 3, DK)
    # tendrils coiled round the shins
    for y, wob in ((45, 1),):
        r = xs(y)
        for x in r:
            if (x + wob + y) % 3 != 2: put(x, y, MID if (x + wob) % 2 else HI)
    # outline: empty neighbours of painted pixels that are outside the body
    for (x, y) in list(px):
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            q = (x + dx, y + dy)
            if q not in px and q not in body: px[q] = OL
    ox, oy = col * CW, row * CH
    for x in range(50):
        for y in range(50): im.putpixel((ox + x, oy + y), (0, 0, 0, 0))
    for (x, y), g in px.items():
        if 0 <= x < 50 and 0 <= y < 50: im.putpixel((ox + x, oy + y), (g, g, g, 255))

paint(7, 11, False, body_mask(0, 0))
paint(8, 11, True, body_mask(1, 0))
im.save(path)
print("painted vine outfit male (7,11), female (8,11)")
