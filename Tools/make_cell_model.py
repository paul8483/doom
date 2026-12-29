"""Small plasma cell (thing 2047, CELLA0): solid mesh + zone-painted texture.

TRELLIS gave a clean box with straps, but its bake is mush: the front panel is
a smear of the sprite's squares and the light band has a torn edge. As with the
flask (make_flask_model.py), the shape is rebuilt as one solid and painted from
geometry in the sprite's colours; the panel is drawn on both long sides, since
the pickup is seen from anywhere.

Usage: python Tools/make_cell_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.spatial import cKDTree

from doomify3d import compose, render, sprite_palette
from make_flask_model import SIZE, checked_solid, pick, ramp_of, smooth, unwrap
from make_key_model import simplify

REPO = Path(__file__).resolve().parent.parent
GLB = REPO / "Textures/Trellis2/GLB/CELLA0_2026-08-09T163603.176.glb"
LUMP = "CELLA0"

# The GLB's own units: 1.0 wide, 0.72 tall, front to +Z.
BAND_LOW, BAND_TOP, BASE_TOP = 0.080, 0.140, -0.292
PANEL_X, FACE_Z = 0.405, 0.283


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=8000)
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    m = trimesh.load(GLB, force="mesh")
    # The panels came as thin ragged sheets: back them with one flat slab.
    slab = trimesh.creation.box([2 * PANEL_X, BAND_TOP - BASE_TOP, 2 * FACE_Z])
    slab.apply_translation([0, (BAND_TOP + BASE_TOP) / 2, 0])
    v = np.r_[np.asarray(m.vertices), np.asarray(slab.vertices)]
    t = np.r_[np.asarray(m.faces), np.asarray(slab.faces) + len(m.vertices)]
    skin, st, normal, cavity = checked_solid(v, t, 320, ring=12, samples=36_000_000)  # many nested shells
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, np.eye(3), LUMP, out)

    near = cKDTree(skin).query(pos.reshape(-1, 3), workers=-1)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.010, -1, 1)
    groove, ridge = np.maximum(cav, 0), np.maximum(-cav, 0)
    x, y, z = np.moveaxis(pos, -1, 0)
    ax, az = np.abs(x), np.abs(z)
    up, face = nrm[..., 1], np.abs(nrm[..., 2])

    pal = sprite_palette(LUMP).astype(int)
    grey = pal[np.ptp(pal, axis=1) == 0]
    blue = pal[pal[:, 2] - pal[:, 0] > 15]
    warm = pal[pal[:, 0] - pal[:, 2] > 25]
    steel, navy, amber = ramp_of(grey, 32), ramp_of(blue, 32), ramp_of(warm, 16)
    img = np.zeros((SIZE, SIZE, 3))

    def paint(zone, ramp, shade):
        img[zone] = pick(ramp, np.broadcast_to(shade, zone.shape))[zone]

    # Lit from above, front and back alike.
    lam = np.clip(0.5 + 0.42 * up + 0.18 * face, 0, 1)
    edge = 0.30 * ridge - 0.30 * groove
    fall = smooth(-0.36, 0.22, y)
    paint(y > -9, navy, 0.14 + 0.52 * lam * (0.40 + 0.60 * fall) + edge)
    # A recessed plate on the short sides, as plain as the sprite's edge.
    end = (np.abs(nrm[..., 0]) > 0.6) & (y < BAND_LOW)
    rim = np.maximum(az - 0.185, np.abs(y + 0.105) - 0.125)
    paint(end & (np.abs(rim) < 0.008), navy, 0.08)
    paint(end & (rim < -0.008), navy, 0.22 + 0.22 * fall)
    paint(end & (rim < -0.03) & (np.abs((y + 0.105) % 0.07 - 0.035) < 0.008), navy, 0.08)
    band = (y > BAND_LOW) & (y < BAND_TOP) & (up < 0.7)
    paint(band, navy, 0.72 + 0.28 * smooth(BAND_LOW, BAND_TOP, y))
    paint(np.abs(y - BAND_LOW) < 0.007, navy, 0.05)
    base = y < BASE_TOP
    paint(base, steel, 0.06 + 0.26 * lam + edge)

    # Straps run over the lid and down both long sides, handles sit on them.
    # Hard steel like the sprite's: bright walls, mid tops, dark ends and seams.
    handle = (ax > 0.292) & (ax < 0.442) & (y > 0.246)
    strap = (ax > 0.314) & (ax < 0.422) & (y > BAND_TOP) & ((y > 0.215) | (az > 0.215))
    plate = (ax < 0.163) & (y > 0.210) & (z > -0.02) & (z < 0.20)
    seam = (ax > 0.302) & (ax < 0.434) & (y > BAND_TOP) & ((y > 0.215) | (az > 0.215))
    paint(seam, navy, 0.05)
    s = np.where(up > 0.55, 0.52, np.where(face > 0.55, 0.88, 0.36))
    s = s + 0.25 * ridge - 0.45 * groove
    paint(strap | handle | plate, steel, s)
    paint((handle & (y < 0.256) | plate & (y < 0.218)) & (up < 0.5), steel, 0.08)

    # Front and back panel.
    on = (az > 0.262) & (face > 0.6) & (y < BAND_TOP) & (y > BASE_TOP) & (ax < PANEL_X)

    def box(cx, cy, hw, hh):
        return on & (np.abs(ax - cx) < hw) & (np.abs(y - cy) < hh)

    def bevel(cx, cy, hw, hh, ramp, lo, hi):
        paint(box(cx, cy, hw + 0.010, hh + 0.010), steel, 0.02)
        s = lo + (hi - lo) * smooth(cy - hh, cy + hh, y)
        paint(box(cx, cy, hw, hh), ramp, s)

    paint(on, steel, 0.16 + 0.16 * smooth(BASE_TOP, 0.10, y))
    paint(on & (ax > PANEL_X - 0.012), steel, 0.05)
    wedge = 0.018 + 0.16 * ax                       # the blue lid dips in the middle
    paint(on & (y > wedge - 0.034), steel, 0.62)
    paint(on & (y > wedge - 0.006), steel, 0.05)
    paint(on & (y > wedge), navy, 0.20 + 0.25 * smooth(0.0, 0.1, y))
    paint(on & (y > BAND_LOW), navy, 0.72 + 0.28 * smooth(BAND_LOW, BAND_TOP, y))
    paint(on & (np.abs(y - BAND_LOW) < 0.007), navy, 0.05)
    bevel(0.105, -0.075, 0.048, 0.026, steel, 0.0, 0.10)      # dark windows
    bevel(0.345, -0.040, 0.030, 0.011, amber, 0.1, 0.45)      # brown leads
    bevel(0.345, -0.078, 0.030, 0.011, amber, 0.1, 0.45)
    bevel(0.240, -0.075, 0.046, 0.042, amber, 0.40, 1.0)      # amber lamps
    paint(box(0.226, -0.055, 0.014, 0.010), steel, 0.85)
    for cx in (0.065, 0.185, 0.305):                   # contacts
        bevel(cx, -0.215, 0.034, 0.032, steel, 0.24, 0.62)
    bevel(0.0, 0.010, 0.020, 0.078, steel, 0.55, 1.0)         # clasp

    arr = np.dstack([np.clip(img.round(), 0, 255),
                     np.full((SIZE, SIZE), 255)]).astype(np.uint8)
    tex = Image.fromarray(arr)
    tex.save(out / f"{LUMP}_albedo.png")
    # render() looks from below; pickups are seen from above.
    compose([np.rot90(render(verts * [1, -1, -1], tris, cuv, tex, q), 2) for q in (180, 145, 90, 0)],
            ["0", "35", "90", "180"], out / "panel.png")


if __name__ == "__main__":
    main()
