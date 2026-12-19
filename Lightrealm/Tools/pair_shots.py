"""Pairs PLAY-mode screenshots: for each moment (action number + tag) the copies' shots side by side, scaled down.

    python Tools/pair_shots.py SHOTS_DIR OUT_DIR [WIDTH_PER_SHOT]

Shots are named p{player}_{action}_{tag}.png (MultiplayerFuzz PlayShots). A moment one copy shot a few actions apart
from another (screens settle at slightly different frames) is matched to the nearest action with the same tag.
"""
import os, re, sys
from PIL import Image, ImageDraw

src, out = sys.argv[1], sys.argv[2]
w = int(sys.argv[3]) if len(sys.argv) > 3 else 960
os.makedirs(out, exist_ok=True)
shots = {}
for f in os.listdir(src):
    m = re.match(r"p(\d+)_(\d+)_([a-z]+)\.png$", f)
    if m:
        shots.setdefault(int(m.group(1)), []).append((int(m.group(2)), m.group(3), os.path.join(src, f)))
players = sorted(shots)
if not players:
    sys.exit("no shots")
base = sorted(shots[players[0]])
n = 0
for seq, tag, path in base:
    row = [(players[0], seq, path)]
    for p in players[1:]:
        cands = [s for s in shots[p] if s[1] == tag and abs(s[0] - seq) <= 6]
        if cands:
            c = min(cands, key=lambda s: abs(s[0] - seq))
            row.append((p, c[0], c[2]))
    if len(row) < 2:
        continue
    ims = []
    for p, s, pth in row:
        im = Image.open(pth).convert("RGB")
        im = im.resize((w, int(im.height * w / im.width)))
        d = ImageDraw.Draw(im)
        d.rectangle([0, 0, 260, 26], fill=(0, 0, 0))
        d.text((6, 6), f"player {p}  #{s}  {tag}", fill=(255, 255, 0))
        ims.append(im)
    sheet = Image.new("RGB", (sum(i.width for i in ims) + 8 * (len(ims) - 1), max(i.height for i in ims)), (40, 40, 40))
    x = 0
    for i in ims:
        sheet.paste(i, (x, 0)); x += i.width + 8
    sheet.save(os.path.join(out, f"{seq:05d}_{tag}.png"))
    n += 1
print(f"{n} paired moments in {out}")
