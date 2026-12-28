"""Soulsphere (thing 2013, SOULA0): solid mesh + textures painted from shape.

TRELLIS returned a good skull ball under one flat orange with torn UV seams.
Same cure as the flask (make_flask_model.py): one closed solid, and the light
computed from the geometry in the sprite's own golds - bright towards the
viewer, browning to the rim, dark sockets and mouth, the sprite's white glint.

The ball spins, so front and back are lit alike.

Usage: python Tools/make_soul_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from scipy.spatial import cKDTree

from doomify3d import sprite_palette
from make_flask_model import (REPO, SIZE, checked_solid, pick, ramp_of, save,
                              smooth, unwrap)
from make_key_model import simplify

GLB = REPO / "Textures/Trellis2/GLB/SOULA0_2026-08-30T134513.211.glb"
LUMP = "SOULA0"


def mouth_plug():
    """The mouth's back wall stops a hair short of its ceiling, and the fill
    leaks out of the slit: a curved bar behind the upper lip closes it."""
    x = np.linspace(-0.27, 0.27, 40)
    back = 0.327 - 0.47 * x ** 2            # the mouth's back wall
    lip = -0.049 + 0.6 * x ** 2             # just under its ceiling
    v = np.stack([np.c_[x, y, z] for y, z in (
        (lip, back - 0.03), (lip, back + 0.022),
        (lip + 0.09, back + 0.022), (lip + 0.09, back - 0.03))], 1).reshape(-1, 3)
    f = [[0, 1, 2], [0, 2, 3]]
    for i in range(len(x) - 1):
        for k in range(4):
            a, b = 4 * i + k, 4 * i + (k + 1) % 4
            f += [[a, b, b + 4], [a, b + 4, a + 4]]
    n = 4 * (len(x) - 1)
    return v, np.array(f + [[n, n + 1, n + 2], [n, n + 2, n + 3]])


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=16000)
    p.add_argument("--gold", type=float, default=0.76,
                   help="sRGB scale of the gold under the x1.85 glow")
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    m = trimesh.load(GLB, force="mesh")
    dense, dt = np.asarray(m.vertices), np.asarray(m.faces)
    bake = np.asarray(m.visual.material.baseColorTexture.convert("L")).astype(float)
    uv = np.asarray(m.visual.uv)[dt].mean(1)
    h, w = bake.shape
    dark_face = bake[np.clip(((1 - uv[:, 1]) * h).astype(int), 0, h - 1),
                     np.clip((uv[:, 0] * w).astype(int), 0, w - 1)] < 60

    pv, pf = mouth_plug()
    skin, st, normal, cavity = checked_solid(
        np.r_[dense, pv], np.r_[dt, pf + len(dense)])
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, np.eye(3), LUMP, out)
    flat = pos.reshape(-1, 3)
    near = cKDTree(skin).query(flat, workers=-1)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.010, -1, 1)
    x, y, z = np.moveaxis(pos, -1, 0)

    # Sockets, nose and mouth: the bake's only reliable information.
    centres = dense[dt].mean(1)
    front = centres[:, 2] > 0
    votes = cKDTree(centres).query(flat, k=60, workers=-1)[1]
    hole = (dark_face & front)[votes].mean(1).reshape(SIZE, SIZE) > 0.5
    # Soft shadow around them, as if the light were lost into the hole.
    edge = cKDTree(centres[dark_face & front]).query(flat, workers=-1)[0]
    shadow = 1 - smooth(0.0, 0.05, edge.reshape(SIZE, SIZE))

    pal = sprite_palette(LUMP).astype(int)
    r, g, b = pal.T
    gold = pal[(g - b > 70) & (b < 100)]          # no flesh tones
    brown = np.array([[51, 43, 19], [95, 67, 35]])
    lit = ramp_of(np.r_[brown, gold], 32)
    pit = ramp_of(np.array([[23, 15, 7], [31, 23, 11], [55, 35, 19], [95, 67, 35]]), 12)

    # Away from the face the shell is smooth: iron out the voxel rings there.
    tree = cKDTree(skin[::4])
    wide = normal[::4][tree.query(skin[::4], k=500, workers=-1)[1]].mean(1)
    wide = wide[tree.query(flat, k=8, workers=-1)[1]].mean(1).reshape(SIZE, SIZE, 3)
    far = smooth(0.04, 0.12, edge.reshape(SIZE, SIZE))[..., None]
    nrm = nrm * (1 - far) + wide * far
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=-1, keepdims=True), 1e-9)
    cav = cav * (1 - far[..., 0])

    face = np.abs(nrm[..., 2])
    s = 0.36 + 0.46 * smooth(0.05, 0.85, face) + 0.28 * nrm[..., 1]
    s += 0.30 * np.maximum(-cav, 0) - 0.30 * np.maximum(cav, 0) - 0.22 * shadow
    img = pick(lit, np.clip(s, 0.10, 1)) * a.gold
    img[hole] = pick(pit, 0.12 + 0.75 * np.maximum(nrm[..., 1], 0))[hole]

    # The sprite's glint, upper left on either side.
    side = x * np.where(z >= 0, 1, -1)
    def block(x0, x1, y0, y1):
        return ~hole & (side > x0) & (side < x1) & (y > y0) & (y < y1)
    img[block(-.25, -.21, .215, .305) | block(-.17, -.13, .215, .305)] = \
        np.array([255, 199, 155]) * a.gold
    img[block(-.21, -.17, .215, .345)] = np.array([255, 245, 235]) * a.gold

    save(img, ~hole, verts, tris, cuv, LUMP, out)


if __name__ == "__main__":
    main()
