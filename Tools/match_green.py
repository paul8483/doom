"""Give a redraw as much green as its native texture has.

A tone match keeps the average colour but moss and mould come back brownish.
The greenness (G - R) of the redraw is mapped by rank onto the native
distribution, so the places drawn greenest become as green as the original;
brightness of every pixel stays the same.

Usage:
  python Tools/match_green.py SLIME13 FLOOR3_3
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures", "WorldRedraw")
LUM = np.array([0.299, 0.587, 0.114])


def load(name, kind):
    return np.asarray(Image.open(os.path.join(ROOT, name, kind)).convert("RGB")).astype(float)


for name in sys.argv[1:]:
    a, native = load(name, "redraw.png"), load(name, "native.png")
    green = a[..., 1] - a[..., 0]
    # Rank by a slightly blurred map: patches of moss, not single pixels.
    soft = ndimage.gaussian_filter(green, 1.5, mode="wrap")
    rank = np.argsort(np.argsort(soft.ravel(), kind="stable")) / (soft.size - 1)
    want = np.sort((native[..., 1] - native[..., 0]).ravel())
    target = np.interp(rank, np.linspace(0, 1, want.size), want).reshape(soft.shape)
    shift = ndimage.gaussian_filter(target - soft, 0.7, mode="wrap")
    # Pushing the rest towards red as hard turns brown brick pink.
    shift = np.where(shift < 0, shift * 0.25, shift * 0.85)
    # Dark joints have no room for colour.
    shift *= np.clip((a @ LUM) / 35, 0, 1)
    before = a @ LUM
    a[..., 0] -= shift * 0.6
    a[..., 1] += shift * 0.4
    a += (before - a @ LUM)[..., None]
    Image.fromarray(np.clip(a + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(ROOT, name, "redraw.png"))
    g = lambda z: ((z[..., 1] > z[..., 0] + 2) & (z[..., 1] > z[..., 2] + 2)).mean()
    print(name, "green native %.2f before %.2f after %.2f" % (g(native), (green > 2).mean(), g(a)))
