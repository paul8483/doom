"""Radiation suit (2025, SUITA0): solid mesh, painted by material.

Same method as make_backpack_model.py: the bake tells steel, rubber, olive
cloth and glass apart, the sprite's palette and the geometry give the light.
Lost by the bake and put back from the sprite: the red lamp next to the blue
one, the olive knee pads with their two bars, the black hole in the collar.

Usage: python Tools/make_suit_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from scipy.ndimage import median_filter

from make_ammo_model import REPO, Model
from make_backpack_model import bake_at
from make_flask_model import ramp_of, smooth

LUMP = "SUITA0"


def legs(step=0.01, fit=0.90):
    """Hull slices that fill both legs: TRELLIS left them hollow, walls open.

    Where the helmet leans on the reader's right boot, that leg borrows the
    left one's slices, mirrored and moved into its own place."""
    src = trimesh.load(next((REPO / "Textures/Trellis2/GLB").glob(LUMP + "*.glb")),
                       force="mesh")
    pts = trimesh.sample.sample_surface(src, 1_500_000, seed=1)[0]
    pts = pts[(np.abs(pts[:, 0]) > 0.005) & (np.abs(pts[:, 0]) < 0.126) & (pts[:, 1] < 0.02)]
    left, right = pts[pts[:, 0] < 0], pts[pts[:, 0] > 0]

    def middle(p):
        p = p[(p[:, 1] > -0.27) & (p[:, 1] < -0.24)]
        return (p.min(0) + p.max(0)) / 2

    flip = np.array([-1.0, 1, 1])
    move = middle(right) - middle(left) * flip
    move[1] = 0
    slices = []
    for low in np.arange(-0.494, 0.0, step):
        for side, helmet in ((left, False), (right, low < -0.28)):
            p = left if helmet else side
            p = p[(p[:, 1] > low) & (p[:, 1] < low + step)]
            if helmet:
                p = p * flip + move
            mid = (p.min(0) + p.max(0)) / 2
            p = mid + (p - mid) * [fit, 0, fit]
            slices.append(trimesh.convex.convex_hull(np.r_[
                p + [0, -0.8 * step, 0], p + [0, 0.8 * step, 0]]))
    return slices


def main(out):
    m = Model(LUMP, out, legs(), 16000, seal=(3, 6), crumbs=200, ring=24)
    x, y, z = m.pos
    n = m.nrm
    bake = bake_at(LUMP, np.moveaxis(m.pos, 0, -1))
    r, g, b = np.moveaxis(bake, -1, 0)
    lum = bake @ [.299, .587, .114]

    pal = m.pal
    grey = ramp_of(np.r_[pal[np.ptp(pal, axis=1) == 0], [[231, 231, 231]]], 40)
    olive = ramp_of(pal[(pal[:, 1] > pal[:, 0]) & (pal[:, 1] - pal[:, 2] > 10)], 24)
    blue = ramp_of(np.array([[0, 0, 83], [0, 0, 139], [0, 0, 203], [31, 31, 255],
                             [115, 115, 255], [171, 171, 255]]), 32)
    red = ramp_of(np.array([[91, 0, 0], [191, 0, 0], [255, 0, 0], [255, 95, 95]]), 16)

    def zone(mask, size=5):
        return median_filter(mask.astype(np.uint8), size) > 0

    glass = zone((b > 1.6 * np.maximum(r, g)) & (b > 60))
    cloth = zone((g - b > 0.10 * np.maximum(g, 1)) & (g > 25) & ~glass, 9)
    rubber = zone((lum < 78) & ~glass & ~cloth)
    pot = (np.sqrt((x - 0.116) ** 2 + (y + 0.41) ** 2 + (z - 0.047) ** 2) < 0.098) \
        | (x > 0.035) & (z > -0.005) & (y < -0.33)
    boot = (y < -0.345) & ~pot & ~glass
    rubber |= boot
    steel = ~(glass | cloth | rubber)

    # Metal wants a hard light: a bright upper front, dark flanks.
    lam = np.clip(0.18 + 0.52 * np.clip(0.55 * n[..., 1] + 0.83 * np.abs(n[..., 2]), 0, 1) ** 2
                  + 0.30 * np.clip(n[..., 1], 0, 1), 0, 1)
    m.paint(y > -9, grey, 0.30)
    m.paint(steel, grey, -0.15 + 0.72 * lam + 0.42 * lam ** 3 + 2.2 * m.edge)
    m.paint(rubber, grey, 0.03 + 0.26 * lam + 0.9 * m.edge)
    m.paint(boot, grey, 0.0 + 0.42 * lam + 1.4 * m.edge)
    m.paint(boot & (y < -0.468), grey, 0.05)
    m.paint((np.abs(x) < 0.007) & (y < -0.02), grey, 0.0)       # between the legs
    m.paint(cloth, olive, 0.10 + 0.72 * lam + 1.0 * m.edge)

    knee = (y < -0.140) & (y > -0.245) & (z > 0.012) & (np.abs(x) < 0.125)
    pad = zone(knee & ~rubber, 15) & knee
    m.paint(pad, olive, 0.12 + 0.55 * lam + 0.8 * m.edge)
    for c in (-0.172, -0.206):
        m.paint(pad & (np.abs(y - c) < 0.0075), olive, 0.98)

    # Inside the collar there is nobody.
    axis = np.hypot(x, z)
    inward = n[..., 0] * x + n[..., 2] * z < 0.15 * axis
    m.paint((y > 0.34) & (axis < 0.104) & inward & (n[..., 1] < 0.8), grey, 0.0)
    m.paint((y > 0.30) & (z < 0.05) & (axis < 0.070) & inward, grey, 0.0)

    helmet = (x > 0.03) & (y < -0.30) & glass
    m.paint(helmet, blue, 0.12 + 0.62 * smooth(-0.44, -0.375, y)
            + 0.30 * np.clip(n[..., 2], 0, 1) ** 4)
    m.paint(helmet & (z < 0.045), grey, 0.35 * lam + 0.15)

    lamps = np.hypot(x - 0.048, y - 0.282) < 0.021
    chest = lamps & (z > 0.066)
    m.paint(chest & (x <= 0.048), blue, 0.60)
    m.paint(chest & (x > 0.048), red, 0.75)
    m.paint(zone((r > 1.35 * g) & (r > 40) & (y > -0.1) & (y < 0.2), 3), red, 0.6 + 0.3 * lam)
    for name, q in (("steel", steel), ("rubber", rubber), ("cloth", cloth), ("glass", glass)):
        print(name, "%.3f" % q.mean())
    q = chest & glass
    if q.any():
        print("lamp", [float(np.median(v[q]).round(3)) for v in (x, y, z)])
    m.save()


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    Path(a.out).mkdir(parents=True, exist_ok=True)
    main(Path(a.out))
