"""
Звукові ефекти «Ліхтарника». На кожен звук кілька варіантів: A м'який, B соковитий, C народний,
F..H — друге коло за побажаннями. Вибрані на слух перелічено в PICKED.

  python3 sounds/synth.py            записати вибрані в Assets/Game/Sounds
  python3 sounds/synth.py all тека   записати всі варіанти, щоб порівняти

Потрібні numpy та scipy. Після заміни файлів: меню «Ліхтарник → Оновити звуки».
Ліхтар, замерзання, розмова й плювок лишилися від першого синтезатора, їх тут немає.
"""
import pathlib
import sys
import numpy as np
from scipy import signal
from scipy.io import wavfile

R = 44100
rng = np.random.default_rng(7)
target = pathlib.Path(__file__).resolve().parent.parent / 'Assets/Game/Sounds'
TAU = 2 * np.pi


# ---------- Основа ----------

def n(sec): return int(sec * R)
def T(sec): return np.arange(n(sec)) / R
def noise(sec): return rng.standard_normal(n(sec)) * 0.35
def midi(m): return 440 * 2 ** ((m - 69) / 12)
def note(name):
    base = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}[name[0]]
    return midi(12 * (int(name[-1]) + 1) + base + (1 if '#' in name else 0))

def env(sec, attack=0.002, power=3.0, hold=0.0):
    """Швидкий початок, полиця, плавний спад до нуля."""
    t = T(sec); a = np.clip(t / max(attack, 1e-5), 0, 1)
    d = np.clip((t - attack - hold) / max(sec - attack - hold, 1e-5), 0, 1)
    return a * (1 - d) ** power

def swell(sec, peak=0.7, power=2.0, tail=2.0):
    """Наростання до peak (частка тривалості), далі спад."""
    x = np.linspace(0, 1, n(sec))
    return np.where(x < peak, (x / peak) ** power, ((1 - x) / (1 - peak)) ** tail)

def mix(*parts):
    """(звук, коли, гучність)"""
    parts = [(p if isinstance(p, tuple) else (p,)) for p in parts]
    parts = [(p[0], p[1] if len(p) > 1 else 0.0, p[2] if len(p) > 2 else 1.0) for p in parts]
    out = np.zeros(max(n(at) + len(x) for x, at, _ in parts))
    for x, at, g in parts: out[n(at):n(at) + len(x)] += x * g
    return out

def filt(x, kind, hz, order=2):
    return signal.sosfilt(signal.butter(order, np.clip(hz, 20, R * 0.48), kind, fs=R, output='sos'), x)
def lp(x, hz, order=2): return filt(x, 'low', hz, order)
def hp(x, hz, order=2): return filt(x, 'high', hz, order)
def bp(x, lo, hi, order=2): return signal.sosfilt(signal.butter(order, [lo, min(hi, R * 0.48)], 'band', fs=R, output='sos'), x)

def sweep(x, start, end, q=1.2, curve=1.0, kind='band', path=None):
    """Смуговий фільтр, що їде від start до end; path — власна крива частот."""
    block = 48; out = np.zeros_like(x); zi = np.zeros(2); L = len(x)
    for i in range(0, L, block):
        hz = path[i] if path is not None else start * (end / start) ** ((i / L) ** curve)
        w = TAU * min(hz, R * 0.45) / R; a = np.sin(w) / (2 * q); c = np.cos(w)
        b = ([a, 0, -a] if kind == 'band' else [(1 - c) / 2, 1 - c, (1 - c) / 2] if kind == 'low' else [(1 + c) / 2, -(1 + c), (1 + c) / 2])
        out[i:i + block], zi = signal.lfilter(np.array(b) / (1 + a), [1, -2 * c / (1 + a), (1 - a) / (1 + a)], x[i:i + block], zi=zi)
    return out

def glide(sec, start, end, curve=1.0, harmonics=(1.0,), vibrato=0.0, rate=6.0):
    t = T(sec); x = (t / sec) ** curve
    hz = start * (end / start) ** x * (1 + vibrato * np.sin(TAU * rate * t))
    ph = np.cumsum(hz) / R * TAU
    return sum(g * np.sin(ph * (k + 1)) for k, g in enumerate(harmonics))

def modal(sec, hz, ratios, gains, decays, detune=0.0):
    """Сума згасних обертонів: дерево, метал, скло, дзвони."""
    t = T(sec); out = np.zeros_like(t)
    for r, g, d in zip(ratios, gains, decays):
        f = hz * r
        if f > R * 0.45: continue
        out += g * np.sin(TAU * f * t + rng.uniform(0, 0.4)) * np.exp(-t / d)
        if detune: out += g * 0.8 * np.sin(TAU * f * (1 + detune) * t) * np.exp(-t / d)
    fade = min(len(out), n(0.02)); out[-fade:] *= np.linspace(1, 0, fade)
    return out * np.clip(t / 0.0006, 0, 1)

def tick(sec=0.012, lo=1500, hi=9000): return bp(noise(sec), lo, hi) * env(sec, 0.0003, 4)

def drive(x, k): return np.tanh(x * k) / np.tanh(k)

_ir = {}
def room(x, size=0.5, wet=0.2, bright=5000, pre=0.008):
    """Простір: шумовий хвіст, що темнішає, і кілька перших відбитків."""
    key = (size, bright)
    if key not in _ir:
        r = np.random.default_rng(int(size * 1000)); t = T(size)
        tail = r.standard_normal(len(t)) * np.exp(-6.2 * t / size)
        tail = lp(tail, bright) * 0.6 + lp(tail, bright * 0.35) * 0.7
        for k in range(7): tail[int(r.uniform(0.004, 0.05) * R)] += r.choice([-1, 1]) * 3.0 * 0.8 ** k
        _ir[key] = tail / np.sqrt(np.sum(tail ** 2))
    y = signal.fftconvolve(np.concatenate([x, np.zeros(n(size))]), _ir[key])[:len(x) + n(size)]
    y = np.concatenate([np.zeros(n(pre)), y])[:len(x) + n(size)]
    return np.concatenate([x, np.zeros(n(size))]) + y * wet

# ---------- Матеріали ----------

