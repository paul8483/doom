"""Blur sphere (thing 2024, PINSA0): solid mesh + greys painted from shape.

TRELLIS returned a true ball with the triangular pit, but the pit runs into a
second hollow at the centre and the pupil came back cyan, below the middle.
The pit gets a floor, the pupil its own ball where the sprite has it, and the
paint (make_flask_model.py's method) follows the sprite: black triangle, three
dark creases, grey lobes and a glint. In game it spins, so the light comes from
above rather than from the viewer, and the creases run on over the sides to meet
behind: the ball stays three-lobed when the pit is out of sight.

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
PUPIL, PUPIL_R = np.array([0.0, 0.0, 0.265]), 0.066
TRIANGLE = np.array([[0.0, 0.185], [-0.165, -0.115], [0.165, -0.115]])
CREASE_END = np.array([[0.0, 0.47], [-0.41, -0.20], [0.41, -0.20]])


def to_segment(p, a, b):
    d = b - a
    t = np.clip(((p - a) @ d) / (d @ d), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * d, axis=-1)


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
    old = v[t].mean(1) - np.array([0.0, -0.01, 0.25]) * ROUND
    t = t[np.linalg.norm(old, axis=1) > 0.085]      # TRELLIS's own pupil
    for bv, bf in (ball([0, 0, -0.10], [0.30, 0.30, 0.335]), ball(PUPIL, PUPIL_R)):
        t = np.r_[t, bf + len(v)]
        v = np.r_[v, bv]

    skin, st, normal, cavity = checked_solid(v, t, seal=(4, 8, 16))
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

    # The triangle and its creases: signed distance to the opening.
    edge = np.full(x.shape, 9.0)
    inside = np.ones(x.shape, bool)
    for i in range(3):
        p0, p1 = TRIANGLE[i], TRIANGLE[(i + 1) % 3]
        edge = np.minimum(edge, to_segment(xy, p0, p1))
        d = p1 - p0
        inside &= d[0] * (xy[..., 1] - p0[1]) - d[1] * (xy[..., 0] - p0[0]) > 0
    ahead = smooth(0.0, 0.22, z)
    s *= 1 - 0.88 * ahead * (1 - smooth(0.0, 0.10, edge))
    # Creases: three half-planes through the axis of the pit.
    crease = np.min([np.where(xy @ d > 0, np.abs(xy @ [-d[1], d[0]]),
                              np.hypot(x, y))
                     for d in CREASE_END / np.linalg.norm(CREASE_END, axis=1)[:, None]], 0)
    s *= 1 - 0.75 * (1 - smooth(0.0, 0.07, crease))
    s = np.where(front & inside, 2, s)

    # The sprite's glint, upper right on either side.
    side = np.where(front, x, -x)
    s += 95 * (1 - smooth(0.0, 0.13, np.hypot(side - 0.15, y - 0.225))) ** 1.3

    img = pick(ramp, level[np.clip(s, 0, 159).astype(int)])
    pupil = np.linalg.norm(pos - PUPIL, axis=-1) < PUPIL_R + 0.006
    glow = 70 + 40 * nrm[..., 1]
    img[pupil] = pick(ramp, level[np.clip(glow, 0, 159).astype(int)])[pupil]

    tex = Image.fromarray(np.dstack(
        [np.clip(img.round(), 0, 255), np.full((SIZE, SIZE), 255)]).astype(np.uint8))
    tex.save(out / f"{LUMP}_albedo.png")
    compose([render(verts, tris, cuv, tex, q) for q in range(0, 360, 45)],
            [str(q) for q in range(0, 360, 45)], out / "panel.png")


if __name__ == "__main__":
    main()
