"""Megaarmor (2019, ARM2A0; red in Freedoom): solid mesh, painted by material.

Same method as make_backpack_model.py. TRELLIS put a second gem on the back:
it is pressed into the wall and painted over. The GLB looks along X and its
shoulders are wider than the sprite's, so they are drawn in.

Usage: python Tools/make_megaarmor_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from scipy.ndimage import median_filter

from make_ammo_model import REPO, Model
from make_backpack_model import bake_at
from make_flask_model import ramp_of, smooth

LUMP = "ARM2A0"
GEM = (0.0, -0.050)
BODY, DRAW_IN = 0.20, 0.82          # shoulders start here, and shrink by this
FRONT = -1                          # the GLB's front is -X


def place(v):
    v = np.c_[-FRONT * v[:, 2], v[:, 1], FRONT * v[:, 0]]
    back = (np.hypot(v[:, 0] - GEM[0], v[:, 1] - GEM[1]) < 0.13) & (v[:, 2] < 0)
    v[back, 2] = np.maximum(v[back, 2], -0.236)
    ax = np.abs(v[:, 0])
    v[:, 0] = np.sign(v[:, 0]) * np.where(ax > BODY, BODY + (ax - BODY) * DRAW_IN, ax)
    return v


def unplace(pos):
    x, y, z = pos
    ax = np.abs(x)
    x = np.sign(x) * np.where(ax > BODY, BODY + (ax - BODY) / DRAW_IN, ax)
    return np.stack([FRONT * z, y, -FRONT * x], -1)


def filling(step=0.01, fit=0.84):
    """Hull slices that fill the torso and both shoulders: the GLB is a shell
    of overlapping sheets with open slits, a flood fill runs out of it."""
    src = trimesh.load(next((REPO / "Textures/Trellis2/GLB").glob(LUMP + "*.glb")),
                       force="mesh")
    pts = place(trimesh.sample.sample_surface(src, 2_000_000, seed=1)[0])
    x, y = pts[:, 0], pts[:, 1]
    slices = []
    for part, lo, hi in ((np.abs(x) < 0.215, -0.292, 0.165),
                         (x > 0.215, -0.075, 0.22), (x < -0.215, -0.075, 0.22)):
        for low in np.arange(lo, hi, step):
            p = pts[part & (y > low) & (y < low + step)]
            if len(p) < 50:
                continue
            mid = (p.min(0) + p.max(0)) / 2
            p = mid + (p - mid) * [fit, 0, fit]
            slices.append(trimesh.convex.convex_hull(np.r_[
                p + [0, -0.8 * step, 0], p + [0, 0.8 * step, 0]]))
    # The collar: a clean ring, lower in front, around a floor.
    ring = trimesh.creation.annulus(0.086, 0.114, 0.10, sections=64)
    floor = trimesh.creation.cylinder(0.10, 0.05, sections=64)
    for part, top, tilt in ((ring, 0.232, -0.17), (floor, 0.180, 0.0)):
        part.apply_transform(trimesh.transformations.rotation_matrix(np.pi / 2, [1, 0, 0]))
        v = np.asarray(part.vertices).copy()
        v[:, 1] += top - v[:, 1].max() + tilt * v[:, 2]
        part.vertices = v
        slices.append(part)
    return slices


def main(out):
    m = Model(LUMP, out, filling(), 16000, place, seal=(3, 6), crumbs=200, ring=70)
    x, y, z = m.pos
    n = m.nrm
    r, g, b = np.moveaxis(bake_at(LUMP, unplace(m.pos)), -1, 0)
    pal = m.pal
    grey = ramp_of(pal[np.ptp(pal, axis=1) == 0], 40)
    reds = pal[(pal[:, 0] > 90) & (pal[:, 1] == pal[:, 2])
               & ((pal[:, 1] == 0) | (pal[:, 0] == 255))]
    gem_red = ramp_of(reds, 48)
    red = ramp_of(np.r_[[[43, 0, 0], [67, 0, 0], [79, 0, 0], [91, 0, 0], [115, 0, 0],
                         [127, 0, 0], [155, 0, 0]], reds[reds[:, 1] < 130]], 64)

    def zone(mask, size=5):
        return median_filter(mask.astype(np.uint8), size) > 0

    paint = zone(r > 1.7 * np.maximum(g, b) + 8)
    steel = zone((r + g + b > 230) & ~paint)
    print("red %.2f steel %.2f" % (paint.mean(), steel.mean()))

    d = np.hypot(x - GEM[0], y - GEM[1])
    back = (d < 0.13) & (z < -0.20)         # where the second gem was
    paint, steel = paint | back, steel & ~back

    up = np.clip(n[..., 1], 0, 1)
    side = np.abs(n[..., 2])
    lam = np.clip(0.55 * np.clip(0.6 * n[..., 1] + 0.8 * side, 0, 1) ** 2 + 0.45 * up, 0, 1)
    fall = smooth(-0.30, 0.22, y)
    m.paint(y > -9, grey, 0.08 + 0.62 * lam ** 2 + 0.9 * m.edge)
    # A soft streak of light high on every bulge, as on the sprite's shoulders.
    glint = np.clip(0.62 * n[..., 1] + 0.62 * side + 0.42 * np.abs(n[..., 0]), 0, 1)
    m.paint(paint, red, -0.10 + 0.24 * fall + 0.36 * lam
            + 0.72 * smooth(0.86, 1.04, glint) * fall + 1.5 * m.edge * ~back)
    m.paint(steel, grey, 0.22 + 0.52 * lam + 0.32 * lam ** 3 + 1.6 * m.edge)
    neck = (np.hypot(x, z * 1.05) < 0.120) & (y > 0.168)
    m.paint(neck, grey, 0.30 * up * smooth(0.185, 0.23, y) + 0.02)

    front = (z > 0.20) & (d < 0.108)
    m.paint(front, grey, 0.20 + 0.30 * smooth(-0.10, 0.10, y - GEM[1]) + 1.2 * m.edge)
    m.paint(front & (d < 0.073), grey, 0.0)
    gem = front & (d < 0.067)
    glow = np.clip(1 - np.hypot(x + 0.018, y - GEM[1] - 0.022) / 0.075, 0, 1)
    m.paint(gem, gem_red, 0.25 + 0.75 * glow)
    m.paint(gem & (np.hypot(x + 0.020, y - GEM[1] - 0.026) < 0.016), grey, 0.96)
    m.save()


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    Path(a.out).mkdir(parents=True, exist_ok=True)
    main(Path(a.out))
