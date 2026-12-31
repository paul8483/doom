"""Turn the smooth HUD wave-3 drawings into pixel art of N texels per unit.

Accepted smooth drawings read as foreign next to the marine's pixel face, so
they are reduced to a coarse grid, given hard edges, few colours and, on the
bar's steel, clustered grain. pixelate(name, n) returns the RGBA patch.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
LUM = np.array([0.299, 0.587, 0.114])


def reduce(im, size, sharpen):
    """Premultiplied box reduction, hard alpha."""
    im = im.convert("RGBA").resize(size, Image.BOX)
    a = np.asarray(im).copy()
    a[..., 3] = np.where(a[..., 3] >= 128, 255, 0)
    rgb = Image.fromarray(a[..., :3], "RGB")
    if sharpen:
        # paint holes with the median so sharpening does not ring at the rim
        solid = a[..., 3] > 0
        base = a[..., :3].copy()
        base[~solid] = np.median(base[solid], 0)
        rgb = Image.fromarray(base).filter(ImageFilter.UnsharpMask(1.0, sharpen, 0))
    a[..., :3] = np.asarray(rgb)
    a[a[..., 3] == 0] = 0
    return a


def posterize(a, colors):
    solid = a[..., 3] > 0
    px = a[solid][:, :3]
    strip = Image.fromarray(px[None], "RGB")
    pal = strip.quantize(colors, method=Image.Quantize.MEDIANCUT, kmeans=3, dither=0)
    a[solid, :3] = np.asarray(pal.convert("RGB"))[0]
    return a


def grain(a, n):
    """Clustered dents on mid-grey steel only: windows, words, icons stay clean."""
    rng = np.random.default_rng(1993)
    h, w = a.shape[:2]
    fine = rng.normal(size=(h, w))
    blotch = np.asarray(Image.fromarray(rng.normal(size=(32, 320)).astype(np.float32))
                        .resize((w, h), Image.NEAREST if n <= 2 else Image.BICUBIC))
    rgb = a[..., :3].astype(np.float32)
    lum = rgb @ LUM
    sat = rgb.max(2) - rgb.min(2)
    steel = (sat < 14) & (lum > 52) & (lum < 125)
    window = (sat < 14) & (lum < 46)
    d = (fine * 4.5 + blotch * 5.5) * steel + (fine * 1.6 + blotch * 2.2) * window
    a[..., :3] = np.clip(rgb + d[..., None], 0, 255).astype(np.uint8)
    return a


def panel(n):
    a = grain(reduce(Image.open(ROOT / "panel-v2" / "assembled.png"), (320 * n, 32 * n), 90), n)
    # greys and colours get separate palettes, or the shells turn grey
    rgb = a[..., :3].astype(int)
    colour = rgb.max(2) - rgb.min(2) >= 22
    out = a.copy()
    for part, colors in ((colour, 28), (~colour, 48)):
        one = a.copy()
        one[~part, 3] = 0
        out[part] = posterize(one, colors)[part]
    return out


def pixelate(name, n):
    if name in ("STBAR", "STARMS"):
        bar = panel(n)
        return Image.fromarray(bar if name == "STBAR" else bar[:, 104 * n:142 * n].copy())
    w, h = Image.open(ROOT / name / "native.png").size
    a = reduce(Image.open(ROOT / name / "assembled.png"), (w * n, h * n), 60)
    colors = 4 if name.startswith(("STY", "STG")) else 7 if name.startswith("STT") else 14
    return Image.fromarray(posterize(a, colors))
