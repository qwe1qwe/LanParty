"""Erzeugt aus den beiden Schriften einen SDF-Atlas (Abstandsfeld). Dadurch bleibt Text in jeder Größe scharf und kann Konturen bekommen.
Aufruf: python make_atlas.py <Ausgabeordner>   (braucht numpy, scipy, pillow, fonttools, uharfbuzz)"""
import sys, os, struct
import numpy as np
from scipy.ndimage import distance_transform_edt
from PIL import Image, ImageDraw, ImageFont
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
import uharfbuzz as hb

HERE = os.path.dirname(os.path.abspath(__file__)); OUT = sys.argv[1]
W, H, EM, SPREAD, UP = 2048, 1024, 52, 7, 6            # Atlasgröße, Pixel je Geviert, Randbreite des Abstandsfelds, Überabtastung
chars = [chr(c) for c in list(range(32, 127)) + list(range(0xA1, 0x180))] + list("ȘșȚț‘’‚“”„†•…‰‹›€™−×←↑→↓≤≥–—")
var = TTFont(f'{HERE}/Baloo2-Variable.ttf'); instantiateVariableFont(var, {'wght': 700}).save('/tmp/Baloo2-Bold.ttf')
fonts = [f'{HERE}/TitanOne-Regular.ttf', '/tmp/Baloo2-Bold.ttf']
glyphs = []; meta = []
for fi, path in enumerate(fonts):
    tt = TTFont(path); cmap = tt.getBestCmap(); upm = tt['head'].unitsPerEm; pf = ImageFont.truetype(path, EM * UP); asc = tt['hhea'].ascent / upm; desc = tt['hhea'].descent / upm
    blob = hb.Blob.from_file_path(path); face = hb.Face(blob); font = hb.Font(face); have = [c for c in chars if ord(c) in cmap]
    def width(s):
        b = hb.Buffer(); b.add_str(s); b.guess_segment_properties(); hb.shape(font, b, {'liga': False, 'kern': True}); return sum(p.x_advance for p in b.glyph_positions) / upm
    adv = {c: width(c) for c in have}; kern = []
    basic = [c for c in have if ord(c) < 127 or c in 'ÄÖÜäöüß']
    for a in basic:
        for b in basic:
            k = width(a + b) - adv[a] - adv[b]
            if abs(k) > .004: kern.append((ord(a), ord(b), k))
    cap = pf.getbbox('H', anchor='ls'); meta.append((asc, desc, -cap[1] / (EM * UP), kern)); print(os.path.basename(path), len(have), 'Zeichen,', len(kern), 'Unterschneidungen, Versalhöhe', round(-cap[1] / (EM * UP), 3))
    for c in have:
        x0, y0, x1, y1 = pf.getbbox(c, anchor='ls')
        if x1 <= x0 or y1 <= y0: glyphs.append((fi, c, adv[c], None)); continue
        pad = SPREAD * UP; ox, oy = x0 - pad, y0 - pad; gw, gh = int(np.ceil((x1 - x0 + 2 * pad) / UP)), int(np.ceil((y1 - y0 + 2 * pad) / UP)); im = Image.new('L', (gw * UP, gh * UP)); ImageDraw.Draw(im).text((-ox, -oy), c, font=pf, fill=255, anchor='ls'); a = np.asarray(im) > 127
        d = distance_transform_edt(a) - distance_transform_edt(~a); d = d.reshape(gh, UP, gw, UP).mean((1, 3)) / UP; sdf = np.clip(d / SPREAD * .5 + .5, 0, 1); glyphs.append((fi, c, adv[c], (ox / UP / EM, -oy / UP / EM, gw, gh, (sdf * 255 + .5).astype(np.uint8))))
atlas = np.zeros((H, W), np.uint8); x = y = row = 0; placed = []
for g in sorted((g for g in glyphs if g[3]), key=lambda g: -g[3][3]):
    gw, gh = g[3][2], g[3][3]
    if x + gw + 1 > W: x = 0; y += row + 1; row = 0
    assert y + gh <= H, 'Atlas zu klein'
    atlas[y:y + gh, x:x + gw] = g[3][4]; placed.append((g, x, y)); x += gw + 1; row = max(row, gh)
print('Atlas belegt bis Zeile', y + row, 'von', H)
os.makedirs(OUT, exist_ok=True); open(f'{OUT}/atlas.bytes', 'wb').write(atlas[::-1].tobytes())       # Unity legt Zeile 0 nach unten
pos = {(g[0], g[1]): (px, py) for g, px, py in placed}; b = bytearray(struct.pack('<iiiii', W, H, EM, SPREAD, len(fonts)))
for fi, (asc, desc, cap, kern) in enumerate(meta):
    gl = [g for g in glyphs if g[0] == fi]; b += struct.pack('<fffi', asc, desc, cap, len(gl))
    for _, c, adv, q in gl:
        if q is None: b += struct.pack('<Hffffhhhh', ord(c), adv, 0, 0, 0, 0, 0, 0, 0)
        else: px, py = pos[(fi, c)]; b += struct.pack('<Hffffhhhh', ord(c), adv, q[0], q[1], 0, px, py, q[2], q[3])
    b += struct.pack('<i', len(kern))
    for a, c, k in kern: b += struct.pack('<HHf', a, c, k)
open(f'{OUT}/metrics.bytes', 'wb').write(b); Image.fromarray(atlas).save('/tmp/atlas.png'); print(len(b), 'Bytes Metrik')
