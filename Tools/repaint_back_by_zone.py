"""Zombie and sergeant: one paint rule for every frame's back.

The fronts are one accepted set of projected hints and stay as they are, but for
a few light rags on legs and belt. The backs are each frame's own TRELLIS bake and drift: white boots in one frame,
grey in the next, green trousers turning brown. Here the bake only says WHERE
jacket, trousers, boots are and where their folds run; each zone takes the mean
and spread the same zone has on the fronts of all frames, in that zone's
colours of the sprite palette. Meshes, UVs and emission masks are not touched.

Usage: python Tools/repaint_back_by_zone.py --monster POSS --src <accepted
albedos> --out <dir>   (--src defaults to the installed folder)
"""
import argparse
import re
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.ndimage import distance_transform_edt
from scipy.spatial import cKDTree

import doomify3d
from make_demon_model import bake_samples
from make_flask_model import REPO, checked_solid
from repaint_back_from_anchor import PROJ, frame_cloud

SIZE = 256
K = PROJ // SIZE
LUM = np.array([.299, .587, .114])
# zone -> colours it may use on the back, dark to light, as a palette test
SHADES = {
    "red": lambda r, g, b: (r > 2.2 * g) & (r > 40),
    "green": lambda r, g, b: (g >= r) & (g > 1.25 * b) & (g < 1.55 * r),
    "skin": lambda r, g, b: (r > 1.12 * g) & (r < 2.1 * g) & (g >= b) & (b > 0.42 * r),
    "steel": lambda r, g, b: np.maximum(np.maximum(r, g), b)
             - np.minimum(np.minimum(r, g), b) < 6,
}
RAMP = {"collar": "red", "blood": "red", "trousers": "green", "jacket": "skin",
        "hands": "skin", "helmet": "skin", "scalp": "red", "belt": "steel",
        "boots": "steel", "armour": "steel", "gun": "steel"}


def zones(monster, frame, rgb, pos):
    """What part each point belongs to, by the bake's hue and the height."""
    r, g, b = np.maximum(rgb, 1).T
    x, y, z = pos.T
    x = np.abs(x)
    red = (r > 1.9 * g) & (r > 35)
    warm = (r > 1.25 * b) & (r >= g)
    out = np.full(len(rgb), "armour", object)
    if monster == "POSS":
        green = (g > 1.35 * b) & (g > 0.92 * r) & (y < 0.08)
        reach = (y < 0.06) | (z > 0.2) | (x > {"A": 0.22, "D": 0.36}.get(frame, 9))
        out[:] = "belt"
        out[warm] = "jacket"
        out[(y > 0.16) & (z < 0.12) & (x < 0.2)] = "jacket"
        out[warm & (rgb @ LUM < 62) & reach] = "hands"
        out[green | (warm & (y < 0.05) & (x < 0.15))] = "trousers"
        out[(y > 0.07) & (y < 0.12) & (x < 0.13) & (z < 0)] = "belt"
        out[y < -0.17] = np.where(green[y < -0.17], "trousers", "boots")
        neck = (y > 0.275) & (x < 0.14)
        out[red & neck] = "collar"
        out[red & ~neck & (y > 0.06) & (r > 60)] = "jacket"  # stray blood
        out[(y > 0.36) & ~red] = "helmet"
    else:
        green = (g > 1.35 * b) & (g > 0.92 * r) & (y < 0.12)
        out[green] = "trousers"
        out[y < -0.14] = np.where(green[y < -0.14], "trousers", "boots")
        flesh = warm & (r > 1.45 * b) & (r > 95)
        out[flesh] = "hands"
        out[(flesh | red) & (y > 0.33)] = "scalp"
        out[red & (y <= 0.33) & (y > 0)] = "hands"
    return out


