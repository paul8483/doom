"""Keycard mesh + textures for the Enhanced 3D keys (BKEY 5, RKEY 13, YKEY 6).

TRELLIS returned a perfect shape under a FLAT bake: the whole body is one
uniform blue, so under the unlit pickup shader every edge, groove and the
socket rim would vanish. The light is therefore baked here from the geometry —
normals, cavity depth and the sprite's own top-to-bottom ramp — and each
material is snapped to the native sprite's colours.

Also turns the front (socket) to +Z and writes the lamp's emission mask; the
lamp albedo is the DARK frame B colour, frame A is what the glow adds.

Usage: python Tools/make_key_model.py --raw <dir with <LUMP>.obj/_albedo.png>
           --out <dir> [--lump BKEYA0] [--yaw 270] [--stretch-x 1.08]
RKEYA0 and YKEYA0 also take --pin-lum 170.
"""
import argparse
import shutil
import sys
from pathlib import Path

import numpy as np
import pymeshlab
import xatlas
from PIL import Image
from scipy.ndimage import (binary_closing, binary_dilation, binary_erosion, binary_fill_holes,
                           distance_transform_edt, gaussian_filter, median_filter)
from scipy.sparse import coo_matrix, diags
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from doomify3d import (compose, load_obj, quantize, render,
                       sprite_palette)

ATLAS = 1024
SIZE = 512

# Per key: how the bake's body and lamp are told apart, which sprite colours
# make the body ramp, the lamp's DARK-phase albedo (the glow adds the bright
# one) and the shade exponent that lands the mean on the sprite's.
KEYS = {
    "BKEYA0": dict(
        lamp=lambda r, g, b: (r > 120) & (r - b > 70),
        body=lambda r, g, b: b - r > 40,
        ramp=lambda c: c[:, 2] - c[:, 0] > 8,
        lamp_rgb=(171, 75, 15), gamma=1.0),
    "RKEYA0": dict(
        lamp=lambda r, g, b: b - r > 25,
        body=lambda r, g, b: r - g > 60,
        ramp=lambda c: (c[:, 0] - c[:, 1] > 40) & (c[:, 0] - c[:, 2] > 40),
        lamp_rgb=(20, 20, 190), gamma=1.35,
        # The bake painted disc, bar and well one grey: split them by shape.
        # Centre x, y, radius, then depth of the disc face and of the bar,
        # all in key heights from the lower back left corner.
        socket=(0.304, 0.723, 0.111, 0.29, 0.33)),
    # Gold only: the sprite's red-browns would turn the whole key bronze, and
    # it has to read as YELLOW at a glance.
    "YKEYA0": dict(
        lamp=lambda r, g, b: (b - g > 50) & (r > 60),
        body=lambda r, g, b: g - b > 40,
        ramp=lambda c: (c[:, 0] - c[:, 2] > 100) & (c[:, 1] > 0.55 * c[:, 0]),
        lamp_rgb=(185, 0, 180), gamma=1.35,
        # The sprite has only a handful of golds: blend between them, or the
        # shading breaks into ragged patches.
        steps=24,
        # Wide flat grooves have no cavity in the middle, so their floor is
        # found by depth: x0, x1, y0, y1 of the grip and the floor's depth.
        grooves=(0.225, 0.59, 0.12, 0.51, 0.246)),
}


def rotate(path_in, path_out, yaw_deg, stretch_x):
    """Same convention as doomify3d.render: the view at yaw becomes +Z."""
    a = np.radians(yaw_deg)
    r = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    s = np.array([stretch_x, 1, 1])
    out = []
    for line in path_in.read_text().splitlines():
        if line.startswith("v "):
            p = r @ np.array([float(x) for x in line.split()[1:4]]) * s
            line = "v %.6f %.6f %.6f" % tuple(p)
        elif line.startswith("vn "):
            continue
        elif line.startswith("f "):
            line = "f " + " ".join(
                "/".join(t.split("/")[:2]) for t in line.split()[1:])
        out.append(line)
    path_out.write_text("\n".join(out) + "\n")


