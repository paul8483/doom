"""Shotgun guy's corpse, frame SPOSL0: the baron's method.

TRELLIS returned a clean body lying on its back. The hint drawn from the feet
was projected over it and smeared: armour on the belly, soles on the shins.
Here the bake only says WHERE armour, trousers, skin and blood are; colours
come from the shape and the sprite's palette. Its face was baked on the crown,
so head, eyes and the mask's blue windows are placed by hand. It also lay on its
shoulder blades with knees bent, boots in the air: lay_flat() lets it down.

Usage: python Tools/make_sergeant_corpse.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import cKDTree

from doomify3d import sprite_palette
from make_demon_model import bake_samples
from make_flask_model import REPO, SIZE, checked_solid, pick, ramp_of, smooth, unwrap
from make_imp_model import drop_specks
from make_key_model import simplify, write_obj

LUMP = "SPOSL0"
# The GLB stands (+Y head, +Z chest); the game wants it on its back, head to -Z.
TURN = np.array([[1, 0, 0], [0, 0, -1], [0, 1, 0]], float)


# Gap under the back by height along the body (GLB units), feet to crown.
GAP_Y = [-0.48, -0.27, -0.22, -0.18, -0.10, -0.02, 0.06, 0.14, 0.24, 0.30, 0.34, 0.38, 0.47]
GAP = [0.175, 0.172, 0.125, 0.096, 0.078, 0.052, 0.018, 0.0, 0.004, 0.022, 0.050, 0.082, 0.120]


def lay_flat(v):
    """Let every part down by the gap under it; its own thickness stays."""
    fine = np.linspace(-0.5, 0.5, 401)
    drop = gaussian_filter1d(np.interp(fine, GAP_Y, GAP), 8, mode="nearest")
    out = v.copy()
    out[:, 2] -= np.interp(v[:, 1], fine, drop)
    out[:, 2] -= 0.030 * smooth(0.22, 0.36, np.abs(v[:, 0]))    # the arms
    return out


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=30000)
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    glb, = (REPO / "Textures/Trellis2/GLB").glob(LUMP + "_*.glb")
    m = trimesh.load(glb, force="mesh")
    skin, st, normal, cavity = checked_solid(
        np.asarray(m.vertices), np.asarray(m.faces), 360, euler=2, ring=20,
        seal=(3, 5, 7, 10, 15, 19), seen=25)
    low, lt = simplify(skin, st, a.tris)
    verts, tris, cuv, lying = unwrap(low, lt, TURN, LUMP, out)
    uv = np.zeros((len(verts), 2))
    uv[tris] = cuv
    write_obj(out / f"{LUMP}.obj", LUMP, lay_flat(verts @ TURN.T) @ TURN, uv, tris)
    pos = lying @ TURN.T                                 # back to the GLB's axes

    flat = pos.reshape(-1, 3)
    near = cKDTree(skin).query(flat, workers=-1)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.0040, -1, 1)
    sp, col = bake_samples(m, 1_000_000)
    k = cKDTree(sp).query(flat, k=6, workers=-1)[1]
    r, g, b = np.maximum(np.median(col[k], axis=1), 1).T
    x, y, z = flat.T
    side = np.abs(x)

    red = (r > 1.8 * g) & (r > 22) & (y < 0.25) & (side < 0.12)
    hand = (r > 1.5 * b) & (r > 90) & (side > 0.34)
    green = (g > 1.3 * b) & (y < 0.06) & (y > -0.27) & ~hand
    green |= (y < -0.005) & (y > -0.16) & (side < 0.15)  # baked streaks
    vote = cKDTree(flat).query(flat, k=16, workers=-1)[1]
    red, hand, green = (
        drop_specks(flat, q[vote].mean(1) > 0.5, 60).reshape(SIZE, SIZE)
        for q in (red, hand, green))
    x, y, z = np.moveaxis(pos, -1, 0)
    side = np.abs(x)
    # The skull: what rises out of the collar, down to the mask.
    warm = ((r > 1.35 * b) & (r > 45)).reshape(SIZE, SIZE)
    head = (y > 0.352) & (side < 0.078) & (warm | ((side < 0.062) & (z > 0.02)))
    head |= (y > 0.415) & (side < 0.08)
    mask = (side < 0.034) & (y < 0.358) & (y > 0.235) & (z > 0.05)
    head &= ~mask

    pal = sprite_palette("SPOSA1").astype(int)
    print("grey", sorted({c[0] for c in pal.tolist() if max(c) - min(c) < 6}))
    iron = ramp_of(np.array([[c] * 3 for c in (
        7, 11, 19, 27, 35, 47, 59, 71, 83, 99, 115, 131, 151, 171, 191)]), 30)
    olive = ramp_of(np.array([
        [11, 15, 7], [23, 27, 11], [39, 43, 23], [55, 63, 39],
        [71, 79, 47], [87, 99, 59], [107, 119, 71]]), 20)
    flesh = ramp_of(np.array([
        [43, 23, 11], [79, 43, 27], [119, 67, 43], [155, 91, 59], [179, 115, 71],
        [203, 135, 91], [231, 159, 115]]), 20)
    blood = ramp_of(np.array([
        [43, 0, 0], [71, 0, 0], [99, 0, 0], [131, 0, 0], [163, 0, 0], [203, 0, 0]]), 16)

    # He is seen from above, so the chest side takes the light.
    ridge, groove = np.maximum(-cav, 0), np.maximum(cav, 0)
    up, along = nrm[..., 2], nrm[..., 1]
    rng = np.random.default_rng(5)
    noise = sum(np.sin(pos @ d + f) for d, f in zip(
        rng.normal(0, 90, (10, 3)), rng.random(10) * 6)) / 3.2
    light = np.where(up > 0, 0.26, 0.12) * up + 0.14 * along
    flank = 1 - np.abs(up)
    glint = np.clip(0.88 * up + 0.40 * along + 0.25 * nrm[..., 0], 0, 1)
    img = pick(iron, np.maximum(
        0.13 + 0.12 * up + 0.13 * along + 0.16 * glint ** 3 + 0.34 * glint ** 12
        + 0.42 * ridge + 0.018 * noise, 0.07) - 0.60 * groove)
    weave = 0.03 * np.sin(x * 900) * np.sin(y * 900)
    img[green] = pick(olive, np.maximum(
        0.27 + 1.1 * light - 0.10 * flank + 0.40 * ridge + weave, 0.08)
        - 0.45 * groove)[green]
    bare = hand | head
    img[bare] = pick(flesh, np.maximum(
        0.42 + 1.1 * light + 0.35 * ridge, 0.1) - 0.60 * groove)[bare]

    # Blood: the baked stain, a ragged rim, and the sprite's red scalp.
    shade = np.maximum(0.14 + 1.1 * light + 0.40 * ridge, 0.05) - 0.45 * groove
    dry = cKDTree(flat[~red.ravel()])
    deep = np.zeros((SIZE, SIZE))
    deep[red] = dry.query(pos[red], workers=-1)[0]
    stain = red & (deep > 0.003 * (1 + noise))
    run = 0.030 + 0.012 * noise + 0.010 * np.sin(y * 70)
    stain |= (up > 0) & (z > 0) & (y < 0.19) & (y > -0.03) & (side < run)
    img[stain] = pick(blood, shade + 0.13 * noise)[stain]
    scalp = head & (y > 0.412 + 0.010 * noise + 0.25 * np.maximum(x, 0))
    img[scalp] = pick(blood, shade + 0.06 + 0.10 * noise)[scalp]

    # Closed dark eyes under the brow.
    face = head & (z > 0.03)
    for s in (-1, 1):
        u, v = s * x - 0.036, y - 0.381
        v = v - 0.25 * u
        img[face & (np.hypot(u / 0.020, v / 0.0105) < 1)] = flesh[2]
        img[face & (np.hypot(u / 0.015, v / 0.0045) < 1)] = [11, 7, 7]

    # Mask windows: one on the snout, one on each cheek plate.
    front = (up > 0.2) & (z > 0.03)
    mid = front & (side < 0.0085) & (y > 0.262) & (y < 0.338)
    cheek = front & (np.abs(side - 0.052) < 0.0065) & (y > 0.277) & (y < 0.318)
    rim = front & (((side < 0.0135) & (y > 0.256) & (y < 0.344))
                   | ((np.abs(side - 0.052) < 0.011) & (y > 0.271) & (y < 0.324)))
    img[rim] = iron[1]
    lit = mid | cheek
    img[lit] = [0, 0, 203]
    img[mid & (side < 0.0045)] = [55, 55, 255]

    arr = np.dstack([np.clip(img.round(), 0, 255),
                     np.full((SIZE, SIZE), 255)]).astype(np.uint8)
    Image.fromarray(arr).save(out / f"{LUMP}_albedo.png")
    on = lit.astype(np.uint8) * 255
    Image.fromarray(np.dstack([on, on, on, 0 * on + 255])).save(
        out / f"{LUMP}_emission.png")
    print("red %.3f green %.3f hand %.3f head %.3f lit %.4f mean %.0f" % (
        red.mean(), green.mean(), hand.mean(), head.mean(), lit.mean(),
        (arr[..., :3] @ [.299, .587, .114]).mean()))


if __name__ == "__main__":
    main()
