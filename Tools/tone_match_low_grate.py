"""Tone match for BRNSMALL + BRNSMALC + BRNSMALR, one grate in three lumps.

They stand side by side in the maps, so one transfer is measured on the whole
sheet, or the joints would show. The original goes from brown at the top to
dark green at the bottom; the drawing is evenly green, so the average colour
is matched along the height. Holes keep their alpha.

Usage:
  python Tools/tone_match_low_grate.py
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures", "WorldRedraw")
PARTS = ["BRNSMALL", "BRNSMALC", "BRNSMALR"]


def sheet(kind):
    return np.concatenate([np.asarray(Image.open(os.path.join(ROOT, n, kind)).convert("RGBA"))
                           for n in PARTS], axis=1).astype(float)


def profile(a, smooth):
    """Median colour of the metal in every row, smoothed over the height."""
    rows = np.stack([np.median(r[r[:, 3] > 0][:, :3], axis=0) for r in a])
    return ndimage.gaussian_filter1d(rows, smooth, axis=0, mode="nearest")


for n in PARTS:
    folder = os.path.join(ROOT, n)
    if not os.path.exists(os.path.join(folder, "redraw-raw.png")):
        os.replace(os.path.join(folder, "redraw.png"), os.path.join(folder, "redraw-raw.png"))
native, a = sheet("native.png"), sheet("redraw-raw.png")
want = profile(native, 5).repeat(4, axis=0)
a[..., :3] += (want - profile(a, 20))[:, None]
metal, nm = a[..., 3] > 0, native[..., 3] > 0
a[..., :3] += native[nm][:, :3].mean(0) - a[metal][:, :3].mean(0)
out = np.clip(a + 0.5, 0, 255).astype(np.uint8)
print("mean native", native[nm][:, :3].mean(0).round(), "now", out[metal][:, :3].mean(0).round())
x = 0
for n in PARTS:
    w = Image.open(os.path.join(ROOT, n, "redraw-raw.png")).width
    Image.fromarray(out[:, x:x + w]).save(os.path.join(ROOT, n, "redraw.png"))
    x += w