def shape_terms(verts, tris):
    """Per-vertex smooth normal and cavity (>0 inside grooves and sockets)."""
    _, first, weld = np.unique(np.round(verts, 5), axis=0,
                               return_index=True, return_inverse=True)
    weld = weld.ravel()
    p, t = verts[first].copy(), weld[tris]
    n = len(p)
    i = np.concatenate([t[:, 0], t[:, 1], t[:, 2]])
    j = np.concatenate([t[:, 1], t[:, 2], t[:, 0]])
    adj = coo_matrix((np.ones(2 * len(i)), (np.r_[i, j], np.r_[j, i])), (n, n)).tocsr()
    adj.data[:] = 1
    avg = diags(1.0 / np.maximum(np.asarray(adj.sum(1)).ravel(), 1)) @ adj

    q = p.copy()
    for _ in range(3):          # voxel steps out, edges kept
        q = q + 0.5 * (avg @ q - q)
    fn = np.cross(q[t[:, 1]] - q[t[:, 0]], q[t[:, 2]] - q[t[:, 0]])
    vn = np.zeros((n, 3))
    for k in range(3):
        np.add.at(vn, t[:, k], fn)
    vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
    wide = q.copy()
    for _ in range(25):
        wide = avg @ wide
    cavity = ((wide - q) * vn).sum(1)
    return vn[weld], cavity[weld]


def surface_nets(field):
    """Isosurface at 0: one vertex per mixed cell, one quad per crossed edge."""
    corners = np.array([[i, j, k] for i in (0, 1) for j in (0, 1) for k in (0, 1)])
    dims = np.array(field.shape) - 1
    val = np.stack([field[c[0]:c[0] + dims[0], c[1]:c[1] + dims[1], c[2]:c[2] + dims[2]]
                    for c in corners], -1)
    mixed = (val > 0).any(-1) & (val <= 0).any(-1)
    cell = np.argwhere(mixed)
    v8 = val[mixed]
    total, count = np.zeros((len(cell), 3)), np.zeros(len(cell))
    for a in range(8):
        for b in range(a + 1, 8):
            if np.abs(corners[a] - corners[b]).sum() != 1:
                continue
            cross = (v8[:, a] > 0) != (v8[:, b] > 0)
            t = v8[cross, a] / (v8[cross, a] - v8[cross, b])
            total[cross] += corners[a] + t[:, None] * (corners[b] - corners[a])
            count[cross] += 1
    verts = cell + total / count[:, None]
    index = np.full(mixed.shape, -1, np.int64)
    index[mixed] = np.arange(len(cell))
    faces = []
    for ax in range(3):
        u, w = (ax + 1) % 3, (ax + 2) % 3
        lo = [slice(None)] * 3; hi = [slice(None)] * 3
        lo[ax], hi[ax] = slice(0, -1), slice(1, None)
        inside, beyond = field[tuple(lo)] > 0, field[tuple(hi)] > 0
        e = np.argwhere(inside != beyond)
        out = inside[tuple(e.T)]
        du, dw = np.eye(3, dtype=int)[u], np.eye(3, dtype=int)[w]
        q = np.stack([index[tuple((e - o).T)] for o in (du + dw, dw, 0 * du, du)], 1)
        q[~out] = q[~out][:, ::-1]
        faces += [q[:, [0, 1, 2]], q[:, [0, 2, 3]]]
    return verts, np.concatenate(faces)


