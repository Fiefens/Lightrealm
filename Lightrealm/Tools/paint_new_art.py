"""Paints the art for the 11-29 playtest additions (Art/NewItemArt.cs, StructureArt.Items) into the content sheets.

Items (16x16, grayscale - the game tints them, NewItemArt.Tint) into the item grid, which grows to 17 rows:
  (2,15) potion flask   (3,15) cult elixir   (4,15) grove gourd   (5,15) fire grenade   (6,15) vine grenade
  (7,15) ship catalog   (0,16) vine outfit   (1,16) cannonball
Furniture (48x48) into the furniture sheet: (4,6) cartography table.
Structures (80x80) appended to structurespritesheet80.png in StructureArt.Items order: cave, shaft, bridge.

Re-running repaints the same cells (idempotent). Backs each PNG up to <name>.bak once.
Usage: python Tools/paint_new_art.py
"""
import math
import os
import random
import shutil
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
CONTENT = os.path.join(HERE, "..", "Content", "playarea")
ITEMS = os.path.join(CONTENT, "items", "itemgrid.png")
FURN = os.path.join(CONTENT, "furniture", "furniture_sheet.png")
STRUCT = os.path.join(CONTENT, "structures", "structurespritesheet80.png")

OUT, DARK, SHADE, BASE, LIGHT, HI = 40, 90, 135, 175, 210, 236


def save(im, p):
    """OneDrive sometimes refuses a direct overwrite: write beside it, then swap."""
    tmp = p + ".tmp.png"
    im.save(tmp)
    os.replace(tmp, p)


def backup(p):
    if not os.path.exists(p + ".bak"):
        shutil.copyfile(p, p + ".bak")


def g(v, a=255):
    v = max(0, min(255, int(v)))
    return (v, v, v, a)


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.px = {}

    def set(self, x, y, v, a=255):
        x, y = int(round(x)), int(round(y))
        if 0 <= x < self.w and 0 <= y < self.h:
            self.px[(x, y)] = g(v, a)

    def get(self, x, y):
        return self.px.get((x, y))

    def rect(self, x0, y0, x1, y1, v):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                self.set(x, y, v)

    def disc(self, cx, cy, r, shade=True, base=BASE):
        for y in range(self.h):
            for x in range(self.w):
                d = math.hypot(x - cx, y - cy)
                if d <= r:
                    # light from the upper left
                    k = ((x - cx) * 0.6 + (y - cy) * 0.8) / max(r, 1)
                    self.set(x, y, base - k * 45 if shade else base)

    def outline(self):
        """A dark 1px outline around everything painted (outside the shape)."""
        add = []
        for (x, y) in list(self.px):
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                n = (x + dx, y + dy)
                if n not in self.px and 0 <= n[0] < self.w and 0 <= n[1] < self.h:
                    add.append(n)
        for n in add:
            self.px[n] = g(OUT)

    def blit(self, im, ox, oy):
        pix = im.load()
        for y in range(self.h):
            for x in range(self.w):
                pix[ox + x, oy + y] = (0, 0, 0, 0)
        for (x, y), c in self.px.items():
            pix[ox + x, oy + y] = c


# ------------------------------------------------------------------ items (16x16)
def flask():
    c = Canvas(16, 16)
    c.disc(8, 10.5, 4.6)
    c.rect(7, 4, 8, 6, LIGHT)          # neck
    c.rect(6, 2, 9, 3, DARK)           # cork
    for x in range(5, 12):             # the liquid line
        if c.get(x, 9):
            c.set(x, 9, HI)
    c.set(6, 8, HI); c.set(6, 9, HI)   # glint
    c.outline()
    return c


def elixir():
    c = Canvas(16, 16)
    c.rect(5, 6, 10, 14, BASE)
    for y in range(6, 15):
        c.set(10, y, SHADE); c.set(9, y, BASE - 15)
    c.rect(6, 5, 9, 5, LIGHT)          # shoulders
    c.rect(7, 3, 8, 4, LIGHT)          # neck
    c.rect(6, 1, 9, 2, DARK)           # stopper
    c.rect(6, 9, 9, 11, HI)            # label
    c.set(7, 10, DARK); c.set(8, 10, DARK)
    c.set(6, 7, HI)
    c.outline()
    return c


def gourd():
    c = Canvas(16, 16)
    c.disc(8, 11, 4.2)
    c.disc(8, 6, 2.6)
    c.rect(8, 2, 8, 3, DARK)           # stem
    for (x, y) in ((9, 2), (10, 1), (11, 1), (10, 2), (11, 2), (12, 2)):
        c.set(x, y, LIGHT)             # the leaf
    c.set(6, 9, HI); c.set(7, 5, HI)
    c.outline()
    return c


