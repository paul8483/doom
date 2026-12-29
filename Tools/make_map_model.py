"""Computer map (thing 2026, PMAPA0): one solid device, four pictures A-D.

Same method as make_backpack_model.py. The sprite's four frames share one body
and differ only in the screen and the row of six red lights, so there is one
mesh and four albedos (PMAPA0..PMAPD0) that ExperimentalPickupModel swaps on
the sprite's own cadence. The screen is the sprite's own pixels.

The GLB came out twice as deep as asked and with its red lights at uneven
steps: it is flattened, and the lights are cut off and set again.

Usage: python Tools/make_map_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image

from make_ammo_model import REPO, Model
from make_flask_model import SIZE, ramp_of, smooth

LUMP = "PMAPA0"
DEPTH = 0.68
SCREEN = (-0.206, 0.316, -0.325, 0.349)     # x0, x1, y0, y1 of the glass
LIGHTS = [0.158 - 0.0745 * i for i in range(6)]
LIGHT_X, LIGHT_HALF = -0.306, 0.025

# The GLB's walls leak: plain blocks just under its faces close them.
CORES = [((-0.450, -0.352, -0.240), (0.352, 0.358, -0.15)),     # back lid
         ((-0.210, -0.330, 0.10), (0.320, 0.354, 0.182)),       # behind the glass
         ((-0.258, -0.370, 0.10), (-0.212, 0.394, 0.220)),      # its frame
         ((0.322, -0.370, 0.10), (0.362, 0.394, 0.220)),
         ((-0.258, -0.370, 0.10), (0.362, -0.331, 0.220)),
         ((-0.258, 0.355, 0.10), (0.362, 0.394, 0.220)),
         ((0.360, -0.250, -0.085), (0.485, 0.255, 0.085)),      # plug
         ((-0.130, -0.450, -0.205), (0.146, -0.360, 0.220))]    # foot


def place(v):
    column = ((np.abs(v[:, 0] - LIGHT_X) < 0.042) & (v[:, 1] > -0.275) & (v[:, 1] < 0.21)
              & (v[:, 2] > 0.157))
    v[column, 2] = 0.157
    return v * [1, 1, DEPTH]


def body():
    """The case itself, with its rounded edges, around the grooves on the left."""
    lo, hi, rad = np.array([-0.499, -0.435, -0.208]), np.array([0.390, 0.420, 0.206]), 0.040
    ball = trimesh.creation.icosphere(subdivisions=4, radius=rad).vertices
    corners = np.stack(np.meshgrid(*zip(lo + rad, hi - rad)), -1).reshape(-1, 3)
    case = trimesh.convex.convex_hull((corners[:, None] + ball).reshape(-1, 3))
    pts = trimesh.sample.sample_surface(case, 400_000, seed=1)[0]
    x, y, z = pts.T
    parts = (z < 0.095, y > 0.232, y < -0.296, x > -0.25)
    return [trimesh.convex.convex_hull(pts[k] * [1, 1, DEPTH]) for k in parts]


def sprite(frame):
    im = Image.open(REPO / f"Textures/Trellis2/NativeInputs/PMAP{frame}0-trellis.png")
    im = im.convert("RGBA")
    return np.asarray(im.crop(im.getbbox()).resize((32, 28), 0))[..., :3].astype(float)


def main(out):
    slabs = [(np.multiply(lo, [1, 1, DEPTH]), np.multiply(hi, [1, 1, DEPTH]))
             for lo, hi in CORES]
    slabs = [(tuple(lo), tuple(hi)) for lo, hi in slabs] + body()
    slabs += [((LIGHT_X - LIGHT_HALF, y - LIGHT_HALF, 0.13 * DEPTH),
               (LIGHT_X + LIGHT_HALF, y + LIGHT_HALF, 0.157 * DEPTH + 0.018)) for y in LIGHTS]
    m = Model(LUMP, out, slabs, 12000, place, seal=(3, 6), crumbs=200, ring=24)
    x, y, z = m.pos
    z = z / DEPTH
    nx, ny, nz = np.moveaxis(m.nrm, -1, 0)
    pal = m.pal
    grey = ramp_of(pal[np.ptp(pal, axis=1) == 0], 48)
    r, g, b = pal.T
    red = ramp_of(pal[(r > 90) & (g == b) & (r > 1.9 * g)], 32)
    blue = ramp_of(pal[(b > 90) & (r == g) & (b > 1.9 * r)], 32)
    gold = ramp_of(pal[(r > g) & (g > b) & (r - b > 90)], 32)
    olive = ramp_of(pal[(g >= r) & (r > b) & (g - r < 25) & (g < 130)], 32)
    print("reds %d blues %d golds %d olives %d" % tuple(len(k) for k in (red, blue, gold, olive)))

    def box(x0, x1, y0, y1):
        return (x > x0) & (x < x1) & (y > y0) & (y < y1)

    # Steel: light on top and falling to dark, as on the sprite.
    fall = smooth(-0.44, 0.42, y)
    up, down = np.clip(ny, 0, 1), np.clip(-ny, 0, 1)
    face = np.clip(nz, 0, 1)
    s = 0.15 + 0.30 * fall + 0.34 * up ** 2 - 0.10 * down + 0.05 * face + 1.0 * m.edge
    s += 0.02 * np.clip(-nz, 0, 1)
    m.paint(y > -9, grey, s)
    rim = box(-0.268, 0.372, -0.381, 0.405) & (z > 0.206)
    m.paint(rim, grey, 0.40 + 0.34 * smooth(-0.40, 0.40, y) + 0.12 * up + 0.7 * m.edge)

    well = box(-0.375, -0.262, -0.29, 0.215) & (z < 0.19) & (z > 0.10)
    m.paint(well, grey, 0.10 + 0.05 * fall + 0.3 * m.edge)
    strip = (x < -0.375) & (y > -0.268) & (y < 0.190) & (z > 0.02) & (z < 0.188)
    m.paint(strip, olive, 0.30 + 0.45 * smooth(-0.475, -0.40, x) + 0.5 * m.edge)

    # The plug on the right: dark, seven gold contacts on both faces.
    plug = (x > 0.396) & (y > -0.275) & (y < 0.28)
    m.paint(plug, grey, 0.07 + 0.10 * up + 0.4 * m.edge)
    row = (0.232 - y) / 0.066
    contact = plug & (row > 0) & (row < 7) & (row % 1 < 0.56) & (np.abs(nz) > 0.6) & (x < 0.478)
    m.paint(contact, gold, 0.35 + 0.55 * smooth(0.50, 0.05, row % 1))

    foot = box(-0.150, 0.166, -0.50, -0.374)
    m.paint(foot, grey, 0.06 + 0.12 * up + 0.4 * m.edge)

    def lamp(zone, ramp, base=0.55):
        m.paint(zone, ramp, base + 0.35 * up - 0.25 * down + 0.10 * face + 0.5 * m.edge)
    lamp(box(-0.090, 0.099, -0.440, -0.380) & (z > 0.226), red)
    lamp(box(-0.449, -0.388, 0.290, 0.361) & (z > 0.206), red)
    lamp(box(-0.365, -0.304, 0.290, 0.361) & (z > 0.206), blue)
    top = (y > 0.4225) & (np.abs(z) < 0.112)
    lamp(top & (np.abs(x + 0.374) < 0.070), gold, 0.45)
    lamp(top & (np.abs(x + 0.006) < 0.074), blue, 0.45)

    x0, x1, y0, y1 = SCREEN
    glass = box(*SCREEN) & (z < 0.214) & (z > 0.10)
    column = np.clip(10 + (x - x0) / (x1 - x0) * 17, 10, 26.99).astype(int)
    line = np.clip(2 + (y1 - y) / (y1 - y0) * 23, 2, 24.99).astype(int)
    base = m.img.copy()
    for k, frame in enumerate("ABCD"):
        art = sprite(frame)
        m.img = base.copy()
        m.img[glass] = art[line, column][glass]
        for i, at in enumerate(LIGHTS):
            light = ((np.abs(x - LIGHT_X) < LIGHT_HALF + 0.005)
                     & (np.abs(y - at) < LIGHT_HALF + 0.005) & (z > 0.166))
            tone = 0.80 + 0.20 * face + 0.10 * up - 0.12 * down
            m.img[light] = (art[9 + 2 * i, 6] * np.clip(tone, 0, 1)[..., None])[light]
        if k:
            tex = np.dstack([np.clip(m.img.round(), 0, 255), np.full((SIZE, SIZE), 255)])
            Image.fromarray(tex.astype(np.uint8)).save(out / f"PMAP{frame}0_albedo.png")
        else:
            m.save()


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    Path(a.out).mkdir(parents=True, exist_ok=True)
    main(Path(a.out))
