"""Finish the skull keys and build the "card + skull" icons (HUD wave 3).

STKEYS3-5: cut the green backdrop, fit the skull to the whole 7x7 icon.
STKEYS6-8: the accepted card with the accepted skull in front, as the native
icons show it. The skull is 6/7 size so its right horn is not cropped.
Run assemble_hud_panel.py first: it writes the cards' assembled.png.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
P = 160  # pixels per native pixel


def cut_green(im):
    a = np.asarray(im.convert("RGB"), np.float32)
    rest = np.maximum(a[..., 0], a[..., 2])
    excess = a[..., 1] - rest
    alpha = np.clip(1 - (excess - 25) / 110, 0, 1)
    a[..., 1] = np.minimum(a[..., 1], rest + 25 * (alpha >= 1))  # no green rim
    rgba = np.dstack([a, alpha * 255]).astype(np.uint8)
    out = Image.fromarray(rgba, "RGBA")
    return out.crop(Image.fromarray((alpha > 0.5).astype(np.uint8) * 255).getbbox())


def drawing(folder):
    for name in ("redraw-v2.png", "redraw-2.png"):
        if (folder / name).exists():
            return Image.open(folder / name)
    raise SystemExit(f"no drawing in {folder}")


def main():
    for i in range(3):
        skull = cut_green(drawing(ROOT / f"STKEYS{3 + i}"))
        print(f"STKEYS{3 + i}", skull.size, f"aspect {skull.width / skull.height:.2f}")
        full = skull.resize((7 * P, 7 * P), Image.LANCZOS)
        full.save(ROOT / f"STKEYS{3 + i}" / "assembled.png")
        both = Image.new("RGBA", (7 * P, 7 * P))
        both.paste(Image.open(ROOT / f"STKEYS{i}" / "assembled.png").convert("RGBA"), (0, 0))
        front = Image.new("RGBA", both.size)
        side = round(5.6 * P)
        front.paste(skull.resize((side, side), Image.LANCZOS), (7 * P - side, 7 * P - side))
        # skull and card share one colour: a dark line keeps them apart
        line = front.getchannel("A").filter(ImageFilter.MaxFilter(61))
        line = np.minimum(line, both.getchannel("A"))
        both.paste((12, 12, 14, 255), (0, 0), Image.fromarray(line))
        both.alpha_composite(front)
        both.save(ROOT / f"STKEYS{6 + i}" / "assembled.png")


if __name__ == "__main__":
    main()
