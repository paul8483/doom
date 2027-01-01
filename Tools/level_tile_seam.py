"""Remove a faint tile seam by levelling the step, without blending pixels.

heal_tile_seam.py cross-fades mirrored edges, which leaves a symmetric smudge
on large shapes (the cobbles of MFLR8_3). Here half of the colour step across
the wrap is added to each side and fades out over BAND pixels, so the drawing
itself stays as it is. Good for a drawing that already matches at the edges.

Usage:
  python Tools/level_tile_seam.py MFLR8_3 ...
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures", "WorldRedraw")
BAND = 14


def level(a, axis):
    a = np.moveaxis(a, axis, 0)
    step = ndimage.gaussian_filter1d(a[0] - a[-1], 1.0, axis=0, mode="wrap")
    # An outline that does not meet is a drawing difference, not a tone step.
    step = np.clip(step, -30, 30)
    fade = np.clip(1 - np.arange(BAND) / BAND, 0, 1) ** 2
    out = a.copy()
    for k in range(BAND):
        out[k] -= step * 0.5 * fade[k]
        out[-1 - k] += step * 0.5 * fade[k]
    return np.moveaxis(out, 0, axis)


if __name__ == "__main__":
    for name in sys.argv[1:]:
        path = os.path.join(ROOT, name, "redraw.png")
        a = np.asarray(Image.open(path).convert("RGB")).astype(float)
        a = level(level(a, 0), 1)
        Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8)).save(path)
        print("levelled", name)