def pluck(hz, sec, bright=0.5, damp=0.996, body=True, position=0.17):
    """Струна Карплуса — Стронга з корпусом: бандура чи кобза."""
    N = R / hz; k = int(N - 0.5); frac = N - 0.5 - k
    exc = np.zeros(n(sec)); burst = rng.uniform(-1, 1, k); burst = lp(burst, 1800 + 9000 * bright, 1)
    exc[:k] = burst; d = max(1, int(k * position)); exc[d:] -= 0.75 * exc[:-d].copy() if d < len(exc) else 0
    g = damp ** (1 + 220 / hz * 0.2); a = np.zeros(k + 3); a[0] = 1
    s = 0.5
    a[k] -= g * s * (1 - frac); a[k + 1] -= g * (s * frac + (1 - s) * (1 - frac)); a[k + 2] -= g * (1 - s) * frac
    y = signal.lfilter([1], a, exc)
    if body: y = y + 0.5 * bp(y, 180, 420) + 0.35 * bp(y, 700, 1300)
    fade = min(len(y), n(0.05)); y[-fade:] *= np.linspace(1, 0, fade)
    return y / (np.max(np.abs(y)) + 1e-9)

def tsymbal(hz, sec, hard=0.6):
    """Цимбали: удар паличкою по хору злегка розстроєних струн."""
    k = np.arange(1, 13); ratios = k * np.sqrt(1 + 0.00035 * k * k); gains = 1 / k ** (1.5 - 0.7 * hard) * np.abs(np.sin(np.pi * k * 0.13)) * 2
    d = sec * 0.42 / k ** 0.75
    y = modal(sec, hz, ratios, gains, d, detune=0.0016)
    return y / np.max(np.abs(y)) + np.pad(tick(0.02, 900, 5000) * 0.5, (0, n(sec) - n(0.02)))

def wood(hz, sec=0.12, hard=1.0):
    return modal(sec, hz, [1, 2.57, 4.95, 7.6], [1, 0.45 * hard, 0.25 * hard, 0.12 * hard], [0.032, 0.018, 0.010, 0.006]) + np.pad(tick(0.006, 1200, 7000) * 0.6 * hard, (0, n(sec) - n(0.006)))

def bell(hz, sec, bright=1.0):
    r = [0.5, 1, 1.19, 1.5, 2, 2.52, 2.67, 3.01, 4.17, 5.43, 6.8, 8.2]
    g = np.array([0.7, 1, 0.75, 0.35, 0.9, 0.35, 0.3, 0.45, 0.35, 0.22, 0.14, 0.08]) * np.array([1] * 5 + [bright] * 7)
    d = sec * np.array([0.45, 0.33, 0.27, 0.2, 0.2, 0.13, 0.12, 0.1, 0.07, 0.05, 0.035, 0.025])
    y = modal(sec, hz, r, g, d, detune=0.0012)
    return y / np.max(np.abs(y)) + np.pad(tick(0.02, 1500, 8000) * 0.35 * bright, (0, n(sec) - n(0.02)))

def glass(hz, sec, k=1.0):
    y = modal(sec, hz, [1, 2.32, 4.25, 6.63], [1, 0.5 * k, 0.28 * k, 0.14 * k], np.array([0.4, 0.22, 0.12, 0.07]) * sec)
    return y / np.max(np.abs(y))

def coin(hz, sec=0.35):
    y = modal(sec, hz, [1, 1.41, 1.73, 2.21, 2.9], [1, 0.8, 0.6, 0.5, 0.3], np.array([0.09, 0.07, 0.06, 0.04, 0.03]) * sec / 0.35 * 1.4)
    return y / np.max(np.abs(y)) + np.pad(tick(0.005, 4000, 14000) * 0.8, (0, n(sec) - n(0.005)))

def drum(hz, sec=0.5, slap=0.4, drop=1.9):
    t = T(sec); f = hz * (1 + (drop - 1) * np.exp(-t / 0.028)); y = np.sin(np.cumsum(f) / R * TAU) * np.exp(-t / (sec * 0.26))
    y += 0.35 * modal(sec, hz, [1.59, 2.14, 2.65], [1, 0.7, 0.4], [sec * 0.12, sec * 0.08, sec * 0.05])
    return y + np.pad(bp(noise(0.05), 300, 3500) * env(0.05, 0.0005, 5) * slap * 2, (0, n(sec) - n(0.05)))

def fire(sec, lo=200, hi=2600, crackle=1.0):
    """Полум'я: гул, що тремтить, і тріск."""
    flutter = 0.6 + 0.4 * lp(rng.standard_normal(n(sec)), 14) * 12
    y = bp(noise(sec), lo, hi) * np.clip(flutter, 0.1, 1.8)
    for _ in range(int(sec * 22 * crackle)):
        at = rng.uniform(0, sec - 0.01); c = tick(rng.uniform(0.002, 0.007), 1800, 11000) * rng.uniform(0.3, 1.5); i = n(at); y[i:i + len(c)] += c[:len(y) - i]
    return y

def whoosh(sec, low=300, high=2400, peak=0.45, q=0.9, power=2.0):
    x = np.linspace(0, 1, n(sec)); hz = low * (high / low) ** np.where(x < peak, x / peak, (1 - x) / (1 - peak))
    return sweep(noise(sec), 0, 0, q, path=hz) * swell(sec, peak, power, power)

def bubbles(sec, count, lo=350, hi=1400, late=1.0):
    out = np.zeros(n(sec))
    for _ in range(count):
        d = rng.uniform(0.02, 0.06); f = rng.uniform(lo, hi); b = glide(d, f, f * rng.uniform(1.4, 2.4)) * env(d, 0.003, 2) * rng.uniform(0.3, 1); i = n(rng.uniform(0, 1) ** late * (sec - d)); out[i:i + len(b)] += b
    return out

def voice(sec, pitch, formants, breath=0.12, rough=0.0, curve=None):
    """Голос: голосові зв'язки крізь форманти. pitch — точки висоти, formants — точки (F1, F2, F3)."""
    t = np.linspace(0, 1, n(sec)); hz = np.interp(t, np.linspace(0, 1, len(pitch)), pitch)
    hz = hz * (1 + 0.012 * np.sin(TAU * 5.3 * t * sec) + rough * lp(rng.standard_normal(len(t)), 70) * 4)
    ph = np.cumsum(hz) / R; src = 2 * (ph % 1) - 1; src = lp(src - 0.6 * np.roll(src, 1), 4200, 1)
    if rough: src = src * (1 + 0.8 * rough * np.sign(np.sin(ph * np.pi)))
    src = src + breath * rng.standard_normal(len(t)); out = np.zeros(len(t)); F = np.array(formants, float)
    for k, g, q in ((0, 1, 5), (1, 0.6, 8), (2, 0.28, 10)):
        out += g * sweep(src, 0, 0, q, path=np.interp(t, np.linspace(0, 1, len(F)), F[:, k]))
    return out

