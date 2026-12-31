"""Rebuild the status bar from the GPT drawing on the game's own coordinates.

GPT returned the accepted look with its own layout (windows too small, icons
under the ammo digits). Digits, keys and face land on fixed coordinates, so
the parts of that drawing - bevelled windows, words, cables, ammo icons,
slashes, steel - are cut out and placed where the game needs them. Windows are
nine-sliced: corners and bevels keep their size, only flat runs stretch.

In:  Textures/HudRedraw/panel-v2/redraw.png
Out: Textures/HudRedraw/panel-v2/assembled.png  (320x32 units at 16 px)
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

DIR = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw" / "panel-v2"
U = 16
K = 160 * U / 1983.0  # source pixel -> output pixel

src = Image.open(DIR / "redraw.png").convert("RGB")
out = Image.new("RGB", (320 * U, 32 * U))


def cut(x0, y0, x1, y1, scale=1.0):
    im = src.crop((x0, y0, x1, y1))
    return im.resize((round(im.width * K * scale), round(im.height * K * scale)), Image.LANCZOS)


def px(v):
    return round(v * U)


def lighten(im, floor):
    """Raise the window's black to `floor`: the small digits carry a dark grey
    shadow that reads as dirt on anything darker than itself."""
    a = np.asarray(im, np.float32)
    lum = a.mean(-1, keepdims=True)
    add = np.clip(1 - (lum - 30) / 40, 0, 1) * (floor - 26) * np.clip((lum - 8) / 14, 0, 1)
    return Image.fromarray(np.clip(a + add, 0, 255).astype(np.uint8))


def nine(box, dst, corner=40, floor=26):
    """box: source rect with its bevel; dst: target rect in units, same meaning."""
    im = lighten(cut(*box), floor)
    w, h = px(dst[2]) - px(dst[0]), px(dst[3]) - px(dst[1])
    c = min(round(corner * K), w // 2 - 1, h // 2 - 1)
    xs, ys = (0, c, im.width - c, im.width), (0, c, im.height - c, im.height)
    xd, yd = (0, c, w - c, w), (0, c, h - c, h)
    res = Image.new("RGB", (w, h))
    for j in range(3):
        for i in range(3):
            part = im.crop((xs[i], ys[j], xs[i + 1], ys[j + 1]))
            res.paste(part.resize((xd[i + 1] - xd[i], yd[j + 1] - yd[j]), Image.LANCZOS),
                      (xd[i], yd[j]))
    # Cut the corners along the bevel's own chamfer, so steel shows outside it.
    a = np.full((h, w), 255, np.uint8)
    yy, xx = np.mgrid[0:h, 0:w]
    ch = round(CHAMFER * K)
    for dx, dy in ((xx, yy), (w - 1 - xx, yy), (xx, h - 1 - yy), (w - 1 - xx, h - 1 - yy)):
        a[dx + dy < ch] = 0
    out.paste(res, (px(dst[0]), px(dst[1])), Image.fromarray(a).filter(ImageFilter.GaussianBlur(1)))


CHAMFER = 26


def steel():
    """Plate: rows of the drawing's clean steel, its own grain kept."""
    im = np.asarray(src.crop((600, 284, 716, 346)), np.float32)
    mean = im.mean((0, 1))
    grain = im - np.asarray(Image.fromarray(im.astype(np.uint8)).filter(
        ImageFilter.GaussianBlur(12)), np.float32)
    tile = np.concatenate([grain, grain[:, ::-1]], 1)
    tile = np.concatenate([tile, tile[::-1]], 0)
    H, W = 32 * U, 320 * U
    g = np.tile(tile, (H // tile.shape[0] + 1, W // tile.shape[1] + 1, 1))[:H, :W]
    y = np.linspace(1.12, 0.80, H)[:, None, None]
    return Image.fromarray(np.clip(mean * y + g, 0, 255).astype(np.uint8))


def lift(box, cx, cy, scale=1.0, thr=(10, 28)):
    """Paste a part without its flat backdrop (backdrop = its border colour)."""
    im = cut(*box, scale)
    a = np.asarray(im, np.float32)
    edge = np.concatenate([a[0], a[-1], a[:, 0], a[:, -1]])
    d = np.abs(a - np.median(edge, 0)).max(-1)
    m = np.clip((d - thr[0]) / (thr[1] - thr[0]), 0, 1)
    m = Image.fromarray((m * 255).astype(np.uint8))
    out.paste(im, (px(cx) - im.width // 2, px(cy) - im.height // 2), m)


def feathered(box, cx, cy, scale=1.0, size=None):
    im = cut(*box, scale)
    if size:
        im = im.resize((px(size[0]), px(size[1])), Image.LANCZOS)
    out.paste(im, (px(cx) - im.width // 2, px(cy) - im.height // 2))


def keys():
    """Key cards: the mark is thickened, it has to survive 38x27 px in game."""
    for i in range(3):
        d = DIR.parent / f"STKEYS{i}"
        im = Image.open(next(f for f in (d / "redraw-v2.png", d / "redraw-2.png")
                             if f.exists())).convert("RGB")
        w, h = im.size
        box = tuple(round(v) for v in (w * 0.135, h * 0.215, w * 0.54, h * 0.775))
        im.paste(im.crop(box).filter(ImageFilter.MaxFilter(35)), box)
        im.resize((1120, 800), Image.LANCZOS).save(d / "assembled.png")


def main():
    keys()
    out.paste(steel(), (0, 0))
    # outer rim of the bar: the drawing's own top and bottom edge
    top = src.crop((800, 0, 1200, 7)).resize((320 * U, 9), Image.LANCZOS)
    out.paste(top, (0, 0))
    bot = src.crop((600, 384, 1250, 396)).resize((320 * U, 15), Image.LANCZOS)
    out.paste(bot, (0, 32 * U - 15))

    nine((74, 73, 508, 269), (0.4, 0.8, 45.4, 21.9))        # AMMO
    nine((540, 70, 1331, 269), (45.6, 0.8, 104.6, 21.9))    # HEALTH
    global CHAMFER
    CHAMFER = 14
    for r in range(2):                                      # ARMS cells
        for c in range(3):
            x, y = 113 + 12 * c, 7 + 10 * r
            nine((1377, 63, 1503, 156), (x - 5.8, y - 4.9, x + 5.8, y + 4.9), 26, 43)
    CHAMFER = 26
    # face socket: right half from the lower row, left half from the upper
    nine((1829, 14, 1964, 384), (143.4, 0.6, 177.2, 31.5))
    nine((178, 454, 904, 660), (177.6, 0.8, 236.4, 21.9))   # ARMOR
    CHAMFER = 16
    for r in range(3):                                      # keys
        y = 5.5 + 10 * r
        nine((980, 426, 1168, 527), (236.8, y - 4.9, 248.4, y + 4.9), 28)
    feathered((1203, 412, 1334, 772), 254.6, 16, size=(10.4, 30))  # cables
    CHAMFER = 30
    nine((1577, 418, 1957, 756), (273.4, 1.2, 317.6, 31.0), 44, 43)    # ammo table

    # ammo table: own slashes are off the grid, repaint the dark and place them
    dark = src.crop((1620, 470, 1740, 700)).resize((px(39), px(26)), Image.LANCZOS)
    dark = lighten(dark, 43)
    out.paste(dark, (px(276), px(3.2)))
    for r in range(4):
        y = 8 + 6 * r
        lift((1744, 438, 1794, 502), 294.9, y, 0.95)
    for box, y in (((1372, 440, 1556, 494), 8), ((1372, 510, 1552, 580), 14),
                   ((1372, 592, 1556, 664), 20), ((1372, 676, 1548, 750), 26)):
        lift(box, 267.1, y, 0.78, (6, 16))

    for box, x, y in (((132, 278, 456, 356), 22.6, 26.4), ((728, 276, 1166, 352), 75, 26.4),
                      ((1426, 276, 1744, 352), 124.6, 26.4), ((336, 668, 752, 744), 207, 26.4)):
        lift(box, x, y, 1.12, (18, 50))
    out.save(DIR / "assembled.png")


if __name__ == "__main__":
    main()