def load(d, monster, frame):
    lump = f"{monster}{frame}1"
    pts, filled, shell, hidden = frame_cloud(d, lump, 256, 0.05)
    back_hi = np.zeros((PROJ, PROJ), bool)
    ij = np.argwhere(filled)
    back_hi[tuple(ij[shell | hidden].T)] = True
    where = np.zeros((PROJ, PROJ, 3))
    pts[:, 1] -= 0.5
    where[tuple(ij.T)] = pts
    # one point per texel: the filled sub-texel nearest its centre
    near = distance_transform_edt(~filled, return_distances=False, return_indices=True)
    c = np.arange(SIZE) * K + K // 2
    gi, gj = np.meshgrid(c, c, indexing="ij")
    ni, nj = near[0][gi, gj], near[1][gi, gj]
    pos = where[ni, nj].reshape(-1, 3)
    share = back_hi.reshape(SIZE, K, SIZE, K).sum((1, 3))
    full = filled.reshape(SIZE, K, SIZE, K).sum((1, 3))
    back = np.where(full > 0, share > 0.5 * full, back_hi[ni, nj])
    covered = full > 0

    glb = sorted((REPO / "Textures/Trellis2/GLB").glob(lump + "_*.glb"))[-1]
    m = trimesh.load(glb, force="mesh")
    sp, col = bake_samples(m, 600_000)
    # Shape terms come from a closed copy: the bake's own shells are double.
    skin, _, nrm, cavity = checked_solid(
        np.asarray(m.vertices), np.asarray(m.faces), 300, euler=None, ring=20,
        seal=(3, 5, 7, 10, 15, 19), seen=25)
    some = pos[covered.ravel()][::97]
    best = None
    for yaw in range(0, 360, 5):                          # some were turned
        q = np.radians(yaw)
        rot = np.array([[np.cos(q), 0, -np.sin(q)], [0, 1, 0], [np.sin(q), 0, np.cos(q)]])
        s = sp[::20] @ rot
        s = s - (s.min(0) + s.max(0)) / 2 + (some.min(0) + some.max(0)) / 2
        e = cKDTree(s).query(some)[0].mean()
        if best is None or e < best[0]:
            best = e, yaw, rot
    err, yaw, rot = best
    sp, nrm, skin = sp @ rot, nrm @ rot, skin @ rot
    shift = (some.min(0) + some.max(0) - sp.min(0) - sp.max(0)) / 2
    sp, skin = sp + shift, skin + shift
    k = cKDTree(sp).query(pos, k=12, workers=2)[1]
    rgb = np.median(col[k], axis=1)
    s = cKDTree(skin).query(pos, workers=2)[1]
    n, cav = nrm[s], np.clip(cavity[s] / 0.0055, -1, 1)
    # Thin parts (a gun) fall within the rear shell's tolerance: what the front
    # view sees stays as it was.
    cell = np.round(pos[:, :2] * 200).astype(int)
    _, inv = np.unique(cell, axis=0, return_inverse=True)
    inv = inv.ravel()
    top = np.full(inv.max() + 1, -np.inf)
    np.maximum.at(top, inv, np.where(covered.ravel(), pos[:, 2], -np.inf))
    back &= ~((n[:, 2] > 0.1) & (pos[:, 2] > top[inv] - 0.02)).reshape(SIZE, SIZE)
    alb = np.asarray(Image.open(d / f"{lump}_albedo.png").convert("RGBA")).copy()
    print(lump, "yaw", yaw, "err %.4f" % err, "back %.2f" % back.mean())
    return dict(lump=lump, pos=pos, back=back.ravel(), covered=covered.ravel(),
                rgb=rgb, n=n, cav=cav, alb=alb)


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--monster", required=True, choices=["POSS", "SPOS"])
    p.add_argument("--src")
    p.add_argument("--out", required=True)
    a = p.parse_args()
    src = Path(a.src or REPO / "Assets/Resources/ExperimentalMonsters" / a.monster)
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)
    pal = doomify3d.sprite_palette(a.monster + "A1").astype(float)
    ramps = {}
    for name, test in SHADES.items():
        c = pal[test(*pal.T)]
        ramps[name] = c[np.argsort(c @ LUM)]
        print(name, ramps[name].astype(int).tolist())

    frames = [load(src, a.monster, f) for f in "ABCDEFG"]
    for f in frames:
        votes = zones(a.monster, f["lump"][4], f["rgb"], f["pos"])
        names, code = np.unique(votes, return_inverse=True)
        near = cKDTree(f["pos"]).query(f["pos"], k=24, workers=2)[1]
        count = np.stack([(code[near] == i).sum(1) for i in range(len(names))], 1)
        f["zone"] = names[count.argmax(1)]
    # The red on the fronts is mixed with skin and orange; name it by hand.
    target = {"collar": (34, 13), "scalp": (42, 12)}
    for z in RAMP:
        if z in target:
            continue
        lum = np.concatenate([
            (f["alb"].reshape(-1, 4)[:, :3] @ LUM)[
                (f["zone"] == z) & ~f["back"] & f["covered"] & (f["n"][:, 2] > 0.3)]
            for f in frames])
        if len(lum) > 200:
            lo, hi = np.percentile(lum, [5, 95])
            lum = np.clip(lum, lo, hi)
            target[z] = lum.mean(), lum.std()
            print("%-9s front mean %5.1f std %4.1f n %d" % (z, *target[z], len(lum)))

    for f in frames:
        near = cKDTree(f["pos"]).query(f["pos"], k=20, workers=2)[1]
        up, rear = f["n"][:, 1], -f["n"][:, 2]
        glint = np.clip(0.55 * up + 0.835 * rear, 0, 1)
        light = (0.7 * up + 0.5 * rear - 0.55 + 1.3 * glint ** 6
                 + 1.1 * np.maximum(-f["cav"], 0) - 1.6 * np.maximum(f["cav"], 0))
        lum = np.median((f["rgb"] @ LUM)[near[:, :9]], axis=1)
        img = f["alb"].reshape(-1, 4).copy()
        now = img[:, :3] @ LUM
        for z in np.unique(f["zone"]):
            on = (f["zone"] == z) & f["back"]
            if z not in target or on.sum() < 5:
                continue
            if z in ("boots", "trousers", "belt"):       # light rags on the front
                stray = np.median(now[near[:, :9]], axis=1) > target[z][0] + 2.0 * target[z][1]
                stray |= now > target[z][0] + 2.8 * target[z][1]
                on |= (f["zone"] == z) & stray
            fold = np.clip((lum[on] - np.median(lum[on])) / max(lum[on].std(), 4), -2, 2)
            want = target[z][0] + target[z][1] * (0.35 * fold + 0.75 * light[on])
            if a.monster == "SPOS" and RAMP[z] == "steel":
                want = want * 0.76          # the front reads darker than its mean
            ramp = ramps[RAMP[z]]
            step = np.abs(want[:, None] - (ramp @ LUM)[None]).argmin(1)
            img[on, :3] = ramp[step]
        Image.fromarray(img.reshape(SIZE, SIZE, 4)).save(out / f"{f['lump']}_albedo.png")


if __name__ == "__main__":
    main()
