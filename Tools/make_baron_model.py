"""Baron of Hell (3003), live frames BOSSA1-BOSSH1: the demon's method.

TRELLIS gave every frame a clean shape and clean paint. The hint projection
over it printed the chest on the back, tore the paint into black specks, and
took frame A - which came back turned a quarter - from the side. Here the bake
only says WHERE steel, muscle, bands and orb are; colours come from the shape
and the sprite's palette by one rule for all frames.

Usage: python Tools/make_baron_model.py --frame A1 --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.spatial import cKDTree

from doomify3d import compose, render
from make_demon_model import bake_samples
from make_flask_model import REPO, SIZE, checked_solid, pick, ramp_of, smooth, unwrap
from make_imp_model import drop_specks
from make_key_model import simplify

FRAMES = ["A1", "B1", "C1", "D1", "E1", "F1", "G1", "H1"]
# Frame A faces +X in its GLB; row vectors, applied after the unwrap.
TURN = {"A1": np.array([[0, 0, 1], [0, 1, 0], [-1, 0, 0]], float)}
# TRELLIS left the pauldrons, soles and cannon open: (closing steps, seen) per
# frame, see solid() in make_key_model.py. C1 and D1 are closed as they come.
HEEL = {"A1": -0.06, "B1": -0.25, "E1": -0.06, "F1": -0.06, "G1": -0.06, "H1": 0.06}
STEPS = (3, 5, 7, 10, 15, 19)
SEAL = {"A1": (STEPS, 25), "B1": (STEPS, 25), "E1": (STEPS, 23),
        "F1": ((3, 4, 5, 7, 10, 15, 19, 24), 22), "G1": (STEPS, 23),
        "H1": (STEPS, 23)}


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--frame", required=True, choices=FRAMES)
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=30000)
    a = p.parse_args()
    lump = "BOSS" + a.frame
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    glb, = (REPO / "Textures/Trellis2/GLB").glob(lump + "_*.glb")
    m = trimesh.load(glb, force="mesh")
    turn = TURN.get(a.frame, np.eye(3))
    seal, seen = SEAL.get(a.frame, (0, 0))
    skin, st, normal, cavity = checked_solid(
        np.asarray(m.vertices), np.asarray(m.faces), 360, euler=None, ring=24,
        seal=seal, seen=seen)
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, pos = unwrap(low, lt, turn, lump, out)
    skin, normal = skin @ turn, normal @ turn

    flat = pos.reshape(-1, 3)
    near = cKDTree(skin).query(flat, workers=2)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.0055, -1, 1)
    sp, col = bake_samples(m, 1_000_000)
    k = cKDTree(sp @ turn).query(flat, k=6, workers=2)[1]
    bake = np.median(col[k], axis=1)
    r, g, b = np.maximum(bake, 1).T
    x, y, z = flat.T

    top = bake.max(1)
    vivid = (top - bake.min(1)) / np.maximum(top, 1) > 0.36
    vivid &= top > 22
    red = vivid & (r > 2.2 * g)
    green = vivid & ~red & (g > 1.12 * r)
    band = vivid & ~red & ~green
    foot = y < -0.33
    green |= band & foot
    band &= ~foot
    # Green heels, soles and calf stripes came on some frames only.
    if a.frame in HEEL:
        green &= ~(foot & (z < HEEL[a.frame]))
    green &= ~((y < -0.17) & ~foot)
    if a.frame == "H1":                                  # knobs behind the skull
        green &= ~((y > 0.15) & (z < 0.03) & (np.abs(x) < 0.16))
        green &= ~((y > 0.27) & (z < 0.03) & (np.abs(x) < 0.24))
    lum = bake @ [.299, .587, .114]
    steel = np.median(lum[~vivid])
    socket = ~vivid & (lum < 0.42 * steel) & (y > 0.22) & (z > 0.05) & (np.abs(x) < 0.12)

    vote = cKDTree(flat).query(flat, k=16, workers=2)[1]
    red, green, band, socket = (
        drop_specks(flat, q[vote].mean(1) > 0.5, 60).reshape(SIZE, SIZE)
        for q in (red, green, band, socket))
    ring = np.zeros_like(band)                           # the orb's mount
    if red.any():
        orb = flat[red.ravel()]
        ring = (cKDTree(orb).query(flat, workers=2)[0] < 0.035).reshape(SIZE, SIZE)
        ring &= band | green
    x, y, z = np.moveaxis(pos, -1, 0)
    print(lump, "red %.3f green %.3f band %.3f socket %.3f"
          % (red.mean(), green.mean(), band.mean(), socket.mean()))

    iron = ramp_of(np.array([[c] * 3 for c in (
        11, 19, 27, 39, 55, 71, 87, 107, 127, 147, 167, 183, 203, 223, 239)]), 32)
    moss = ramp_of(np.array([
        [11, 23, 7], [23, 51, 15], [31, 67, 23], [39, 83, 27], [55, 115, 43],
        [67, 147, 55], [83, 175, 71], [103, 223, 95]]), 24)
    gold = ramp_of(np.array([
        [95, 67, 35], [127, 83, 47], [195, 155, 47], [215, 187, 67],
        [235, 219, 87]]), 16)
    wood = ramp_of(np.array([[31, 23, 11], [63, 43, 27], [107, 71, 39], [127, 83, 47]]), 12)
    blood = ramp_of(np.array([
        [107, 27, 27], [163, 59, 59], [187, 87, 87], [255, 95, 95]]), 14)

    ridge, groove = np.maximum(-cav, 0), np.maximum(cav, 0)
    up, face = nrm[..., 1], nrm[..., 2]
    light = 0.30 * up + np.where(face > 0, 0.16, -0.12) * face
    flank = 1 - np.abs(face)
    # Polished plate: a small white glint over dark steel, a faint floor bounce.
    glint = np.maximum(0.55 * up + 0.835 * face, 0.95 * (0.55 * up - 0.835 * face))
    glint = np.clip(glint, 0, 1)
    img = pick(iron, np.maximum(
        0.27 + 0.16 * up + 0.22 * glint ** 2 + 0.42 * glint ** 9
        + 0.16 * smooth(-0.35, -0.85, up) - 0.12 * flank ** 2 + 0.45 * ridge,
        0.10) - 0.85 * groove)
    img[green] = pick(moss, np.maximum(
        0.24 + 0.8 * light + 0.45 * glint ** 7 - 0.14 * flank ** 2 + 0.75 * ridge, 0.10) - 0.70 * groove)[green]
    claw = green & (y < -0.33)
    tip = claw & (up > 0.25) & (groove < 0.3)
    img[tip] = pick(gold, 0.10 + 0.8 * up + 0.2 * ridge)[tip]
    img[band] = pick(gold, 0.45 + 1.2 * light + 0.3 * ridge - 0.6 * groove)[band]
    img[ring] = pick(wood, 0.45 + 1.2 * light + 0.4 * ridge - 0.6 * groove)[ring]
    img[red] = pick(blood, 0.12 + 1.0 * light + 0.7 * glint ** 5 + 0.3 * ridge - 0.6 * groove)[red]
    img[socket] = iron[0]

    arr = np.dstack([np.clip(img.round(), 0, 255),
                     np.full((SIZE, SIZE), 255)]).astype(np.uint8)
    pic = Image.fromarray(arr)
    pic.save(out / f"{lump}_albedo.png")
    compose([render(verts, tris, cuv, pic, q) for q in (0, 90, 180, 270)],
            [lump, "90", "180", "270"], out / f"panel-{lump}.png")


if __name__ == "__main__":
    main()
