"""Tone match for flats with a lamp: the lamp and the panel separately.

One transfer for the whole tile (tone_match_redraw.py) is ruled by the bright
lamp and leaves the panel around it too dark. The lamp area is found in each
picture by its own look, then both areas get their own mean/std transfer.

Usage:
  python Tools/tone_match_lamp.py CEIL3_4 CEIL3_6
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Textures", "WorldRedraw")
LAMP = {
    "CEIL3_4": lambda a: a[..., 1] > 150,             # yellow-white panes
    "CEIL3_6": lambda a: a[..., 0] - a[..., 2] > 18,  # dull beige strip on grey steel
}


def lamp_box(a, test, scale):
    """The lamp mask with its small gaps closed."""
    return ndimage.binary_closing(np.pad(test(a), 4 * scale, "edge"), iterations=2 * scale)[
        4 * scale:-4 * scale, 4 * scale:-4 * scale]


for name in sys.argv[1:]:
    folder = os.path.join(ROOT, name)
    raw = os.path.join(folder, "redraw-raw.png")
    out = os.path.join(folder, "redraw.png")
    if not os.path.exists(raw):
        os.replace(out, raw)
    native = np.asarray(Image.open(os.path.join(folder, "native.png")).convert("RGB")).astype(float)
    a = np.asarray(Image.open(raw).convert("RGB")).astype(float)
    ln, la = lamp_box(native, LAMP[name], 1), lamp_box(a, LAMP[name], 4)
    result = np.zeros_like(a)
    for lamp in (True, False):
        n, r = native[ln == lamp], a[la == lamp]
        gain = np.clip(n.std(0) / r.std(0), 0.7, 1.4)
        result[la == lamp] = (r - r.mean(0)) * gain + n.mean(0)
        print(name, "lamp" if lamp else "panel", "native", n.mean(0).round(), "drawn", r.mean(0).round())
    print("  lamp share native %.3f drawn %.3f" % (ln.mean(), la.mean()))
    Image.fromarray(np.clip(result + 0.5, 0, 255).astype(np.uint8)).save(out)
