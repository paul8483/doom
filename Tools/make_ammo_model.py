"""Clip (2007, CLIPA0) and ammo box (2048, AMMOA0): solid meshes, zone paint.

Same method as make_cell_model.py: TRELLIS gave the shapes, its bake lost the
drawing. The clip's rounds were a grey check pattern with torn brass, the box's
raised letters came out as garble instead of the sprite's AMMO.

Usage: python Tools/make_ammo_model.py --out <dir> [CLIPA0] [AMMOA0]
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
FONT = {"A": ("01110", "11011", "11011", "11111", "11011"),
        "M": ("11011", "11111", "11111", "10101", "10101"),
        "O": ("01110", "11011", "11011", "11011", "01110")}


class Model:
    """The rebuilt solid with a picture to paint on, in the GLB's own units."""

    def __init__(self, lump, out, slabs, tris, prepare=lambda v: v, seal=0,
                 crumbs=0, ring=12, glb=None):
        self.lump, self.out = lump, out
        m = trimesh.load(next((REPO / "Textures/Trellis2/GLB").glob((glb or lump) + "*.glb")),
                         force="mesh")
        v, t = prepare(np.asarray(m.vertices).copy()), np.asarray(m.faces)
        for box in slabs:                       # clean stand-ins for ragged sheets
            if isinstance(box, tuple):
                lo, hi = box
                box = trimesh.creation.box(np.subtract(hi, lo))
                box.apply_translation(np.add(hi, lo) / 2)
            t = np.r_[t, np.asarray(box.faces) + len(v)]
            v = np.r_[v, np.asarray(box.vertices)]
        skin, st, normal, cavity = checked_solid(v, t, 320, euler=None, ring=ring, seal=seal,
                                                 samples=40_000_000,
                                                 crumbs=crumbs)
        low, lt = simplify(skin, st, tris)
        self.verts, self.tris, self.cuv, pos = unwrap(low, lt, np.eye(3), lump, out)
        near = cKDTree(skin).query(pos.reshape(-1, 3), workers=-1)[1]
        self.nrm = normal[near].reshape(SIZE, SIZE, 3)
        cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.010, -1, 1)
        self.edge = 0.30 * np.maximum(-cav, 0) - 0.30 * np.maximum(cav, 0)
        self.pos = np.moveaxis(pos, -1, 0)
        self.img = np.zeros((SIZE, SIZE, 3))
        self.pal = sprite_palette(lump).astype(int)

    def paint(self, zone, ramp, shade):
        self.img[zone] = pick(ramp, np.broadcast_to(shade, zone.shape))[zone]

    def save(self):
        arr = np.dstack([np.clip(self.img.round(), 0, 255),
                         np.full((SIZE, SIZE), 255)]).astype(np.uint8)
        tex = Image.fromarray(arr)
        tex.save(self.out / f"{self.lump}_albedo.png")
        flip = np.array([1, -1, -1])            # render() looks from below
        compose([np.rot90(render(self.verts * flip, self.tris, self.cuv, tex, q), 2)
                 for q in (180, 135, 90, 0)], ["0", "45", "90", "180"],
                self.out / f"{self.lump}.png")


def clip(out):
    m = Model("CLIPA0", out, [((-0.169, -0.375, 0.085), (0.169, 0.425, 0.262)),
                              # the core, for walls too leaky to be filled
                              ((-0.11, -0.47, -0.19), (0.11, 0.47, 0.17))], 8000)
    x, y, z = m.pos
    ax, up = np.abs(x), m.nrm[..., 1]
    grey = m.pal[np.ptp(m.pal, axis=1) == 0]
    steel = ramp_of(np.r_[[[11, 11, 11]], grey], 32)
    gold = ramp_of(m.pal[m.pal[:, 0] - m.pal[:, 2] > 60], 32)

    # The magazine: near-black steel with lit edges.
    lam = np.clip(0.5 + 0.5 * up, 0, 1)
    m.paint(y > -9, steel, 0.10 + 0.16 * lam + 1.7 * m.edge)

    # Five rounds lie across it, brass and then steel, as rows on the sprite.
    row = (0.463 - y) / 0.158
    turn = row % 1
    lit = np.clip(1.05 - 1.15 * np.abs(turn - 0.36), 0, 1)      # a lying cylinder
    gap = (turn < 0.055) | (turn > 0.945)
    inside = (y < 0.428) & (y > -0.326)
    brass = inside & (z > -0.062) & (z < 0.085) & (ax > 0.134)
    m.paint(brass, gold, 0.18 + 0.80 * lit)
    m.paint(brass & (np.abs(z - 0.055) < 0.008), gold, 0.10)    # the case's rim
    lead = inside & (z > 0.085)
    front = smooth(0.262, 0.10, z)
    m.paint(lead, steel, 0.16 + (0.62 + 0.24 * front) * lit)
    m.paint((brass | lead) & gap, steel, 0.0)
    m.paint(lead & (z < 0.097), steel, 0.05)
    # End on: two columns of noses, one per side.
    nose = lead & (m.nrm[..., 2] > 0.7) & (z > 0.24)
    d = np.hypot(ax - 0.084, (turn - 0.5) * 0.158) / 0.070
    m.paint(nose, steel, 0.0)
    m.paint(nose & (d < 1), steel, 0.46 + 0.36 * np.clip(0.5 - turn, -0.5, 0.5) + 0.12 * (d < 0.8))
    m.paint(nose & (d < 0.42), steel, 0.95 - 0.40 * turn)
    m.paint((y <= -0.326) & (z > -0.062) & (y > -0.42), steel, 0.16)
    m.paint((y >= 0.428) & (z > 0.085), steel, 0.35)

    # The window at the back shows the rounds inside.
    window = (z < -0.19) & (ax < 0.078) & (y > -0.285) & (y < 0.292)
    rung = ((0.292 - y) / 0.0824) % 1
    m.paint(window, gold, 0.02 + 0.50 * np.clip(1.1 - 1.6 * np.abs(rung - 0.35), 0, 1))
    m.paint(window & (rung > 0.88), steel, 0.0)
    m.paint((z < -0.19) & ~window & (ax < 0.088) & (y > -0.295) & (y < 0.302), steel, 0.02)
    m.save()


