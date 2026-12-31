"""Recover the single light net the Freedoom liquids are made of.

NUKAGE, FWATER, SLIME01-08 and BLOOD all animate the same way: one net moves
sideways, the same net turned by 180 degrees moves down, and a frame is their
sum (measured: the sum reproduces SLIME01-04 within 3.5 of a 45 deviation).
SLIME01-04 is the cleanest series, so the net is solved from it, per
frequency, by least squares over the four frames.

Writes Textures/WorldRedraw/FLUID/layer.png (64x64) and
Textures/WorldRedraw/upload/FLUID-layer-x4.png (256x256, the GPT input).
"""
import os

import numpy as np
from PIL import Image

import export_wall_texture as wad

STEP = 16
FRAMES = ["SLIME01", "SLIME02", "SLIME03", "SLIME04"]


def solve():
    data, lumps, index = wad.load_wad(wad.WAD)
    pal = np.frombuffer(data[lumps[index["PLAYPAL"]][1]:][:768], np.uint8).reshape(256, 3).astype(float)

    def flat(name):
        off = lumps[index[name]][1]
        return pal[np.frombuffer(data[off:off + 4096], np.uint8).reshape(64, 64)].sum(2)

    frames = [flat(n) for n in FRAMES]
    mean = np.mean(frames)
    spec = np.array([np.fft.fft2(f - mean) for f in frames])
    ky, kx = np.meshgrid(np.fft.fftfreq(64), np.fft.fftfreq(64), indexing="ij")
    side, down = np.zeros((64, 64), complex), np.zeros((64, 64), complex)
    k = np.arange(len(frames))
    for y in range(64):
        for x in range(64):
            m = np.stack([np.exp(-2j * np.pi * kx[y, x] * STEP * k),
                          np.exp(-2j * np.pi * ky[y, x] * STEP * k)], axis=1)
            side[y, x], down[y, x] = np.linalg.pinv(m, rcond=1e-3) @ spec[:, y, x]
    return np.fft.ifft2(side).real, np.fft.ifft2(down).real


def main():
    side, down = solve()
    turned = down[::-1, ::-1]
    corr = np.fft.ifft2(np.conj(np.fft.fft2(turned)) * np.fft.fft2(side)).real
    dy, dx = np.unravel_index(corr.argmax(), corr.shape)
    turned = np.roll(turned, (dy, dx), (0, 1))
    print("sideways net vs down net turned 180: correlation %.3f at shift (%d, %d)"
          % (np.corrcoef(side.ravel(), turned.ravel())[0, 1], dy, dx))
    net = (side + turned) / 2
    lo, hi = np.percentile(net, 1), np.percentile(net, 99.7)
    img = Image.fromarray(np.clip((net - lo) / (hi - lo) * 255, 0, 255).astype(np.uint8))
    out = os.path.join(wad.OUT_ROOT, "FLUID")
    os.makedirs(out, exist_ok=True)
    img.save(os.path.join(out, "layer.png"))
    img.resize((256, 256), Image.NEAREST).save(
        os.path.join(wad.OUT_ROOT, "upload", "FLUID-layer-x4.png"))


main()
