"""Alle Geräusche. Aufruf: python sfx.py <Ausgabeordner>"""
import sys, os
import numpy as np, soundfile as sf
from synth import *

def N(sec): return int(sec * SR)
def sweep(f0, f1, sec, kind='sine', t=None): n = N(sec); return osc(kind, glide(f0, f1, n, t or sec / 4), n)
def lin(f0, f1, sec, kind='sine'): n = N(sec); return osc(kind, np.linspace(f0, f1, n), n)
def env(x, a=.003, t=.1): n = len(x); return x * np.clip(np.arange(n) / SR / a, 0, 1) * decay(n, t)
def add(*parts):
    """(Signal, Startzeit) übereinanderlegen"""
    n = max(len(p) + N(o) for p, o in parts); y = np.zeros(n)
    for p, o in parts: y[N(o):N(o) + len(p)] += p
    return y
def room(y, t=.35, mix=.25):
    m = N(t); ir = filt(noise(m), 'lowpass', 5000) * decay(m, t / 4); ir /= np.sqrt(np.sum(ir ** 2)); w = signal.fftconvolve(np.concatenate([y, np.zeros(m)]), ir)[:len(y) + m]; return np.concatenate([y, np.zeros(m)]) * (1 - mix * .3) + w * mix
def bubble(f0, f1, sec, v=1): n = N(sec); return osc('sine', np.linspace(f0, f1, n), n) * np.sin(np.linspace(0, np.pi, n)) * v
def arp(notes, step, inst=bell, v=.5, d=.3): return add(*[(inst(m, d, v), i * step) for i, m in enumerate(notes)])
def formant(f, vowels, sec, v=1):
    """Comic-Stimme: Sägezahn durch zwei Resonanzen, die zwischen Vokalen wandern."""
    n = N(sec); src = osc('saw', f, n) + .05 * noise(n); F = dict(a=(800, 1200), e=(450, 1900), i=(300, 2300), o=(480, 850), u=(330, 700), m=(250, 900)); out = np.zeros(n); k = len(vowels); seg = np.linspace(0, k - 1e-6, n)
    for i, vw in enumerate(vowels):
        w = np.clip(1 - np.abs(seg - i - .5), 0, 1) if k > 1 else np.ones(n); f1, f2 = F[vw]; y = filt(src, 'bandpass', [f1 * .8, f1 * 1.25], 2) + .7 * filt(src, 'bandpass', [f2 * .85, f2 * 1.18], 2); out += y * w
    return out * v