def choir(notes, sec, bright=1800):
    """М'який хор: кілька розстроєних голосів на звук «а»."""
    t = T(sec); y = np.zeros(len(t))
    for m in notes:
        for d in (-0.006, 0.0, 0.007): y += (2 * ((midi(m) * (1 + d) * t + rng.uniform()) % 1) - 1)
    y = lp(y, bright); return (bp(y, 500, 900) + 0.7 * bp(y, 1000, 1500) + 0.3 * y) / len(notes) / 2

def bow(hz, sec, trem=0.0, rate=11, end=None):
    """Смичок: віолончель чи ліра."""
    t = T(sec); f = hz * ((end or hz) / hz) ** (t / sec) * (1 + 0.004 * np.sin(TAU * 5.5 * t)); ph = np.cumsum(f) / R
    y = (2 * (ph % 1) - 1) + 0.7 * (2 * ((ph * 1.004) % 1) - 1) + 0.12 * rng.standard_normal(len(t))
    y = lp(y, 2600) + 0.8 * bp(y, 250, 500) + 0.5 * bp(y, 900, 1600)
    return y * (1 - trem * (0.5 + 0.5 * np.sin(TAU * rate * t))) * 0.4

def run(f, names, step, sec, **k): return mix(*[(f(note(x), sec, **k), i * step, 0.75 + 0.25 * i / len(names)) for i, x in enumerate(names)])
def rev(x): return x[::-1].copy()
def cut(x, sec, fade=0.03):
    x = x[:n(sec)].copy(); k = min(len(x), n(fade)); x[-k:] *= np.linspace(1, 0, k); return x


# ---------- Звуки ----------

def click():
    a = lp(wood(620, 0.09, 0.5), 3800)
    b = mix((tick(0.006, 2500, 12000), 0, 1), (wood(1150, 0.05, 1), 0.001, 0.8), (tick(0.004, 3000, 9000), 0.032, 0.45))
    c = cut(pluck(note('A4'), 0.14, 0.35, 0.965), 0.13, 0.06)
    return a, b, c

def bolt():
    a = mix((whoosh(0.16, 900, 3200, 0.2), 0, 1.2), (glide(0.13, 1100, 620) * env(0.13, 0.004, 2.5), 0, 0.28))
    b = mix((fire(0.2, 500, 5200, 0.5) * env(0.2, 0.003, 2.6), 0, 1), (glide(0.12, 900, 240, 0.6, (1, 0.3)) * env(0.12, 0.002, 2.5), 0, 0.5))
    c = mix((tsymbal(note('E6'), 0.22, 0.3) * env(0.22, 0.001, 2.5), 0, 0.45), (whoosh(0.15, 1200, 4200, 0.25), 0, 0.9))
    return a, b, c

def slash():
    a = whoosh(0.26, 350, 3000, 0.38, 0.8)
    b = mix((whoosh(0.22, 500, 5200, 0.42, 1.0, 2.6), 0, 1.3), (modal(0.4, 2150, [1, 1.37, 1.93, 2.61, 3.3], [1, 0.8, 0.6, 0.5, 0.3], [0.12, 0.1, 0.08, 0.05, 0.04]) * np.clip(T(0.4) / 0.03, 0, 1), 0.07, 0.09))
    c = mix((whoosh(0.2, 260, 1700, 0.4, 0.8), 0, 1), (whoosh(0.17, 700, 4600, 0.5, 1.4), 0.05, 0.9), (drum(95, 0.16, 0.1), 0.09, 0.22))
    return a, b, c

def crack(sec=0.09):
    y = hp(noise(sec), 700) * env(sec, 0.0004, 5)
    for _ in range(9): c = tick(0.004, 1500, 14000) * rng.uniform(1, 3); i = n(rng.uniform(0, sec * 0.6)); y[i:i + len(c)] += c[:len(y) - i]
    return y

def thunder():
    rumble = lambda s, c: (lp(noise(s), c) + 0.5 * bp(noise(s), c, c * 4)) * env(s, 0.02, 2.4) * (0.7 + 0.5 * np.clip(lp(rng.standard_normal(n(s)), 6) * 16, -1, 1))
    a = mix((crack(0.07), 0, 0.8), (rumble(1.0, 260), 0.02, 3.2), (glide(0.5, 95, 38) * env(0.5, 0.004, 2.5), 0.01, 0.7))
    b = drive(mix((crack(0.12), 0, 1.6), (crack(0.06), 0.075, 1.1), (rumble(1.1, 420), 0.03, 3.4), (glide(0.6, 120, 32) * env(0.6, 0.002, 2.2), 0.005, 1.0)), 1.6)
    c = room(mix((crack(0.05), 0, 0.7), (drum(58, 0.8, 0.9), 0.01, 1.2), (rumble(1.2, 190), 0.05, 3.0)), 1.1, 0.35, 2400)
    return a, b, c

def splash():
    a = mix((bp(noise(0.3), 500, 4200) * env(0.3, 0.006, 3), 0, 0.8), (bubbles(0.42, 9), 0.05, 0.13))
    b = mix((lp(noise(0.5), 1500) * env(0.5, 0.004, 2.6), 0, 1.2), (hp(noise(0.4), 2500) * swell(0.4, 0.15, 1, 2.5), 0.03, 0.45), (glide(0.14, 160, 60) * env(0.14, 0.002, 2), 0, 0.8), (bubbles(0.6, 14, 220, 900), 0.1, 0.13))
    c = mix((glass(2600, 0.16, 1.2), 0, 0.28), (glass(3500, 0.12, 1.2), 0.025, 0.2), (bp(noise(0.34), 700, 5000) * env(0.34, 0.01, 3), 0.03, 0.75), (bubbles(0.45, 8, 500, 1700), 0.1, 0.11))
    return a, b, c

def bellhit():
    a = room(bell(note('E4'), 2.2, 0.7), 1.0, 0.18)
    b = room(mix((bell(note('A3'), 2.6, 1.1), 0, 1), (drum(70, 0.3, 0.6), 0, 0.5)), 1.3, 0.25)
    c = room(mix((bell(note('A5'), 1.5, 1.1), 0, 0.9), (bell(note('E5'), 1.6, 0.8), 0.012, 0.6)), 0.7, 0.2)
    return a, b, c

