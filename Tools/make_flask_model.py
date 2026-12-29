"""Health bonus flask (thing 2014, BON1A0): solid mesh + zone-painted textures.

TRELLIS gave a good shape, but baked "glass" as ragged paint over nested
shells. The keys' method (make_key_model.py) is used instead: the shape is
rebuilt as one solid and every part gets its colour from geometry - cap, neck,
collar, straps, base, liquid - in the sprite's own greens and greys.

The glass is stored dark: in game it glows (x1.85) and stands in its own green
light, and a sprite-bright albedo saturates into one flat blob.

Usage: python Tools/make_flask_model.py --out <dir>
"""
import argparse
from pathlib import Path

import numpy as np
import trimesh
import xatlas
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter1d
from scipy.spatial import cKDTree

from doomify3d import compose, render, sprite_palette
from make_key_model import rasterize, shape_terms, simplify, solid, write_obj

REPO = Path(__file__).resolve().parent.parent
GLB = REPO / "Textures/Trellis2/GLB/BON1A0_2026-08-21T224219.671.glb"
LUMP = "BON1A0"
SIZE = 512
GLOW = 1.85                 # 1 + ExperimentalPickupModel.GemBlinkStrength

# Heights in the GLB's own units (the flask is 1.0 tall, centred on 0).
BASE_TOP, COLLAR_LOW, COLLAR_TOP, CAP_LOW = -0.393, 0.214, 0.318, 0.404
NECK_R = 0.118


def ramp_of(colours, steps):
    c = colours[np.argsort(colours @ [.299, .587, .114])].astype(float)
    at = np.linspace(0, len(c) - 1, steps)
    return np.stack([np.interp(at, np.arange(len(c)), c[:, k]) for k in range(3)], 1)


