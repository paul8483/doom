"""Cut the red digit sheet into patches and draw the small digits (HUD wave 3).

Tall digits (STTNUM*, STTPRCNT, STTMINUS): one scale for the whole sheet, so
height and stroke stay equal; each glyph is centred in its 13x16 patch.
Small digits (STYSNUM*, STGNUM*, 4x6): drawn here as strokes in the same
chamfered shapes - at 21x32 screen pixels a generated picture falls apart.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from assemble_hud_keys import cut_green

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
TALL = [f"STTNUM{i}" for i in range(10)] + ["STTPRCNT", "STTMINUS"]
P = 32            # output pixels per native pixel
GLYPH = 284       # height of a digit on the sheet
TALL_H, TALL_W = 14.4, 12.3   # units: digit height, widest glyph
WIDEST = 298      # percent sign on the sheet

L, R, T, B, M, C = 0.80, 3.05, 0.72, 5.12, 2.86, 0.55
STROKE = 0.92
TOP = [(L, T + C), (L + C, T), (R - C, T), (R, T + C)]
SMALL = {
    0: [[(L, T + C), (L + C, T), (R - C, T), (R, T + C), (R, B - C), (R - C, B),
         (L + C, B), (L, B - C), (L, T + C)]],
    1: [[(1.15, T + 0.85), (2.15, T), (2.15, B)]],
    2: [TOP + [(R, 2.45), (L, B), (R, B)]],
    3: [[(L, T), (R - C, T), (R, T + C), (R, M - C * .7), (R - C * .7, M),
         (R, M + C * .7), (R, B - C), (R - C, B), (L, B)], [(1.5, M), (R - C * .7, M)]],
    4: [[(2.45, B), (2.45, T), (L - .15, 3.72), (R + .15, 3.72)]],
    5: [[(R, T), (L, T), (L, M - .1), (R - C, M - .1), (R, M - .1 + C), (R, B - C),
         (R - C, B), (L, B)]],
    6: [[(R, T), (L + C, T), (L, T + C), (L, B - C), (L + C, B), (R - C, B),
         (R, B - C), (R, M + C), (R - C, M), (L, M)]],
    7: [[(L, T), (R, T), (R, T + .4), (1.65, B)]],
    8: [[(L, T + C), (L + C, T), (R - C, T), (R, T + C), (R, M - C * .6), (R - C * .6, M),
         (L + C * .6, M), (L, M - C * .6), (L, T + C)],
        [(L + C * .6, M), (R - C * .6, M), (R, M + C * .6), (R, B - C), (R - C, B),
         (L + C, B), (L, B - C), (L, M + C * .6), (L + C * .6, M)]],
    9: [[(L, B), (R - C, B), (R, B - C), (R, T + C), (R - C, T), (L + C, T),
         (L, T + C), (L, M + .1 - C), (L + C, M + .1), (R, M + .1)]],
}


def tall():
    sheet = Image.open(ROOT / "digits-v2" / "redraw.png")
    cw, ch = sheet.width / 4, sheet.height / 3
    ky, kx = TALL_H / GLYPH, TALL_W / WIDEST
    for i, name in enumerate(TALL):
        x, y = i % 4 * cw, i // 4 * ch
        g = cut_green(sheet.crop((round(x), round(y), round(x + cw), round(y + ch))))
        g = g.resize((round(g.width * kx * P), round(g.height * ky * P)), Image.LANCZOS)
        # the glyph is pure red: green above blue is the sheet's background
        px = np.array(g)
        px[..., 1] = np.minimum(px[..., 1], px[..., 2])
        g = Image.fromarray(px, "RGBA")
        out = Image.new("RGBA", (13 * P, 16 * P))
        out.paste(g, ((out.width - g.width) // 2, (out.height - g.height) // 2))
        out.save(ROOT / name / "assembled.png")


def small(name, digit, top, bottom):
    s = P * 2
    m = Image.new("L", (4 * s, 6 * s))
    d = ImageDraw.Draw(m)
    r = STROKE / 2
    for line in SMALL[digit]:
        pts = [(x * s, y * s) for x, y in line]
        d.line(pts, 255, round(STROKE * s))
        for x, y in pts:
            d.regular_polygon((x, y, r * s * 1.08), 8, 22.5, fill=255)
    edge = m.filter(ImageFilter.MaxFilter(2 * round(0.17 * s) + 1))
    t = np.linspace(0, 1, m.height)[:, None, None]
    fill = np.array(top) * (1 - t) + np.array(bottom) * t
    fill = np.broadcast_to(fill, (m.height, m.width, 3)).astype(np.uint8)
    out = Image.new("RGBA", m.size, (14, 14, 14, 0))
    out.putalpha(edge)
    out.paste(Image.fromarray(fill).convert("RGBA"), (0, 0), m)
    out.resize((4 * P, 6 * P), Image.LANCZOS).save(ROOT / name / "assembled.png")


def main():
    tall()
    for i in range(10):
        small(f"STYSNUM{i}", i, (255, 255, 130), (250, 222, 70))
        small(f"STGNUM{i}", i, (145, 145, 148), (112, 112, 116))


if __name__ == "__main__":
    main()