def hollows(wall, seen, coarse=4, reach=26):
    """Cells that see a wall in at least `seen` of 26 directions: the inside of
    open shells (a pauldron, a sole) that no closing can shut."""
    size = [-(-n // coarse) * coarse for n in wall.shape]
    big = np.zeros(size, bool)
    big[tuple(slice(n) for n in wall.shape)] = wall
    big = big.reshape(size[0] // coarse, coarse, size[1] // coarse, coarse,
                      size[2] // coarse, coarse).any((1, 3, 5))
    hits = np.zeros(big.shape, np.uint8)
    padded = np.pad(big, reach)
    for d in np.ndindex(3, 3, 3):
        d = np.array(d) - 1
        if d.any():
            hit = np.zeros(big.shape, bool)
            for step in range(1, reach + 1):
                hit |= padded[tuple(slice(reach + s * step, reach + s * step + n)
                                    for s, n in zip(d, big.shape))]
            hits += hit
    inside = (hits >= seen) & ~big
    for axis in range(3):
        inside = inside.repeat(coarse, axis)
    return inside[tuple(slice(n) for n in wall.shape)] & ~wall


def solid(verts, tris, cells=240, samples=4_000_000, seal=0, seen=0):
    """Rebuild the reconstruction as one watertight solid. Its own mesh is
    thousands of cracked shells, and every decimator tears those open.
    seal: a slit into the hollow up to 2*seal cells wide does not leak; the
    deep inside is found behind a heavier closing and grown back to the walls,
    so the outside keeps its shape. seen: see hollows()."""
    lo = verts.min(0)
    pitch = (verts.max(0) - lo).max() / cells
    a, b, c = verts[tris[:, 0]], verts[tris[:, 1]], verts[tris[:, 2]]
    area = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2
    rng = np.random.default_rng(1)
    pick = rng.choice(len(tris), samples, p=area / area.sum())
    u, w = rng.random((2, len(pick)))
    flip = u + w > 1
    u[flip], w[flip] = 1 - u[flip], 1 - w[flip]
    pts = a[pick] + u[:, None] * (b - a)[pick] + w[:, None] * (c - a)[pick]
    pad = 6
    shape = np.ceil((verts.max(0) - lo) / pitch).astype(int) + 2 * pad + 1
    grid = np.zeros(shape, bool)
    g = np.round((pts - lo) / pitch).astype(int) + pad
    grid[g[:, 0], g[:, 1], g[:, 2]] = True
    wall = binary_closing(grid, iterations=2)
    # Step by step: a thin limb closes early, a wide opening only late.
    for k in ([seal] if np.isscalar(seal) else seal):
        if not k:
            continue
        inner = (slice(k, -k),) * 3
        shut = binary_closing(np.pad(wall, k), iterations=k)[inner]
        core = binary_fill_holes(shut) & ~shut
        wall |= binary_dilation(core, iterations=k + 1, mask=~wall)
    if seen:
        wall |= binary_dilation(hollows(wall, seen), iterations=5, mask=~wall)
    grid = binary_fill_holes(wall)
    # the surface sampling is one cell fat: step back to the real wall
    field = gaussian_filter(binary_erosion(grid).astype(np.float32), 0.9)
    v, f = surface_nets(field - 0.4)
    print("solid fill %.2f of its box" % grid.mean())
    return (v - pad) * pitch + lo, f


def simplify(verts, tris, target):
    ms = pymeshlab.MeshSet()
    ms.add_mesh(pymeshlab.Mesh(verts, tris))
    ms.meshing_decimation_quadric_edge_collapse(
        targetfacenum=target, preservenormal=True, preservetopology=True,
        optimalplacement=True, planarquadric=True, qualitythr=0.4)
    m = ms.current_mesh()
    v, f = m.vertex_matrix(), m.face_matrix().astype(np.int64)
    volume = np.einsum("ij,ij->i", v[f[:, 0]], np.cross(v[f[:, 1]], v[f[:, 2]])).sum()
    return v, (f if volume > 0 else f[:, ::-1])


def write_obj(path, lump, v, vt, tris):
    with open(path, "w", newline="\n") as f:
        f.write(f"mtllib {lump}.mtl\nusemtl material_0\n")
        f.writelines("v %.6f %.6f %.6f\n" % tuple(x) for x in v)
        f.writelines("vt %.6f %.6f\n" % tuple(x) for x in vt)
        f.writelines("f " + " ".join(f"{k + 1}/{k + 1}" for k in t) + "\n" for t in tris)


def rasterize(tris, cuv, attrs, size):
    """Interpolate per-vertex attributes over the UV atlas."""
    out = np.zeros((size, size, attrs.shape[1]))
    hit = np.zeros((size, size), bool)
    for f, tri in enumerate(tris):
        x = cuv[f, :, 0] * size - 0.5
        y = (1 - cuv[f, :, 1]) * size - 0.5
        x0, x1 = max(0, int(np.floor(x.min()))), min(size - 1, int(np.ceil(x.max())))
        y0, y1 = max(0, int(np.floor(y.min()))), min(size - 1, int(np.ceil(y.max())))
        d = (y[1] - y[2]) * (x[0] - x[2]) + (x[2] - x[1]) * (y[0] - y[2])
        if x1 < x0 or y1 < y0 or abs(d) < 1e-9:
            continue
        px, py = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        a = ((y[1] - y[2]) * (px - x[2]) + (x[2] - x[1]) * (py - y[2])) / d
        b = ((y[2] - y[0]) * (px - x[2]) + (x[0] - x[2]) * (py - y[2])) / d
        c = 1 - a - b
        m = (a >= -.05) & (b >= -.05) & (c >= -.05)
        if m.any():
            v = attrs[tri]
            out[py[m], px[m]] = a[m, None] * v[0] + b[m, None] * v[1] + c[m, None] * v[2]
            hit[py[m], px[m]] = True
    return out, hit


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--raw", required=True)
    p.add_argument("--out", required=True)
    p.add_argument("--lump", default="BKEYA0")
    p.add_argument("--yaw", type=float, default=270)
    p.add_argument("--stretch-x", type=float, default=1.08)
    p.add_argument("--pin-lum", type=float, default=0)
    p.add_argument("--tris", type=int, default=16000)
    a = p.parse_args()
    raw, out, lump = Path(a.raw), Path(a.out), a.lump
    key = KEYS[lump]
    work = out / "work"
    work.mkdir(parents=True, exist_ok=True)
    rotate(raw / f"{lump}.obj", work / f"{lump}.obj", a.yaw, a.stretch_x)
    for f in (f"{lump}.mtl", f"{lump}_albedo.png"):
        shutil.copy(raw / f, work / f)
    dense, dt, dcuv = load_obj(work / f"{lump}.obj")
    skin, st = solid(dense, dt)
    normal, cavity = shape_terms(skin, st)
    volume = np.einsum("ij,ij->i", skin[st[:, 0]],
                       np.cross(skin[st[:, 1]], skin[st[:, 2]])).sum()
    if volume < 0:
        normal, cavity = -normal, -cavity
    lo, hi = dense.min(0), dense.max(0)
    size_y = hi[1] - lo[1]
    raw_tex = np.asarray(Image.open(raw / f"{lump}_albedo.png").convert("RGB")).astype(float)
    centre = dcuv.mean(1)
    tw, th = raw_tex.shape[1], raw_tex.shape[0]
    face_rgb = raw_tex[np.clip(((1 - centre[:, 1]) * th).astype(int), 0, th - 1),
                       np.clip((centre[:, 0] * tw).astype(int), 0, tw - 1)]

    low, lt = simplify(skin, st, a.tris)
    atlas = xatlas.Atlas()
    atlas.add_mesh(low.astype(np.float32), lt.astype(np.uint32))
    pack = xatlas.PackOptions()
    pack.resolution, pack.padding = ATLAS, 8
    atlas.generate(pack_options=pack)
    remap, tris, uv = atlas[0]
    verts, tris = low[remap], tris.astype(np.int64)
    # doomify3d reads v upward
    uv = np.c_[uv[:, 0], 1 - uv[:, 1]]
    write_obj(out / f"{lump}.obj", lump, verts, uv, tris)
    (out / f"{lump}.mtl").write_text(
        "newmtl material_0\nKd 1.000000 1.000000 1.000000\nillum 1\n"
        f"map_Kd {lump}_albedo.png\n", newline="\n")
    cuv = uv[tris]
    print("tris", len(tris), "charts", atlas.chart_count)

    pos, hit = rasterize(tris, cuv, verts, ATLAS)
    print("atlas used %.0f%%" % (100 * hit.mean()))
    idx = distance_transform_edt(~hit, return_distances=False, return_indices=True)
    pos = pos[idx[0], idx[1]]
    flat = pos.reshape(-1, 3)
    face = cKDTree(dense[dt].mean(1)).query(flat, workers=-1)[1]
    near = cKDTree(skin).query(flat, workers=-1)[1]
    data = np.c_[normal[near], cavity[near] / size_y,
                 (flat[:, 1] - lo[1]) / size_y].reshape(ATLAS, ATLAS, 5)
    bake = face_rgb[face].reshape(ATLAS, ATLAS, 3)

    nrm, cav, h = data[..., :3], data[..., 3], data[..., 4]
    nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=-1, keepdims=True), 1e-9)
    light = np.array([-0.35, 0.75, 0.55]); light /= np.linalg.norm(light)
    lam = np.clip((nrm @ light) * 0.5 + 0.5, 0, 1)
    h = np.clip(h, 0, 1)
    dark = np.clip(cav / 0.012, -1, 1)          # + groove, - ridge
    shade = 0.04 + 0.42 * lam ** 1.6 + 0.32 * h ** 1.7 - 0.30 * np.maximum(dark, 0) \
        + 0.22 * np.maximum(-dark, 0)
    if "grooves" in key:
        x0, x1, y0, y1, floor = key["grooves"]
        x, y, z = np.moveaxis((pos - lo) / size_y, -1, 0)
        shade -= 0.30 * ((x > x0) & (x < x1) & (y > y0) & (y < y1)
                         & (z < floor) & (nrm[..., 2] > 0.6))
    shade = np.clip(shade, 0, 1) ** key["gamma"]

    bake = np.dstack([median_filter(bake[..., k], 11) for k in range(3)])
    r, g, b = bake[..., 0], bake[..., 1], bake[..., 2]
    lum = bake @ [.299, .587, .114]
    lamp = key["lamp"](r, g, b)
    body = key["body"](r, g, b) & ~lamp
    grey = ~lamp & ~body
    if "socket" in key:
        cx, cy, rad, disc_z, bar_z = key["socket"]
        x, y, z = np.moveaxis((pos - lo) / size_y, -1, 0)
        on = np.hypot(x - cx, y - cy) < rad
        lum[grey & (h > 0.4)] = 12
        lum[grey & on & (z >= disc_z)] = 130
        lum[grey & on & (z >= bar_z)] = 205
    if a.pin_lum:
        lum[grey & (h < 0.12)] = a.pin_lum

    pal = sprite_palette(lump).astype(int)
    hue = pal[key["ramp"](pal)]
    ramp = hue[np.argsort(hue @ [.299, .587, .114])]
    if "steps" in key:
        at = np.linspace(0, len(ramp) - 1, key["steps"])
        ramp = np.stack([np.interp(at, np.arange(len(ramp)), ramp[:, k])
                         for k in range(3)], 1).round().astype(int)
        pal = np.unique(np.r_[pal, ramp], axis=0)
    img = np.zeros((ATLAS, ATLAS, 3))
    img[body] = ramp[np.round(shade[body] * (len(ramp) - 1)).astype(int)]
    # disc and pins: the bake is far lighter than the sprite's steel
    img[grey] = (lum * 0.62 * (0.55 + 0.75 * lam) * (1 - 0.35 * np.maximum(dark, 0)))[grey][:, None]
    small = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).resize((SIZE, SIZE), Image.BOX)
    arr = quantize(np.asarray(small.convert("RGBA")), pal.astype(np.uint8)).copy()
    lamp_s = np.asarray(Image.fromarray(lamp.astype(np.uint8) * 255).resize((SIZE, SIZE), Image.BOX)) > 127
    arr[lamp_s, :3] = key["lamp_rgb"]
    arr[..., 3] = 255
    tex = Image.fromarray(arr)
    tex.save(out / f"{lump}_albedo.png")
    m = lamp_s.astype(np.uint8) * 255
    Image.fromarray(np.dstack([m, m, m, np.full_like(m, 255)])).save(out / f"{lump}_emission.png")

    crop = np.asarray(Image.open(Path(__file__).resolve().parent.parent /
        f"Textures/Trellis2/NativeInputs/{lump}-crop.png").convert("RGBA")).astype(float)
    views = [render(verts, tris, cuv, tex, y) for y in (0, 35, 90, 180)]
    w = np.array([.299, .587, .114])
    v = views[0].astype(float); ok = v[..., 3] > 0; nk = crop[..., 3] > 0
    print("lamp share %.4f" % lamp_s.mean())
    print("mean rgb mesh", v[ok][:, :3].mean(0).round(), "sprite", crop[nk][:, :3].mean(0).round())
    print("std mesh", v[ok][:, :3].std(0).round(), "sprite", crop[nk][:, :3].std(0).round())
    compose(views, ["0", "35", "90", "180"], out / "panel.png")


if __name__ == "__main__":
    main()