S = {}
def reg(name, y, peak=.8): y = np.asarray(y, float); y = y * (peak / (np.max(np.abs(y)) + 1e-9)); f = min(200, len(y) // 4); y[-f:] *= np.linspace(1, 0, f); S[name] = y

# Oberfläche
reg('ui_hover', env(sweep(900, 1250, .05, 'tri'), .002, .02), .22); reg('ui_click', add((env(sweep(700, 1500, .09, 'square'), .001, .025) * .5, 0), (env(noise(N(.02)), .001, .004), 0)), .45); reg('ui_back', env(sweep(900, 420, .12, 'square'), .002, .04), .4)
reg('ui_confirm', arp([76, 81, 88], .055, pluck, .5, .12), .55); reg('ui_error', add((env(lin(200, 190, .13, 'square'), .002, .08), 0), (env(lin(150, 140, .2, 'square'), .002, .1), .12)), .45); reg('ui_type', env(filt(noise(N(.03)), 'bandpass', [1500, 5000]), .001, .006), .3)
reg('toast', arp([84, 91], .07, marimba, .6), .4); reg('join', arp([67, 72, 76, 79], .06, marimba, .6), .5); reg('leave', arp([79, 74, 67], .08, marimba, .6), .45); reg('emote', bubble(300, 1100, .11), .5); reg('ready', add((env(sweep(500, 1000, .08, 'tri'), .002, .05), 0), (bell(88, .2, .4), .05)), .5)
# Ablauf
reg('tick', env(sweep(1900, 1500, .05, 'tri'), .001, .012), .5); reg('count', add((bell(72, .3, .7), 0), (env(sweep(520, 520, .25, 'square'), .002, .06) * .3, 0)), .7); reg('go', room(add((bell(84, .5, .7), 0), (bell(88, .5, .5), 0), (bell(91, .5, .5), 0), (lead(72, .35, .4, 'square'), 0), (crash(.35), 0))), .8)
reg('whistle', room(np.sin(2 * np.pi * np.cumsum(2350 + 130 * np.sign(np.sin(2 * np.pi * 34 * np.arange(N(.75)) / SR))) / SR) * adsr(N(.75), .01, .1, .9, .08) + .15 * filt(noise(N(.75)), 'bandpass', [2000, 4000])), .6)
reg('spin', env(sweep(1200, 900, .035, 'tri'), .001, .01), .4); reg('chosen', room(arp([60, 64, 67, 72, 76, 79, 84], .05, pluck, .5, .25)), .7); reg('card', add((env(filt(noise(N(.16)), 'bandpass', [600, 3500]), .03, .05), 0)), .35)
reg('fanfare', room(add(*[(brass(m, d, .5), t) for m, d, t in ((67, .12, 0), (67, .12, .14), (67, .12, .28), (72, .5, .42), (76, .5, .42), (79, .9, .62), (72, .9, .62), (64, .9, .62))], (crash(.4), .62)), .6, .3), .85); reg('lose', room(add(*[(brass(m, d, .5), t) for m, d, t in ((66, .22, 0), (65, .22, .26), (64, .22, .52), (63, .8, .78))])), .7)
reg('points', env(sweep(700, 1100, .06, 'tri'), .001, .02), .4); reg('bonus', arp([79, 83, 86, 91], .05, bell, .5), .6); reg('drumroll', np.concatenate([snare(.25 + .5 * i / 44)[:N(.045)] * np.linspace(1, .4, N(.045)) for i in range(44)]), .6)
def crowd(sec, cheer=True):
    n = N(sec); y = filt(noise(n), 'bandpass', [400, 3200]) * .5; r = np.random.default_rng(3)
    for _ in range(int(sec * 60)): i = r.integers(0, n - 3000); y[i:i + 900] += filt(r.uniform(-1, 1, 900), 'bandpass', [900, 4500]) * decay(900, .006) * 1.4 * r.uniform(.4, 1)
    if cheer:
        for _ in range(9): f = r.uniform(280, 620); d = r.uniform(.5, 1.0); v = formant(np.concatenate([np.linspace(f, f * 1.5, N(d / 2)), np.linspace(f * 1.5, f * 1.1, N(d) - N(d / 2))]), 'ei', d, .5); i = r.integers(0, max(1, n - len(v))); y[i:i + len(v)] += v * .6
    return y * np.clip(np.arange(n) / SR / .15, 0, 1) * np.clip((n - np.arange(n)) / SR / .7, 0, 1)
reg('cheer', crowd(2.6), .7); reg('applause', crowd(2.4, False), .55)
# Figuren
reg('jump', env(sweep(260, 620, .16, 'tri'), .004, .09), .5); reg('land', add((env(sweep(170, 70, .1), .001, .04), 0), (env(filt(noise(N(.06)), 'lowpass', 1500), .001, .02) * .5, 0)), .4); reg('dash', env(filt(noise(N(.24)), 'bandpass', [500, 3200]), .02, .07), .5); reg('step', env(filt(noise(N(.05)), 'bandpass', [300, 1400]), .002, .012), .3)
reg('bump', add((env(sweep(420, 110, .16), .001, .06), 0), (env(noise(N(.05)), .001, .012) * .5, 0), (env(sweep(700, 300, .1, 'square'), .001, .03) * .25, 0)), .75); reg('boing', osc('tri', 240 + 190 * np.sin(2 * np.pi * 13 * np.arange(N(.42)) / SR) * decay(N(.42), .16) + np.linspace(0, 180, N(.42)), N(.42)) * decay(N(.42), .15), .65)
reg('out', room(add((formant(np.linspace(620, 190, N(.55)), 'aou', .55, 1), 0), (env(sweep(500, 90, .5, 'tri'), .01, .2) * .5, 0))), .7); reg('hurt', formant(np.linspace(520, 330, N(.2)), 'au', .2), .6); reg('yay', formant(np.concatenate([np.linspace(380, 640, N(.18)), np.linspace(640, 560, N(.22))]), 'ei', N(.18) / SR + N(.22) / SR), .6); reg('respawn', arp([72, 79, 84], .05, bell, .5), .5); reg('heart', add((bell(76, .2, .5), 0), (env(sweep(700, 250, .25, 'tri'), .002, .1), .05)), .6)
# Spielspezifisch
reg('crack', add(*[(env(filt(noise(N(.03)), 'highpass', 1800), .001, .006) * a, o) for a, o in ((1, 0), (.6, .03), (.8, .055))]), .4); reg('crumble', add(*[(env(filt(noise(N(.05)), 'bandpass', [500, 4200]), .001, .013) * rng.uniform(.4, 1), rng.uniform(0, .22)) for _ in range(14)]), .5); reg('splash', add((env(filt(noise(N(.7)), 'bandpass', [400, 5200]), .006, .16), 0), (bubble(300, 900, .1, .5), .12), (bubble(250, 700, .13, .5), .22), (env(sweep(200, 60, .2), .002, .07) * .7, 0)), .75); reg('wave', env(filt(noise(N(1.9)), 'lowpass', 1500), .5, .5) + env(filt(noise(N(1.9)), 'bandpass', [1500, 5000]), .7, .35) * .4, .8); reg('sink', add(*[(bubble(500 - i * 40, 900 - i * 50, .09, 1), i * .07) for i in range(8)]), .6)
reg('zap', env(lin(1800, 120, .35, 'saw'), .001, .1) + env(filt(noise(N(.35)), 'highpass', 2500), .001, .06) * .6, .6); reg('pickup', arp([84, 88, 91], .04, pluck, .5, .1), .5); reg('powerbad', arp([70, 66, 61], .06, lead, .4, .1), .5); reg('erase', env(filt(noise(N(.5)), 'bandpass', [800, 6000]) * (1 + np.sin(2 * np.pi * 18 * np.arange(N(.5)) / SR)), .05, .2), .5)
t = np.arange(N(1.0)) / SR; eng = sum(np.sin(2 * np.pi * 60 * k * t + k) / k ** .8 for k in (1, 2, 3, 4, 5, 6, 8)) * (1 + .35 * np.sin(2 * np.pi * 30 * t)); S['engine_loop'] = eng / np.max(np.abs(eng)) * .5
dn = filt(noise(N(1.2)), 'bandpass', [1400, 3600]); dn = dn[:N(1.0)] * 1.0; dn[:N(.2)] = dn[:N(.2)] * np.linspace(0, 1, N(.2)) + filt(noise(N(1.2)), 'bandpass', [1400, 3600])[N(1.0):N(1.2)] * np.linspace(1, 0, N(.2)); S['drift_loop'] = dn / np.max(np.abs(dn)) * .4
reg('boost', env(filt(noise(N(.7)), 'bandpass', [300, 4000]), .02, .2) + env(lin(180, 700, .7, 'saw'), .02, .22) * .5, .65); reg('horn', add((lead(65, .16, .5, 'square'), 0), (lead(69, .16, .5, 'square'), 0), (lead(65, .3, .5, 'square'), .2), (lead(69, .3, .5, 'square'), .2)), .65); reg('spinout', osc('tri', 700 + 350 * np.sin(2 * np.pi * 7 * np.arange(N(.7)) / SR), N(.7)) * np.linspace(1, .1, N(.7)), .5); reg('lap', arp([72, 79], .09, bell, .6), .55)
for i, f in enumerate((330, 290, 370)): n = N(.62); reg(f'baa{i + 1}', formant(f * (1 + .05 * np.sign(np.sin(2 * np.pi * 9.5 * np.arange(n) / SR)) + .02 * np.sin(2 * np.pi * 19 * np.arange(n) / SR)), 'eae', .62) * adsr(n, .05, .1, .9, .15), .5)
reg('munch', add(*[(env(filt(noise(N(.06)), 'bandpass', [700, 3000]), .004, .016), i * .13) for i in range(3)]), .35); reg('splat', add((env(filt(noise(N(.2)), 'lowpass', 2300), .001, .045), 0), (env(sweep(380, 90, .16), .001, .05), 0), (bubble(400, 200, .08, .4), .06)), .65); reg('throw', env(filt(noise(N(.2)), 'bandpass', [700, 2600]), .04, .05), .45); reg('snowhit', add((env(filt(noise(N(.22)), 'bandpass', [900, 7000]), .001, .05), 0), (env(sweep(260, 110, .1), .001, .04) * .6, 0)), .65); reg('snowform', env(filt(noise(N(.14)), 'bandpass', [2000, 6500]), .03, .04), .3); reg('freeze', room(arp([96, 93, 98, 91, 100, 88], .035, bell, .5)), .6); reg('thaw', add(*[(bubble(500 + i * 90, 900 + i * 120, .07, .7), i * .06) for i in range(5)]), .5)
reg('box', add((env(sweep(190, 95, .12), .001, .05), 0), (env(filt(noise(N(.09)), 'lowpass', 2200), .001, .025) * .7, 0)), .6); reg('perfect', bell(84, .4, .6), .55); reg('topple', add(*[(env(sweep(200 - i * 8, 80, .12), .001, .045), .07 * i) for i in range(6)], (env(filt(noise(N(.5)), 'lowpass', 1800), .01, .15) * .5, 0)), .7); reg('paint', env(filt(noise(N(.045)), 'bandpass', [900, 2800]), .006, .012), .22); reg('reveal', room(arp([72, 76, 79, 84, 88], .07, bell, .4)), .6); reg('found', arp([79, 84, 88, 91], .05, pluck, .5, .15), .6); reg('wrong', add((env(lin(233, 220, .2, 'square'), .002, .1), 0), (env(lin(165, 155, .3, 'square'), .002, .14), .1)), .5)
reg('note', add((env(sweep(1300, 1000, .04, 'tri'), .001, .014), 0), (rim(.4), 0)), .4); reg('notemiss', env(lin(180, 130, .13, 'square'), .002, .05), .3)
reg('sizzle', env(filt(noise(N(.4)), 'highpass', 3500) * (1 + .6 * np.sign(np.sin(2 * np.pi * 27 * np.arange(N(.4)) / SR))), .01, .14), .4); reg('boom', room(add((env(sweep(150, 32, .8), .001, .22), 0), (env(filt(noise(N(.8)), 'lowpass', 1300), .001, .15), 0), (env(noise(N(.08)), .001, .02), 0)), .7, .3), .95); reg('pass', add((env(sweep(500, 900, .1, 'tri'), .001, .05), 0), (env(filt(noise(N(.16)), 'highpass', 3000), .001, .05) * .5, .02)), .55)
reg('putt', add((env(sweep(900, 420, .06), .001, .018), 0), (env(noise(N(.012)), .0005, .003), 0)), .6); reg('hole', add((env(sweep(300, 170, .1), .001, .04), 0), (env(sweep(340, 200, .09), .001, .035), .09), (env(sweep(380, 220, .08), .001, .03), .17), (arp([79, 84, 88, 91], .05, bell, .4), .22)), .7); reg('bonk', env(sweep(600, 320, .07, 'tri'), .001, .02), .5)
n = N(2.0); lava = filt(noise(n + N(.3)), 'lowpass', 260); lv = lava[:n].copy(); lv[:N(.3)] = lv[:N(.3)] * np.linspace(0, 1, N(.3)) + lava[n:n + N(.3)] * np.linspace(1, 0, N(.3)); S['lava_loop'] = lv / np.max(np.abs(lv)) * .5
wd = filt(noise(n + N(.3)), 'bandpass', [350, 2200]); w2 = wd[:n].copy(); w2[:N(.3)] = w2[:N(.3)] * np.linspace(0, 1, N(.3)) + wd[n:n + N(.3)] * np.linspace(1, 0, N(.3)); S['wind_loop'] = w2 / np.max(np.abs(w2)) * .5
reg('candy', arp([88, 95], .045, bell, .5), .45); reg('flap', add((env(filt(noise(N(.09)), 'bandpass', [500, 2600]), .015, .022), 0)), .45)
for i, f in enumerate((620, 540)): reg(f'cluck{i + 1}', add((formant(np.linspace(f, f * .7, N(.07)), 'o', N(.07) / SR), 0), (formant(np.linspace(f * .9, f * 1.25, N(.11)), 'a', N(.11) / SR), .1)), .5)
reg('squawk', formant(np.concatenate([np.linspace(700, 980, N(.1)), np.linspace(980, 480, N(.28))]), 'ae', N(.1) / SR + N(.28) / SR), .55); reg('squeak', env(np.concatenate([lin(900, 1500, .09, 'pulse25'), lin(1500, 1000, .12, 'pulse25')]), .004, .12), .6); reg('switch', add((env(noise(N(.012)), .0005, .003), 0), (env(sweep(2600, 1500, .03, 'square'), .0005, .008), .004)), .6); reg('door', osc('saw', 90 + 45 * np.sin(np.linspace(0, 7, N(.7))) + np.linspace(0, 60, N(.7)), N(.7), 0, .2) * np.sin(np.linspace(0, np.pi, N(.7))), .4)
mm = lambda f, v, d: formant(f * (1 + .03 * np.sin(2 * np.pi * 6 * np.arange(N(d)) / SR)), v, d); reg('mama', room(add((mm(310, 'mo', .16), 0), (mm(400, 'ae', .2), .19), (mm(360, 'i', .13), .42), (mm(300, 'ao', .34), .58))), .8); reg('caught', room(add((mm(420, 'ei', .22), 0), (env(sweep(700, 200, .35, 'square'), .002, .12) * .35, .05))), .65)
reg('ring', arp([83, 90], .05, bell, .6), .55); reg('goldring', arp([83, 87, 90, 95], .045, bell, .55), .65); reg('chute', add((env(filt(noise(N(.5)), 'lowpass', 1600), .01, .13), .02), (env(sweep(220, 60, .3), .002, .1), .02), (env(filt(noise(N(.1)), 'highpass', 3000), .001, .02) * .4, 0)), .8); reg('splatground', add((env(sweep(130, 36, .4), .001, .12), 0), (env(filt(noise(N(.4)), 'lowpass', 2600), .001, .08), 0), (S['boing'] * .3, .14)), .85); reg('goal', room(add((S['whistle'][:N(.5)] * .5, 0), (S['fanfare'][:N(1.0)] * .7, .25))), .8); reg('kick', add((env(sweep(230, 80, .14), .001, .05), 0), (env(noise(N(.03)), .001, .008) * .5, 0)), .7); reg('pizza', room(arp([67, 71, 74, 79, 74, 79, 83], .09, marimba, .5)), .6); reg('pop', env(sweep(380, 1100, .06), .001, .02), .5)

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); total = 0
    for k, y in S.items(): sf.write(f'{out}/{k}.wav', np.clip(y, -1, 1), SR, subtype='PCM_16'); total += os.path.getsize(f'{out}/{k}.wav')
    print(len(S), 'Geräusche,', total // 1024, 'kB'); print(' '.join(S))