def axe():
    spin = lambda count, step, lo, hi: [(whoosh(step * 1.6, lo, hi, 0.5, 1.0, 1.6), i * step, 1 - 0.16 * i) for i in range(count)]
    a = mix(*spin(3, 0.09, 350, 1700))
    b = mix(*spin(3, 0.08, 280, 2600), (modal(0.3, 1650, [1, 1.52, 2.24, 2.9], [1, 0.7, 0.5, 0.3], [0.08, 0.06, 0.05, 0.03]), 0.0, 0.07), (drum(110, 0.14, 0.2), 0, 0.3))
    c = mix(*spin(4, 0.062, 450, 1500), (wood(330, 0.1, 0.8), 0, 0.35), (wood(290, 0.1, 0.5), 0.124, 0.2))
    return a, b, c

def hit():
    a = mix((glide(0.09, 300, 120) * env(0.09, 0.001, 2.5), 0, 0.7), (bp(noise(0.06), 350, 1700) * env(0.06, 0.001, 3), 0, 2.2))
    b = drive(mix((glide(0.1, 380, 80, 0.6, (1, 0.4)) * env(0.1, 0.0008, 2.4), 0, 0.8), (bp(noise(0.06), 600, 4800) * env(0.06, 0.0005, 3), 0, 2.6), (tick(0.006, 1800, 9000), 0.012, 1.4)), 1.6)
    c = mix((wood(240, 0.11, 1), 0, 1), (glide(0.07, 150, 80) * env(0.07, 0.001, 2.5), 0, 0.5))
    return a, b, c

def kill():
    a = mix((bp(noise(0.28), 250, 2200) * env(0.28, 0.008, 3), 0, 1), (glide(0.16, 320, 110) * env(0.16, 0.004, 2.4), 0, 0.5))
    b = drive(mix((glide(0.2, 420, 48, 0.6, (1, 0.35)) * env(0.2, 0.001, 2.2), 0, 1), (bp(noise(0.1), 500, 6000) * env(0.1, 0.0006, 3), 0, 1.2), (bubbles(0.16, 5, 200, 600), 0.03, 0.4)), 1.7)
    c = mix((voice(0.34, [330, 260, 120], [(700, 1200, 2500), (400, 900, 2300)], 0.5) * env(0.34, 0.02, 2.2), 0, 0.9), (wood(180, 0.12, 0.6), 0, 0.7), (glass(2900, 0.2), 0.03, 0.08))
    return a, b, c

def spark():
    a = glass(note('E6'), 0.24) * 0.8
    b = mix((glide(0.09, 700, 1500, 0.8) * env(0.09, 0.002, 2), 0, 1), (glass(2700, 0.1), 0.03, 0.18))
    c = tsymbal(note('A6'), 0.28, 0.35) * env(0.28, 0.0005, 1.6)
    return a, b, c

def coins():
    a = mix((coin(4200, 0.16), 0, 0.6), (coin(5300, 0.34), 0.055, 0.8))
    b = mix(*[(coin(rng.uniform(3300, 6400), rng.uniform(0.12, 0.3)), at, g) for at, g in ((0, 0.8), (0.035, 0.6), (0.06, 0.7), (0.105, 0.5), (0.15, 0.4), (0.21, 0.28))], (lp(noise(0.08), 1200) * env(0.08, 0.002, 3), 0, 0.5))
    c = mix((bell(note('E6'), 0.4, 0.5), 0, 0.5), (bell(note('A6'), 0.6, 0.5), 0.07, 0.6))
    return a, b, c

def heal():
    pad = lambda ns, s: choir(ns, s, 1600) * swell(s, 0.3, 1.2, 1.8)
    a = room(mix((pad([69, 72, 76, 81], 1.1), 0, 1.4), (glass(note('E6'), 0.6), 0.12, 0.13), (glass(note('A6'), 0.7), 0.24, 0.12)), 0.8, 0.25)
    b = mix((bubbles(0.3, 6, 300, 900, 0.8), 0, 0.5), (run(glass, ['A5', 'C6', 'E6', 'A6'], 0.06, 0.6), 0.08, 0.45), (pad([57, 64, 69], 0.9), 0.05, 1.0))
    c = room(mix((run(pluck, ['A3', 'E4', 'A4', 'C5', 'E5'], 0.055, 1.1, bright=0.4), 0, 0.8), (tsymbal(note('A5'), 0.9, 0.2), 0.3, 0.2)), 0.6, 0.18)
    return a, b, c

def levelup():
    a = room(mix((run(glass, ['D5', 'F5', 'A5', 'D6', 'F6'], 0.07, 0.9), 0, 0.7), (choir([62, 69, 74, 77], 1.3) * swell(1.3, 0.35, 1.5, 1.6), 0, 1.0)), 0.9, 0.28)
    b = mix((whoosh(0.32, 300, 5000, 0.85, 0.9, 2.2), 0, 0.8), (drum(82, 0.5, 0.6), 0.26, 0.8), (run(tsymbal, ['D5', 'A5', 'D6'], 0.045, 1.1), 0.26, 0.7), (choir([62, 69, 74], 1.0) * env(1.0, 0.01, 2), 0.26, 0.8))
    c = room(mix((run(tsymbal, ['D4', 'F4', 'A4', 'D5', 'F5', 'A5', 'D6'], 0.048, 1.2), 0, 0.75), (pluck(note('D3'), 1.3, 0.5), 0.3, 0.7), (drum(98, 0.35, 0.5), 0.3, 0.5)), 0.7, 0.2)
    return a, b, c

def hurt():
    a = mix((glide(0.2, 260, 85, 1, (1, 0.35)) * env(0.2, 0.002, 2.2), 0, 0.8), (bp(noise(0.12), 300, 1700) * env(0.12, 0.002, 3), 0, 2), (bp(noise(0.22), 500, 1900) * swell(0.22, 0.3, 1, 2), 0.04, 0.3))
    b = drive(mix((glide(0.26, 240, 42, 0.6, (1, 0.3)) * env(0.26, 0.001, 2), 0, 1.1), (bp(noise(0.1), 500, 5500) * env(0.1, 0.0005, 3), 0, 2.8), (wood(420, 0.1, 1.4), 0.008, 1.0)), 1.8)
    c = mix((drum(88, 0.4, 1.0), 0, 1), (bow(note('D3'), 0.36, end=note('A2')) * env(0.36, 0.004, 1.8), 0, 0.6), (wood(310, 0.08), 0, 0.4))
    return a, b, c

