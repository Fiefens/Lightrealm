"""Paints the Path of Void icon (a near-black disc with a violet rim) into the free item-grid cell (1, 15).

Game1.LoadContent maps ItemIndex["void"] = new Point(1, 15). Backs the PNG up to itemgrid.png.bak first (once).
Usage: python Tools/paint_void_icon.py
"""
import math
import os
import shutil
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
PNG = os.path.join(HERE, "..", "Content", "playarea", "items", "itemgrid.png")
CELL = 16
COL, ROW = 1, 15

if not os.path.exists(PNG + ".bak"):
    shutil.copyfile(PNG, PNG + ".bak")

im = Image.open(PNG).convert("RGBA")
px = im.load()
x0, y0 = COL * CELL, ROW * CELL
cx = cy = (CELL - 1) / 2.0
for y in range(CELL):
    for x in range(CELL):
        px[x0 + x, y0 + y] = (0, 0, 0, 0)
        d = math.hypot(x - cx, y - cy)
        if d <= 4.6:
            px[x0 + x, y0 + y] = (6, 2, 12, 255)          # the hole
        elif d <= 5.7:
            px[x0 + x, y0 + y] = (40, 14, 70, 255)        # inner shade
        elif d <= 6.6:
            px[x0 + x, y0 + y] = (150, 90, 220, 255)      # violet rim
        elif d <= 7.4:
            px[x0 + x, y0 + y] = (90, 40, 150, 150)       # soft outer glow
im.save(PNG)
print("painted void icon at cell", (COL, ROW))
