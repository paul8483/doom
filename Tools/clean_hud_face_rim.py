"""Remove pale backdrop leftovers from the rim of the marine's face patches.

The generation's white canvas left grey-white specks along hair, ears and jaw.
A speck is an opaque texel within the rim of the silhouette, colourless (skin and
blood are strongly red over blue) and clearly brighter than the texels around
it. It takes the median of its clean neighbours. Crumbs that do not touch the
head (kept by the native mask, which is wider than the drawn head) are cut.

Rewrites Textures/HudRedraw/<LUMP>/redraw.png. Usage: [LUMP ...] (default all).
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
RIM = 5
HAIR_RIM = 10    # upper third: the drawn hair sits deeper inside the mask


def clean(rgba):
    a = rgba.astype(np.float32).copy()
    solid = a[..., 3] > 0
    # crumbs hang on by a texel or two: judge the parts by their eroded cores
    parts, count = ndimage.label(ndimage.binary_erosion(np.pad(solid, 3, "edge"),
                                                        iterations=2)[3:-3, 3:-3])
    sizes = ndimage.sum(parts > 0, parts, range(1, count + 1))
    head = parts == 1 + int(np.argmax(sizes))
    solid &= ndimage.binary_dilation(head, iterations=4)
    a[~solid] = 0
    # canvas edge counts as silhouette
    depth = ndimage.distance_transform_edt(np.pad(solid, 1))[1:-1, 1:-1]
    rim = np.full(solid.shape, RIM)
    rim[:solid.shape[0] // 3] = HAIR_RIM
    rgb = a[..., :3]
    lum = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
    grey = (rgb[..., 0] - rgb[..., 2]) < np.maximum(18, 0.30 * lum)
    padded = np.where(solid, lum, np.nan)
    around = ndimage.generic_filter(padded, np.nanmedian, size=7, mode="constant", cval=np.nan)
    bad = solid & (depth <= rim) & grey & (lum > 34) & (lum > around + 12)
    # the blurred skirt of a speck
    skirt = ndimage.binary_dilation(bad) & solid & (depth <= rim) & grey & (lum > 26)
    bad |= skirt
    good = solid & ~bad
    for y, x in zip(*np.nonzero(bad)):
        for r in (2, 3, 5, 8):
            win = (slice(max(0, y - r), y + r + 1), slice(max(0, x - r), x + r + 1))
            m = good[win]
            if m.sum() >= 4:
                a[y, x, :3] = np.median(rgb[win][m], 0)
                break
    return a.round().astype(np.uint8), bad


def main():
    names = sys.argv[1:] or sorted(p.name for p in ROOT.glob("STF*") if p.is_dir())
    for name in names:
        path = ROOT / name / "redraw.png"
        out, bad = clean(np.asarray(Image.open(path).convert("RGBA")))
        Image.fromarray(out, "RGBA").save(path)
        print(name, int(bad.sum()), end="; ")


if __name__ == "__main__":
    main()
