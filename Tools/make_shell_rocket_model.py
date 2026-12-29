"""Shells (2008, SHELA0), rocket (2010, ROCKA0), chainsaw (2005, CSAWA0).

Shells and rocket are rebuilt and painted from geometry like the ammo box
(make_ammo_model.py): TRELLIS left them flat, without the metal shine that
makes the sprites read. The chainsaw keeps its mesh and UVs - its bake holds
every detail, only squeezed into one grey - so each material just gets its own
ramp back, as for the torch stands (recolour_torch_stand.py).

Usage: python Tools/make_shell_rocket_model.py --out <dir> [SHELA0] [ROCKA0] [CSAWA0]
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.ndimage import distance_transform_edt, median_filter

from doomify3d import compose, load_obj, render
from make_ammo_model import Model
from make_flask_model import SIZE, pick, ramp_of, smooth
from make_key_model import rasterize

REPO = Path(__file__).resolve().parent.parent


def shine(phi, start, lobes, sharp):
    """Soft vertical highlights, so a cylinder looks round from any side."""
    return (0.5 + 0.5 * np.cos(lobes * (phi - np.radians(start)))) ** sharp


def post(cx, cz, radius, low, high):
    """An upright cylinder, to fill a part whose own walls leak."""
    c = trimesh.creation.cylinder(radius=radius, height=high - low, sections=64)
    c.apply_transform(trimesh.transformations.rotation_matrix(np.pi / 2, [1, 0, 0]))
    c.apply_translation([cx, (low + high) / 2, cz])
    return c


def shells(out):
    core = [((-0.27, -0.350, -0.228), (0.27, -0.112, 0.228))]
    core += [post(c, 0, 0.228, -0.350, -0.112) for c in (-0.27, 0.27)]
    core += [post(c, 0, 0.150, -0.2, 0.045) for c in (-0.318, 0, 0.318)]
    core += [post(c, 0, 0.128, -0.2, 0.350) for c in (-0.318, 0, 0.318)]
    m = Model("SHELA0", out, core, 9000, seal=(3, 6))
    x, y, z = m.pos
    up = m.nrm[..., 1]
    olive = ramp_of(m.pal[(m.pal[:, 1] > m.pal[:, 0])], 32)
    warm = m.pal[m.pal[:, 0] > m.pal[:, 1]]
    gold = ramp_of(np.r_[warm[warm[:, 1] > 80], [[255, 255, 160]]], 32)
    case = ramp_of(np.r_[[[55, 19, 0], [83, 31, 0]], warm[warm[:, 1] < 130]], 32)

    cx = np.round(np.clip(x / 0.318, -1, 1)) * 0.318
    r, phi = np.hypot(x - cx, z), np.arctan2(x - cx, z)
    lit = shine(phi, 25, 4, 1.4)

    tray = y < -0.100
    side = 0.24 + 0.20 * smooth(-0.36, -0.10, y)
    m.paint(tray, olive, np.where(up > 0.5, 0.60, side) + m.edge)
    m.paint(tray & (y > -0.130) & (up < 0.75), olive, 0.82)
    m.paint(y < -0.315, olive, 0.10)
    m.paint((np.abs(y + 0.300) < 0.008) & (up < 0.5), olive, 0.0)
    cup = ~tray & ((y < 0.062) | (r > 0.146))
    m.paint(cup, olive, 0.22 + 0.55 * lit)
    m.paint(cup & (y < -0.082), olive, 0.02)
    m.paint(cup & (y > 0.030), olive, 0.70 + 0.28 * lit)
    m.paint(cup & (up > 0.6) & (y > 0.030) & (r < 0.143), olive, 0.02)

    body = ~tray & ~cup
    m.paint(body, case, 0.14 + 0.80 * lit)
    m.paint(body & (y < 0.078), case, 0.0)
    m.paint(body & (y > 0.225), case, 0.05 + 0.35 * lit)
    m.paint(body & (y > 0.262), gold, 0.18 + 0.72 * lit)
    m.paint(body & (np.abs(y - 0.306) < 0.007), case, 0.05)
    head = body & (up > 0.55) & (y > 0.33)
    m.paint(head, gold, 0.70 + 0.25 * shine(phi, 25, 2, 2))
    m.paint(head & (r > 0.120), gold, 1.0)
    m.paint(head & (np.abs(r - 0.102) < 0.008), case, 0.15)
    m.paint(head & (r < 0.052), case, 0.05)
    m.paint(head & (r < 0.040), gold, 0.42)
    m.save()


def rocket(out):
    m = Model("ROCKA0", out, [((-0.10, -0.45, -0.10), (0.10, 0.25, 0.10))], 9000, seal=(3, 6))
    x, y, z = m.pos
    r, phi = np.hypot(x, z), np.arctan2(x, z)
    grey = ramp_of(m.pal[np.ptp(m.pal, axis=1) == 0], 40)
    gold = ramp_of(m.pal[m.pal[:, 0] - m.pal[:, 2] > 60], 32)
    dark = np.array([[11, 11, 11], [27, 27, 27], [39, 39, 39], [55, 55, 55]])

    lit = 0.80 * shine(phi, 28, 4, 1.8) + 0.20 * shine(phi, 70, 8, 3)
    steel = 0.20 + 0.74 * lit
    m.paint(y > -9, grey, steel)
    m.paint(y > 0.20, grey, np.clip(steel + 0.10 - 0.25 * smooth(0.36, 0.50, y), 0, 1))
    for seam in (0.205, 0.045, -0.200, -0.392):
        m.paint(np.abs(y - seam) < 0.010, grey, 0.02)
        m.paint(np.abs(y - seam + 0.016) < 0.006, grey, 0.55 + 0.45 * lit)
    m.paint((y < -0.402) | (r < 0.135) & (y < -0.38), dark, 0.3 + 0.7 * lit)
    m.paint((y < -0.40) & (y > -0.425) & (r > 0.14), grey, 0.35 + 0.4 * lit)

    belt = (y < -0.020) & (y > -0.180)
    m.paint(belt, dark, 0.2 + 0.6 * lit)
    m.paint(belt & (y < -0.055) & (y > -0.145), gold, 0.12 + 0.86 * lit)
    m.paint(belt & (np.abs(y + 0.100) < 0.006), gold, 0.0)

    fin = (r > 0.182) & (y < 0.0) & (y > -0.24)
    across = np.minimum(np.abs(x), np.abs(z))       # from the fin's own middle
    m.paint(fin, gold, 0.30 + 0.42 * smooth(-0.23, -0.04, y) + 0.8 * m.edge)
    m.paint(fin & (r > 0.236), gold, 0.62 + 0.36 * smooth(0.05, 0.0, across))
    m.paint(fin & (m.nrm[..., 1] < -0.6), gold, 0.0)
    m.save()


def saw(out):
    lump = "CSAWA0"
    verts, tris, cuv = load_obj(
        REPO / f"Assets/Resources/ExperimentalPickups/{lump}/{lump}.obj")
    glb = trimesh.load(next((REPO / "Textures/Trellis2/GLB").glob(lump + "*.glb")),
                       force="mesh")
    bake = np.asarray(glb.visual.material.baseColorTexture.convert("RGB")).astype(float)
    size = len(bake)
    pos, hit = rasterize(tris, cuv, verts, size)
    idx = distance_transform_edt(~hit, return_distances=False, return_indices=True)
    bake = bake[idx[0], idx[1]]
    lum = bake @ [.299, .587, .114]
    soft = np.dstack([median_filter(bake[..., k], 3) for k in range(3)])
    r, g, b = np.moveaxis(soft, -1, 0)
    top = np.maximum(soft.max(-1), 1)
    red = (r - np.maximum(g, b) > 0.35 * top) & (g < 0.62 * r) & (b > 0.6 * g)
    green = (g - r > 0.12 * top) & (g - b > 0.05 * top)
    amber = (r - b > 0.62 * top) & (g > 0.40 * r) & (r > 110)
    brown = (r - b > 0.20 * top) & ~red & ~amber & ~green
    steel = ~(red | green | amber | brown)
    img = np.zeros(bake.shape)
    for name, zone, ramp, lo, hi, power in (
            ("steel", steel, [[11, 11, 11], [39, 39, 39], [71, 71, 71], [107, 107, 107],
                              [151, 151, 151], [191, 191, 191]], 0.02, 1.0, 1.25),
            ("brown", brown, [[43, 27, 15], [71, 51, 35], [95, 67, 35], [119, 79, 43],
                              [151, 99, 59]], 0.0, 1.0, 1.0),
            ("amber", amber, [[155, 91, 19], [195, 155, 47], [235, 219, 87]], 0, 1, 1),
            ("green", green, [[39, 83, 27], [63, 131, 47], [83, 175, 71],
                              [119, 255, 111]], 0.2, 1, 1),
            ("red", red, [[79, 0, 0], [127, 0, 0], [191, 0, 0]], 0, 1, 1)):
        if not (zone & hit).any():
            continue
        a, c = np.percentile(lum[zone & hit], [2, 98])
        s = np.clip((lum - a) / max(c - a, 1), 0, 1) ** power
        img[zone] = pick(ramp_of(np.array(ramp), 24), lo + (hi - lo) * s)[zone]
        print(name, "%.3f" % ((zone & hit).sum() / hit.sum()))
    tex = Image.fromarray(img.round().astype(np.uint8)).resize((SIZE, SIZE), Image.BOX)
    tex = tex.convert("RGBA")
    tex.save(out / f"{lump}_albedo.png")
    flip = np.array([1, -1, -1])
    compose([np.rot90(render(verts * flip, tris, cuv, tex, q), 2)
             for q in (90, 135, 270, 180)], ["90", "45", "270", "0"], out / f"{lump}.png")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("lumps", nargs="*", default=["SHELA0", "ROCKA0", "CSAWA0"])
    args = ap.parse_args()
    Path(args.out).mkdir(parents=True, exist_ok=True)
    for n in args.lumps:
        {"SHELA0": shells, "ROCKA0": rocket, "CSAWA0": saw}[n](Path(args.out))