def grenade(kind):
    c = Canvas(16, 16)
    c.disc(8, 10, 4.6)
    c.rect(7, 4, 9, 5, DARK)           # cap
    if kind == "fire":
        c.set(9, 3, LIGHT); c.set(10, 2, HI); c.set(10, 1, LIGHT); c.set(11, 2, LIGHT)   # lit fuse
        for (x, y) in ((6, 9), (7, 8), (8, 9), (9, 8), (10, 9), (7, 12), (8, 11), (9, 12)):
            c.set(x, y, HI)            # flame marks
    else:
        c.set(8, 3, LIGHT); c.set(9, 2, LIGHT); c.set(10, 2, LIGHT)                    # a sprout
        for t in range(0, 14):         # a vine wound round it
            a = t / 13 * math.pi * 1.6
            x = 8 + math.cos(a) * 3.6
            y = 10 + math.sin(a) * 2.2 - 1.5 + t * 0.25
            c.set(x, y, DARK)
        c.set(5, 8, HI)
    c.outline()
    return c


def catalog():
    c = Canvas(16, 16)
    c.rect(3, 2, 12, 13, BASE)         # cover
    c.rect(3, 2, 4, 13, DARK)          # spine
    c.rect(5, 13, 12, 13, LIGHT)       # page edges
    c.rect(5, 14, 12, 14, SHADE)
    # a little ship on the cover: hull and a sail
    c.rect(6, 10, 11, 10, DARK)
    c.rect(7, 11, 10, 11, DARK)
    c.rect(8, 4, 8, 9, DARK)           # mast
    for y in range(4, 9):
        for x in range(9, 9 + (y - 3)):
            if x <= 11:
                c.set(x, y, HI)
    c.outline()
    return c


def vine_outfit():
    c = Canvas(16, 16)
    # a wrap across the torso and hips, with leaves
    for y in range(2, 15):
        half = 4 if y < 9 else 3
        for x in range(8 - half, 8 + half):
            if (x + y) % 3 != 0:
                c.set(x, y, BASE if (x + 2 * y) % 5 else SHADE)
    for (x, y) in ((3, 3), (12, 3), (2, 4), (13, 4), (4, 9), (11, 10), (6, 14), (10, 14)):
        c.set(x, y, LIGHT)             # leaves sticking out
    for y in range(3, 14, 3):
        c.set(8, y, HI)
    c.outline()
    return c


def cannonball():
    c = Canvas(16, 16)
    c.disc(8, 8.5, 5.2, base=SHADE)
    c.set(6, 6, HI); c.set(7, 6, LIGHT); c.set(6, 7, LIGHT)
    c.outline()
    return c


# ------------------------------------------------------------------ furniture (48x48)
def cartography_table():
    c = Canvas(48, 48)
    c.rect(9, 2, 38, 2, 176)           # table top (front view, like the plain table)
    c.rect(9, 3, 38, 4, 150)
    c.rect(9, 5, 38, 6, 126)
    c.rect(9, 7, 38, 7, 84)
    c.rect(10, 8, 12, 21, 126)         # legs
    c.rect(35, 8, 37, 21, 84)
    c.rect(14, 8, 15, 18, 104)
    c.rect(32, 8, 33, 18, 104)
    c.rect(14, 14, 33, 14, 84)         # stretcher
    # the chart, spread over the top and hanging over the front
    c.rect(13, 0, 34, 1, 236)
    c.rect(16, 2, 31, 9, 226)
    for x in range(17, 31, 3):         # coastline and sea lines
        c.set(x, 4, 150); c.set(x + 1, 5, 150)
    c.set(24, 7, 40); c.set(25, 6, 40); c.set(23, 6, 40); c.set(24, 5, 40); c.set(24, 6, 40)   # the X
    c.rect(29, 2, 29, 6, 64)           # a knife pinning it down
    # rolled charts leaning on a leg
    c.rect(5, 12, 7, 21, 200)
    c.rect(5, 12, 7, 12, 236)
    return c