def pick(ramp, shade):
    return ramp[np.round(np.clip(shade, 0, 1) * (len(ramp) - 1)).astype(int)]


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def checked_solid(verts, tris, cells=240, euler=2, ring=48, seal=0, seen=0,
                  samples=4_000_000, crumbs=0):
    """One closed solid with voxel-step-free normals and cavity per vertex."""
    skin, st = solid(verts, tris, cells, max(samples, int(4e6 * (cells / 240) ** 2)), seal,
                     seen)
    if crumbs:                  # pinhole bubbles where two parts nearly touch
        label = trimesh.graph.connected_component_labels(
            trimesh.Trimesh(skin, st, process=False).face_adjacency, node_count=len(st))
        st = st[np.bincount(label)[label] > crumbs]
        used, st = np.unique(st, return_inverse=True)
        skin, st = skin[used], st.reshape(-1, 3)
    # A leaking fill leaves hollow, torn walls that only show in game.
    body = trimesh.Trimesh(skin, st, process=False)
    print("parts", body.body_count, "euler", body.euler_number)
    # euler=None: limbs that touch the body make honest loops; no open edge may.
    if euler is None:
        shared = np.unique(body.edges_sorted, axis=0, return_counts=True)[1]
        sound = not (shared % 2).any()
    else:
        sound = body.euler_number == euler
    if body.body_count != 1 or not sound:
        raise SystemExit("the solid leaks or has holes")
    normal, cavity = shape_terms(skin, st)
    if np.einsum("ij,ij->i", skin[st[:, 0]],
                 np.cross(skin[st[:, 1]], skin[st[:, 2]])).sum() < 0:
        normal, cavity = -normal, -cavity
    ring = cKDTree(skin).query(skin, k=ring, workers=-1)[1]
    normal = normal[ring].mean(1)
    normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
    return skin, st, normal, cavity[ring[:, :ring.shape[1] // 2]].mean(1)


def unwrap(low, lt, turn, lump, out):
    """New atlas, OBJ + MTL, and the surface point under every texel."""
    atlas = xatlas.Atlas()
    atlas.add_mesh(low.astype(np.float32), lt.astype(np.uint32))
    pack = xatlas.PackOptions()
    pack.resolution, pack.padding = SIZE, 4
    atlas.generate(pack_options=pack)
    remap, tris, uv = atlas[0]
    verts, tris = low[remap] @ turn, tris.astype(np.int64)
    uv = np.c_[uv[:, 0], 1 - uv[:, 1]]
    write_obj(out / f"{lump}.obj", lump, verts, uv, tris)
    (out / f"{lump}.mtl").write_text(
        "newmtl material_0\nKd 1.000000 1.000000 1.000000\nillum 1\n"
        f"map_Kd {lump}_albedo.png\n", newline="\n")
    cuv = uv[tris]
    pos, hit = rasterize(tris, cuv, verts, SIZE)
    print("tris", len(tris), "charts", atlas.chart_count,
          "atlas %.0f%%" % (100 * hit.mean()))
    idx = distance_transform_edt(~hit, return_distances=False, return_indices=True)
    return verts, tris, cuv, pos[idx[0], idx[1]]


def save(img, glowing, verts, tris, cuv, lump, out):
    """Albedo, emission mask and a panel through the shader's glow formula."""
    arr = np.dstack([np.clip(img.round(), 0, 255),
                     np.full((SIZE, SIZE), 255)]).astype(np.uint8)
    Image.fromarray(arr).save(out / f"{lump}_albedo.png")
    mask = glowing.astype(np.uint8) * 255
    Image.fromarray(np.dstack([mask, 0 * mask, 0 * mask, 0 * mask + 255])).save(
        out / f"{lump}_emission.png")
    glow = arr.astype(float)
    lin = (glow[..., :3] / 255) ** 2.2 * np.where(glowing, GLOW, 1)[..., None]
    glow[..., :3] = np.clip(lin, 0, 1) ** (1 / 2.2) * 255
    shown = Image.fromarray(glow.astype(np.uint8))
    compose([render(verts, tris, cuv, shown, q) for q in (0, 35, 90, 180)],
            ["0", "35", "90", "180"], out / "panel.png")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--out", required=True)
    p.add_argument("--tris", type=int, default=16000)
    p.add_argument("--glass", type=float, default=0.75,
                   help="sRGB scale of the glass albedo under the glow")
    a = p.parse_args()
    out = Path(a.out)
    out.mkdir(parents=True, exist_ok=True)

    m = trimesh.load(GLB, force="mesh")
    v = np.asarray(m.vertices)
    dense = v
    dt = np.asarray(m.faces)

    # The glass neck is open between globe and collar: plug it, or the inside
    # cannot be filled and the nested liquid shell survives.
    plug = trimesh.creation.cylinder(radius=0.145, height=0.13, sections=96)
    pv = np.asarray(plug.vertices)[:, [0, 2, 1]] + [0, 0.16, 0]
    dv = np.r_[dense, pv]
    df = np.r_[dt, np.asarray(plug.faces)[:, ::-1] + len(dense)]
    skin, st, normal, cavity = checked_solid(dv, df)
    # Globe radius per height: the smallest outer radius over all directions.
    r = np.hypot(skin[:, 0], skin[:, 2])
    ang = ((np.arctan2(skin[:, 2], skin[:, 0]) + np.pi) / (2 * np.pi) * 48).astype(int) % 48
    ys = np.arange(BASE_TOP + 0.012, COLLAR_LOW - 0.012, 0.006)
    prof = []
    for y in ys:
        on = np.abs(skin[:, 1] - y) < 0.006
        prof.append(np.percentile([r[on & (ang == k)].max(initial=0) or 9
                                   for k in range(48)], 20))
    prof = gaussian_filter1d(np.array(prof), 1)
    print("globe radius", prof.max().round(3))

    low, lt = simplify(skin, st, a.tris)
    # The window to +Z, straps at the sides as on the sprite. Turned after the
    # rebuild: off-axis voxel steps shatter the UV atlas.
    q = np.radians(90 - 25)
    turn = np.array([[np.cos(q), 0, -np.sin(q)], [0, 1, 0], [np.sin(q), 0, np.cos(q)]])
    skin, normal = skin @ turn, normal @ turn

    # The middle of the front window, for the glow and the highlight.
    belt = (np.abs(skin[:, 1] + 0.12) < 0.04) & (r < prof.max() + 0.011)
    a2 = 2 * np.arctan2(skin[belt, 0], skin[belt, 2])
    middle = np.arctan2(np.sin(a2).mean(), np.cos(a2).mean()) / 2
    print("window centre %.0f deg" % np.degrees(middle))

    verts, tris, cuv, pos = unwrap(low, lt, turn, LUMP, out)
    near = cKDTree(skin).query(pos.reshape(-1, 3), workers=-1)[1]
    nrm = normal[near].reshape(SIZE, SIZE, 3)
    cav = np.clip(cavity[near].reshape(SIZE, SIZE) / 0.010, -1, 1)
    x, y, z = np.moveaxis(pos, -1, 0)
    rad = np.hypot(x, z)

    cap = (y > CAP_LOW + 0.012) | ((y > CAP_LOW - 0.012) & (rad > NECK_R + 0.012))
    globe = np.interp(y, ys, prof)
    glass = (y > BASE_TOP) & (y < COLLAR_LOW - 0.004) & (rad < globe + 0.011)
    neck = ~cap & (y > COLLAR_TOP - 0.004) & (rad < NECK_R + 0.012)
    metal = ~cap & ~glass

    pal = sprite_palette(LUMP).astype(int)
    green = pal[(pal[:, 1] - pal[:, 0] > 10) & (pal[:, 1] - pal[:, 2] > 10)
                & (pal[:, 1] > 1.4 * pal[:, 0])]
    grey = pal[np.ptp(pal, axis=1) == 0]
    lit, iron = ramp_of(green, 28), ramp_of(grey[grey[:, 0] <= 191], 24)

    # The flask is seen from any side, so the back is lit like the front.
    light = np.array([0.80, 0.60]) / np.hypot(0.80, 0.60)
    across = np.abs(nrm[..., 2])
    lam = np.clip((light[0] * nrm[..., 1] + light[1] * across) * 0.5 + 0.5, 0, 1)
    groove, ridge = np.maximum(cav, 0), np.maximum(-cav, 0)

    img = np.zeros((SIZE, SIZE, 3))
    s = 0.02 + 0.55 * lam ** 1.6 + 0.55 * ridge - 0.25 * groove
    s = np.where(neck, s * 0.45, s)
    s = np.where((y > COLLAR_LOW - 0.02) & ~neck, s + 0.16, s)
    img[metal] = pick(iron, s)[metal]
    img[cap] = pick(lit, 0.12 + 0.62 * lam ** 1.3 + 0.18 * ridge)[cap]

    # Liquid: each window glows from its middle and darkens to the frame.
    phi = np.arctan2(x, z) - middle
    phi = (phi + np.pi / 2) % np.pi - np.pi / 2             # signed, per window
    side = np.abs(phi)
    up = (y + 0.13) / 0.30
    d = np.hypot(side / 0.95, up)
    s = 1.0 - 0.72 * smooth(0.05, 1.15, d)
    s -= 0.18 * smooth(0.2, 1.0, -up)                       # sediment
    surface = 0.115
    s = np.where(y > surface, 0.42 + 0.1 * lam, s)          # empty glass above
    s = np.where(np.abs(y - surface) < 0.007, 0.95, s)      # the liquid's rim
    img[glass] = pick(lit, s)[glass] * a.glass
    # Highlight: the sprite's two stepped white pixels, upper left, both sides.
    def block(p0, p1, y0, y1):
        return glass & (phi > p0) & (phi < p1) & (y > y0) & (y < y1)
    shine = block(-.50, -.25, -.01, .05) | block(-.75, -.50, -.07, -.01)
    img[shine] = np.array([223, 223, 223]) * (a.glass + 0.06)

    save(img, glass, verts, tris, cuv, LUMP, out)


if __name__ == "__main__":
    main()