def dash():
    a = whoosh(0.28, 400, 2600, 0.3, 0.7)
    b = mix((whoosh(0.32, 160, 1500, 0.35, 0.8), 0, 1.2), (whoosh(0.22, 900, 6500, 0.4, 1.1), 0.02, 0.7), (glide(0.16, 70, 150) * env(0.16, 0.01, 2), 0, 0.4))
    flap = whoosh(0.3, 300, 1500, 0.4, 0.7) * (0.45 + 0.55 * np.abs(np.sin(TAU * 13 * T(0.3))))
    c = mix((flap, 0, 1.3), (whoosh(0.2, 1200, 4500, 0.3), 0, 0.4))
    return a, b, c

def beacon():
    flame = lambda s: fire(s, 180, 2400) * swell(s, 0.18, 1.3, 2.2)
    a = room(mix((flame(0.9), 0, 1), (whoosh(0.4, 150, 1300, 0.35), 0, 0.9), (choir([62, 69, 74, 77], 1.4, 1500) * swell(1.4, 0.35, 1.5, 1.7), 0.1, 1.2)), 0.8, 0.22)
    b = mix((hp(noise(0.16), 2600) * swell(0.16, 0.7, 1.5, 2), 0, 0.7), (flame(0.8), 0.13, 1.2), (glide(0.3, 60, 130) * env(0.3, 0.02, 2), 0.13, 0.5), (bell(note('D5'), 1.4, 0.6), 0.24, 0.35), (bell(note('A5'), 1.2, 0.5), 0.34, 0.25))
    c = room(mix((flame(0.7), 0, 0.8), (run(pluck, ['D3', 'A3', 'D4', 'F4', 'A4'], 0.06, 1.6, bright=0.45), 0.1, 0.85), (tsymbal(note('D5'), 1.2, 0.25), 0.42, 0.25)), 0.8, 0.22)
    return a, b, c

def roar():
    a = voice(1.4, [85, 135, 120, 70], [(420, 900, 2200), (760, 1250, 2500), (640, 1050, 2300), (350, 750, 2100)], 0.09, 0.5) * swell(1.4, 0.22, 1, 1.6); a = lp(a, 2400) + 0.5 * bp(a, 250, 700)
    b = drive(mix((voice(1.6, [58, 88, 76, 42], [(330, 700, 1900), (620, 980, 2200), (300, 650, 1800)], 0.1, 0.9) * swell(1.6, 0.25, 1, 1.5), 0, 1.6), (voice(1.6, [29, 44, 38, 21], [(260, 520, 1500), (420, 760, 1700)], 0.06, 0.6) * swell(1.6, 0.3, 1, 1.5), 0, 0.9), (lp(noise(1.5), 700) * swell(1.5, 0.3, 1.2, 1.6), 0, 0.5)), 2.2)
    horn = lambda s: sum(g * np.sin(np.cumsum(np.interp(T(s), [0, 0.12, s], [92, 110, 107])) / R * TAU * k) for k, g in ((1, 1), (2, 0.8), (3, 0.7), (4, 0.45), (5, 0.3), (6, 0.2), (7, 0.12))) * swell(s, 0.25, 0.8, 1.2)
    c = room(mix((lp(drive(horn(1.5), 1.5), 1500), 0, 0.5), (voice(1.2, [110, 210, 180, 90], [(400, 850, 2200), (700, 1150, 2400), (380, 800, 2100)], 0.08, 0.45) * swell(1.2, 0.3, 1, 1.7), 0.1, 0.9)), 1.2, 0.3, 2600)
    return a, b, c

def telegraph():
    a = glide(0.9, 140, 420, 1.3, (1, 0.4, 0.2)) * swell(0.9, 0.86, 1.6, 1.5) * (0.65 + 0.35 * np.sin(TAU * np.cumsum(np.linspace(6, 20, n(0.9))) / R))
    b = mix(*[(drum(72 + 7 * i, 0.22, 0.5), at, 0.55 + 0.1 * i) for i, at in enumerate((0, 0.27, 0.49, 0.66, 0.78))], (whoosh(0.9, 120, 1500, 0.9, 1.2, 2), 0, 0.6))
    c = mix((bow(note('D3'), 0.92, 0.7, 13, note('A3')) * swell(0.92, 0.88, 1.5, 1.4), 0, 1), (bow(note('G#3'), 0.92, 0.7, 14, note('D#4')) * swell(0.92, 0.88, 2, 1.4), 0, 0.6))
    return a, b, c

def beam():
    a = mix((fire(0.8, 140, 3200, 1.5) * env(0.8, 0.02, 1.7), 0, 1.3), (whoosh(0.5, 200, 1700, 0.2), 0, 0.8), (glide(0.6, 85, 42) * env(0.6, 0.01, 1.8), 0, 0.6))
    b = drive(mix((fire(0.85, 200, 6000, 1.6) * env(0.85, 0.008, 1.8), 0, 1.4), (glide(0.7, 480, 70, 0.6, (1, 0.6, 0.4, 0.3)) * env(0.7, 0.004, 2), 0, 0.5), (glide(0.7, 70, 34) * env(0.7, 0.004, 1.6), 0, 1)), 1.8)
    c = room(mix((lp(fire(1.0, 60, 1300, 1.2), 1500) * swell(1.0, 0.12, 1, 1.7), 0, 2), (voice(0.9, [70, 95, 50], [(400, 800, 2000), (600, 950, 2200), (300, 700, 1900)], 0.8, 0.6) * env(0.9, 0.02, 1.8), 0, 0.6)), 0.8, 0.2, 2500)
    return a, b, c

def win():
    a = room(mix((run(glass, ['A5', 'C6', 'E6', 'A6'], 0.12, 1.4), 0, 0.5), (choir([57, 64, 69, 73, 76], 2.4) * swell(2.4, 0.35, 1.3, 1.7), 0.25, 1.5), (bell(note('A4'), 2.0, 0.5), 0.5, 0.35)), 1.2, 0.3)
    b = room(mix((run(tsymbal, ['A4', 'C#5', 'E5'], 0.13, 1.0), 0, 0.7), (drum(80, 0.6, 0.8), 0.39, 1), (run(tsymbal, ['A4', 'E5', 'A5', 'C#6'], 0.012, 2.2), 0.39, 0.9), (choir([57, 64, 69, 73], 2.0) * env(2.0, 0.02, 1.6), 0.39, 1.2), (bell(note('A5'), 1.8, 0.8), 0.39, 0.3)), 1.1, 0.25)
    c = room(mix(*[(pluck(note(x), 1.2, 0.55), at, 0.7) for x, at in (('A3', 0), ('E4', 0.13), ('A4', 0.26), ('B4', 0.39), ('C#5', 0.52), ('E5', 0.65))], (run(pluck, ['A2', 'E3', 'A3', 'C#4', 'E4', 'A4'], 0.022, 2.2, bright=0.5), 0.82, 1.0), (tsymbal(note('A5'), 1.8, 0.4), 0.88, 0.35), (drum(90, 0.5, 0.6), 0.82, 0.6)), 0.9, 0.22)
    return a, b, c