# ------------------------------------------------------------------ structures (80x80)
def cave(rnd):
    c = Canvas(80, 80)
    # a mound of rock, a dark mouth in it
    for x in range(4, 76):
        t = (x - 40) / 36.0
        top = int(30 + 34 * t * t + rnd.randint(-2, 2))
        for y in range(top, 80):
            k = (y - top) / 50.0
            v = 120 - k * 40 + ((x * 7 + y * 3) % 11 - 5) * 3
            c.set(x, y, v)
    # strata cracks
    for i in range(18):
        x0, y0 = rnd.randint(10, 70), rnd.randint(38, 74)
        for j in range(rnd.randint(3, 8)):
            c.set(x0 + j, y0 + (j // 3), 60)
    # the mouth: an arch, black inside, a lighter lip
    for y in range(48, 80):
        for x in range(26, 55):
            dx = (x - 40) / 14.0
            dy = (y - 80) / 31.0
            if dx * dx + dy * dy <= 1.0:
                c.set(x, y, 18)
            elif dx * dx + dy * dy <= 1.25 and y < 79:
                c.set(x, y, 165)
    # a torch by the mouth (white flame: left untinted)
    c.rect(57, 58, 58, 70, 70)
    c.rect(56, 55, 59, 57, 250)
    return c


def shaft(rnd):
    c = Canvas(80, 80)
    # a tall narrow tower of stacked, uneven levels with scaffolding, tethers off the top
    x0, x1 = 30, 50
    y = 79
    level = 0
    while y > 6:
        h = rnd.randint(9, 13)
        off = rnd.randint(-2, 2)
        for yy in range(max(4, y - h), y + 1):
            for xx in range(x0 + off, x1 + off + 1):
                edge = xx in (x0 + off, x1 + off) or yy == y - h
                c.set(xx, yy, 70 if edge else 118 + ((xx * 5 + yy * 3) % 7) * 4)
        # a window per level
        wx = rnd.randint(x0 + off + 4, x1 + off - 6)
        c.rect(wx, y - h + 4, wx + 2, y - h + 6, 20)
        # scaffold poles and planks on alternating sides
        side = x1 + off + 1 if level % 2 == 0 else x0 + off - 7
        c.rect(side, y - h, side + 6, y - h, 150)
        c.rect(side + (0 if level % 2 == 0 else 6), y - h, side + (0 if level % 2 == 0 else 6), y, 100)
        y -= h
        level += 1
    # ropes off the top to both sides (tethers)
    for sx, ex in ((x0, 2), (x1, 78)):
        for t in range(0, 41):
            f = t / 40.0
            xx = sx + (ex - sx) * f
            yy = y + 4 + 10 * f + 6 * math.sin(f * math.pi)
            c.set(xx, yy, 60)
    # a little roof hut
    c.rect(34, max(0, y - 2), 46, y + 3, 95)
    return c


def bridge(rnd):
    c = Canvas(80, 80)
    # two thin posts and a sagging rope walk strung between them, high up
    for px in (6, 72):
        c.rect(px, 20, px + 2, 79, 90)
        c.rect(px - 2, 18, px + 4, 20, 120)
    for t in range(0, 67):
        f = t / 66.0
        x = 8 + f * 64
        sag = 14 * math.sin(f * math.pi)
        yplank = 26 + sag
        c.set(x, yplank, 140)
        c.set(x, yplank + 1, 100)
        if t % 4 == 0:
            c.set(x, yplank + 2, 80)                                      # plank ends
            for k in range(1, 9):                                         # hanger ropes
                c.set(x, yplank - k, 70) if k % 2 else None
        c.set(x, 16 + sag * 0.9, 60)                                      # hand rope
    # loose tethers hanging down
    for x0 in (22, 41, 58):
        yy = 26 + 14 * math.sin(((x0 - 8) / 64.0) * math.pi)
        for k in range(rnd.randint(10, 24)):
            c.set(x0 + (k // 6), yy + 2 + k, 75)
    return c


def main():
    rnd = random.Random(1129)

    # items
    backup(ITEMS)
    im = Image.open(ITEMS).convert("RGBA")
    if im.height < 272:
        grown = Image.new("RGBA", (im.width, 272), (0, 0, 0, 0))
        grown.paste(im, (0, 0))
        im = grown
    for (col, row), art in (((2, 15), flask()), ((3, 15), elixir()), ((4, 15), gourd()), ((5, 15), grenade("fire")),
                            ((6, 15), grenade("vine")), ((7, 15), catalog()), ((0, 16), vine_outfit()), ((1, 16), cannonball())):
        art.blit(im, col * 16, row * 16)
    save(im, ITEMS)

    # furniture
    backup(FURN)
    im = Image.open(FURN).convert("RGBA")
    cartography_table().blit(im, 4 * 48, 6 * 48)
    save(im, FURN)

    # structures: cells 44, 45, 46 (cave, shaft, bridge)
    backup(STRUCT)
    im = Image.open(STRUCT).convert("RGBA")
    need = 47 * 80
    if im.width < need:
        grown = Image.new("RGBA", (need, im.height), (0, 0, 0, 0))
        grown.paste(im, (0, 0))
        im = grown
    for i, art in ((44, cave(rnd)), (45, shaft(rnd)), (46, bridge(rnd))):
        art.blit(im, i * 80, 0)
    save(im, STRUCT)
    print("painted items, cartography table, cave / shaft / bridge")


if __name__ == "__main__":
    main()
