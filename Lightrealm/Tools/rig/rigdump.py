"""Turn LIGHTREALM_RIGDUMP raw frames into PNG strips (one row per animation, 4x).
usage: python Tools/rig/rigdump.py <dumpdir> <out.png> [weapon]"""
import glob, os, sys
from PIL import Image

d, out = sys.argv[1], sys.argv[2]
want = sys.argv[3] if len(sys.argv) > 3 else None
rows = []
for p in sorted(glob.glob(os.path.join(d, "*.raw"))):
    name = os.path.basename(p)[:-4]
    if want and not name.startswith(want + "_"): continue
    b = open(p, "rb").read(); w, h, n = b[0], b[1], b[2]
    strip = Image.new("RGBA", (w * n, h), (138, 170, 136, 255))
    for i in range(n):
        fr = Image.frombytes("RGBA", (w, h), b[3 + i * w * h * 4: 3 + (i + 1) * w * h * 4])
        strip.alpha_composite(fr, (i * w, 0))
    rows.append((name, strip.crop((0, 18, w * n, h))))
W = max(r[1].width for r in rows); H = sum(r[1].height for r in rows)
im = Image.new("RGBA", (W, H), (138, 170, 136, 255)); y = 0
for _, r in rows: im.paste(r, (0, y)); y += r.height
im = im.resize((im.width * 3, im.height * 3), Image.NEAREST); im.save(out)
print("\n".join(n for n, _ in rows))
