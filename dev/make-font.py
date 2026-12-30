"""Makes Oasis Play's own font, "Oasis Sans": the Arabic letters of Vazirmatn, everything else (Latin, numbers, signs) of IBM Plex Sans Arabic.
One file for a weight, so every screen (Avalonia, the Windows menu, the frame counter, the covers' words) has the same Arabic beside the same
English. Both are SIL OFL 1.1; the joined font has a name of its own, as "Plex" is a reserved one.

  python dev/make-font.py <Vazirmatn[wght].ttf> <folder with IBMPlexSansArabic-Regular/Medium/SemiBold.ttf> <out folder>

Vazirmatn: https://github.com/google/fonts/tree/main/ofl/vazirmatn - Plex: https://github.com/IBM/plex (needs: pip install fonttools)"""
import os, sys, tempfile
from fontTools import merge, subset
from fontTools.ttLib import TTFont
from fontTools.ttLib.scaleUpem import scale_upem
from fontTools.varLib import instancer

vazir, plex, out = sys.argv[1:4]
ARABIC = [(0x0600, 0x06FF), (0x0750, 0x077F), (0x0870, 0x08FF), (0xFB50, 0xFDFF), (0xFE70, 0xFEFC)]
arabic = lambda c: any(a <= c <= b for a, b in ARABIC)


def only(font, keep):
    o = subset.Options(); o.layout_features = ['*']; o.name_IDs = ['*']; o.notdef_outline = True; o.hinting = False; o.glyph_names = False
    s = subset.Subsetter(o); s.populate(unicodes=[c for c in font.getBestCmap() if keep(c)]); s.subset(font)


for weight, name in ((400, 'Regular'), (500, 'Medium'), (600, 'SemiBold')):
    a = instancer.instantiateVariableFont(TTFont(vazir), {'wght': weight})
    upem = a['head'].unitsPerEm; p = TTFont(os.path.join(plex, f'IBMPlexSansArabic-{name}.ttf')); scale_upem(p, upem)
    lines = {t: {k: getattr(p[t], k) for k in ks} for t, ks in
        (('hhea', ('ascent', 'descent', 'lineGap')), ('OS/2', ('sTypoAscender', 'sTypoDescender', 'sTypoLineGap', 'usWinAscent', 'usWinDescent')))}
    only(a, arabic); only(p, lambda c: not arabic(c))
    with tempfile.TemporaryDirectory() as tmp:
        files = [os.path.join(tmp, x) for x in ('p.ttf', 'a.ttf')]; p.save(files[0]); a.save(files[1])
        f = merge.Merger(merge.Options(drop_tables=['DSIG', 'STAT', 'meta', 'gasp', 'HVAR', 'MVAR', 'avar'])).merge(files)
    for t, v in lines.items():   # (the height of a line: Plex's, so nothing on the screens moved when the Arabic changed; Vazirmatn's letters fit in it)
        for k, n in v.items(): setattr(f[t], k, n)
    f['OS/2'].usWeightClass = weight; f['OS/2'].fsSelection = f['OS/2'].fsSelection & ~0x61 | (0x40 if weight == 400 else 0); f['head'].macStyle = 0
    f['name'].names = []
    for i, text in ((0, 'Copyright 2015 The Vazirmatn Project Authors. Copyright 2017 IBM Corp.'), (1, 'Oasis Sans' + ('' if weight == 400 else ' ' + name)), (2, 'Regular'),
                    (3, f'OasisSans-{name}'), (4, f'Oasis Sans {name}'), (5, 'Version 1.000'), (6, f'OasisSans-{name}'), (13, 'SIL Open Font License, Version 1.1'),
                    (14, 'https://openfontlicense.org'), (16, 'Oasis Sans'), (17, name)): f['name'].setName(text, i, 3, 1, 0x409)
    path = os.path.join(out, f'OasisSans-{name}.ttf'); f.save(path); print(path, os.path.getsize(path), 'bytes,', len(f.getBestCmap()), 'letters')
