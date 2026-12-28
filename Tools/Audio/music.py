"""Alle Musikstücke. Aufruf: python music.py <Ausgabeordner> [Name ...]"""
import sys, os
import numpy as np, soundfile as sf
from synth import *

def chord(key, scale, deg, size=3, inv=0):
    """Akkord als Terzschichtung auf einer Stufe."""
    s = SCALES[scale]; notes = [key + s[(deg - 1 + 2 * i) % 7] + 12 * ((deg - 1 + 2 * i) // 7) for i in range(size)]
    for i in range(inv): notes[i] += 12
    return sorted(notes)

def comp(mx, inst, chords, rhythm, v, step=.5, pan=0, rev=.15, echo=0, pump=False, gate=.8, bars=None, start=0):
    """Akkorde (einer je Takt) in einem Rhythmus: x = Anschlag, '.' = halten, - = Pause"""
    r = rhythm.replace(' ', '').replace('|', ''); per = int(mx.beats / step); bars = bars or len(chords)
    for bar in range(bars):
        ch = chords[bar % len(chords)]; pat = [r[(bar * per + i) % len(r)] for i in range(per)]; i = 0
        while i < per:
            if pat[i] != 'x': i += 1; continue
            j = i + 1
            while j < per and pat[j] == '.': j += 1
            for m in ch: mx.play(inst, [[(start + bar) * mx.beats + i * step, (j - i) * step, m]], v, pan, rev, echo, pump, gate)
            i = j

def bassline(mx, inst, roots, pattern, v, step=.5, start=0, pump=False, rev=.02, gate=.85):
    """pattern: 1 = Grundton, 5 = Quinte, 8 = Oktave, 3 = Terz, 4 = Quarte, - Pause, . halten"""
    iv = {'1': 0, '5': 7, '8': 12, '3': 4, 'm': 3, '4': 5, '6': 9, '7': 10, '2': 2, 'l': -1}; p = pattern.replace(' ', '').replace('|', ''); per = int(mx.beats / step)
    for bar, r in enumerate(roots):
        i = 0; pat = [p[(bar * per + k) % len(p)] for k in range(per)]
        while i < per:
            if pat[i] not in iv: i += 1; continue
            j = i + 1
            while j < per and pat[j] == '.': j += 1
            mx.play(inst, [[(start + bar) * mx.beats + i * step, (j - i) * step, r + iv[pat[i]]]], v, 0, rev, 0, pump, gate); i = j

CHARTS = {}

# ---------------------------------------------------------------- Menüs
def menu():
    mx = Mix(100, 24, swing=.12); K = 62; S = 'major'
    A = [chord(K - 12, S, d, 4) for d in (1, 6, 4, 5)]; B = [chord(K - 12, S, d, 4) for d in (2, 5, 3, 6, 2, 5, 1, 1)]; ch = A * 4 + B
    comp(mx, epiano, ch, 'x..x.-x- x..x..-x', .16, rev=.3); roots = [50, 47, 43, 45] * 4 + [40, 45, 42, 47, 40, 45, 50, 50]
    bassline(mx, bass, [r - 12 for r in roots], '1..1-5.1 1.-1.5-8', .34)
    mx.drums('x-----o---x-----', kick, 2, 24, .8, kickduck=True); mx.drums('----x-------x--o', snare, 2, 24, .38, rev=.12); mx.drums('x-o-x-o-x-o-x-oo', hat, 0, 24, .2, pan=.2)
    mel = "3 . 5 . 6 . 5 3 | 2 . . 3 1 . - - | 6, . 1 . 2 . 3 . | 5 . . . 2 . . - | 3 . 5 . 6 . 1' 6 | 5 . . 3 2 . - - | 1 . 2 . 3 . 5 . | 2 . . . . . - -"
    mx.play(marimba, melody(mel, K, S, start=16), .34, .15, .25, .3); mx.play(whistle, melody(mel, K + 12, S, start=32), .13, -.15, .35, .25); mx.play(marimba, melody(mel, K, S, start=32), .2, .25, .2)
    mb = "2 4 6 . 4 . 2 . | 3 5 7 . 5 . 3 . | 5 . 3 . 1' . 7 . | 6 . . . 5 . 3 . | 2 4 6 . 1' . 6 . | 7 . 5 . 2 . 4 . | 3 . . . 5 . . . | 1 . . . - - - -"
    mx.play(whistle, melody(mb, K + 12, S, start=64), .15, 0, .35, .3); mx.play(marimba, melody(mb, K, S, start=64), .26, .2, .25); return mx.render()

def lobby():
    mx = Mix(112, 24, swing=.1); K = 55; S = 'dorian'; ch = [chord(K, 'minor' if d == 6 else S, d, 4) for d in (1, 4, 1, 4, 6, 7, 1, 5)] * 3
    comp(mx, clav, ch, '--x-x--x -x-x--x-', .1, step=.25, pan=.25); comp(mx, organ, [c[:3] for c in ch], '--x- --x- --x- --xx', .05, step=.5, pan=-.3)
    r = [43, 48, 43, 48, 51, 53, 43, 50] * 3; r = [x - 12 for x in r]; bassline(mx, bass, r, '1--8-1-71--5-478', .4, step=.25)
    mx.drums('x--o--x---x-o---', kick, 0, 24, .9, kickduck=True); mx.drums('----x--o-o--x--o', snare, 0, 24, .42, rev=.08); mx.drums('x-xxx-xxx-xxx-xo', hat, 0, 24, .16, pan=.25); mx.drums('--------------x-', cowbell, 0, 24, .4, pan=-.3)
    m = "5 . 7 5 - 1' . 7 | 5 4 3 . 1 . - - | 5 . 7 5 - 1' . 2' | 1' 7 5 . 4 . - - | 3' . 2' 1' - 7 . 5 | 4 . 5 7 - 1' . - | 5 . 4 3 1 . 3 4 | 5 . . . - - - -"
    mx.play(lead, melody(m, K + 12, S, start=32), .17, .1, .2, .3); mx.play(brass, melody(m, K, S, start=64), .14, -.1, .25); mx.play(lead, melody(m, K + 12, S, start=64), .13, .2, .2, .25); return mx.render()

def vote():
    mx = Mix(126, 16); K = 60; S = 'minor'; roots = [36] * 4 + [44] * 2 + [41] * 2 + [36] * 4 + [44, 46, 43, 43]
    bassline(mx, bass, [r - 0 for r in roots], '1-11-11- 1-11-18-', .34, step=.25, pump=True); mx.drums('x---x---x---x---', kick, 0, 16, .85, kickduck=True); mx.drums('--x---x---x---x-', hat, 0, 16, .3); mx.drums('----x-------x---', clap, 4, 16, .4, rev=.15); mx.drums('xoxoxoxoxoxoxoxo', shaker, 0, 16, .25, pan=.3)
    o = "1 3 5 1' 5 3 | 1 3 5 1' 5 3 5 3 1 3" ; pat = "1 5 3 5 1' 5 3 5"
    for b in range(16): d = {36: 0, 44: 8, 41: 5, 46: 10, 43: 7}[roots[b]]; mx.play(marimba, [[b * 4 + i * .5, .5, K + d + x] for i, x in enumerate((0, 7, 12, 7, 15 if d in (0, 5) else 16, 12, 7, 12))], .26, .2 if b % 2 else -.2, .2, .25)
    m = "- - - - 5 . 6 . | 5 . 3 . 1 . . . | - - - - 5 . 1' . | 7 . 5 . . . - - "; mx.play(lead, melody(m, K + 12, S, start=0), .1, 0, .3, .35); mx.play(lead, melody(m, K + 12, S, start=32), .12, 0, .3, .35)
    for b in (7, 15): mx.put(riser(mx.sec(4), .5), b * 4, 0, .1)
    return mx.render()

# ---------------------------------------------------------------- Spielmusik
def action():
    mx = Mix(152, 32); K = 64; S = 'minor'; prog = [1, 6, 3, 7, 1, 6, 4, 5]; rt = {1: 40, 6: 36, 3: 43, 7: 38, 4: 45, 5: 35}; roots = [rt[d] for d in prog] * 4
    bassline(mx, bass, roots, '1111 1181 1111 1158', .33); ch = [chord(K - 12, S, d, 3) for d in prog] * 4
    for b, c in enumerate(ch):
        seq = c + [c[0] + 12] + [c[2], c[1]]; mx.play(pluck, [[b * 4 + i * .25, .25, seq[i % 6]] for i in range(16)], .1, .3 if b % 2 else -.3, .1, .2, kind='square')
    comp(mx, supersaw, ch, 'x...x..x ..x.x.x.', .06, step=.5, start=0); mx.drums('x---x---x-x-x---', kick, 0, 32, .95, kickduck=True); mx.drums('----x-------x---', snare, 0, 32, .6, rev=.1); mx.drums('x-xxx-xxx-xxx-xx', hat, 0, 32, .22, pan=.2); mx.put(crash(.5), 0); mx.put(crash(.5), 64)
    A = "1' . . 7 5 . 3 . | 6 . . 5 3 . 1 . | 3 . 4 . 5 . 7 . | 2' . . . 7 . . . | 1' . . 2' 3' . 1' . | 6 . . 7 1' . 6 . | 4 . 6 . 1' . 4' . | 3' . 2' . 7 . . ."
    B = "5 5 . 5 7 . 5 . | 3 3 . 3 6 . 3 . | 5 . 7 . 3' . 2' . | 2' . 7 . 4 . . . | 1' 1' . 1' 3' . 1' . | 6 . 1' . 3' . 6' . | 4' . 3' . 1' . 6 . | 7 . 7 . 7 . 2' ."
    mx.play(lead, melody(A, K, S, start=0), .2, 0, .15, .2); mx.play(lead, melody(B, K, S, start=32), .19, .1, .15, .2, kind='square'); mx.play(lead, melody(A, K, S, start=64), .2, 0, .15, .2); mx.play(lead, melody(A, K + 12, S, start=64), .08, -.3, .2, .3)
    mx.play(lead, melody(B, K, S, start=96), .19, .1, .15, .2, kind='square'); mx.play(brass, melody(B, K - 12, S, start=96), .1, -.2, .15)
    for b in (15, 31): mx.play(lambda m, d, v: tom(m, v), [[b * 4 + 2 + i * .25, .25, 57 - i * 2] for i in range(8)], .6)
    return mx.render(rev_time=.9)

def sneaky():
    mx = Mix(94, 24, swing=.3); K = 57; S = 'harm'; prog = [1, 1, 4, 5, 1, 6, 5, 1]; walk = {1: (45, 40, 45, 48), 4: (50, 45, 41, 44), 5: (40, 44, 47, 44), 6: (41, 45, 48, 46)}
    for b in range(24): mx.play(pizz, [[b * 4 + i, 1, n - 0] for i, n in enumerate(walk[prog[b % 8]])], .6, 0, .12)
    comp(mx, pizz, [chord(K, S, d, 3) for d in prog] * 3, '-x-x-x-x -x-x-xx-', .16, pan=.3, rev=.25); mx.drums('----x-------x---', snap, 0, 24, .55, rev=.25); mx.drums('x-------x-o-----', kick, 0, 24, .5); mx.drums('--o---o---o---o-', shaker, 0, 24, .5, pan=.35)
    A = "1 - 3 - 5 . 4 3 | 2 3 1 . - - 5, . | 4 - 6 - 1' . 7 6 | 5 . . . - - - - | 1' - 7 - 6 . 5 4 | 3 4 2 . - - 6, 7, | 5, 7, 2 4 3 . 2 . | 1 . . - - - - -"
    B = "5 . 5 6 5 . 3 . | 1' . . . - - 7 6 | 4 . 4 5 4 . 2 . | 7 . . . - - 6 5 | 3 5 1' . 3' . 2' 1' | 6 . 4 . 1' . 6 . | 7 5 4 2 7, . 2 . | 1 . . . - - - -"
    mx.play(reed, melody(A, K - 12, S), .17, -.1, .2); mx.play(marimba, melody(B, K + 12, S, start=32), .3, .2, .3, .2); mx.play(reed, melody(A, K - 12, S, start=64), .17, -.1, .2); mx.play(marimba, melody(A, K + 12, S, start=64), .22, .3, .3, .2)
    for b in (15, 23): mx.play(marimba, [[b * 4 + 2 + i * .25, .25, K + 24 + x] for i, x in enumerate((0, 3, 7, 8, 11, 12))], .2, .3, .3)
    return mx.render(rev_time=1.1)

def party():
    mx = Mix(132, 32); K = 65; S = 'major'; prog = [1, 1, 5, 5, 5, 5, 1, 1, 4, 4, 1, 1, 5, 5, 1, 1] * 2; bs = {1: (41, 36), 5: (36, 43), 4: (46, 41)}
    for b, d in enumerate(prog): mx.play(tuba, [[b * 4 + i * 2, .9, bs[d][i % 2]] for i in range(2)] + [[b * 4 + 1 + i * 2, .01, 30] for i in range(0)], .5, 0, .08)
    ch = [chord(K - 12, S, d, 4 if d == 5 else 3) for d in prog]; comp(mx, accordion, ch, '--x---x- --x---xx', .085, step=.5, pan=.25, gate=.45); comp(mx, organ, ch, '--x---x- --x---x-', .05, step=.5, pan=-.3, gate=.4)
    mx.drums('x-------x-------', kick, 0, 32, .8); mx.drums('----x-------x-o-', snare, 0, 32, .42, rev=.08); mx.drums('--x---x---x---x-', hat, 0, 32, .35); mx.drums('x---------------', crash, 0, 1, .4)
    A = "5 . 3 5 1' . 5 . | 3 . 5 3 1 . . . | 2 . 4 2 7, . 2 . | 5 . 4 . 2 . . . | 2 . 4 6 5 . 4 . | 7 . 6 5 4 . 2 . | 1 2 3 4 5 . 3 . | 1 . 1 . 1 . - -"
    B = "6 . 6 . 1' . 6 . | 4 . 6 . 1' . . . | 5 . 5 . 1' . 5 . | 3 . 5 . 1' . . . | 7 6 5 4 5 . 7 . | 2' . 1' 7 6 5 4 2 | 3 . 5 . 1' . 3' . | 1' . . . - - - -"
    for s, tx, o in ((0, A, 0), (32, B, 0), (64, A, 0), (96, B, 0)): mx.play(accordion, melody(tx, K + o, S, start=s), .2, -.05, .12); mx.play(lead, melody(tx, K + 12, S, start=s), .07 if s < 64 else .11, .25, .15, .15)
    for b in (15, 31): mx.play(lambda m, d, v: tom(m, v), [[b * 4 + 2 + i * .25, .25, 55 - (i % 4) * 4] for i in range(8)], .5)
    return mx.render(rev_time=.8)

def neon():
    mx = Mix(172, 40); K = 66; S = 'minor'; prog = [1, 1, 6, 6, 3, 3, 7, 7]; rt = {1: 42, 6: 38, 3: 45, 7: 40}
    roots = [rt[d] for d in prog] * 5; bassline(mx, reese, [r - 12 if r > 40 else r for r in roots], '1..1..1. ..1.8.7.', .4, step=.5, pump=True, gate=.95)
    mx.drums('x---------x-----', kick, 4, 40, 1.0, kickduck=True); mx.drums('----x--o-o--x---', snare, 4, 40, .7, rev=.1); mx.drums('x-xoxoxox-xoxoxo', hat, 0, 40, .22, pan=.2)
    for b in range(40):
        c = chord(K - 12, S, prog[b % 8], 3); s = [c[0], c[1], c[2], c[0] + 12, c[2], c[1]]; mx.play(pluck, [[b * 4 + i * .25, .25, s[(i + b) % 6] + (12 if i % 8 > 5 else 0)] for i in range(16)], .1 if b < 8 else .085, .35 if b % 2 else -.35, .15, .3)
    comp(mx, supersaw, [chord(K - 12, S, d, 3) for d in prog] * 4, 'x.......', .075, start=8, pump=True)
    m = "5 . . . 7 . 5 . | 4 . 3 . 1 . . . | 3 . . . 5 . 6 . | 5 . . . 3 . . . | 5 . . . 1' . 7 . | 5 . 3 . 5 . . . | 4 . . . 2 . 7, . | 2 . . . . . - -"
    mx.play(lead, melody(m, K, S, start=32), .17, 0, .3, .35, kind='saw'); mx.play(lead, melody(m, K + 12, S, start=96), .15, 0, .3, .35, kind='saw'); mx.play(lead, melody(m, K, S, start=128), .15, 0, .3, .35, kind='saw'); mx.put(crash(.6), 16); mx.put(crash(.6), 96); mx.put(riser(mx.sec(8), .6), 8); return mx.render(rev_time=1.6)

def winter():
    mx = Mix(120, 28); K = 60; S = 'major'; prog = [1, 5, 6, 3, 4, 1, 2, 5]; rt = {1: 36, 5: 35, 6: 33, 3: 40, 4: 41, 2: 38}; seq = (prog * 4)[:28]; bassline(mx, bass, [rt[d] for d in seq], '1-5-8-5- 1-5-1-5-', .3)
    comp(mx, pizz, [chord(K, S, d, 3) for d in seq], '-x-x-x-x', .22, pan=.2, rev=.2); mx.drums('xoxoxoxoxoxoxoxo', sleigh, 0, 28, 1.0, step=.5, pan=.1, rev=.25); mx.drums('x-------x-----o-', kick, 0, 28, .8, kickduck=True); mx.drums('----x-------x---', snare, 0, 28, .35, rev=.2); mx.drums('--x---x---x---x-', hat, 8, 28, .25)
    A = "3 . 5 . 1' . 5 . | 7 . 5 . 2 . . . | 1' . 7 6 5 . 3 . | 5 . . . 3 . . . | 4 . 6 . 1' . 6 . | 5 . 3 . 1 . . . | 2 . 4 . 6 . 4 . | 5 . . . 7 . . ."
    B = "1' 7 1' . 5 . . . | 2' 1' 7 . 5 . . . | 1' 7 6 . 3 . . . | 5 4 3 . 5 . . . | 6 5 6 . 1' . 6 . | 5 . 1' . 3' . . . | 2' . 1' . 6 . 4 . | 5 . 7 . 2' . . ."
    for s, tx in ((0, A), (32, B), (64, A)): mx.play(bell, melody(tx, K + 12, S, start=s), .2, -.1, .3, .15)
    mx.play(bell, melody(' '.join(B.split('|')[:4]).replace('|', ' '), K + 12, S, start=96), .2, -.1, .3, .15); mx.play(whistle, melody(A, K + 12, S, start=64), .09, .2, .3); return mx.render(rev_time=1.8)

def results():
    mx = Mix(110, 16, swing=.1); K = 58; S = 'major'; seq = [1, 5, 6, 4, 1, 5, 4, 5] * 2; rt = {1: 34, 5: 41, 6: 43, 4: 39}
    comp(mx, epiano, [chord(K, S, d, 4) for d in seq], 'x..x..x- --x.-x--', .15, rev=.25); bassline(mx, bass, [rt[d] for d in seq], '1--1--5- 1-1---8-', .36); mx.drums('x-----x-x-------', kick, 0, 16, .85, kickduck=True); mx.drums('----x-------x---', clap, 0, 16, .4, rev=.12); mx.drums('x-o-x-o-x-o-x-o-', hat, 0, 16, .22)
    m = "3 . 5 . 1' . 7 . | 5 . . 4 2 . . . | 3 . 1 . 6 . 5 . | 4 . . . 6 . . . | 5 . 1' . 3' . 2' . | 7 . . 5 2 . . . | 4 . 6 . 1' . 6 . | 5 . . . . . - -"; mx.play(marimba, melody(m, K + 12, S), .32, .1, .25, .2); mx.play(lead, melody(m, K + 12, S, start=32), .13, -.1, .25, .25); mx.play(marimba, melody(m, K + 12, S, start=32), .24, .2, .2); return mx.render()

def podium():
    mx = Mix(124, 28); K = 60; S = 'major'; prog = [1, 5, 6, 4, 1, 4, 5, 5]; rt = {1: 36, 5: 43, 6: 45, 4: 41}; seq = (prog * 4)[:28]
    bassline(mx, bass, [rt[d] - (12 if rt[d] > 40 else 0) for d in seq], '1.111.11 1.111.58', .34, pump=True); comp(mx, supersaw, [chord(K, S, d, 3) for d in seq], 'x...x.x.', .085, pump=True); mx.drums('x---x---x---x---', kick, 0, 28, .95, kickduck=True); mx.drums('----x-------x---', clap, 0, 28, .5, rev=.15); mx.drums('----x-------x---', snare, 0, 28, .4); mx.drums('--x---x---x---x-', hat, 0, 28, .4); mx.put(crash(.7), 0); mx.put(crash(.6), 32); mx.put(crash(.6), 64)
    A = "5 5 5 . 1' . . . | 7 . 6 . 5 . 2 . | 3 3 3 . 6 . . . | 5 . 4 . 6 . 1' . | 5 5 5 . 3' . . . | 2' . 1' . 6 . 4 . | 5 . 6 . 7 . 2' . | 1' . . 7 5 . . ."
    B = "3' . . 2' 1' . 5 . | 2' . . 1' 7 . . . | 1' . . 7 6 . 3 . | 6 . 1' . 4' . . . | 3' . 5' . 3' . 1' . | 4' . 3' . 2' . 1' . | 7 . 2' . 5' . 4' . | 2' . . . 7 . . ."
    for s, tx in ((0, A), (32, B), (64, A)): mx.play(brass, melody(tx, K, S, start=s), .24, -.12, .25); mx.play(brass, melody(tx, K + 12, S, start=s), .1, .15, .25); mx.play(lead, melody(tx, K + 12, S, start=s), .07, .2, .2, .2)
    mx.play(brass, melody("5 5 5 . 1' . . . | 5 5 5 . 3' . . . | 2' . 1' . 7 . 2' . | 1' . . . . . - -", K, S, start=96), .26, 0, .25); return mx.render(rev_time=1.5)

# ---------------------------------------------------------------- Lieder für Taktlos (Audio und Noten gemeinsam)
def chart(name, title, mx, notes, skip=None):
    """Aus der Melodie Pfeile machen: steigt die Melodie, wandert der Pfeil nach rechts, fällt sie, nach links."""
    lane = 1; prev = None; out = []; last = -9
    for b, d, m in sorted(notes):
        t = mx.t(b)
        if t - last < .17: continue
        if prev is not None and m != prev: stepn = (1 if abs(m - prev) <= 4 else 2) * (1 if m > prev else -1); lane = (lane + stepn) % 4
        out.append((round(t, 4), lane)); prev = m; last = t
    CHARTS[name] = (title, mx.bpm, mx.length / SR + 1.0, out)

def intro_clicks(mx):
    for i in range(4): mx.put(rim(1.0 if i else 1.4), 4 + i, 0, .1)

def song1():
    mx = Mix(120, 32); K = 69; S = 'minor'; prog = [1, 6, 3, 7]; rt = {1: 45, 6: 41, 3: 48, 7: 43}; seq = prog * 8; bassline(mx, bass, [rt[d] - 12 for d in seq], '-1-8-1-8 -1-8-1-5', .42, pump=True)
    comp(mx, pluck, [chord(K - 12, S, d, 4) for d in seq], 'x--x--x- --x--x--', .1, step=.25, pan=.2, rev=.2, echo=.25, pump=True); comp(mx, supersaw, [chord(K - 12, S, d, 3) for d in prog] * 4, 'x.......', .07, start=16, pump=True); mx.drums('x---x---x---x---', kick, 0, 32, 1.0, kickduck=True); mx.drums('----x-------x---', clap, 2, 32, .5, rev=.15); mx.drums('--x---x---x---x-', hat, 1, 32, .5); mx.drums('xoxoxoxoxoxoxoxo', shaker, 8, 32, .25, pan=.3); intro_clicks(mx)
    A = "1 . . . 3 . . . | 6, . . . 1 . . . | 5 . . . 3 . . . | 2 . . . 7, . . . | 1 . . . 3 . 5 . | 6 . . . 5 . 3 . | 5 . . . 3 . 2 . | 2 . 1 . 7, . . ."
    B = "1' . 7 . 5 . 3 . | 6 . 5 . 3 . 1 . | 3 . 5 . 7 . 5 . | 4 . 2 . 7, . 2 . | 1' . 7 1' 5 . 3 5 | 6 . 5 6 3 . 1 3 | 5 . 7 . 3' . 2' 7 | 2' . 7 . 5 . 4 2"
    C = "5 5 . 3 5 . 1' . | 6 6 . 5 3 . . . | 5 5 . 3 5 . 7 . | 2' . 7 . 4 . . . | 5 5 . 3 1' . 3' . | 6 6 . 1' 6 . 3 . | 7 . 5 7 3' . 2' . | 1' . 7 . 1' . . ."
    n = melody(A, K, S, start=8) + melody(B, K, S, start=40) + melody(C, K, S, start=72) + melody("1' . 7 1' 5 . 3 5 | 6 . 5 6 3 . 1 3 | 5 . 7 . 3' . 2' 7 | 1' . . . . . . .", K, S, start=104)
    mx.play(lead, n, .23, 0, .2, .2, kind='saw'); mx.play(bell, n, .12, .2, .2); chart('song1', 'Kellerdisco', mx, n); return mx.render(loop=False)

def song2():
    mx = Mix(142, 36); K = 62; S = 'major'; prog = [1, 1, 5, 5, 4, 1, 5, 1]; bs = {1: (38, 33), 5: (33, 40), 4: (43, 38)}; seq = (prog * 5)[:36]
    for b, d in enumerate(seq): mx.play(tuba, [[b * 4 + i * 2, .9, bs[d][i]] for i in range(2)], .5, 0, .06); mx.play(bass, [[b * 4 + i * 2, .8, bs[d][i]] for i in range(2)], .2)
    comp(mx, accordion, [chord(K, S, d, 3) for d in seq], '--x---x-', .1, pan=.25, gate=.4); comp(mx, clav, [chord(K, S, d, 3) for d in seq], '--x---x- --x-x-x-', .08, pan=-.3, gate=.4); mx.drums('x-------x-------', kick, 0, 36, .95); mx.drums('----x-------x-oo', snare, 0, 36, .5, rev=.08); mx.drums('--x---x---x---x-', hat, 0, 36, .45); intro_clicks(mx)
    A = "1 . 3 . 5 . 3 . | 1' . . . 5 . . . | 2 . 4 . 7 . 5 . | 2' . . . 7 . . . | 6 . 4 . 6 . 1' . | 5 . 3 . 1 . . . | 2 . 4 . 7, . 2 . | 1 . . . . . . ."
    B = "5 . 5 3 5 . 1' . | 5 . 5 3 5 . . . | 7 . 7 5 7 . 2' . | 7 . 7 5 4 . . . | 6 . 6 4 6 . 1' . | 3' . 1' . 5 . 3 . | 2 . 4 . 5 . 7 . | 1' . . . 1' . . ."
    n = melody(A, K + 12, S, start=8) + melody(B, K + 12, S, start=40) + melody(A, K + 12, S, start=72) + melody(B, K + 12, S, start=104) + melody("1' . 5 . 3 . 5 . | 1' . . . . . . .", K + 12, S, start=136)
    mx.play(accordion, n, .24, -.05, .12); mx.play(lead, [[b, d, m] for b, d, m in n if b >= 72], .13, .25, .15, .15); chart('song2', 'Pixelpolka', mx, n); return mx.render(loop=False, rev_time=.8)

def song3():
    mx = Mix(104, 28, swing=.08); K = 64; S = 'dorian'; prog = [1, 4, 1, 4, 3, 4, 1, 1]; rt = {1: 40, 4: 45, 3: 43}; seq = (prog * 4)[:28]; bassline(mx, bass, [rt[d] - 12 for d in seq], '1--1-81-7-1-458-', .5, step=.25)
    comp(mx, clav, [chord(K - 12, S, d, 4) for d in seq], '--x--x-x -x--x-x-', .12, step=.25, pan=.25); comp(mx, brass, [chord(K - 12, S, d, 3) for d in seq], '-------- ------xx', .08, step=.5, pan=-.2, rev=.2, gate=.5); mx.drums('x--x--x---x-o---', kick, 0, 28, 1.0, kickduck=True); mx.drums('----x--o-o--x---', snare, 1, 28, .6, rev=.1); mx.drums('xoxoxoxoxoxoxoxo', hat, 1, 28, .28, pan=.2); mx.drums('--x-----x-------', cowbell, 8, 28, .4, pan=-.3); intro_clicks(mx)
    A = "1 . . 3 . . 4 . | 5 . . . - - - - | 7 . . 5 . . 4 . | 3 . . . 1 . . . | 5 . . 7 . . 1' . | 6 . . . 4 . . . | 5 . 4 . 3 . 1 . | 1 . . . . . - -"
    B = "5 . 7 . 1' . 7 5 | 4 . 5 . 6 . . . | 5 . 7 . 1' . 3' . | 2' . 1' . 6 . 4 . | 3 . 5 . 7 . 5 . | 4 . 6 . 1' . 6 . | 5 . 4 5 7 . 5 . | 1' . . . 5 . . ."
    n = melody(A, K, S, start=8) + melody(B, K, S, start=40) + melody(B, K, S, start=72) + melody("5 . 4 5 7 . 5 . | 1' . . . . . . .", K, S, start=104)
    mx.play(brass, n, .26, 0, .2); mx.play(lead, n, .13, .2, .2, .25); chart('song3', 'Lüfterlärm', mx, n); return mx.render(loop=False)

TRACKS = dict(menu=menu, lobby=lobby, vote=vote, action=action, sneaky=sneaky, party=party, neon=neon, winter=winter, results=results, podium=podium, song1=song1, song2=song2, song3=song3)

def write_charts(path):
    import re
    L = ['namespace LanParty.Core', '{', '    /// <summary>Erzeugt von Tools/Audio/music.py – nicht von Hand ändern. Noten und Audiodateien gehören zusammen.</summary>', '    public static class SongBook', '    {', '        public static readonly Song[] All =', '        {']
    for i, (n, (title, bpm, length, notes)) in enumerate(CHARTS.items()):
        t = ', '.join(('%.3f' % a).rstrip('0').rstrip('.') + 'f' for a, _ in notes); l = ', '.join(str(b) for _, b in notes)
        L += ['            new Song', '            {', f'                Name = "{title}", Clip = "{n}", Bpm = {bpm}f, Length = {length:.2f}f,', f'                Times = new[] {{ {t} }},', f'                Lanes = new byte[] {{ {l} }}', '            }' + (',' if i < len(CHARTS) - 1 else '')]
    L += ['        };', '    }', '}', '']; open(path, 'w', encoding='utf-8').write('\n'.join(L))

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); names = sys.argv[2:] or list(TRACKS)
    for n in names:
        y = TRACKS[n](); sf.write(f'{out}/{n}.wav', y.astype(np.float32), SR, subtype='FLOAT'); os.system(f'ffmpeg -y -loglevel error -i {out}/{n}.wav -c:a libvorbis -q:a 4 {out}/{n}.ogg && rm {out}/{n}.wav'); print(n, f'{len(y) / SR:.1f} s', f'{os.path.getsize(f"{out}/{n}.ogg") / 1024:.0f} kB', f'RMS {np.sqrt(np.mean(y ** 2)):.3f}', flush=True)
    if all(f'song{i}' in names for i in (1, 2, 3)): write_charts(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/LanParty/Core/Games/SongBook.cs')); print({k: len(v[3]) for k, v in CHARTS.items()})
