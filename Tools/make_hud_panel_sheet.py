"""Build the GPT input for the status-bar redraw (HUD wave 3).

The bar is 10:1, a shape image models cannot draw, so the first wave came back
as a copy of the native pixels. Here STARMS is laid over STBAR (as in game) and
the bar is cut at x=160 into two stacked rows: one 160x64 sheet, 2.5:1. The cut
runs through the socket of the marine's face, which covers it in game.

Writes Textures/HudRedraw/panel-v2/{native.png,native-x16.png}.
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
ARMS_X = 104
HALF = 160
SCALE = 16


def main():
    bar = Image.open(ROOT / "STBAR" / "native.png").convert("RGB")
    bar.paste(Image.open(ROOT / "STARMS" / "native.png").convert("RGB"), (ARMS_X, 0))
    sheet = Image.new("RGB", (HALF, 64))
    sheet.paste(bar.crop((0, 0, HALF, 32)), (0, 0))
    sheet.paste(bar.crop((HALF, 0, 320, 32)), (0, 32))
    out = ROOT / "panel-v2"
    out.mkdir(exist_ok=True)
    sheet.save(out / "native.png")
    sheet.resize((HALF * SCALE, 64 * SCALE), Image.NEAREST).save(out / "native-x16.png")
    for i in range(3):
        key = ROOT / f"STKEYS{i}"
        Image.open(key / "native.png").convert("RGB").resize(
            (1120, 800), Image.NEAREST).save(key / "native-x160.png")


if __name__ == "__main__":
    main()
