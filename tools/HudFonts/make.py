#!/usr/bin/env python3
# 글꼴 파일에서 글자 폭과 가진 글자를 뽑아 Core/Hud/HudFontData.cs를 만든다.
#   pip install fonttools && python3 tools/HudFonts/make.py
# 글꼴을 바꾸면 다시 돌린다. HudFontTests가 파일과 표가 맞는지 본다.
import os
from fontTools.ttLib import TTFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "../../Assets/RiggedScale")
FONTS = [("Sans", "IBMPlexSansKR-Bold"), ("Black", "BlackHanSans-Regular"), ("Serif", "SongMyung-Regular")]
OTHER = "·×°±−–—…“”‘’←→↑↓▲▼◀▶●○★☆◆◇■□①②③④⑤"


def quote(s):
    return '"' + s.replace("\\", "\\\\").replace('"', '\\"') + '"'


out = ["// tools/HudFonts/make.py가 만든 파일이다. 손으로 고치지 않는다.", "namespace RiggedScale.Core", "{",
       "    /// <summary>글꼴마다의 글자 폭 (글자 크기 1000에 대한 값). 글꼴 파일은 Resources/Fonts에 있다.</summary>",
       "    static class HudFontData", "    {"]
for name, file in FONTS:
    f = TTFont(os.path.join(ROOT, "Resources/Fonts", file + ".ttf"))
    cmap, adv, upm = f.getBestCmap(), f["hmtx"], f["head"].unitsPerEm
    w = lambda c: round(adv[cmap[c]][0] * 1000 / upm)
    ascii_ = [w(c) if c in cmap else 0 for c in range(32, 127)]
    other = [c for c in OTHER if ord(c) in cmap]
    han = [c for c in range(0xAC00, 0xD7A4) if c in cmap]
    counts = {}
    for c in han:
        counts[w(c)] = counts.get(w(c), 0) + 1
    palette = sorted(counts, key=lambda k: -counts[k])
    out.append("        public static readonly int[] %sAscii = { %s };" % (name, ", ".join(map(str, ascii_))))
    out.append("        public const string %sOther = %s;" % (name, quote("".join(other))))
    out.append("        public static readonly int[] %sOtherWidth = { %s };" % (name, ", ".join(str(w(ord(c))) for c in other)))
    out.append("        public static readonly int[] %sHangulWidth = { %s };" % (name, ", ".join(map(str, palette))))
    if len(han) == 11172 and len(palette) == 1:
        out.append("        public const string %sHangul = null;         // 현대 한글 11172자가 다 있고 폭이 같다" % name)
        out.append("        public const string %sHangulPick = null;" % name)
    else:
        text, pick = "".join(map(chr, han)), "".join(chr(ord("A") + palette.index(w(c))) for c in han)
        for label, s in (("Hangul", text), ("HangulPick", pick)):
            out.append("        public const string %s%s =" % (name, label))
            rows = [s[i:i + 100] for i in range(0, len(s), 100)]
            out.append(" +\n".join("            " + quote(r) for r in rows) + ";")
out += ["    }", "}", ""]
path = os.path.join(ROOT, "Core/Hud/HudFontData.cs")
open(path, "w", encoding="utf-8", newline="\n").write("\n".join(out))
print(path, os.path.getsize(path), "bytes")
