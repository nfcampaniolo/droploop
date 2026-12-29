"""Riduce Zen Kaku Gothic New ai caratteri usati: latino, kana e quelli di LocTable.cs. Uso: python3 Assets/Art/make_fonts.py (serve fonttools)."""
import os, re
from fontTools import subset
from fontTools.ttLib import TTFont
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts')
text = open(os.path.join(ROOT, 'Assets/Scripts/Core/LocTable.cs'), encoding='utf-8').read() + open(os.path.join(ROOT, 'Assets/Scripts/Core/Loc.cs'), encoding='utf-8').read()
chars = {ord(c) for c in text if ord(c) >= 32} | set(range(0x20, 0x7F)) | set(range(0xA0, 0x180)) | set(range(0x3040, 0x3100)) | {ord(c) for c in '–—‘’“”…·×−★☆✖、。「」！？（）～：'}
for w in ('Regular', 'Bold'):
    src = os.path.join(ROOT, 'reference', 'fonts', f'ZenKakuGothicNew-{w}.ttf'); dst = os.path.join(OUT, f'ZenKaku-{w}.ttf')
    font = TTFont(src); have = font.getBestCmap()
    print(w, 'mancano:', ''.join(chr(c) for c in sorted(chars) if c not in have and c > 0x180))
    o = subset.Options(); o.name_IDs = ['*']; s = subset.Subsetter(o); s.populate(unicodes=chars); s.subset(font); font.save(dst)
    print(dst, os.path.getsize(dst))
