"""Pack a standalone build for a GitHub release.

Usage: python Tools/zip_release.py <build dir> <windows|linux> <version> <previous version>
Leaves Burst debug data out, sets unix modes for Linux, checks the archive and
compares its file list with the previous release.
"""
import re
import sys
import zipfile
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "Builds"


def names(path):
    return {n.split("/", 1)[1] for n in zipfile.ZipFile(path).namelist()}


def main():
    src, system, version, previous = Path(sys.argv[1]), *sys.argv[2:5]
    root = f"DoomUnity-{version}-{system}-x64"
    target = OUT / f"{root}.zip"
    ggm = (src / "DoomUnity_Data" / "globalgamemanagers").read_bytes()
    if not re.search(rb"(?<![\d.])" + re.escape(version.encode()) + rb"(?![\d.])", ggm):
        raise SystemExit(f"{src}: not a {version} build")
    if not list((src / "Licenses").iterdir()):
        raise SystemExit("no licenses")
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for f in sorted(src.rglob("*")):
            rel = f.relative_to(src)
            if not f.is_file() or "DoNotShip" in rel.parts[0]:
                continue
            info = zipfile.ZipInfo.from_file(f, f"{root}/{rel.as_posix()}")
            info.compress_type = zipfile.ZIP_DEFLATED
            if system == "linux":
                info.create_system = 3
                run = f.suffix in (".so", ".x86_64") or ".so." in f.name
                info.external_attr = (0o100755 if run else 0o100644) << 16
            z.writestr(info, f.read_bytes())
    bad = zipfile.ZipFile(target).testzip()
    old, new = names(OUT / f"DoomUnity-{previous}-{system}-x64.zip"), names(target)
    print(target.name, target.stat().st_size, "bad:", bad, "files:", len(new),
          "added:", sorted(new - old), "removed:", sorted(old - new))


if __name__ == "__main__":
    main()
