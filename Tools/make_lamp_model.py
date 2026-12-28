"""Floor lamp (thing 2028, COLUA0): solid mesh + textures painted by zones.

TRELLIS kept the shape but baked the glass as cracked grey cloth and the steel
almost black. Same cure as the flask (make_flask_model.py): one closed solid,
every part found from the geometry and painted in the sprite's own colours -
steel body, bronze ports, amber windows running from white-yellow to orange.

Usage: python Tools/make_lamp_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from scipy.ndimage import gaussian_filter1d
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

from doomify3d import sprite_palette
from make_flask_model import (REPO, SIZE, checked_solid, pick, ramp_of, save,
                              smooth, unwrap)
from make_key_model import simplify

GLB = REPO / "Textures/Trellis2/GLB/COLUA0_2026-08-21T215051.587.glb"
LUMP = "COLUA0"

# In the GLB's units: the lamp is 1.0 tall, centred on 0.
GLASS_LOW, GLASS_TOP, GLASS_R = -0.193, 0.177, 0.1185
HOLE_Y, HOLE_R, HOLE_RING = 0.333, 0.052, 0.078     # the big front porthole
DOME = 0.27                                         # ports above this are lit


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=30000)
    p.add_argument("--glass", type=float, default=0.76,
                   help="sRGB scale of the amber under the x1.85 glow")
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    m = trimesh.load(GLB, force="mesh")
    skin, st, normal, cavity = checked_solid(
        np.asarray(m.vertices), np.asarray(m.faces), 480, ring=24)      # fine grid: port rims and step edges stay crisp

    # The body is turned: whatever stands out of its profile is a port.
    r = np.hypot(skin[:, 0], skin[:, 2])
    ang = ((np.arctan2(skin[:, 0], skin[:, 2]) + np.pi) / (2 * np.pi) * 72).astype(int) % 72
    ys = np.arange(-0.5, 0.5, 0.004)
    prof = []
    for y in ys:
        on = np.abs(skin[:, 1] - y) < 0.004
        top = np.zeros(72)
        np.maximum.at(top, ang[on], r[on])
        prof.append(np.percentile(top, 35))
    prof = gaussian_filter1d(np.array(prof), 0.7)
    y = skin[:, 1]
    proud = (r > np.interp(y, ys, prof) + 0.005) & \
        ((y > 0.185) | ((y > -0.32) & (y < -0.20))) & (y < 0.47)
    e = np.r_[st[:, :2], st[:, 1:], st[:, [2, 0]]]
    e = e[proud[e].all(1)]
    _, label = connected_components(
        coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (len(skin),) * 2), False)
    label[~proud] = -1
    ids, count = np.unique(label[proud], return_counts=True)
    port = np.full(len(skin), 9.0)          # distance from the port's axis, 1 = rim
    lit_port = np.zeros(len(skin), bool)
    for i in ids[count > 60]:
        on = label == i
        c = (skin[on].min(0) + skin[on].max(0)) / 2
        axis = normal[on].mean(0)
        axis /= np.linalg.norm(axis)
        d = skin[on] - c
        d = np.linalg.norm(d - (d @ axis)[:, None] * axis, axis=1)
        rim = np.percentile(d, 95)
        port[on] = d / rim
        lit_port[on] = c[1] > DOME and rim > 0.014
        print("port at", c.round(3), "radius %.3f" % rim)

    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, np.eye(3), LUMP, out)
    near = cKDTree(skin).query(pos.reshape(-1, 3), workers=-1)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.0035, -1, 1)
    port = port[near].reshape(SIZE, SIZE)
    lit_port = lit_port[near].reshape(SIZE, SIZE)
    x, y, z = np.moveaxis(pos, -1, 0)
    rad, phi = np.hypot(x, z), np.arctan2(x, z)

    glass = (y > GLASS_LOW) & (y < GLASS_TOP) & (rad < GLASS_R)
    hole = np.hypot(x, y - HOLE_Y)
    lens = (z > 0.04) & (hole < HOLE_R) & (rad < np.interp(y, ys, prof) + 0.03)
    ring = (z > 0.04) & (hole < HOLE_RING) & (port < 9) & ~lens
    bronze = ((port < 9) & ~lens) | ring
    eye = lit_port & (port < 0.62) & ~ring & ~lens
    bronze &= ~eye

    pal = sprite_palette(LUMP).astype(int)
    steel = ramp_of(pal[np.ptp(pal, axis=1) == 0], 32)
    brown = ramp_of(np.array([[47, 27, 11], [67, 47, 27], [91, 71, 43], [119, 95, 63],
                              [167, 131, 79], [195, 155, 47]]), 20)
    amber = ramp_of(np.array([[135, 67, 7], [155, 91, 19], [175, 123, 31], [195, 155, 47],
                              [215, 187, 67], [235, 219, 87], [255, 255, 143]]), 24)

    # Light from above plus four soft streaks, so it reads round from any side.
    streak = 0.5 + 0.5 * np.cos(4 * (np.arctan2(nrm[..., 0], nrm[..., 2]) + 0.35))
    flat = np.hypot(nrm[..., 0], nrm[..., 2])
    ridge, groove = np.maximum(-cav, 0), np.maximum(cav, 0)
    s = 0.16 + 0.38 * np.maximum(nrm[..., 1], 0) + 0.52 * streak ** 1.5 * flat \
        - 0.18 * np.maximum(-nrm[..., 1], 0) + 0.45 * ridge - 0.30 * groove
    img = pick(steel, s)
    img[bronze] = pick(brown, 0.8 * s + 0.16)[bronze]

    # Rims and seams the light alone leaves soft.
    line = bronze & ~ring & (np.abs(port - 0.66) < 0.07)
    img[line] = pick(brown, s * 0.35)[line]
    foot = (port > 0.97) & (port < 9) & ~ring & ~lens
    img[foot] = pick(steel, 0.12 + 0 * s)[foot]

    # Porthole glass: a dark brown ball, lit from the upper left.
    d = np.hypot(x + 0.014, y - HOLE_Y - 0.016) / HOLE_R
    img[lens] = pick(brown[:12], 0.95 - 0.95 * smooth(0.0, 1.35, d))[lens]

    # Windows: six, the middle of each burns, the sides fall to orange; the
    # sprite's one-pixel weave runs across.
    w = (phi + np.pi / 6) % (np.pi / 3) - np.pi / 6
    px = 1 / 48
    s = 1.0 - 0.85 * smooth(0.03, 0.33, np.abs(w))
    s -= 0.30 * smooth(GLASS_TOP - 0.10, GLASS_TOP, y)
    s -= 0.10 * (np.floor(y / px) % 2)
    s -= 0.05 * (np.floor(w * 0.115 / px) % 2)
    img[glass] = (pick(amber, s) * (a.glass + 0.12 * np.clip(s, 0, 1))[..., None])[glass]
    img[eye] = pick(amber, 0.95 - 0.8 * port)[eye] * a.glass

    save(img, glass | eye, verts, tris, cuv, LUMP, out)


if __name__ == "__main__":
    main()
