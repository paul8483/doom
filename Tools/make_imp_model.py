"""Imp (3001), live frames TROOA1-TROOH1: the demon's method.

TRELLIS gave every frame a clean shape and clean paint, but its own tone, plus
extras no other frame has (yellow plates on the back in A and G, yellow leg
spikes in D). The hint projection that evened the tone left grey patches and
yellow stains on the tentacles. Here the bake only says WHERE horns, plates,
claws and eyes are; colours come from the shape and the sprite's palette by one
rule for all frames.

Usage: python Tools/make_imp_model.py --frame A1 --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree

from doomify3d import compose, render
from make_demon_model import bake_samples, otsu
from make_flask_model import REPO, SIZE, checked_solid, pick, ramp_of, smooth, unwrap
from make_key_model import simplify

# Eye centres (x, y), GLB units; the imp looks along +Z.
EYES = {
    "A1": ((-0.050, 0.310), (0.050, 0.310)), "B1": ((-0.046, 0.326), (0.046, 0.327)),
    "C1": ((-0.056, 0.326), (0.059, 0.328)), "D1": ((-0.061, 0.319), (0.065, 0.318)),
    "E1": ((-0.031, 0.346), (0.072, 0.344)), "F1": ((-0.050, 0.244), (0.029, 0.240)),
    "G1": ((-0.061, 0.154), (0.058, 0.155)), "H1": ((0.095, 0.333), (0.149, 0.293)),
}
# A slit leads into these hollow bodies (make_key_model.solid).
SEAL = {"E1": 4, "H1": 7}


def drop_specks(at, mask, least=110):
    """Clear patches smaller than `least` texels on the surface."""
    i = np.flatnonzero(mask)
    d, k = cKDTree(at[i]).query(at[i], k=9, workers=2)
    row = np.repeat(np.arange(len(i)), 8)
    link = d[:, 1:].ravel() < 0.008
    patch = connected_components(coo_matrix(
        (np.ones(link.sum()), (row[link], k[:, 1:].ravel()[link])),
        shape=(len(i),) * 2), directed=False)[1]
    out = np.zeros(len(mask), bool)
    out[i] = np.bincount(patch)[patch] >= least
    return out


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--frame", required=True, choices=sorted(EYES))
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=30000)
    a = p.parse_args()
    lump = "TROO" + a.frame
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    glb, = (REPO / "Textures/Trellis2/GLB").glob(lump + "_*.glb")
    m = trimesh.load(glb, force="mesh")
    skin, st, normal, cavity = checked_solid(
        np.asarray(m.vertices), np.asarray(m.faces), 360, euler=None, ring=24,
        seal=SEAL.get(a.frame, 0))
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, np.eye(3), lump, out)

    flat = pos.reshape(-1, 3)
    near = cKDTree(skin).query(flat, workers=2)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.0055, -1, 1)
    sp, col = bake_samples(m, 1_000_000)
    k = cKDTree(sp).query(flat, k=6, workers=2)[1]
    bake = np.median(col[k], axis=1)
    r, g, b = np.maximum(bake, 1).T
    x, y, z = flat.T

    # Yellow is the bake with little blue for its red; the cut is per frame,
    # because frame G's brown is far warmer than the others'.
    red = (r > (1.95 if a.frame == "G1" else 1.7) * g) & (r > 50)
    sat = 1 - b / r
    cut = otsu(sat[~red & (r > 25)])
    yellow = ~red & (sat > cut) & (r > 45)
    print(lump, "cut %.2f" % cut, "body sat %.2f" % np.median(sat[~red & ~yellow]),
          "yellow %.3f red %.3f" % (yellow.mean(), red.mean()))

    # Every frame gets the same plan: plates on the belly, claws on hands and
    # feet, horns in front. What single frames add on the back stays brown.
    eye_y = np.mean([e[1] for e in EYES[a.frame]])
    head = (y > eye_y - 0.10) & (np.abs(x) < 0.21)
    hand = np.abs(x) > 0.20
    behind = (z < 0.0) & ~hand
    if a.frame == "D1":
        behind = ((z < 0) | (nrm[..., 2].ravel() < 0)) & ~hand
        behind &= y > -0.43                              # leg spikes
    else:
        behind &= y > -0.33
    keel = (np.abs(x) < 0.030) & (y > -0.33) & (a.frame != "H1")
    sole = nrm[..., 1].ravel() < -0.65
    yellow &= ~head & ~behind & ~keel & ~(sole & (y < -0.38))
    red &= z > {"H1": -1, "F1": -0.14, "E1": -0.14,
                "C1": -0.05, "A1": -0.05}.get(a.frame, -0.09)
    red &= y > eye_y - 0.07

    vote = cKDTree(flat).query(flat, k=16, workers=2)[1]
    red, yellow = red[vote].mean(1) > 0.5, yellow[vote].mean(1) > 0.5
    red, yellow = drop_specks(flat, red), drop_specks(flat, yellow)
    red, yellow = red.reshape(SIZE, SIZE), yellow.reshape(SIZE, SIZE)
    x, y, z = np.moveaxis(pos, -1, 0)

    brown = ramp_of(np.array([
        [11, 11, 11], [23, 15, 7], [31, 23, 11], [47, 27, 11], [63, 43, 27],
        [79, 59, 35], [95, 67, 35], [107, 71, 39], [127, 83, 47],
        [155, 99, 59], [179, 115, 71], [215, 139, 91]]), 28)
    gold = ramp_of(np.array([
        [115, 43, 0], [135, 67, 7], [155, 91, 19], [175, 123, 31],
        [195, 155, 47], [215, 187, 67], [235, 219, 87]]), 18)
    blood = ramp_of(np.array([
        [79, 0, 0], [115, 0, 0], [155, 0, 0], [203, 0, 0], [255, 0, 0]]), 18)

    # Light from above and a little from the front; folds do most of the work.
    ridge, groove = np.maximum(-cav, 0), np.maximum(cav, 0)
    light = 0.28 * nrm[..., 1] + np.where(
        nrm[..., 2] > 0, 0.12, -0.09) * nrm[..., 2]     # the back must not go black
    # Dark flanks, as the sprite's outlines; leathery grain on bare skin.
    flank = 1 - np.abs(nrm[..., 2])
    grain = sum(np.sin(pos @ d) for d in np.random.default_rng(3).normal(0, 210, (14, 3)))
    img = pick(brown, np.maximum(
        0.13 + 1.15 * light - 0.20 * flank ** 2 + 0.013 * grain + 0.62 * ridge,
        0.10) - 0.55 * groove)
    plate = yellow & (groove < 0.40)
    # Plates burn from orange edges to a yellow middle.
    skin_pt = flat[~plate.ravel()]
    edge = np.zeros((SIZE, SIZE))
    edge[plate] = cKDTree(skin_pt).query(pos[plate], workers=2)[0]
    img[plate] = pick(gold, 0.02 + 0.42 * smooth(0, 0.022, edge) + 1.0 * light
                      + 0.25 * ridge - 0.5 * groove + 0.012 * grain)[plate]
    img[red] = pick(blood, 0.20 + 1.8 * light + 0.45 * ridge - 0.6 * groove)[red]

    # Slit eyes in dark sockets, slanting down to the nose.
    (ax, ay), (bx, by) = EYES[a.frame]
    tilt = np.arctan2(by - ay, bx - ax)                  # H's head leans
    for ex, ey, side in ((ax, ay, -1), (bx, by, 1)):
        q = tilt + side * 0.42
        u = (x - ex) * np.cos(q) + (y - ey) * np.sin(q)
        v = -(x - ex) * np.sin(q) + (y - ey) * np.cos(q)
        there = (np.hypot(x - ex, y - ey) < 0.05) & (z > 0) & (nrm[..., 2] > 0)
        there &= z > np.percentile(z[there], 90) - 0.05
        img[there & (np.hypot(u / 0.040, v / 0.026) < 1)] = brown[0]
        d = np.hypot(u / 0.024, v / 0.0125)
        img[there & (d < 1)] = gold[-5]
        img[there & (d < 0.6)] = [255, 255, 115]

    arr = np.dstack([np.clip(img.round(), 0, 255),
                     np.full((SIZE, SIZE), 255)]).astype(np.uint8)
    pic = Image.fromarray(arr)
    pic.save(out / f"{lump}_albedo.png")
    compose([render(verts, tris, cuv, pic, q) for q in (0, 90, 180, 270)],
            [lump, "90", "180", "270"], out / f"panel-{lump}.png")


if __name__ == "__main__":
    main()
