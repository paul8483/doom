"""Torch stands TBLU, TGRN, SMBT, SMGT: one brass for all, painted by one rule.

The TRELLIS shapes and bakes are good, but the bakes came in different metals
(tan, olive, dark) and snapping them to the sprite palette broke each into
grey, orange and yellow mottles. Mesh and UVs stay as shipped; the bake only
says how light a spot is and WHAT it is - brass, steel horn, sapphire, eye -
and every part takes its own ramp of the sprite's colours.

Usage: python Tools/recolour_torch_stand.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
from PIL import Image
from scipy.ndimage import distance_transform_edt, median_filter

from doomify3d import compose, load_obj, render
from make_flask_model import pick, ramp_of
from make_key_model import rasterize

REPO = Path(__file__).resolve().parent.parent
SRC, SIZE = 1024, 512
# The sprites' own colours, dark to light.
BRASS = np.array([[7, 7, 7], [23, 15, 7], [47, 27, 11], [63, 47, 23], [75, 55, 27],
                  [95, 67, 35], [127, 83, 47], [155, 99, 59], [179, 115, 71],
                  [215, 139, 91], [239, 163, 115]])
STEEL = np.array([[31, 31, 31], [59, 59, 59], [87, 87, 87], [107, 107, 107],
                  [131, 131, 131], [171, 171, 171]])
GEM = np.array([[0, 0, 83], [0, 0, 131], [55, 55, 255], [83, 83, 255], [231, 231, 255]])
EYE = np.array([[39, 111, 31], [63, 147, 47], [91, 191, 79], [111, 239, 103]])

# pole: height range (y) of the plain shaft, dark on the sprites.
STANDS = {
    "TBLU": dict(pole=(-0.24, 0.20), gem=True),
    "TGRN": dict(pole=(-0.24, 0.24), gem=False),
    "SMBT": dict(pole=None, gem=True),
    "SMGT": dict(pole=None, gem=False),
}


def stand(name, out):
    folder = REPO / f"Assets/Resources/ExperimentalTorches/{name}"
    verts, tris, cuv = load_obj(folder / f"{name}_stand_mesh.obj")
    glb = trimesh.load(next((REPO / "Textures/Trellis2/GLB").glob(f"{name}*.glb")),
                       force="mesh")
    bake = np.asarray(glb.visual.material.baseColorTexture.convert("RGB")).astype(float)
    pos, hit = rasterize(tris, cuv, verts, SRC)
    idx = distance_transform_edt(~hit, return_distances=False, return_indices=True)
    bake, pos = bake[idx[0], idx[1]], pos[idx[0], idx[1]]
    x, y, z = np.moveaxis(pos, -1, 0)

    lum = bake @ [.299, .587, .114]
    soft = np.dstack([median_filter(bake[..., k], 5) for k in range(3)])
    r, g, b = np.moveaxis(soft, -1, 0)
    span = np.maximum(soft.max(-1), 1)
    gem = STANDS[name]["gem"] & ((b - r) / span > 0.45) & (z > 0) & (np.abs(x) < 0.12)
    horn = STANDS[name]["gem"] & ((b - r) / span > -0.24) & (span > 18) & (y > 0) & ~gem \
        & (np.hypot(x, z) > (0.10 if STANDS[name]["pole"] else 0.21))
    eye = ~np.bool_(STANDS[name]["gem"]) & ((b - r) / span > 0.10) & (y > 0) & (z > 0)
    if name == "TGRN":                          # its bake left the sockets empty
        eye = (np.hypot(np.abs(x) - 0.044, (y - 0.411) * 1.2) < 0.012) & (z > 0.04)
    brass = ~(gem | horn | eye)

    def shade(zone):
        lo, hi = np.percentile(lum[zone & hit], [3, 98])
        return np.clip((lum - lo) / (hi - lo), 0, 1)

    def even(value, zone):                      # same middle grey on both stands
        return value ** (np.log(0.5) / np.log(value[zone & hit].mean()))

    img = np.zeros((SRC, SRC, 3))
    s = 0.04 + 0.90 * shade(brass) ** 1.5
    if STANDS[name]["pole"]:
        lo, hi = STANDS[name]["pole"]
        on = (y > lo) & (y < hi) & (np.hypot(x, z) < 0.075)
        s = np.where(on, 0.20 + 0.22 * shade(on), s)
    parts = [(brass, BRASS, s)]
    if gem.any():
        parts.append((gem, GEM, 0.15 + 0.60 * shade(gem)))
    if horn.any():
        parts.append((horn, STEEL, 0.08 + 0.87 * even(shade(horn), horn)))
    if eye.any():
        parts.append((eye, EYE, 0.2 + 0.8 * shade(eye)))
    for zone, colours, value in parts:
        img[zone] = pick(ramp_of(colours, 24), value)[zone]
    print(name, {n: round(float((q & hit).sum() / hit.sum()), 4) for n, q in
                 dict(gem=gem, horn=horn, eye=eye).items()})

    small = Image.fromarray(img.round().astype(np.uint8)).resize((SIZE, SIZE), Image.BOX)
    small = small.convert("RGBA")
    small.save(out / f"{name}_stand_mesh_albedo.png")
    flip = np.array([1, -1, -1])                # render() looks from below
    compose([np.rot90(render(verts * flip, tris, cuv, small, q), 2)
             for q in (180, 145, 90, 0)], ["0", "35", "90", "180"], out / f"{name}.png")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("names", nargs="*", default=list(STANDS))
    args = ap.parse_args()
    Path(args.out).mkdir(parents=True, exist_ok=True)
    for n in args.names:
        stand(n, Path(args.out))
