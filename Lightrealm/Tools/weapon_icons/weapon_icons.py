"""Hand-shaped 16x16 weapon icons in the rig lab's style (WSH greys, 1px dark outline, tip to the upper right).
usage: weapon_icons.py wart.json itemgrid_in.png itemgrid_out.png
Weapons listed in HAND are drawn here; the rest come from make_icons.py (generated straight from WART)."""
import json, math, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import make_icons as gen
from PIL import Image


class Icon:
    def __init__(s): s.px = {}

    def P(s, x, y, sh, ol=True):
        if 0 <= x < 16 and 0 <= y < 16: s.px[(x, y)] = (sh, ol)

    def N(s, x, y, sh): s.P(x, y, sh, False)

    def haft(s, x0, y0, n, sh=4, butt=5):          # n pixels from (x0,y0) toward the upper right
        for t in range(n): s.P(x0 + t, y0 - t, sh)
        if butt: s.P(x0, y0, butt)

    def line(s, pts, shade, ol=False):              # 8-connected polyline; shade(i, n) per pixel
        out = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            n = max(abs(round(x1) - round(x0)), abs(round(y1) - round(y0)), 1)
            for t in range(n):
                p = (round(x0 + (x1 - x0) * t / n), round(y0 + (y1 - y0) * t / n))
                if not out or out[-1] != p: out.append(p)
        last = (round(pts[-1][0]), round(pts[-1][1]))
        if out[-1] != last: out.append(last)
        for i, (x, y) in enumerate(out): s.P(x, y, shade(i, len(out)), ol)
        return out

    def diag(s, u, v, sh, ol=True):                 # u along the haft line x+y=15, v toward the edge side
        if (u + v + 15) % 2 == 0: s.P((u + v + 15) // 2, (v + 15 - u) // 2, sh, ol)

    def disc(s, cx, cy, r, shade):
        for y in range(16):
            for x in range(16):
                if math.hypot(x - cx, y - cy) <= r: s.P(x, y, shade(x - cx, y - cy))

    def grid(s, rows):                              # 16 strings: '2'-'7' outlined shade, 'b'-'g' unoutlined, '.' empty
        assert len(rows) == 16 and all(len(r) == 16 for r in rows), [len(r) for r in rows]
        for y, row in enumerate(rows):
            for x, ch in enumerate(row):
                if ch.isdigit(): s.P(x, y, int(ch))
                elif ch != '.': s.N(x, y, ord(ch) - ord('a') + 1)
        return s

    def done(s):
        out = {k: v[0] for k, v in s.px.items()}
        for (x, y), (sh, ol) in s.px.items():
            if ol:
                for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                    q = (x + dx, y + dy)
                    if q not in out and 0 <= q[0] < 16 and 0 <= q[1] < 16: out[q] = 1
        return out


def battleaxe():
    """Belled crescent like the old icon: convex edge, concave cheeks, horns curling back toward the haft."""
    i = Icon(); i.haft(1, 14, 12); i.P(13, 2, 5)                   # haft to (12,3) + spike
    c = 2
    for u in range(c - 6, c + 7):
        vmax = 7 - (u - c) ** 2 / 8
        vmin = 1 if abs(u - c) <= 1 else vmax - 2.2
        for v in range(1, 8):
            if vmin <= v <= vmax:
                sh = 7 if v > vmax - 1 else 6 if v > vmax - 2 else 3 if v == 1 else 5 if u >= c else 4
                i.diag(u, v, sh)
    for v, us in ((-1, (1, 2, 3)), (-2, (2,)), (-3, (3,))): [i.diag(u, v, 3) for u in us]   # back spur
    return i


def warhammer():
    """Old icon's T: a long narrow head square across the top of the haft, face on the edge side."""
    i = Icon(); i.haft(1, 14, 9)                                    # haft to (9,6)
    for u in range(5, 9):
        for v in range(-4, 5):
            sh = 6 if v >= 4 else 5 if u == 8 else 2 if v <= -4 else 3 if u == 5 else 4
            i.diag(u, v, sh)
    i.diag(9, 0, 5); i.diag(10, -1, 4); i.diag(10, 1, 4)            # cap
    return i


def spear():
    """Old icon's long narrow point on the WART shaft."""
    i = Icon(); i.haft(1, 14, 9)                                    # shaft to (9,6)
    i.P(10, 5, 2)                                                   # dark collar
    for u in range(7, 16): i.diag(u, 0, 7 if u >= 14 else 6)
    for u in range(8, 13): i.diag(u, -1, 5); i.diag(u, 1, 4)
    return i


def pike():
    """Longest pole, small needle head, forward lugs and a hanging tassel."""
    i = Icon(); i.haft(0, 15, 12, butt=4)                           # pole to (11,4)
    i.P(12, 3, 2)                                                   # collar
    for u in range(11, 16): i.diag(u, 0, 7 if u >= 14 else 6)       # needle
    i.diag(12, -1, 5); i.diag(12, 1, 4)
    for v in (-2, 2): i.diag(9, v, 5 if v < 0 else 4)               # lugs, raked forward
    for v in (-3, 3): i.diag(10, v, 6)
    for k, (x, y) in enumerate([(12, 5), (12, 6), (13, 7), (13, 8), (12, 9)]): i.N(x, y, 6 if k % 2 else 4)   # tassel
    i.N(13, 6, 3); i.N(14, 8, 3)
    return i


def pickaxe():
    """Symmetric arc across the top, tapering to a point on both sides."""
    i = Icon(); i.haft(2, 14, 8)                                    # haft to (9,7)
    for v in range(-5, 6):
        drop = 0 if abs(v) <= 1 else 1 if abs(v) <= 3 else 2
        thick = 2 if abs(v) <= 3 else 1
        for du in range(thick):
            i.diag(9 - drop - du, v, 6 if du == 0 and abs(v) < 4 else 4)
    return i


def mace():
    """Solid dark ball with short flanges."""
    i = Icon(); i.haft(1, 14, 7, sh=3)                              # short dark haft to (7,8)
    i.P(8, 7, 2)
    i.disc(10.5, 4.5, 2.9, lambda dx, dy: 4 if dx - dy < -2.4 else 2 if dx + dy > 1.2 else 3)
    for x, y in ((10, 0), (14, 1), (15, 5), (6, 3)): pass
    for x, y in ((10, 1), (13, 1), (14, 4), (7, 4), (13, 7)): i.P(x, y, 2)   # flanges
    i.P(9, 3, 5)
    return i


def flail():
    i = Icon(); i.haft(1, 14, 5)                                    # handle to (5,10)
    i.P(6, 9, 2)
    i.line([(7, 9), (8, 10), (9, 10), (10, 9), (11, 8), (11, 7)], lambda k, n: 6 if k % 2 else 4)   # sagging chain
    i.disc(11.5, 4.0, 2.2, lambda dx, dy: 5 if dx + dy < -1 else 2 if dx + dy > 1 else 3)
    i.P(11, 1, 2); i.P(14, 3, 2); i.P(9, 3, 2); i.P(13, 6, 2)       # studs
    i.P(10, 3, 6)
    return i


def scourge():
    i = Icon(); i.haft(1, 14, 5)                                    # handle to (5,10)
    i.P(6, 9, 5)
    tails = [[(7, 8), (8, 6), (8, 4), (9, 2), (9, 1)],
             [(7, 8), (9, 7), (11, 5), (12, 4), (14, 2)],
             [(7, 8), (9, 9), (11, 9), (13, 8), (15, 8)]]
    for t in tails:                                                 # each wire: light strand over a dark shadow
        ln = i.line(t, lambda k, n: 7 if k in (n // 2, n - 1) else 5)
        for x, y in ln[1:]:
            if (x + 1, y + 1) not in i.px: i.N(x + 1, y + 1, 2)
    return i


def scythe():
    i = Icon(); i.haft(1, 14, 10)                                   # snath to (10,5), no grip peg
    for x, y in [(10, 4), (11, 3), (12, 3), (13, 3), (14, 4), (14, 5), (14, 6), (13, 7)]: i.P(x, y, 4)
    for x, y in [(11, 4), (12, 4), (13, 4), (13, 5), (13, 6)]: i.P(x, y, 6)
    i.P(13, 7, 7); i.P(10, 4, 3)
    return i


def dagger():
    i = Icon()
    i.P(4, 12, 5); i.P(5, 11, 2)                                    # pommel + one-pixel grip
    for x, y in ((5, 9), (7, 11)): i.P(x, y, 4)                     # crossguard
    i.P(6, 10, 3)
    for t in range(6):                                              # blade: bright edge over grey
        i.P(7 + t, 9 - t, 6)
        if t < 5: i.P(7 + t, 10 - t, 4)
    i.P(13, 3, 5)
    return i


def chain():
    i = Icon(); i.haft(1, 14, 3, sh=3)                              # short grip to (3,12)
    i.P(4, 11, 5)
    for cx, cy in ((6, 9), (9, 7), (12, 5)):                        # round links (dark centre = hole)
        for dx, dy, s in ((-1, 0, 5), (1, 0, 4), (0, -1, 6), (0, 1, 3)): i.P(cx + dx, cy + dy, s)
    for x, y in ((8, 8), (11, 6)): i.P(x, y, 5)                     # side-on links between them
    i.P(13, 3, 4); i.P(14, 2, 6); i.P(14, 3, 3)                     # hook weight
    return i


def whip():
    """The old icon's curl: a coil of lash with a shadow, tail cracking up and right."""
    i = Icon(); i.haft(1, 14, 4)                                    # handle to (4,11)
    i.P(5, 10, 5)
    pts = [(6, 10)]
    for k in range(61):
        a = math.pi * 0.85 - k / 60 * 3.2 * math.pi
        r = 3.6 - k / 60 * 1.2
        pts.append((9.4 + r * math.cos(a) + k / 60 * 0.8, 9.0 + r * math.sin(a) * 0.75 - k / 60 * 0.8))
    pts += [(12, 6), (13, 4), (14, 3), (14, 2), (15, 1)]
    ln = i.line(pts, lambda k, n: 6 if k >= n - 3 else 5 if k % 3 else 4)
    for x, y in ln:
        if (x + 1, y + 1) not in i.px and y < 14: i.N(x + 1, y + 1, 2)
    return i


# ---- pixel-grid versions (these replace the formula drafts above) ----
#      0123456789012345
def battleaxe():
    """Old icon's belled head: spur behind, broad crescent in front with a convex bright edge."""
    return Icon().grid([
        "................",
        "................",
        ".............6..",
        "........2...5.6.",
        ".........3.4357.",
        ".........343457.",
        ".........434567.",
        "........434567..",
        ".......4..4567..",
        "......4...567...",
        ".....4...567....",
        "....4...67......",
        "...4...6........",
        "..4.............",
        ".5..............",
        "................"])


def warhammer():
    """Old icon's mallet: a three-stripe head square across the haft, bright face at the lower right."""
    return Icon().grid([
        "................",
        "................",
        "........233.....",
        ".........345....",
        "..........345...",
        "..........4345..",
        ".........4..667.",
        "........4.......",
        ".......4........",
        "......4.........",
        ".....4..........",
        "....4...........",
        "...4............",
        "..4.............",
        ".5..............",
        "................"])


def pickaxe():
    """Narrow arc, mirror-symmetric about the haft, both ends pointed."""
    return Icon().grid([
        "................",
        "................",
        "........45......",
        ".......6.46.....",
        "..........46....",
        "..........446...",
        ".........4..45..",
        "........4....4..",
        ".......4....6...",
        "......4.........",
        ".....4..........",
        "....4...........",
        "...4............",
        "..4.............",
        ".5..............",
        "................"])


def pike():
    """Longest pole; needle head, raked lugs at the collar and a tassel hanging under them."""
    return Icon().grid([
        "................",
        "..............7.",
        ".........6...6..",
        "..........556...",
        "...........24...",
        "..........4.4...",
        ".........4..36..",
        "........4...5...",
        ".......4....6...",
        "......4....5.4..",
        ".....4..........",
        "....4...........",
        "...4............",
        "..4.............",
        ".4..............",
        "................"])


def chain():
    """Square links like the old icon (dark dot = the hole), climbing in an S from a short grip."""
    return Icon().grid([
        "................",
        "............efe.",
        "............eac.",
        "............dcc.",
        "..........efe...",
        "..........eac...",
        ".......efedcc...",
        ".......eac......",
        ".......dcc......",
        ".....efe........",
        ".....eac........",
        "....3dcc........",
        "...3............",
        "..3.............",
        ".5..............",
        "................"])


def mace():
    """Solid dark ball, three short flanges, mirror-symmetric about the haft."""
    i = Icon(); i.haft(1, 14, 7, sh=3)                              # haft to (7,8)
    i.P(8, 7, 2)                                                    # collar
    i.disc(10.5, 4.5, 2.6, lambda dx, dy: 4 if dx - dy < -2.5 else 2 if dx + dy > 0.9 else 3)
    for x, y in ((13, 2), (8, 2), (13, 7)): i.P(x, y, 2)            # flanges: tip and both sides
    i.P(9, 3, 5)
    return i


def dagger():
    """Short blade over a one-pixel grip; smaller overall than the swords."""
    i = Icon()
    i.P(4, 12, 5); i.P(5, 11, 2)                                    # pommel + grip
    for x, y in ((5, 9), (7, 11)): i.P(x, y, 4)                     # crossguard
    i.P(6, 10, 3)
    for t in range(5):
        i.P(7 + t, 9 - t, 6)
        if t < 4: i.P(7 + t, 10 - t, 4)
    i.P(12, 4, 5)
    return i


HAND = {"battleaxe": battleaxe, "warhammer": warhammer, "spear": spear, "pike": pike, "pickaxe": pickaxe,
        "mace": mace, "flail": flail, "scourge": scourge, "scythe": scythe, "dagger": dagger, "chain": chain, "whip": whip}


def main():
    d = json.load(open(sys.argv[1])); wsh = d["WSH"]
    sheet = Image.open(sys.argv[2]).convert("RGBA")
    for name, pts in d["weapons"].items():
        item = gen.NAME_TO_ITEM.get(name, name); cx, cy = gen.GRID[item]
        px = HAND[name]().done() if name in HAND else gen.build(pts, name not in gen.UPRIGHT)[0]
        icon = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        for (x, y), s in px.items(): icon.putpixel((x, y), (wsh[s],) * 3 + (255,))
        sheet.paste(icon, (cx * 16, cy * 16))
    sheet.save(sys.argv[3])


if __name__ == "__main__": main()
