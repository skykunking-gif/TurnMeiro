"""日本語フォントをゲームで使う文字だけに絞る（WebGL 用）。

使い方: python Tools/make_font_subset.py <NotoSansJP[wght].ttf> Assets/TurnMeiro/Scripts Assets/TurnMeiro/Resources/Fonts/NotoSansJP-Medium.ttf
元フォント: https://fonts.google.com/noto/specimen/Noto+Sans+JP （OFL）。可変フォントを太さ500で固定し、スクリプト中の文字＋かな・ASCII だけ残す。
"""
import sys, glob
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer
from fontTools import subset

src, scripts_dir, out = sys.argv[1], sys.argv[2], sys.argv[3]
chars = set(chr(c) for c in range(0x20, 0x7F))          # ASCII
chars |= set(chr(c) for c in range(0x3000, 0x3100))     # CJK punct, hiragana, katakana
chars |= set(chr(c) for c in range(0xFF01, 0xFF5F))     # fullwidth forms
chars |= set("★☆°×÷←→↑↓・…―–—※○●◎△▲▽▼□■◆◇♪「」『』【】〜～")
for p in glob.glob(scripts_dir + "/*.cs"):
    chars |= set(open(p, encoding="utf-8").read())
chars = {c for c in chars if ord(c) >= 0x20}

f = TTFont(src)
print("axes:", [(a.axisTag, a.minValue, a.defaultValue, a.maxValue) for a in f["fvar"].axes])
f = instancer.instantiateVariableFont(f, {"wght": 500})
opts = subset.Options(); opts.layout_features = ["*"]; opts.name_IDs = ["*"]; opts.notdef_outline = True
s = subset.Subsetter(opts); s.populate(text="".join(chars)); s.subset(f)
f.save(out)
print("chars:", len(chars), "glyphs:", len(f.getGlyphOrder()))