def lose():
    a = room(mix((choir([57, 60, 64], 1.0) * swell(1.0, 0.3, 1, 1.5), 0, 1), (choir([53, 57, 60], 1.6) * swell(1.6, 0.25, 1, 1.6), 0.75, 1), (glass(note('E5'), 1.0), 0, 0.15), (glass(note('C5'), 1.4), 0.75, 0.15)), 1.3, 0.35, 2600)
    b = room(mix((bell(note('D3'), 2.6, 0.6), 0, 1), (drum(52, 0.9, 0.4), 0, 0.9), (bow(note('A2'), 1.8, end=note('G#2')) * swell(1.8, 0.2, 1, 1.6), 0.1, 0.6)), 1.4, 0.3, 2400)
    c = room(mix(*[(pluck(note(x), 1.5, 0.35), at, 0.8) for x, at in (('A4', 0), ('G#4', 0.24), ('F4', 0.48), ('E4', 0.72), ('A3', 1.05))], (bow(note('A2'), 1.7) * swell(1.7, 0.3, 1.2, 1.7), 0.5, 0.4)), 1.1, 0.26, 3000)
    return a, b, c

def creak(sec, lo=90, hi=210, count=34):
    """Скрип: дерево чіпляється й зривається дедалі частіше."""
    out = np.zeros(n(sec)); t = 0.0
    while t < sec - 0.03:
        x = t / sec; w = modal(0.03, lo * (hi / lo) ** x * rng.uniform(0.96, 1.04), [3, 5.1, 8.3, 12.7], [1, 0.8, 0.5, 0.3], [0.008, 0.006, 0.004, 0.003]); i = n(t)
        out[i:i + len(w)] += w * np.sin(np.pi * x) ** 0.6 * rng.uniform(0.6, 1); t += 1 / (count * (0.6 + 1.2 * np.sin(np.pi * x))) * rng.uniform(0.85, 1.15)
    return out

def chest():
    glow = lambda: run(glass, ['A5', 'D6', 'F6', 'A6', 'D7'], 0.05, 0.9)
    a = room(mix((wood(190, 0.14, 0.7), 0, 0.8), (creak(0.26, 60, 110, 40), 0.03, 0.25), (glow(), 0.24, 0.45), (choir([62, 69, 74], 1.0) * swell(1.0, 0.3, 1.3, 1.8), 0.2, 0.8)), 0.8, 0.24)
    b = mix((modal(0.2, 950, [1, 1.7, 2.6, 3.9], [1, 0.8, 0.5, 0.3], [0.03, 0.025, 0.02, 0.012]), 0, 0.5), (wood(150, 0.18, 1.2), 0.05, 1), (drum(75, 0.35, 0.3), 0.05, 0.6), (cut(coins()[1], 0.4), 0.2, 0.5), (run(tsymbal, ['D5', 'A5', 'D6', 'F6'], 0.05, 1.0), 0.22, 0.6))
    c = room(mix((creak(0.3, 70, 150, 36), 0, 0.4), (wood(220, 0.14, 1), 0.27, 0.7), (run(tsymbal, ['A4', 'D5', 'F5', 'A5', 'D6'], 0.055, 1.2, hard=0.4), 0.32, 0.7), (pluck(note('D3'), 1.2, 0.4), 0.32, 0.5)), 0.7, 0.2)
    return a, b, c

def evolve():
    a = room(mix((choir([62, 69, 74, 77, 81], 2.2) * swell(2.2, 0.4, 1.8, 1.8), 0, 1.6), (run(glass, ['D5', 'A5', 'D6', 'F6', 'A6', 'D7'], 0.09, 1.2), 0.35, 0.45), (bell(note('D4'), 2.0, 0.5), 0.8, 0.45)), 1.3, 0.32)
    b = drive(room(mix((whoosh(0.7, 120, 6000, 0.95, 0.9, 2.4), 0, 1), (rev(cut(bell(note('D5'), 0.7), 0.7)), 0, 0.35), (drum(62, 0.9, 0.9), 0.68, 1.2), (bell(note('D4'), 2.2, 1.0), 0.68, 0.7), (run(tsymbal, ['D4', 'A4', 'D5', 'F5', 'A5', 'D6'], 0.02, 2.0), 0.68, 0.6), (choir([50, 62, 69, 74], 1.8) * env(1.8, 0.02, 1.6), 0.68, 1.2)), 1.1, 0.25), 1.2)
    c = room(mix((run(pluck, ['D3', 'F3', 'A3', 'D4', 'F4', 'A4', 'D5', 'F5', 'A5'], 0.06, 1.7, bright=0.6), 0, 0.8), (tsymbal(note('D6'), 1.8, 0.4), 0.56, 0.5), (bell(note('D5'), 1.8, 0.7), 0.56, 0.4), (drum(80, 0.6, 0.7), 0.56, 0.8)), 1.0, 0.25)
    return a, b, c

def boom():
    a = mix((lp(noise(0.7), 1100) * env(0.7, 0.004, 3), 0, 2.6), (bp(noise(0.3), 300, 1500) * env(0.3, 0.002, 3), 0, 1.4), (glide(0.45, 140, 45) * env(0.45, 0.003, 2), 0, 0.7))
    debris = sum((np.pad(tick(0.006, 900, 6000) * rng.uniform(0.3, 1), (n(rng.uniform(0.08, 0.6)), n(0.8)))[:n(0.7)] for _ in range(22)))
    b = drive(mix((crack(0.06), 0, 1.2), (lp(noise(0.8), 1900) * env(0.8, 0.002, 3), 0, 2.8), (glide(0.6, 190, 38, 0.6, (1, 0.4)) * env(0.6, 0.001, 1.9), 0, 0.9), (debris, 0, 0.6)), 2.2)
    c = room(mix((drum(54, 0.7, 1.2), 0, 1.2), (drum(80, 0.4, 0.8), 0.012, 0.6), (fire(0.6, 250, 3200, 1.4) * env(0.6, 0.004, 2.4), 0, 2.0)), 0.8, 0.22, 3200)
    return a, b, c

