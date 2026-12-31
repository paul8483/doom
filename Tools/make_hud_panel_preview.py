"""Before/after mock of the whole status bar at 1920x1080 size (HUD wave 3)."""
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent / "Textures" / "HudRedraw"
Q = 5.4


def bar(new, ammo, health, armor, arms, keys, face, counts):
    def img(name):
        f = "assembled.png" if new and (ROOT / name / "assembled.png").exists() else "redraw.png"
        return Image.open(ROOT / name / f).convert("RGBA"), Image.LANCZOS if f[0] == "a" else 0

    out = Image.new("RGB", (1728, 173))

    def put(name, x, y):
        w, h = Image.open(ROOT / name / "native.png").size
        im, mode = img(name)
        im = im.resize((round(w * Q), round(h * Q)), mode)
        out.paste(im, (round(x * Q), round(y * Q)), im)
        return w

    def num(v, x, y, pre):
        for c in reversed(str(v)):
            w = Image.open(ROOT / f"{pre}{c}" / "native.png").width
            put(f"{pre}{c}", x - w, y)
            x -= w

    if new:
        out.paste(Image.open(ROOT / "panel-v2" / "assembled.png").resize(out.size, Image.LANCZOS))
    else:
        put("STBAR", 0, 0)
        put("STARMS", 104, 0)
    num(ammo, 44, 3, "STTNUM")
    for v, x in ((health, 90), (armor, 221)):
        put("STTPRCNT", x, 3)
        num(v, x, 3, "STTNUM")
    for i in range(6):
        put(("STYSNUM" if i + 2 in arms else "STGNUM") + str(i + 2), 111 + i % 3 * 12, 4 + i // 3 * 10)
    for i, k in enumerate(keys):
        put(f"STKEYS{k}", 239, 3 + 10 * i)
    for (v, m), y in zip(counts, (5, 11, 17, 23)):
        num(v, 288, y, "STYSNUM")
        num(m, 314, y, "STYSNUM")
    put(face, 148, 2)
    return out


def main():
    a = (10, 56, 52, (2, 3), (0, 1, 2), "STFST20", ((10, 400), (0, 100), (8, 100), (20, 600)))
    b = (347, 198, 200, (2, 3, 4, 5, 6, 7), (3, 7, 5), "STFST00", ((347, 400), (69, 100), (25, 100), (580, 600)))
    rows = [bar(False, *a), bar(True, *a), bar(True, *b)]
    out = Image.new("RGB", (1728, 173 * 3 + 20), (200, 0, 200))
    for i, r in enumerate(rows):
        out.paste(r, (0, i * 183))
    out.save(ROOT / "panel-v2" / "full-bylo-stalo.png")


if __name__ == "__main__":
    main()
