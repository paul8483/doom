"""Blur sphere (thing 2024, PINSA0): round solid mesh + greys painted from shape.

The sprite's dark eye sits on one side only, and in game the sphere spins: a pit
in front and a plain back read as two different things. The user chose the plain
side for all of it, so TRELLIS's round back half is used twice and its pitted
front is dropped. Paint (make_flask_model.py's method): grey lobes lit from
above, three dark creases meeting on either side, and the sprite's glint.

Usage: python Tools/make_blursphere_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.spatial import cKDTree

from doomify3d import compose, render, sprite_palette
from make_flask_model import (REPO, SIZE, checked_solid, pick, ramp_of, smooth,
                              unwrap)
from make_key_model import simplify

GLB = REPO / "Textures/Trellis2/GLB/PINSA0_2026-12-29T150434.315.glb"
LUMP = "PINSA0"
ROUND = np.array([1.0, 0.95, 1.04])     # the drawing was 4% too tall
CREASE_END = np.array([[0.0, 0.47], [-0.41, -0.20], [0.41, -0.20]])


def ball(centre, radii):
    s = trimesh.creation.icosphere(subdivisions=5)
    return np.asarray(s.vertices) * radii + centre, np.asarray(s.faces)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=12000)
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    m = trimesh.load(GLB, force="mesh")
    v, t = np.asarray(m.vertices) * ROUND, np.asarray(m.faces)
    bv, bf = ball([0, 0, -0.10], [0.30, 0.30, 0.335])       # floor for the pit
    v, t = np.r_[v, bv], np.r_[t, bf + len(v)]
    skin = checked_solid(v, t, seal=(4, 8, 16))[0]

    # The ball by direction from its centre, both halves from the back one.
    sphere = trimesh.creation.icosphere(subdivisions=6)
    d, st = np.asarray(sphere.vertices), np.asarray(sphere.faces)
    back = np.where(d[:, 2:] > 0, d * [-1, 1, -1], d)
    rad = np.linalg.norm(skin, axis=1)
    near = cKDTree(skin / rad[:, None]).query(back, k=64, workers=-1)[1]
    r = np.median(rad[near], 1)
    print("radius", r.min().round(3), r.max().round(3))
    skin = d * r[:, None]
    normal = np.asarray(trimesh.Trimesh(skin, st, process=False).vertex_normals)
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, np.eye(3), LUMP, out)
    near = cKDTree(skin).query(pos.reshape(-1, 3), workers=-1)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    x, y, z = np.moveaxis(pos, -1, 0)
    front = z > 0
    xy = pos[..., :2]

    greys = sprite_palette(LUMP).astype(int)
    lum = greys[:, 0]
    ramp = ramp_of(greys, 64)
    level = np.interp(np.arange(0, 160), np.sort(lum), np.linspace(0, 1, len(lum)))

    # Grey lobes, lit from above.
    s = 10 + 66 * smooth(-1.0, 1.0, nrm[..., 1])

    # Creases: three half-planes through the z axis.
    crease = np.min([np.where(xy @ d > 0, np.abs(xy @ [-d[1], d[0]]),
                              np.hypot(x, y))
                     for d in CREASE_END / np.linalg.norm(CREASE_END, axis=1)[:, None]], 0)
    s *= 1 - 0.75 * (1 - smooth(0.0, 0.07, crease))

    # The sprite's glint, upper right on either side.
    side = np.where(front, x, -x)
    s += 95 * (1 - smooth(0.0, 0.13, np.hypot(side - 0.15, y - 0.225))) ** 1.3

    img = pick(ramp, level[np.clip(s, 0, 159).astype(int)])
    tex = Image.fromarray(np.dstack(
        [np.clip(img.round(), 0, 255), np.full((SIZE, SIZE), 255)]).astype(np.uint8))
    tex.save(out / f"{LUMP}_albedo.png")
    compose([render(verts, tris, cuv, tex, q) for q in range(0, 360, 45)],
            [str(q) for q in range(0, 360, 45)], out / "panel.png")


if __name__ == "__main__":
    main()