def box(out):
    face = 0.404

    def flatten(v):                             # garbled letters back into the wall
        low = v[:, 1] < 0.09
        v[low, 2] = np.clip(v[low, 2], 0.008 - face, face - 0.008)
        return v

    m = Model("AMMOA0", out, [((-0.40, -0.34, -face), (0.40, 0.08, face)),
                               ((-0.40, 0.195, -0.412), (0.40, 0.335, 0.412)),
                               ((-0.465, -0.414, -0.376), (0.465, 0.37, 0.376))], 8000,
              flatten, seal=(3, 6))
    x, y, z = m.pos
    up, side = m.nrm[..., 1], np.abs(m.nrm[..., 0])
    pal = m.pal
    grey = ramp_of(np.r_[[[11, 11, 11], [35, 35, 35]], pal[np.ptp(pal, axis=1) == 0]], 32)
    olive = ramp_of(pal[(pal[:, 1] > pal[:, 0]) & (pal[:, 1] - pal[:, 2] > 15)], 32)
    gold = ramp_of(pal[pal[:, 0] - pal[:, 2] > 100], 24)

    fall = smooth(-0.42, 0.42, y)
    lam = np.clip(0.5 + 0.5 * up, 0, 1)
    m.paint(y > -9, olive, 0.17 + 0.24 * fall + 0.36 * lam ** 2 + m.edge)
    m.paint(y < -0.345, grey, 0.10 + 0.14 * lam + m.edge)
    band = (y > 0.125) & (y < 0.172) & (up < 0.75)
    m.paint(band, grey, 0.08 + 0.10 * smooth(0.125, 0.172, y))
    m.paint((y >= 0.172) & (y < 0.186) & (up < 0.6), olive, 0.85)

    # An embossed frame on the short sides.
    end = (side > 0.6) & (y < 0.12)
    rim = np.maximum(np.abs(z) - 0.27, np.abs(y + 0.115) - 0.165)
    m.paint(end & (np.abs(rim) < 0.012), olive, 0.72)
    m.paint(end & (np.abs(rim + 0.018) < 0.008), olive, 0.06)

    # Front and back; u runs to the reader's right on both.
    on = np.abs(z) > 0.385
    u = x * np.sign(z)

    def rect(x0, x1, y0, y1):
        return on & (u > x0) & (u < x1) & (y > y0) & (y < y1)

    m.paint(rect(-0.215, 0.215, -0.072, 0.072), olive, 0.02)
    m.paint(rect(-0.215, 0.215, -0.072, -0.060), olive, 0.62)
    tube = np.clip(1.1 - 1.5 * np.abs((y + 0.046) / 0.092 - 0.66), 0, 1)
    nose = np.abs(y) < 0.046 * np.sqrt(np.clip((u + 0.185) / 0.075, 0, 1))
    m.paint(rect(-0.185, 0.060, -0.046, 0.046) & nose, gold, 0.15 + 0.85 * tube)
    m.paint(rect(-0.055, -0.043, -0.046, 0.046), gold, 0.10)
    m.paint(rect(0.068, 0.170, -0.046, 0.046), grey, 0.20 + 0.75 * tube)
    m.paint(rect(0.148, 0.156, -0.046, 0.046), grey, 0.15)

    cell, left, top = 0.0305, -0.358, -0.118
    for dx, dy, light in ((0.010, -0.010, False), (0, 0, True)):
        for i, letter in enumerate("AMMO"):
            for r, line in enumerate(FONT[letter]):
                for c, bit in enumerate(line):
                    if bit == "1":
                        x0 = left + i * 6.15 * cell + c * cell + dx
                        y1 = top - r * cell + dy
                        q = rect(x0 - 5e-4, x0 + cell + 5e-4, y1 - cell - 5e-4, y1 + 5e-4)
                        m.paint(q, grey if light else olive,
                                0.52 + 0.48 * smooth(top - 5 * cell, top, y) if light else 0.0)

    clasp = (np.abs(z) > 0.36) & (np.abs(x) < 0.050) & (y > 0.090) & (y < 0.215)
    m.paint(clasp, grey, 0.05)
    m.paint(clasp & (np.abs(x) < 0.040) & (y > 0.100) & (y < 0.206), grey,
            0.50 + 0.48 * smooth(0.10, 0.20, y))
    m.save()


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("lumps", nargs="*", default=["CLIPA0", "AMMOA0"])
    args = ap.parse_args()
    Path(args.out).mkdir(parents=True, exist_ok=True)
    for name in args.lumps:
        {"CLIPA0": clip, "AMMOA0": box}[name](Path(args.out))
