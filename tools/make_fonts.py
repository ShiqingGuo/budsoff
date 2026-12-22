"""Builds the small embedded UI fonts in src/BudsOff/Assets/Fonts (committed, so the build needs no Python).

Sources (SIL Open Font License, from github.com/google/fonts):
  ofl/googlesansflex/GoogleSansFlex[ROND,opsz,slnt,wdth,wght].ttf
  ofl/notosanssc/NotoSansSC[wght].ttf
Usage: pip install fonttools brotli
       python3 tools/make_fonts.py <GoogleSansFlex.ttf> <NotoSansSC.ttf>

Each output is a static instance under its own family name with a Regular style, because WinForms can only pick
Regular or Bold by name: "BtAT Sans" (400), "BtAT Sans Medium" (500), "BtAT Display" (400, large optical size),
and the Chinese "BtAT SC" (400) / "BtAT SC Medium" (500). The Chinese font keeps only the characters the UI text uses
(Strings.cs) plus ASCII; the app falls back to Microsoft YaHei UI for anything else (e.g. unusual device names).
Each font gets a .chars file listing the code points it covers.
"""
import os
import re
import sys

from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from fontTools import subset

ROOT = os.path.join(os.path.dirname(__file__), "..")
OUT = os.path.join(ROOT, "src", "BudsOff", "Assets", "Fonts")
STRINGS = os.path.join(ROOT, "src", "BudsOff", "Strings.cs")

LATIN = set(range(0x20, 0x7F)) | set(range(0xA0, 0x180)) | {0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026, 0x00B7, 0x2605, 0x2192, 0x00D7}


def rename(font, family, full):
    name = font["name"]
    for rec in list(name.names):
        if rec.nameID in (16, 17, 21, 22, 25):
            name.removeNames(nameID=rec.nameID)
    for nid, value in ((1, family), (2, "Regular"), (4, full), (6, full.replace(" ", "-"))):
        name.setName(value, nid, 3, 1, 0x409)
        name.setName(value, nid, 1, 0, 0)
    os2 = font["OS/2"]
    os2.fsSelection = (os2.fsSelection & ~0b1100001) | 0b1000000  # REGULAR bit, not bold/italic
    font["head"].macStyle = 0


def make(src, axes, family, codepoints, out_name):
    font = TTFont(src)
    font = instantiateVariableFont(font, axes)
    opts = subset.Options()
    opts.layout_features = ["kern", "liga", "calt", "ccmp", "locl", "mark", "mkmk"]
    opts.name_IDs = ["*"]
    opts.notdef_outline = True
    opts.hinting = False
    sub = subset.Subsetter(opts)
    sub.populate(unicodes=sorted(codepoints))
    sub.subset(font)
    rename(font, family, family)
    path = os.path.join(OUT, out_name)
    font.save(path)
    covered = sorted(set(font.getBestCmap().keys()))
    with open(path[:-4] + ".chars", "w", encoding="utf-8") as f:
        f.write(",".join("%X" % c for c in covered))
    print(out_name, os.path.getsize(path), "bytes,", len(covered), "chars")


def main():
    gsf, nsc = sys.argv[1], sys.argv[2]
    os.makedirs(OUT, exist_ok=True)
    text = open(STRINGS, encoding="utf-8").read()
    used = {ord(c) for c in "".join(re.findall(r'"((?:[^"\\]|\\.)*)"', text))}
    cjk = {c for c in used if c >= 0x2E80} | {0x3001, 0x3002, 0xFF0C, 0xFF1A, 0xFF1B, 0xFF08, 0xFF09, 0xFF1F, 0xFF01, 0x201C, 0x201D}

    # Google Sans Flex has no CJK; keep Latin, punctuation and the few symbols the UI draws.
    latin_cp = LATIN | {c for c in used if c < 0x2E80}
    make(gsf, {"wght": 400, "opsz": 14, "wdth": 100, "ROND": 0, "slnt": 0}, "BtAT Sans", latin_cp, "BtATSans.ttf")
    make(gsf, {"wght": 500, "opsz": 14, "wdth": 100, "ROND": 0, "slnt": 0}, "BtAT Sans Medium", latin_cp, "BtATSansMedium.ttf")
    make(gsf, {"wght": 400, "opsz": 28, "wdth": 100, "ROND": 0, "slnt": 0}, "BtAT Display", latin_cp, "BtATDisplay.ttf")
    make(nsc, {"wght": 400}, "BtAT SC", cjk | LATIN, "BtATSC.ttf")
    make(nsc, {"wght": 500}, "BtAT SC Medium", cjk | LATIN, "BtATSCMedium.ttf")


if __name__ == "__main__":
    main()
