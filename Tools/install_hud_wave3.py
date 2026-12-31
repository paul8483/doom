"""Install HUD wave 3 into Assets/Resources/EnhancedHud.

Panel, ARMS inset, keys and digits ship as pixel art at 3x native
(pixelate_hud.py), the marine's faces at 4x (redraw.png). Mirrors
HudRedrawAllowlist.ScaleFor.
"""
from pathlib import Path

from pixelate_hud import ROOT, pixelate

OUT = ROOT.parent.parent / "Assets" / "Resources" / "EnhancedHud"
SCALE = 3


def main():
    for png in sorted(OUT.glob("*.png")):
        if png.stem.startswith("STF"):
            png.write_bytes((ROOT / png.stem / "redraw.png").read_bytes())
            continue
        im = pixelate(png.stem, SCALE)
        im.convert("RGB" if png.stem in ("STBAR", "STARMS") else "RGBA").save(png)


if __name__ == "__main__":
    main()
