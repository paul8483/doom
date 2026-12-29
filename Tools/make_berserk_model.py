"""Berserk (thing 2023, PSTRA0): a fist in a steel gauntlet with red glass panes.

Same method as make_backpack_model.py: one closed solid, painted by material in
the sprite's own greys, reds and browns. The GLB lies along Z and is longer
than the sprite: it is turned to X (fist to the right) and shortened. The first
GLB (T153134) had a thumb on both sides of the fist; do not use it.

Usage: python Tools/make_berserk_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from scipy.ndimage import median_filter
from scipy.spatial import cKDTree

from make_ammo_model import Model
from make_backpack_model import bake_at
from make_flask_model import ramp_of, smooth

LUMP = "PSTRA0"
GLB = "PSTRA0_2026-12-29T155119"
SHORTER = 0.90                      # 32x19 on the sprite, 1.9:1 in the GLB
PANE_MID, PANE_HALF = -0.155, 0.125  # the glass along the tube, GLB units


def place(v):
    return np.c_[-v[:, 2] * SHORTER, v[:, 1], v[:, 0]]


def main(out):
    core = trimesh.creation.cylinder(0.190, 0.54 * SHORTER, sections=96)
    core.apply_transform(trimesh.transformations.rotation_matrix(np.pi / 2, [0, 1, 0]))
    core.apply_translation([-0.19 * SHORTER, 0, 0])
    m = Model(LUMP, out, [core], 16000, place, seal=(3, 6), crumbs=200, ring=24, glb=GLB)
    x, y, z = m.pos
    u = x / SHORTER
    n = m.nrm
    r, g, b = np.moveaxis(bake_at(GLB, np.stack([z, y, -u], -1)), -1, 0)
    pal = m.pal
    grey = ramp_of(pal[np.ptp(pal, axis=1) == 0], 48)
    red = ramp_of(pal[(pal[:, 0] > 60) & (pal[:, 1] == pal[:, 2])
                      & (pal[:, 0] > 1.9 * pal[:, 1])], 48)
    skin = ramp_of(pal[(pal[:, 0] > pal[:, 1]) & (pal[:, 1] > pal[:, 2])
                       & (pal[:, 0] - pal[:, 2] < 60)], 48)

    def zone(mask):
        return median_filter(mask.astype(np.uint8), 5) > 0

    glass = zone((r > 1.7 * np.maximum(g, b) + 8) & (np.abs(u - PANE_MID) < PANE_HALF + 0.02))
    fist = zone((u > 0.06) & (r - b > 18)) | (u > 0.20)
    knuckle = zone((r > 1.7 * np.maximum(g, b) + 8) & (u > 0.35))
    print("glass %.2f fist %.2f" % (glass.mean(), fist.mean()))

    # The tube is seen from any side: lit from above, with a streak half way up.
    rad = np.hypot(y, z)
    # On the round steel the light follows the tube's angle: the mesh normals
    # ripple there and tear the streak.
    round_ = smooth(0.5, 0.8, np.hypot(n[..., 1], n[..., 2])) * (rad > 0.19)
    up = n[..., 1] * (1 - round_) + y / np.maximum(rad, 1e-6) * round_
    lam = np.clip(0.5 + 0.5 * up, 0, 1)
    streak = np.exp(-((up - 0.45) / 0.20) ** 2) * (1 - np.abs(n[..., 0]))
    ring = (rad > 0.246) & ((u < -0.25) | (u > 0.05))
    s = 0.02 + 0.33 * lam ** 2 + 0.27 * streak + 1.5 * m.edge
    s = np.where(ring, s + 0.05 + 0.34 * streak ** 2, s)
    # The cuff's bevelled lip is the sprite's brightest line; its throat is black.
    lip = ring & (u > 0.135)
    s = np.where(lip, 0.42 + 0.46 * lam + 1.0 * m.edge, s)
    s = np.where((u > 0.07) & (rad < 0.244), 0.02 + 0.10 * lam, s)
    m.paint(u > -9, grey, s)

    along = np.clip(1 - np.abs(u - PANE_MID) / PANE_HALF, 0, 1)
    s = 0.06 + 0.34 * lam + 0.30 * smooth(0.0, 0.7, along) + 0.9 * m.edge
    # Broken glints along the pane, as the sprite's single bright pixels.
    tick = np.floor((u + 0.5) / 0.036).astype(int) % 3 == 0
    radial = np.abs((n[..., 1] * y + n[..., 2] * z) / np.maximum(rad, 1e-6))
    s += np.where(tick & (rad > 0.232) & (radial > 0.96) & (along > 0.12), 0.22, 0)
    m.paint(glass, red, s)

    front = smooth(0.10, 0.34, u)
    lam = np.clip(0.5 + 0.5 * n[..., 1], 0, 1)
    s = (0.10 + 0.78 * lam ** 1.3) * (0.12 + 0.88 * front) + 0.04 * front + 2.4 * m.edge
    m.paint(fist, skin, s)
    # Blood on the knuckles: loose sprite-sized specks around the baked marks.
    mark = np.c_[u[knuckle], y[knuckle], z[knuckle]]
    far = cKDTree(mark).query(np.stack([u, y, z], -1).reshape(-1, 3))[0].reshape(u.shape)
    cell = np.floor(np.stack([u, y, z], -1) / 0.026).astype(int)
    speck = (np.sin((cell * [12.99, 78.23, 37.72]).sum(-1)) * 43758.5) % 1
    stain = fist & (u > 0.30) & (m.edge > -0.16) & (speck < 0.36 - 4.0 * far)
    m.paint(stain, red, 0.22 + 0.50 * lam + 0.6 * m.edge)
    m.save()


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    Path(a.out).mkdir(parents=True, exist_ok=True)
    main(Path(a.out))
