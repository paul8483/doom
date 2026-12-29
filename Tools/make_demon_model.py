"""Demon (3002) and spectre (58), live frames SARGA1-SARGH1.

TRELLIS gave every frame a clean shape - maw, teeth, horns, segments - but its
own colour, from maroon to magenta; a front projection of the drawings hid that
at the price of a smeared maw and stains on the sides. Here the bake only says
WHERE horns and teeth are. Every colour comes from the shape and the sprite's
palette by one rule for all frames, so nothing flickers while it walks.

Usage: python Tools/make_demon_model.py --frame A1 --out <dir>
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

# Inside of the lips, seen from the front: centre x, y and radii, GLB units.
MAW = {
    "A1": (-0.046, 0.208, 0.066, 0.086), "B1": (-0.044, 0.225, 0.070, 0.093),
    "C1": (0.143, 0.227, 0.062, 0.084), "D1": (-0.047, 0.218, 0.060, 0.086),
    "E1": (-0.044, 0.195, 0.073, 0.095), "F1": (0.000, 0.211, 0.088, 0.113),
    "G1": (-0.052, 0.173, 0.062, 0.080), "H1": (-0.042, 0.232, 0.068, 0.080),
}

# These throats open straight into the hollow body: a plug at this depth, or
# the inside cannot be filled.
THROAT = {"B1": (-0.044, 0.225, 0.068), "C1": (0.135, 0.230, 0.055)}


def otsu(x):
    h, e = np.histogram(x, 128)
    c = (e[1:] + e[:-1]) / 2
    w = np.cumsum(h)
    m = np.cumsum(h * c)
    with np.errstate(all="ignore"):
        k = (m[-1] * w / w[-1] - m) ** 2 / (w * (w[-1] - w))
    return c[np.nanargmax(k[:-1])]


def bake_samples(mesh, count):
    """Surface points with the colour TRELLIS baked there."""
    tex = np.asarray(mesh.visual.material.baseColorTexture.convert("RGB"))
    n = tex.shape[0]
    p, f = trimesh.sample.sample_surface(mesh, count, seed=1)[:2]
    w = trimesh.triangles.points_to_barycentric(mesh.triangles[f], p)
    uv = (mesh.visual.uv[mesh.faces[f]] * w[..., None]).sum(1)
    col = tex[np.clip(((1 - uv[:, 1]) * n).astype(int), 0, n - 1),
              np.clip((uv[:, 0] * n).astype(int), 0, n - 1)]
    return p, col.astype(float)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--frame", required=True, choices=sorted(MAW))
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=30000)
    a = p.parse_args()
    lump = "SARG" + a.frame
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    glb, = (REPO / "Textures/Trellis2/GLB").glob(lump + "_*.glb")
    m = trimesh.load(glb, force="mesh")
    mv, mf = np.asarray(m.vertices), np.asarray(m.faces)
    if a.frame in THROAT:
        plug = trimesh.creation.cylinder(radius=0.055, height=0.02, sections=48)
        mf = np.r_[mf, np.asarray(plug.faces) + len(mv)]
        mv = np.r_[mv, np.asarray(plug.vertices) + THROAT[a.frame]]
    skin, st, normal, cavity = checked_solid(
        mv, mf, 360, euler=None, ring=24)
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, np.eye(3), lump, out)

    near = cKDTree(skin).query(pos.reshape(-1, 3), workers=2)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.0055, -1, 1)
    sp, col = bake_samples(m, 1_000_000)
    k = cKDTree(sp).query(pos.reshape(-1, 3), k=6, workers=2)[1]
    bake = np.median(col[k], axis=1).reshape(SIZE, SIZE, 3)
    x, y, z = np.moveaxis(pos, -1, 0)
    r, g, b = np.moveaxis(bake, -1, 0)

    cx, cy, rx, ry = MAW[a.frame]
    d = np.hypot((x - cx) / rx, (y - cy) / ry)          # 1 = inner lip
    front = z > 0.02
    maw = (d < 1.0) & (z > -0.06)                       # the throat goes deep
    bright = g - 0.5 * b
    cut = otsu(bright[maw])
    if a.frame == "A1":                 # pale gums: split once more
        cut = otsu(bright[maw & (bright > cut)])
    teeth = maw & (bright > cut)
    # Horns lean from the flesh's own hue towards orange or towards pure red.
    skin_at = front & (d > 1.25) & (d < 3)
    warm, blue = (g - b) / np.maximum(r, 1), b / np.maximum(r, 1)
    horn = (warm > np.median(warm[skin_at]) + 0.11) | \
        (blue < np.median(blue[skin_at]) - 0.15)
    crown = (z > -0.10) & (d > 1.15) & (y > cy - 0.05)
    horn &= crown & \
        ((y > cy + 0.4 * ry) | (np.abs(x - cx) > rx + 0.075))
    # Vote among neighbours on the surface: no stray specks, whole tips.
    flat = pos.reshape(-1, 3)
    vote = cKDTree(flat).query(flat[crown.ravel()], k=40, workers=2)[1]
    full = np.zeros(horn.size, bool)
    full[crown.ravel()] = horn.ravel()[vote].mean(1) > 0.5
    horn = full.reshape(horn.shape) & (d > 1.1)

    pal = sprite_palette("SARGA1").astype(int)
    red = pal[(pal[:, 1] == pal[:, 2]) & (pal[:, 0] - pal[:, 1] > 50)]
    flesh = ramp_of(red[red[:, 0] >= 91], 28)
    gore = ramp_of(red[red[:, 0] <= 143], 16)
    orange = ramp_of(pal[(pal[:, 0] - pal[:, 1] > 90) & (pal[:, 1] - pal[:, 2] > 30)], 16)
    bone = ramp_of(np.array([[155, 127, 107], [255, 183, 183], [255, 223, 203]]), 12)

    # Light from above and a little from the front; folds do most of the work.
    ridge, groove = np.maximum(-cav, 0), np.maximum(cav, 0)
    light = 0.5 + 0.30 * nrm[..., 1] + 0.08 * nrm[..., 2]
    s = np.maximum(1.5 * (light - 0.5) + 0.44, 0.24) + 0.36 * ridge - 0.95 * groove
    s -= 0.12 * smooth(-0.25, -0.5, y)
    s -= 0.22 * front * smooth(1.22, 1.0, d)            # lips turn inwards
    img = pick(flesh, s)

    rim = z[maw].max()
    deep = smooth(0.0, 0.055, rim - z)
    img[maw] = pick(gore, 0.95 - 0.95 * deep - 0.3 * groove)[maw]
    img[teeth] = pick(bone, 1.0 - 0.55 * smooth(0.55, 1.0, d) - 0.4 * groove)[teeth]
    img[horn] = pick(orange, 2.2 * (light - 0.5) + 0.5 + 0.3 * ridge - 0.4 * groove)[horn]
    print(lump, "teeth", int(teeth.sum()), "horn", int(horn.sum()), "maw", int(maw.sum()))

    arr = np.dstack([np.clip(img.round(), 0, 255),
                     np.full((SIZE, SIZE), 255)]).astype(np.uint8)
    pic = Image.fromarray(arr)
    pic.save(out / f"{lump}_albedo.png")
    compose([render(verts, tris, cuv, pic, q) for q in (0, 35, 120, 240)],
            [lump, "35", "120", "240"], out / f"panel-{lump}.png")


if __name__ == "__main__":
    main()
