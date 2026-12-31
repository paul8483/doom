"""Rebuild the bare metal between the controls of the CONS1_1 redraw.

The generation pasted the buttons, screen and speaker as one rectangle whose
metal is brighter and brushed differently, which shows as a pale box in game.
The controls stay untouched; only the metal between them is rebuilt: row
brightness comes from the clean columns on both sides, brushing from the clean
metal under the box (mirrored, so it continues without a step).

Also writes CONS1_5/7/9, which in the WAD are CONS1_1 rotated texel for texel.

Usage:
  python Tools/heal_console_patch.py        # heal redraw-gpt.png -> redraw-raw.png
  python Tools/heal_console_patch.py --rotate   # after tone_match_redraw.py
"""
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                    "Textures", "WorldRedraw")
SRC = os.path.join(ROOT, "CONS1_1")
BOX = (24, 72, 232, 178)  # x0, y0, x1, y1 of the pasted rectangle
CONTROLS = [(28, 80, 52, 105), (28, 111, 52, 137), (28, 143, 52, 169),
            (60, 80, 180, 173), (188, 76, 228, 169)]
TURNS = {"CONS1_5": 2, "CONS1_7": 1, "CONS1_9": 3}  # 90 degrees CCW each


def heal():
    gpt, raw = os.path.join(SRC, "redraw-gpt.png"), os.path.join(SRC, "redraw-raw.png")
    if not os.path.exists(gpt):
        os.replace(raw, gpt)
    img = np.asarray(Image.open(gpt).convert("RGB")).astype(float)
    x0, y0, x1, y1 = BOX
    clean = np.concatenate([img[:, :22], img[:, 234:]], axis=1).mean(1)
    smooth = np.stack([np.convolve(np.pad(clean[:, c], 3, "edge"), np.ones(7) / 7, "valid")
                       for c in range(3)], axis=1)
    # Brushing as a ratio to the row's own brightness.
    under = img[y1:].mean(axis=1, keepdims=True)
    brushing = img[y1:] / under
    out = img.copy()
    n = len(brushing)
    for y in range(y0, y1):
        k = (y1 - 1 - y) % (2 * n)
        k = k if k < n else 2 * n - 1 - k
        out[y, x0:x1] = smooth[y] * brushing[k, x0:x1]
    for a, b, c, d in CONTROLS:
        out[b:d, a:c] = img[b:d, a:c]
    Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8)).save(raw)


def rotate():
    done = np.asarray(Image.open(os.path.join(SRC, "redraw.png")).convert("RGB"))
    for name, turns in TURNS.items():
        Image.fromarray(np.rot90(done, turns).copy()).save(os.path.join(ROOT, name, "redraw.png"))


rotate() if "--rotate" in sys.argv else heal()
