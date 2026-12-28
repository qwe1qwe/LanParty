"""Kleiner Synthesizer für die Musik und Geräusche von LAN PARTY. Alles wird hier berechnet, es gibt keine Samples von außen."""
import numpy as np
from scipy import signal

SR = 44100
rng = np.random.default_rng(1234)
_tables = {}

def hz(m): return 440.0 * 2 ** ((m - 69) / 12.0)

def table(kind, hmax):
    """Bandbegrenzte Wellenform mit hmax Obertönen (kein Aliasing)."""
    hmax = int(max(1, min(512, hmax))); key = (kind, hmax)
    if key in _tables: return _tables[key]
    x = np.arange(4096) / 4096.0 * 2 * np.pi; y = np.zeros(4096)
    for h in range(1, hmax + 1):
        if kind == 'saw': a = 1.0 / h
        elif kind == 'square': a = 1.0 / h if h % 2 else 0
        elif kind == 'pulse25': a = np.sin(np.pi * h * 0.25) / h * 1.4
        elif kind == 'pulse12': a = np.sin(np.pi * h * 0.125) / h * 1.8
        elif kind == 'tri': a = (1.0 if (h // 2) % 2 == 0 else -1.0) / (h * h) if h % 2 else 0
        elif kind == 'organ': a = {1: 1, 2: .7, 3: .5, 4: .35, 6: .25, 8: .2}.get(h, 0)
        elif kind == 'reed': a = {1: .5, 2: 1, 3: .9, 4: .5, 5: .6, 6: .25, 7: .3, 9: .15}.get(h, 0)
        elif kind == 'brass': a = (1.0 / h) * min(1, h / 3.0) * 1.3
        else: a = 1.0 if h == 1 else 0
        if a: y += a * np.sin(h * x)
    y /= np.max(np.abs(y)) + 1e-9; _tables[key] = y; return y

def osc(kind, freq, n, phase=0.0, bright=1.0):
    """freq: Zahl oder Feld (Vibrato, Gleiten). bright 0..1 begrenzt die Obertöne wie ein Tiefpass."""
    f = np.asarray(freq, float) if np.ndim(freq) else np.full(n, float(freq)); ph = (np.cumsum(f) / SR + phase) % 1.0
    t = table(kind, SR * 0.45 / max(20.0, float(np.max(f))) * bright); i = ph * 4096; k = i.astype(int); fr = i - k
    return t[k % 4096] * (1 - fr) + t[(k + 1) % 4096] * fr

def adsr(n, a=0.005, d=0.1, s=0.6, r=0.08):
    a, d, r = int(a * SR), int(d * SR), int(r * SR); e = np.full(n, s, float); a = min(a, n)
    if a: e[:a] = np.linspace(0, 1, a, endpoint=False)
    m = min(d, n - a)
    if m > 0: e[a:a + m] = s + (1 - s) * np.exp(-np.linspace(0, 5, m))
    r = min(r, n)
    if r: e[-r:] *= np.linspace(1, 0, r)
    return e

def decay(n, t, power=1.0): return np.exp(-np.arange(n) / SR / t) ** power
def noise(n): return rng.uniform(-1, 1, n)
def filt(x, kind, f, order=2):
    b = signal.butter(order, np.clip(np.asarray(f) / (SR / 2), 1e-4, 0.99), kind, output='sos'); return signal.sosfilt(b, x)
def glide(f0, f1, n, t): return f1 + (f0 - f1) * np.exp(-np.arange(n) / SR / t)

# ---- Instrumente: (Tonhöhe, Länge in Sekunden, Lautstärke) -> Mono-Signal ----
def pluck(m, d, v, kind='saw', dark=0.12, t=0.18):
    n = int((d + 0.25) * SR); f = hz(m); e = decay(n, t); y = osc(kind, f, n) * e + osc(kind, f * 1.004, n, 0.3, dark) * (1 - e) * decay(n, t * 3.2); y[-400:] *= np.linspace(1, 0, 400); return y * v * adsr(n, .002, .05, 1, .2)
def bass(m, d, v, kind='saw'):
    n = int(d * SR) + 1200; f = hz(m); e = decay(n, 0.09); y = osc(kind, f, n, 0, 0.16) * 0.55 + osc(kind, f, n, 0, 0.6) * e * 0.6 + osc('sine', f, n) * 0.75; return np.tanh(y * 1.3) * v * adsr(n, .003, .12, .75, .03)
def reese(m, d, v):
    n = int(d * SR) + 1500; f = hz(m); y = sum(osc('saw', f * k, n, p, 0.10) for k, p in ((0.993, .1), (1, .4), (1.007, .8))) * .4 + osc('sine', f, n) * .6; return np.tanh(y * 1.4) * v * adsr(n, .006, .2, .85, .04)
def lead(m, d, v, kind='pulse25', vib=5.5, depth=0.006, slide=None):
    n = int(d * SR) + 1500; t = np.arange(n) / SR; f = hz(m) * (1 + depth * np.sin(2 * np.pi * vib * t) * np.clip((t - .12) * 6, 0, 1))
    if slide is not None: f = f * (1 + (hz(slide) / hz(m) - 1) * np.exp(-t / .025))
    y = osc(kind, f, n) * .7 + osc(kind, f * 1.005, n, .37) * .35; return y * v * adsr(n, .006, .16, .62, .035)
def supersaw(m, d, v):
    n = int(d * SR) + 6000; f = hz(m); y = sum(osc('saw', f * k, n, p, .35) for k, p in ((.988, .1), (.994, .55), (1, .3), (1.006, .8), (1.012, .45))) / 3; return y * v * adsr(n, .03, .3, .75, .13)
def epiano(m, d, v):
    n = int((d + .5) * SR); f = hz(m); t = np.arange(n) / SR; mod = np.sin(2 * np.pi * f * 14 * t) * decay(n, .05) * .35 + np.sin(2 * np.pi * f * t) * decay(n, .5) * .9; y = np.sin(2 * np.pi * f * t + mod) * decay(n, .9); return y * v * adsr(n, .003, .1, 1, .25)
def marimba(m, d, v):
    n = int(.7 * SR); f = hz(m); t = np.arange(n) / SR; return (np.sin(2 * np.pi * f * t) * decay(n, .16) + .35 * np.sin(2 * np.pi * f * 3.93 * t) * decay(n, .035) + .1 * np.sin(2 * np.pi * f * 9.2 * t) * decay(n, .012)) * v
def bell(m, d, v):
    n = int(1.6 * SR); f = hz(m); t = np.arange(n) / SR; return sum(a * np.sin(2 * np.pi * f * k * t) * decay(n, z) for k, a, z in ((1, .8, .5), (2.0, .45, .32), (3.01, .25, .2), (4.2, .16, .12), (5.4, .1, .07))) * v * .7
def organ(m, d, v):
    n = int(d * SR) + 800; t = np.arange(n) / SR; return osc('organ', hz(m) * (1 + .003 * np.sin(2 * np.pi * 6.2 * t)), n) * v * adsr(n, .004, .05, .9, .02)
def reed(m, d, v):
    n = int(d * SR) + 900; t = np.arange(n) / SR; return (osc('reed', hz(m) * (1 + .004 * np.sin(2 * np.pi * 5 * t) * np.clip(t * 4 - .5, 0, 1)), n) + .04 * noise(n) * decay(n, .03)) * v * adsr(n, .015, .1, .8, .03)
def accordion(m, d, v):
    n = int(d * SR) + 900; f = hz(m); return (osc('reed', f, n, .1, .5) + osc('reed', f * 1.008, n, .5, .5) + osc('reed', f * .993, n, .8, .5)) / 2.2 * v * adsr(n, .012, .08, .85, .03)
def brass(m, d, v):
    n = int(d * SR) + 1500; t = np.arange(n) / SR; f = hz(m) * (1 - .03 * np.exp(-t / .03)); e = np.clip(t / .05, 0, 1); y = osc('brass', f, n, 0, .2) * (1 - e * .6) + osc('brass', f, n, 0, .75) * e * .6 + osc('brass', f * 1.006, n, .4, .5) * .3; return y * v * adsr(n, .018, .15, .8, .05)
def tuba(m, d, v):
    n = int(d * SR) + 900; f = hz(m); return (osc('brass', f, n, 0, .06) + osc('sine', f, n) * .6) * v * adsr(n, .012, .12, .6, .05)
def pizz(m, d, v):
    n = int(.45 * SR); f = hz(m); return (osc('tri', f, n) * decay(n, .09) + osc('saw', f, n, .2, .3) * decay(n, .03) * .5) * v
def whistle(m, d, v):
    n = int(d * SR) + 1500; t = np.arange(n) / SR; f = hz(m) * (1 + .009 * np.sin(2 * np.pi * 5.8 * t) * np.clip(t * 5 - .4, 0, 1)); return (osc('sine', f, n) + .06 * filt(noise(n), 'bandpass', [hz(m) * .8, hz(m) * 1.3])) * v * adsr(n, .03, .1, .85, .06)
def clav(m, d, v):
    n = int((d + .06) * SR); f = hz(m); return (osc('pulse12', f, n) * decay(n, .11) + osc('square', f, n, 0, .2) * decay(n, .05) * .5) * v * adsr(n, .001, .05, 1, .03)

# ---- Schlagzeug ----
def kick(v=1.0, hard=1.0): n = int(.32 * SR); return np.tanh((np.sin(2 * np.pi * np.cumsum(glide(190 * hard, 47, n, .032)) / SR) * decay(n, .12) + filt(noise(n), 'highpass', 2500) * decay(n, .004) * .5) * 1.6) * v
def snare(v=1.0): n = int(.28 * SR); return (filt(noise(n), 'bandpass', [900, 9000]) * decay(n, .075) * .95 + np.sin(2 * np.pi * np.cumsum(glide(320, 185, n, .02)) / SR) * decay(n, .06) * .7) * v
def clap(v=1.0):
    n = int(.3 * SR); e = np.zeros(n)
    for o in (0, .011, .023): k = int(o * SR); e[k:] += decay(n - k, .006)
    k = int(.03 * SR); e[k:] += decay(n - k, .07) * .8; return filt(noise(n), 'bandpass', [1100, 5200]) * e * v * 1.3
def hat(v=1.0, t=.028): n = int((t * 5 + .01) * SR); return filt(noise(n), 'highpass', 7800, 4) * decay(n, t) * v * .7
def tom(m=45, v=1.0): n = int(.35 * SR); return (np.sin(2 * np.pi * np.cumsum(glide(hz(m) * 1.8, hz(m), n, .04)) / SR) * decay(n, .11) + noise(n) * decay(n, .01) * .15) * v
def crash(v=1.0): n = int(1.6 * SR); return filt(noise(n), 'highpass', 4200) * decay(n, .42) * v * .6
def cowbell(v=1.0): n = int(.25 * SR); return (osc('square', 562, n) + osc('square', 845, n)) * decay(n, .055) * v * .35
def shaker(v=1.0): n = int(.09 * SR); return filt(noise(n), 'bandpass', [5000, 12000]) * np.sin(np.linspace(0, np.pi, n)) * v * .5
def snap(v=1.0): n = int(.15 * SR); return filt(noise(n), 'bandpass', [1800, 4200]) * decay(n, .018) * v * 1.6
def rim(v=1.0): n = int(.08 * SR); return (np.sin(2 * np.pi * 1700 * np.arange(n) / SR) + np.sin(2 * np.pi * 820 * np.arange(n) / SR)) * decay(n, .012) * v * .5
def sleigh(v=1.0): n = int(.16 * SR); t = np.arange(n) / SR; return sum(np.sin(2 * np.pi * f * t + p) for f, p in ((4120, 0), (5230, 1), (6410, 2), (7890, 3))) * decay(n, .045) * v * .12
def riser(d, v=1.0): n = int(d * SR); t = np.linspace(0, 1, n); return (filt(noise(n), 'highpass', 1500) * t ** 2 * .35 + osc('saw', 200 * 2 ** (t * 2.2), n, 0, .25) * t ** 2 * .25) * v

SCALES = dict(major=[0, 2, 4, 5, 7, 9, 11], minor=[0, 2, 3, 5, 7, 8, 10], dorian=[0, 2, 3, 5, 7, 9, 10], mixo=[0, 2, 4, 5, 7, 9, 10], harm=[0, 2, 3, 5, 7, 8, 11])

def degree(tok, key, scale):
    """'5' = fünfte Stufe, ' = Oktave hoch, , = Oktave runter, # / b = Halbton."""
    up = tok.count("'") - tok.count(','); alt = tok.count('#') - tok.count('b'); return key + SCALES[scale][int(tok.strip("',#b")) - 1] + 12 * up + alt

def melody(text, key, scale, step=.5, start=0.0):
    """Notenzeile: Stufen getrennt durch Leerzeichen, '.' hält, '-' pausiert, '|' ist nur Lesehilfe. Ergebnis: [Schlag, Länge, Tonhöhe]"""
    out = []; pos = start; hold = False
    for tok in text.replace('|', ' ').split():
        if tok == '.':
            if hold: out[-1][1] += step
        elif tok == '-': hold = False
        else: out.append([pos, step, degree(tok, key, scale)]); hold = True
        pos += step
    return out

class Mix:
    def __init__(self, bpm, bars, beats=4, swing=0.0):
        self.bpm, self.bars, self.beats, self.swing = bpm, bars, beats, swing; self.length = int(round(bars * beats * 60.0 / bpm * SR)); self.tail = SR * 4; n = self.length + self.tail
        self.dry = np.zeros((n, 2)); self.wet = np.zeros((n, 2)); self.echo = np.zeros((n, 2)); self.duck = np.ones(n); self.pumped = np.zeros((n, 2))
    def t(self, beat):
        if self.swing: b = np.floor(beat * 2) / 2; f = beat - b; k = int(round(b * 2)) % 2; beat = b + f * (1 - self.swing if k else 1 + self.swing) + (self.swing * .5 if k else 0)
        return beat * 60.0 / self.bpm
    def sec(self, beats): return beats * 60.0 / self.bpm
    def put(self, y, beat, pan=0.0, rev=0.0, echo=0.0, pump=False):
        i = int(self.t(beat) * SR); n = min(len(y), len(self.dry) - i)
        if n <= 0: return
        st = np.stack([y[:n] * np.sqrt(.5 * (1 - pan)), y[:n] * np.sqrt(.5 * (1 + pan))], 1); (self.pumped if pump else self.dry)[i:i + n] += st
        if rev: self.wet[i:i + n] += st * rev
        if echo: self.echo[i:i + n] += st * echo
    def play(self, inst, notes, v=.3, pan=0.0, rev=.15, echo=0.0, pump=False, gate=.92, at=0.0, **kw):
        for b, d, m in notes: self.put(inst(m, self.sec(d) * gate, v, **kw), b + at, pan, rev, echo, pump)
    def drums(self, pattern, fn, bar0, bar1, v=.8, pan=0.0, rev=.04, step=.25, kickduck=False):
        """Muster aus x (laut), o (leise), - (Pause); wird Takt für Takt wiederholt."""
        pat = pattern.replace(' ', ''); per = int(round(self.beats / step)); cnt = 0
        for bar in range(bar0, bar1):
            for i in range(per):
                c = pat[(cnt + i) % len(pat)]
                if c in 'xo':
                    b = bar * self.beats + i * step; self.put(fn(v if c == 'x' else v * .45), b, pan, rev)
                    if kickduck: k = int(self.t(b) * SR); m = min(int(.24 * SR), len(self.duck) - k); self.duck[k:k + m] = np.minimum(self.duck[k:k + m], 1 - .62 * np.exp(-np.linspace(0, 5, m)))
            cnt += per
    def render(self, loop=True, rev_time=1.3, echo_beats=.75, gain=1.0):
        n = len(self.dry); m = int(rev_time * 1.6 * SR); ir = np.stack([filt(noise(m), 'lowpass', 6500) for _ in range(2)], 1) * np.exp(-np.arange(m) / SR / (rev_time * .3))[:, None]; ir[:int(.012 * SR)] = 0; ir /= np.sqrt(np.sum(ir ** 2, 0)) + 1e-9
        src = self.wet + self.pumped * .12; wet = np.stack([signal.fftconvolve(src[:, c], ir[:, c])[:n] for c in range(2)], 1) * .55
        D = int(self.sec(echo_beats) * SR); e = self.echo.copy(); out = np.zeros_like(e)
        for k in range(1, 5):
            if D * k < n: s = np.zeros_like(e); s[D * k:] = e[:n - D * k]; out += (s[:, ::-1] if k % 2 else s) * .5 ** k
        y = self.dry + (self.pumped + wet * .5) * self.duck[:, None] + wet * .5 + out
        if loop: y[:self.tail] += y[self.length:self.length + self.tail]; y = y[:self.length]
        else:
            y = y[:self.length + SR * 2]; f = int(1.8 * SR); y[-f:] *= np.linspace(1, 0, f)[:, None] ** 1.5
        y = np.stack([filt(y[:, c], 'highpass', 28) for c in range(2)], 1); y *= 1.0 / (np.percentile(np.abs(y), 99.7) + 1e-9); y = np.tanh(y * .95 * gain) * .86; return y