def debuff():
    a = mix((glide(0.42, 520, 220, 1, (1, 0.25), 0.03, 9) * env(0.42, 0.01, 1.8), 0, 0.7), (glide(0.42, 551, 207, 1, (1, 0.25), 0.03, 8) * env(0.42, 0.01, 1.8), 0, 0.6))
    b = mix((sweep(noise(0.5), 5200, 700, 2.2) * swell(0.5, 0.2, 1, 1.8), 0, 2), (voice(0.45, [150, 120, 80], [(350, 1800, 2700), (300, 900, 2300)], 0.9, 0.3) * swell(0.45, 0.25, 1, 1.8), 0, 0.7))
    c = room(mix((rev(cut(bell(note('G#3'), 0.4, 0.7), 0.4)), 0, 0.7), (bow(note('D3'), 0.4, end=note('G#2')) * env(0.4, 0.01, 1.8), 0.2, 0.6), (bell(note('G#3'), 0.6, 0.4), 0.38, 0.4)), 0.6, 0.22, 2600)
    return a, b, c

def freeze():
    crackle = lambda s, k: sum((np.pad(glass(rng.uniform(2200, 7500), rng.uniform(0.02, 0.07), 1.5) * rng.uniform(0.2, 1), (n(rng.uniform(0, 1) ** 1.6 * (s - 0.08)), n(s)))[:n(s)] for _ in range(k)))
    a = mix((crackle(0.55, 34), 0, 0.7), (hp(noise(0.5), 3500) * swell(0.5, 0.15, 1, 2.4), 0, 0.35))
    b = mix((tick(0.02, 1500, 12000), 0, 1.4), (crackle(0.5, 46), 0.01, 0.9), (mix(*[(glass(f, 0.6, 1.3), 0.01 * i, 0.3) for i, f in enumerate((2100, 2870, 3650, 4900))]), 0, 1), (glide(0.12, 300, 90) * env(0.12, 0.001, 2), 0, 0.5))
    c = room(mix((bp(noise(0.7), 900, 5200) * swell(0.7, 0.35, 1.5, 1.8), 0, 0.6), (run(glass, ['E6', 'B5', 'G#6', 'D7'], 0.07, 0.8), 0.05, 0.45), (crackle(0.5, 14), 0.1, 0.5)), 0.9, 0.3, 8000)
    return a, b, c

def portal():
    swirl = lambda s, r: sweep(noise(s), 0, 0, 2.4, path=500 * 2 ** (1.2 * np.sin(TAU * np.cumsum(np.linspace(r * 0.6, r * 1.6, n(s))) / R))) * swell(s, 0.55, 1.4, 1.6)
    a = room(mix((swirl(1.8, 2.2), 0, 2), (choir([62, 69, 74, 76], 1.8) * swell(1.8, 0.5, 1.6, 1.6), 0, 1.3), (glass(note('A6'), 0.9), 0.8, 0.1)), 1.3, 0.35)
    b = room(mix((swirl(1.6, 3.4), 0, 2.2), (glide(1.3, 55, 190, 1.5, (1, 0.5, 0.3)) * swell(1.3, 0.85, 1.6, 1.5), 0, 0.7), (drum(48, 0.8, 0.5), 1.1, 1.2), (rev(cut(bell(note('D5'), 1.1), 1.1)), 0, 0.3)), 1.1, 0.28)
    c = room(mix((swirl(1.7, 1.7), 0, 1.6), (rev(cut(run(pluck, ['A5', 'E5', 'A4', 'D4'], 0.12, 1.3), 1.2)), 0, 0.6), (run(tsymbal, ['D4', 'A4', 'E5', 'A5'], 0.09, 1.4, hard=0.3), 0.95, 0.5)), 1.2, 0.32)
    return a, b, c

def door():
    a = mix((creak(0.42, 70, 130, 32), 0, 0.5), (wood(120, 0.2, 0.7), 0.42, 1), (glide(0.12, 110, 55) * env(0.12, 0.002, 2.2), 0.42, 0.7))
    b = mix((modal(0.12, 780, [1, 1.9, 3.1], [1, 0.7, 0.4], [0.02, 0.014, 0.01]), 0, 0.5), (creak(0.34, 50, 95, 30), 0.07, 0.6), (drum(68, 0.35, 0.8), 0.42, 1.1), (wood(140, 0.18, 1.3), 0.42, 0.9), (modal(0.12, 640, [1, 2.1, 3.3], [1, 0.6, 0.4], [0.02, 0.014, 0.01]), 0.47, 0.35))
    c = mix((creak(0.3, 80, 160, 34), 0, 0.35), (bell(note('E6'), 0.7, 0.8), 0.16, 0.3), (bell(note('G6'), 0.6, 0.8), 0.25, 0.22), (bell(note('E6'), 0.6, 0.8), 0.35, 0.16), (wood(150, 0.18, 0.9), 0.38, 0.9))
    return a, b, c

def talk():
    O, A, U, M = (450, 800, 2400), (700, 1150, 2500), (330, 700, 2300), (260, 900, 2200)
    syl = lambda s, p, f: voice(s, p, f, 0.06, 0.04) * swell(s, 0.3, 0.7, 1.2)
    a = lp(mix((syl(0.16, [120, 135], [M, O]), 0), (syl(0.24, [128, 105], [M, A, M]), 0.19)), 2600)
    b = lp(mix((syl(0.1, [130, 150], [U, A]), 0), (syl(0.1, [150, 138], [M, O]), 0.115), (syl(0.09, [140, 128], [A, U]), 0.225), (syl(0.17, [128, 98], [O, A, M]), 0.325)), 3400)
    c = mix((cut(pluck(note('D4'), 0.4, 0.4, 0.985), 0.3, 0.12), 0, 0.8), (cut(pluck(note('F4'), 0.5, 0.4, 0.985), 0.42, 0.2), 0.13, 0.9))
    return a, b, c


# ---------- Друге коло ----------

def soft(x, attack=0.015):
    """Округлий початок: без жодного клацання."""
    k = n(attack); x = x.copy(); x[:k] *= 0.5 - 0.5 * np.cos(np.linspace(0, np.pi, k)); return x

def bolt2():
    breath = lp(whoosh(0.24, 420, 1500, 0.35, 0.7, 1.6), 2400)
    wings = lp(bp(noise(0.26), 380, 1700), 2200) * swell(0.26, 0.35, 1.2, 1.6) * (0.5 + 0.5 * np.sin(TAU * 34 * T(0.26)))
    star = soft(glide(0.3, note('A5'), note('A5') * 0.995, 1, (1, 0.12)) * env(0.3, 0.018, 2.6), 0.02)
    warm = soft(glide(0.24, 330, 470, 0.7, (1, 0.25)) * swell(0.24, 0.3, 1.2, 2), 0.03)
    return {'F': breath, 'G': mix((wings, 0, 1), (warm, 0, 0.06)), 'H': mix((star, 0, 0.35), (breath, 0, 0.5)), 'I': mix((warm, 0, 0.45), (breath, 0, 0.6))}

