"""FLOOR0_6 and FLOOR0_7 are FLOOR0_5 without its rust specks (0.7% of the
texels differ), so they are made from the accepted FLOOR0_5 redraw: every
rust speck is covered with a clean piece of the same metal plate.

Usage:
  python Tools/make_clean_floor0.py
"""
import os

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures", "WorldRedraw")


def read(name, kind):
    return np.asarray(Image.open(os.path.join(ROOT, name, kind)).convert("RGB")).astype(float)


def main():
    src = read("FLOOR0_5", "redraw.png")
    warm = src[..., 0] - src[..., 2]
    # Seeds are clearly orange; only their own faint edge is added, because the
    # grooves and the bolts are slightly warm too and must stay.
    level = np.median(warm)
    rust = ndimage.binary_dilation(warm > level + 12, iterations=3, mask=warm > level + 2)
    rust = ndimage.binary_dilation(rust, iterations=1)
    labels, count = ndimage.label(ndimage.binary_dilation(rust, iterations=1))
    out = src.copy()
    for k in range(1, count + 1):
        area = labels == k
        rim = ndimage.binary_dilation(area, iterations=3) & ~rust
        best = None
        for dy in range(-60, 61, 3):
            for dx in range(-90, 91, 3):
                if np.roll(rust, (dy, dx), (0, 1))[area].any():
                    continue
                moved = np.roll(src, (dy, dx), (0, 1))
                lum = moved[area].mean(1)
                cost = lum.max() - lum.min() + 2 * abs(moved[rim] - src[rim]).mean()
                if best is None or cost < best[0]:
                    best = (cost, moved)
        soft = np.clip(ndimage.gaussian_filter(area.astype(float), 0.8) * 1.6, 0, 1)[..., None]
        out = out * (1 - soft) + best[1] * soft
    # The drawing darkens towards the top and bottom edge of the tile, which
    # shows as a dark band across a large floor: level the plate brightness.
    lum = np.median(out.mean(2), axis=1)
    groove = lum < np.median(lum) - 12
    groove = ndimage.binary_dilation(groove, iterations=4)
    rows = np.arange(len(lum))
    plain = np.interp(rows, rows[~groove], lum[~groove])
    plain = ndimage.gaussian_filter1d(plain, 0.7, mode="nearest")
    print("band before", (plain.max() - plain.min()).round(1))
    out += (np.median(plain) - plain)[:, None, None]
    for name in ("FLOOR0_6", "FLOOR0_7"):
        shift = read(name, "native.png").mean((0, 1)) - out.mean((0, 1))
        img = np.clip(out + shift + 0.5, 0, 255).astype(np.uint8)
        Image.fromarray(img).save(os.path.join(ROOT, name, "redraw.png"))
        print(name, "specks covered", count, "mean", img.mean((0, 1)).round(1))


main()
