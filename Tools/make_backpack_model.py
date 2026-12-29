"""Backpack (8, BPAKA0): solid mesh, its materials told apart by the bake.

The TRELLIS shape is excellent and its bake says clearly WHERE the straps, the
steel and the dark webbing are, only in one flat reddish brown. So the mesh is
rebuilt as for the ammo box (make_ammo_model.py) and every material gets its
own ramp from the sprite, lit by the geometry.

Usage: python Tools/make_backpack_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from scipy.ndimage import median_filter
from scipy.spatial import cKDTree

from make_ammo_model import REPO, Model
from make_flask_model import SIZE, ramp_of, smooth

LUMP = "BPAKA0"


def bake_at(lump, pos):
    """The GLB's own colour at each texel of the new atlas."""
    m = trimesh.load(next((REPO / "Textures/Trellis2/GLB").glob(lump + "*.glb")),
                     force="mesh")
    pts, f = trimesh.sample.sample_surface(m, 3_000_000, seed=1)
    tri = np.asarray(m.faces)[f]
    bary = trimesh.triangles.points_to_barycentric(np.asarray(m.vertices)[tri], pts)
    uv = (np.asarray(m.visual.uv)[tri] * bary[..., None]).sum(1)
    tex = np.asarray(m.visual.material.baseColorTexture.convert("RGB")).astype(float)
    h, w = tex.shape[:2]
    col = tex[np.clip((1 - uv[:, 1]) * h, 0, h - 1).astype(int),
              np.clip(uv[:, 0] * w, 0, w - 1).astype(int)]
    near = cKDTree(pts).query(pos.reshape(-1, 3), k=9, workers=-1)[1]
    return np.median(col[near], axis=1).reshape(SIZE, SIZE, 3)


def main(out):
    m = Model(LUMP, out, [
        # the shoulder straps touch the lid in shreds: one solid piece each
        ((0.146, 0.255, -0.325), (0.224, 0.385, -0.270)),
        ((-0.224, 0.255, -0.325), (-0.146, 0.385, -0.270))], 16000, seal=(3, 6), crumbs=200, ring=70)
    x, y, z = m.pos
    n = m.nrm
    bake = bake_at(LUMP, np.moveaxis(m.pos, 0, -1))
    lum = bake @ [.299, .587, .114]
    warm = (bake[..., 0] - bake[..., 2]) / np.maximum(bake[..., 0], 1)
    print("lum", np.percentile(lum, [2, 25, 50, 75, 98]).round(),
          "warm", np.percentile(warm, [2, 25, 50, 75, 98]).round(2))

    grey = m.pal[np.ptp(m.pal, axis=1) == 0]
    steel = ramp_of(np.r_[grey, [[223, 223, 223]]], 32)
    brown = ramp_of(m.pal[np.ptp(m.pal, axis=1) > 0], 40)

    # One light, high in front, plus a softer one so no side falls flat.
    lam = np.clip(0.30 + 0.45 * n[..., 1] + 0.22 * np.abs(n[..., 2])
                  + 0.10 * np.abs(n[..., 0]), 0, 1)
    metal = median_filter(((warm < 0.22) & (lum > 45)).astype(np.uint8), 5) > 0
    ax = np.abs(np.abs(x) - 0.184)
    front = (ax < 0.046) & (z > -0.12) & ((y > 0.02) | (y > -0.045) & (z < 0.240))
    back = (z < -0.262) & (ax < np.where(y > 0.15, 0.046, 0.085)) & (lum > 52) & (y < 0.40)
    light = median_filter(((front & (lum > 34) | back) & ~metal).astype(np.uint8), 7) > 0
    cloth = ~(metal | light)
    top = np.clip(n[..., 1], 0, 1)
    # The bake's own shadows: folds, gaps between pockets, the dark webbing.
    fold = smooth(8, 74, lum)
    m.paint(cloth, brown, -0.16 + 0.20 * lam + 0.30 * top + 0.50 * fold ** 1.5
            + 1.5 * m.edge)
    m.paint(light, brown, 0.28 + 0.80 * lam + 1.6 * m.edge)
    m.paint(metal, steel, -0.22 + 1.12 * lam + 1.8 * m.edge)
    for name, zone in (("cloth", cloth), ("light", light), ("metal", metal)):
        print(name, "%.3f" % zone.mean())
    m.save()


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    Path(a.out).mkdir(parents=True, exist_ok=True)
    main(Path(a.out))