def roll(s, cut, attack, power=2.2, wobble=1.0):
    m = np.clip(1 + wobble * lp(rng.standard_normal(n(s)), 7) * 18, 0.25, 2)
    return soft((lp(noise(s), cut) + 0.45 * bp(noise(s), cut * 0.8, cut * 3)) * env(s, attack, power) * m, attack)

def thunder2():
    low = lambda s, a, b: soft(glide(s, a, b, 0.7, (1, 0.5, 0.25)) * env(s, 0.02, 2.2), 0.02)
    a = room(mix((roll(1.0, 420, 0.03), 0, 3), (low(0.6, 110, 45), 0, 0.5)), 0.9, 0.25, 2200)
    t = T(0.42); hum = np.tanh(3 * np.sin(TAU * 62 * t) + 2.2 * lp(rng.standard_normal(len(t)), 260) * 5) * swell(0.42, 0.12, 1, 1.8)
    b = room(mix((lp(soft(hum, 0.02), 1300), 0, 0.5), (roll(0.95, 500, 0.05), 0.04, 2.6), (low(0.5, 95, 42), 0.03, 0.4)), 0.8, 0.2, 2200)
    c = room(mix((soft(lp(noise(0.4), 1500) * env(0.4, 0.014, 3), 0.014), 0, 2.2), (soft(drum(64, 0.7, 0.0, 2.4), 0.008), 0, 0.8), (roll(1.0, 360, 0.08), 0.06, 2)), 1.0, 0.28, 2000)
    d = room(mix((roll(1.3, 300, 0.16, 1.8, 1.5), 0, 3), (roll(0.8, 520, 0.12, 2), 0.18, 1.4)), 1.4, 0.45, 1800)
    return {'F': a, 'G': b, 'H': c, 'I': d}

SOUNDS = dict(Click=click, Bolt=bolt, Slash=slash, Thunder=thunder, Splash=splash, Bell=bellhit, Axe=axe, Hit=hit, Kill=kill, Spark=spark, Coin=coins, Heal=heal, LevelUp=levelup, Hurt=hurt,
    Dash=dash, Beacon=beacon, Roar=roar, Telegraph=telegraph, Beam=beam, Win=win, Lose=lose, Chest=chest, Evolve=evolve, Boom=boom, Debuff=debuff, Freeze=freeze, Portal=portal, Door=door, Talk=talk)


# ---------- Гучність ----------

def loudness(x):
    """Найгучніші 60 мс із поправкою на слух (спрощена K-крива)."""
    y = hp(x, 170, 1); y = y + 0.6 * hp(y, 1800, 1); k = n(0.06)
    y = np.pad(y, (0, k)); return 10 * np.log10(np.max(signal.fftconvolve(y ** 2, np.ones(k) / k)) + 1e-12)

# Гучність, під яку зведено гру: новий звук не має раптом стати гучнішим за попередній.
LOUD = dict(Click=-13.160114352327836, Bolt=-8.17524005313875, Slash=-8.543274682627228, Thunder=-9.636016734571692,
    Splash=-10.156198658601243, Bell=-11.177997996006257, Axe=-10.6640532625789, Hit=-14.367811057837018,
    Kill=-11.447790147576303, Spark=-7.244702435336016, Coin=-5.114998361383889, Heal=-10.782361811160698,
    LevelUp=-10.093283249829222, Hurt=-12.872368792324782, Dash=-10.004595429682102, Beacon=-11.305804833478854,
    Roar=-15.800582216538512, Telegraph=-12.32137130166516, Beam=-11.627371833095474, Win=-9.1726106054612,
    Lose=-10.992897611149214, Chest=-10.923468744441214, Evolve=-11.456363574062301, Boom=-12.427392475863963,
    Debuff=-10.726352538553122, Freeze=-8.01374001857834, Portal=-11.886188447518546, Door=-14.99435271120782,
    Talk=-10.455843362771393)

def finish(x, name):
    """Обрізає тишу й вирівнює гучність."""
    x = np.nan_to_num(np.asarray(x, float)); x = hp(x, 28, 1); loud = np.max(np.abs(x))
    live = np.where(np.abs(x) > loud * 0.0025)[0]; x = x[max(0, live[0] - 20):live[-1] + n(0.02)]
    k = min(len(x), n(0.012)); x[-k:] *= np.linspace(1, 0, k)
    g = 10 ** ((LOUD[name] - loudness(x)) / 20); x = x * g; peak = np.max(np.abs(x))
    if peak > 0.92: x = np.tanh(x / peak * 1.15) / np.tanh(1.15) * 0.92 if peak < 1.6 else np.tanh(x * 1.2) / np.tanh(1.2 * peak) * 0.92
    return x

def write(path, x):
    path.parent.mkdir(parents=True, exist_ok=True); wavfile.write(path, R, (np.clip(x, -1, 1) * 32000).astype(np.int16))

PICKED = dict(Click='A', Bolt='F', Slash='B', Thunder='H', Splash='B', Bell='B', Axe='B', Hit='C', Kill='C', Spark='B', Coin='B', Heal='B', LevelUp='B', Hurt='C', Dash='B',
    Roar='C', Telegraph='C', Beam='C', Win='C', Lose='C', Chest='A', Evolve='C', Boom='B', Debuff='C', Portal='A', Door='A')

def everything():
    """Порядок важливий: від нього залежить випадковість, а отже й кожен звук до останнього відліку."""
    global rng
    for name, make in SOUNDS.items():
        for letter, x in zip("ABC", make()): yield name, letter, finish(x, name)
    rng = np.random.default_rng(23)
    for letter, x in bolt2().items(): yield 'Bolt', letter, finish(x, 'Bolt') * 10 ** (-5 / 20)  # світлячки літають тихо
    for letter, x in thunder2().items(): yield 'Thunder', letter, finish(x, 'Thunder')

if __name__ == '__main__':
    every = sys.argv[2:] if sys.argv[1:2] == ['all'] else None
    for name, letter, x in everything():
        if every: write(pathlib.Path(every[0]) / f"{name}-{letter}.wav", x)
        elif PICKED.get(name) == letter: write(target / f"{name}.wav", x); print(name, letter)
