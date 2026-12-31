"""One GPT input sheet for the tall red status-bar digits (HUD wave 3).

4x3 cells on flat green, reading order 0-9, percent, minus.
Writes Textures/HudRedraw/digits-v2/native-sheet.png (1536x1024).
"""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
LUMPS = [f"STTNUM{i}" for i in range(10)] + ["STTPRCNT", "STTMINUS"]
COLS, ROWS, SCALE = 4, 3, 18
SHADOW = (47, 47, 47)


def main():
    sheet = Image.new("RGBA", (1536, 1024), (0, 255, 0, 255))
    cw, ch = sheet.width / COLS, sheet.height / ROWS
    for i, lump in enumerate(LUMPS):
        im = Image.open(ROOT / lump / "native.png").convert("RGBA")
        # the grey drop shadow is not part of the glyph
        im.putdata([(0, 0, 0, 0) if p[:3] == SHADOW else p for p in im.getdata()])
        im = im.resize((im.width * SCALE, im.height * SCALE), Image.NEAREST)
        x = round((i % COLS + 0.5) * cw - im.width / 2)
        y = round((i // COLS + 0.5) * ch - im.height / 2)
        sheet.alpha_composite(im, (x, y))
    out = ROOT / "digits-v2"
    out.mkdir(exist_ok=True)
    sheet.convert("RGB").save(out / "native-sheet.png")


if __name__ == "__main__":
    main()
