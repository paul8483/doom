"""Build every liquid frame from the two drawn light nets.

The way the originals are built (see split_fluid_layer.py): one net moves
sideways, the same net turned by 180 degrees moves down, a frame is their sum.
Colour is not drawn: the brightness ranks of a frame are mapped onto the
colours of the native lump, so tone and hue match the original exactly.

Writes Textures/WorldRedraw/<LUMP>/redraw.png for every frame.

Usage:
  python Tools/make_fluid_frames.py
"""
import os

import numpy as np
from PIL import Image

import export_wall_texture as wad

FLUID = os.path.join(wad.OUT_ROOT, "FLUID")
SIZE = 256
# net, lumps in animation order, sideways direction
SERIES = [
    ("net-acid", ["NUKAGE1", "NUKAGE2", "NUKAGE3"], -1),
    ("net-acid", ["SLIME01", "SLIME02", "SLIME03", "SLIME04"], 1),
    ("net-acid", ["SLIME05", "SLIME06", "SLIME07", "SLIME08"], 1),
    ("net-water", ["FWATER1", "FWATER2", "FWATER3", "FWATER4"], 1),
    ("net-water", ["BLOOD1", "BLOOD2", "BLOOD3"], -1),
]
LUM = np.array([0.299, 0.587, 0.114])
PHASE = 96  # rows between the two nets in frame 1, measured on SLIME01


def native_colours():
    data, lumps, index = wad.load_wad(wad.WAD)
    pal = np.frombuffer(data[lumps[index["PLAYPAL"]][1]:][:768], np.uint8).reshape(256, 3).astype(float)

    def colours(name):
        off = lumps[index[name]][1]
        px = pal[np.frombuffer(data[off:off + 4096], np.uint8)]
        px = px[np.argsort(px @ LUM, kind="stable")]
        # The palette has only a few steps per liquid: a plain lookup draws
        # contour bands around every line, so the steps are blurred into a ramp.
        # The brightest colours are few and stay, they are the knots.
        t = np.linspace(-2.5, 2.5, 901)
        w = np.exp(-t * t / 2)
        pad = np.pad(px, ((450, 450), (0, 0)), "reflect", reflect_type="odd")
        ramp = np.stack([np.convolve(pad[:, c], w / w.sum(), "valid") for c in range(3)], axis=1)
        ramp = np.clip(ramp, 0, 255)
        keep = np.clip((np.arange(len(px)) - (len(px) - 400)) / 400, 0, 1)[:, None]
        ramp = ramp * (1 - keep) + px * keep
        return ramp + (px.mean(0) - ramp.mean(0))

    return colours


def frame(net, k, count, direction):
    step = int(round(k * SIZE / count))
    side = np.roll(net, direction * step, axis=1)
    down = np.roll(np.roll(net, -PHASE, axis=0)[::-1, ::-1], step, axis=0)
    return side + down


def main():
    colours = native_colours()
    for net_name, names, direction in SERIES:
        net = np.asarray(Image.open(os.path.join(FLUID, net_name + ".png")).convert("L")).astype(float)
        frames = [frame(net, k, len(names), direction) for k in range(len(names))]
        # One scale for the whole series, or a frame would breathe in brightness.
        pool = np.sort(np.concatenate([f.ravel() for f in frames]))
        for name, f in zip(names, frames):
            ramp = colours(name)
            rank = np.searchsorted(pool, f.ravel()) / (len(pool) - 1)
            at = rank * (len(ramp) - 1)
            rgb = np.stack([np.interp(at, np.arange(len(ramp)), ramp[:, c]) for c in range(3)], axis=1)
            out = np.clip(rgb + 0.5, 0, 255).astype(np.uint8).reshape(SIZE, SIZE, 3)
            folder = os.path.join(wad.OUT_ROOT, name)
            os.makedirs(folder, exist_ok=True)
            Image.fromarray(out).save(os.path.join(folder, "redraw.png"))
            print("%-8s mean %s" % (name, out.reshape(-1, 3).mean(0).round(1)), "native", ramp.mean(0).round(1))


main()
