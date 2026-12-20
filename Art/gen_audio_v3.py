# GRAVEMOSH v3 ses paketi: hepsi burada sentezlenir (indirme yok, tamamen bize ait).
# Rock temasi: Tokmak'in vuruslari davul, Voltaj'inki distorsiyonlu gitar, Siren'inki tahta + civili sopa.
# Muzik dosyalarina dokunmaz.
# python -I gen_audio_v3.py <out_dir>
import sys, os, glob, math
import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt, fftconvolve

OUT = sys.argv[1]
SR = 44100
written = set()


# ------------------------------------------------------------------ basics
def T(d):
    return np.arange(int(d * SR)) / SR


def R(seed):
    return np.random.default_rng(seed)


def noise(d, seed):
    return R(seed).standard_normal(int(d * SR))


def _sos(kind, f, o):
    return butter(o, f, kind, fs=SR, output="sos")


def lp(x, f, o=2):
    return sosfilt(_sos("lowpass", min(f, SR * 0.45), o), x)


def hp(x, f, o=2):
    return sosfilt(_sos("highpass", f, o), x)


def bp(x, lo, hi, o=2):
    return sosfilt(_sos("bandpass", [lo, min(hi, SR * 0.45)], o), x)


def env(d, tau, att=0.001):
    t = T(d)
    e = np.exp(-t / tau)
    a = max(1, int(att * SR))
    e[:a] *= np.linspace(0, 1, a)
    return e


def osc(freq, d, kind="sin", ph0=0.0):
    n = int(d * SR)
    f = freq[:n] if isinstance(freq, np.ndarray) else np.full(n, float(freq))
    ph = 2 * np.pi * np.cumsum(f) / SR + ph0
    if kind == "sin":
        return np.sin(ph)
    if kind == "saw":
        return 2 * ((ph / (2 * np.pi)) % 1.0) - 1
    return np.sign(np.sin(ph))


def mix(*parts):
    n = max(len(p) + int(o * SR) for p, g, o in parts)
    y = np.zeros(n)
    for p, g, o in parts:
        s = int(o * SR)
        p = fade(np.asarray(p, float), min(0.03, len(p) / SR * 0.25))
        y[s:s + len(p)] += p * g
    return y


def drive(x, k):
    return np.tanh(x * k) / np.tanh(k)


def norm(y, peak=0.9):
    return y / (np.max(np.abs(y)) + 1e-9) * peak


def fade(x, f=0.01):
    n = int(f * SR)
    x = x.copy()
    if len(x) > n:
        x[-n:] *= np.linspace(1, 0, n)
    return x


def room(x, rt=0.45, wet=0.14, seed=99, tone=4500):
    """A small dark hall around a sound (the church arena)."""
    d = rt * 1.2
    ir = noise(d, seed) * np.exp(-T(d) / (rt / 6.9))
    ir = lp(ir, tone)
    ir[:int(0.01 * SR)] = 0
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    w = fftconvolve(x, ir)[:len(x) + int(rt * SR)]
    y = np.zeros(len(w))
    y[:len(x)] = x
    return y + w * wet * (np.max(np.abs(x)) / (np.max(np.abs(w)) + 1e-9))


def save(name, y, peak=0.85, cut=85):
    y = hp(np.asarray(y, float), cut, 4)
    a = np.abs(y)
    idx = np.nonzero(a > a.max() * 10 ** (-58 / 20))[0]
    if len(idx):
        y = y[:idx[-1] + 1]
    y = fade(norm(y, peak), 0.006)
    os.makedirs(OUT, exist_ok=True)
    sf.write(os.path.join(OUT, name + ".wav"), y.astype(np.float32), SR, subtype="PCM_16")
    written.add(name)


def variants(name, ys, peak=0.85, cut=85):
    save(name, ys[0], peak, cut)
    for i, y in enumerate(ys[1:], 1):
        save("%s__%d" % (name, i), y, peak, cut)


# ------------------------------------------------------------------ drums (Tokmak)
def kick(d=0.5, f0=48, f1=160, tf=0.04, ta=0.25, click=0.25, seed=1):
    t = T(d)
    f = f0 + (f1 - f0) * np.exp(-t / tf)
    body = drive(osc(f, d) * np.exp(-t / ta), 1.6)
    c = hp(noise(0.006, seed), 1800) * env(0.006, 0.002)
    return mix((body, 1, 0), (c, click, 0))


def tom(f0=110, d=0.6, seed=2):
    t = T(d)
    f = f0 * (1 + 0.4 * np.exp(-t / 0.03))
    a = osc(f, d) * np.exp(-t / 0.25)
    b = osc(f * 1.58, d) * np.exp(-t / 0.1) * 0.35
    stick = bp(noise(0.03, seed), f0 * 3, f0 * 30) * env(0.03, 0.006) * 0.6
    return mix((drive(a + b, 1.4), 1, 0), (stick, 1, 0))


def snare(d=0.4, seed=3, tune=1.0):
    t = T(d)
    tone = osc(185 * tune * (1 + 0.2 * np.exp(-t / 0.01)), d) * np.exp(-t / 0.05) * 0.7 \
        + osc(330 * tune, d) * np.exp(-t / 0.03) * 0.3
    wires = bp(noise(d, seed), 1800, 9500) * np.exp(-t / 0.11)
    return tone * 0.9 + wires * 0.9


def cymbal(d=1.8, seed=4, bright=1.0, tau=0.6, tone=7500):
    t = T(d)
    fr = np.array([205.3, 304.4, 369.6, 522.7, 540.0, 800.0]) * 3.9 * bright
    m = sum(osc(f * (1 + 0.003 * i), d, "sq") for i, f in enumerate(fr))
    m = hp(m, 5000, 4)
    n = hp(noise(d, seed), 4500)
    e = np.exp(-t / tau)
    e[:int(0.004 * SR)] *= np.linspace(0, 1, int(0.004 * SR))
    return fade(lp((m * 0.3 + n * 0.8) * e, tone, 4), 0.05)


def stick(f=1800, seed=5):
    d = 0.12
    t = T(d)
    return osc(f, d) * np.exp(-t / 0.018) + osc(f * 2.71, d) * np.exp(-t / 0.008) * 0.5 \
        + bp(noise(d, seed), 2000, 9000) * np.exp(-t / 0.003) * 0.6


# ------------------------------------------------------------------ guitar (Voltaj)
def ks(freq, d, decay=0.996, seed=0, bright=0.6):
    """Plucked string (Karplus-Strong), computed one period at a time."""
    n = int(d * SR)
    N = max(2, int(round(SR / freq)))
    exc = R(seed).uniform(-1, 1, N + 1)
    exc = lp(exc, 600 + 9000 * bright, 1)
    y = np.zeros(n + N + 1)
    y[:N + 1] = exc
    s = N + 1
    while s < len(y):
        e = min(s + N, len(y))
        L = e - s
        y[s:e] = decay * 0.5 * (y[s - N:s - N + L] + y[s - N - 1:s - N - 1 + L])
        s = e
    return y[N + 1:N + 1 + n]


def amp(x, gain=24, tone=3600):
    """Distortion and a speaker cabinet."""
    x = hp(x, 80)
    x = np.tanh(norm(x, 1.0) * gain)
    y = bp(x, 90, tone)
    y = y + 0.35 * bp(y, 500, 1500)
    return lp(y, tone + 1500)


def chord(root, d=1.2, mute=False, seed=0, gain=24, octave=True, strum=0.006):
    notes = [root, root * 1.4983] + ([root * 2] if octave else [])
    dec = 0.935 if mute else 0.9968
    parts = []
    for i, f in enumerate(notes):
        parts.append((ks(f * (1 + 0.0015 * i), d, dec, seed + i, 0.45 if mute else 0.85), 1, i * strum))
    x = amp(mix(*parts), gain)
    t = np.arange(len(x)) / SR
    x = x * (np.exp(-t / 0.11) if mute else np.minimum(1, np.exp(-(t - d * 0.35) / (d * 0.22))))
    pick = hp(noise(0.01, seed + 9), 3000) * env(0.01, 0.002) * 0.25
    return mix((x, 1, 0), (pick, 1, 0))


E2, F2, G2, A2, Bb2, B2, C3, D2 = 82.41, 87.31, 98.0, 110.0, 116.54, 123.47, 130.81, 73.42


# ------------------------------------------------------------------ bat (Siren)
def bat_crack(seed, pitch=1.0, spike=1.0):
    d = 0.4
    t = T(d)
    r = R(seed)
    fr = np.array([480, 1150, 2150, 3400]) * pitch * (1 + r.uniform(-0.04, 0.04, 4))
    dc = [0.05, 0.03, 0.02, 0.012]
    am = [1, 0.75, 0.5, 0.3]
    wood = sum(a * osc(f, d) * np.exp(-t / k) for f, k, a in zip(fr, dc, am))
    crack = bp(noise(d, seed), 1200, 7000) * np.exp(-t / 0.004) * 1.6
    sp = sum(osc(f, d) * np.exp(-t / k) for f, k in zip([2900 * pitch, 4610 * pitch, 6880 * pitch], [0.2, 0.13, 0.08]))
    return fade(wood + crack + sp * spike * 0.14, 0.05)


# ------------------------------------------------------------------ shared pieces
def punch(weight=1.0, seed=0):
    d = 0.18 + 0.25 * weight
    t = T(d)
    thump = kick(d, f0=55 / (0.8 + 0.2 * weight), f1=170, tf=0.025, ta=0.05 + 0.08 * weight, click=0.0, seed=seed)
    smack = bp(noise(d, seed + 1), 600, 3200) * np.exp(-t / (0.012 + 0.01 * weight))
    crunch = hp(noise(d, seed + 2), 3000) * np.exp(-t / 0.005) * 0.35
    return drive(mix((thump, 1, 0), (smack, 0.75, 0), (crunch, 1, 0)), 2.0)


def whoosh(d, f0, f1, q=2.0, seed=0, peak_at=0.45, low=0.0):
    """Noise through a sweeping resonant band (the air cut by a weapon)."""
    n = int(d * SR)
    x = noise(d, seed).tolist()
    tt = np.linspace(0, 1, n)
    fc = np.where(tt < peak_at, f0 + (f1 - f0) * (tt / peak_at) ** 0.7,
                  f1 - (f1 - f0) * 0.6 * ((tt - peak_at) / (1 - peak_at))).tolist()
    y = [0.0] * n
    lo = bd = 0.0
    qq = 1.0 / q
    for i in range(n):
        f = 2 * math.sin(math.pi * fc[i] / SR)
        hi = x[i] - lo - qq * bd
        bd += f * hi
        lo += f * bd
        y[i] = bd
    y = np.array(y)
    e = np.where(tt < peak_at, (tt / peak_at) ** 2.2, ((1 - tt) / (1 - peak_at)) ** 1.6)
    out = y * e
    if low > 0:
        out = out + lp(noise(d, seed + 7), 220) * e * low * (np.max(np.abs(out)) / 3)
    return lp(out, 6500)


def clicks(d, rate, seed, f_lo=900, f_hi=2600, decay=1.0):
    """Debris: little wood/stone clicks that thin out."""
    r = R(seed)
    y = np.zeros(int(d * SR) + int(0.12 * SR))
    for k in range(int(rate * d)):
        at = r.uniform(0, d) ** 1.6 / d ** 0.6
        s = int(at * SR)
        c = lp(stick(r.uniform(f_lo, f_hi), seed + k), 3500) * r.uniform(0.2, 1.0) * math.exp(-at / decay)
        y[s:s + len(c)] += c
    return y


def zap(d=0.35, seed=0, big=False):
    r = R(seed)
    t = T(d)
    n = len(t)
    f = (95 if big else 130) * (1 + 0.25 * np.sin(2 * np.pi * 7 * t)) * (1 + 0.6 * lp(r.standard_normal(n), 25) * 6)
    buzz = bp(osc(np.abs(f), d, "saw"), 150, 6000)
    gate = np.zeros(n)
    for _ in range(int((90 if big else 60) * d)):
        p = r.integers(0, n)
        L = int(r.integers(60, 500))
        gate[p:p + L] = r.uniform(0.4, 1.0)
    crack = bp(noise(d, seed + 1), 1800, 5500) * gate
    e = env(d, d * (0.6 if big else 0.4), 0.003)
    return lp(drive((buzz * 0.8 + crack * 0.45) * e, 2.5), 6000)


# ================================================================== the pack
print("hits...")
# generic hits (skills, items)
variants("hit_light", [room(mix((punch(0.6, 10 + i), 1, 0), (bp(noise(0.05, 20 + i), 2500, 8000) * env(0.05, 0.006), 0.3, 0)), 0.3, 0.1, 30 + i)
                       for i in range(5)], 0.85)
variants("hit_heavy", [room(mix((punch(1.2, 40 + i), 1, 0), (kick(0.4, 65, 140, 0.03, 0.12, 0.2, 50 + i), 0.35, 0),
                                (bp(noise(0.5, 60 + i), 200, 1500) * env(0.5, 0.1), 0.25, 0)), 0.5, 0.12, 70 + i)
                       for i in range(5)], 0.8, 120)

# TOKMAK: every hit is a drum
toms = [150, 128, 112, 96, 84]
variants("hit_light_tok", [room(mix((tom(toms[i], 0.5, 100 + i), 1, 0), (lp(snare(0.3, 110 + i, 1 + 0.05 * i), 7000), 0.22, 0),
                                    (punch(0.6, 120 + i), 0.55, 0)), 0.4, 0.12, 130 + i) for i in range(5)], 0.88)
variants("hit_heavy_tok", [room(mix((kick(0.4, 75, 170, 0.03, 0.1, 0.35, 140 + i), 0.35, 0), (tom(125 - 6 * i, 0.6, 150 + i), 0.8, 0),
                                    (cymbal(1.0, 160 + i, 1 + 0.06 * i, 0.28), 0.13, 0.005), (punch(1.1, 170 + i), 0.5, 0)),
                                0.6, 0.14, 180 + i) for i in range(3)], 0.85, 120)

# VOLTAJ: every hit is a guitar chug (a riff over the fight), the thrower an open power chord
roots = [E2, G2, A2, Bb2, D2]
variants("hit_light_vol", [room(mix((chord(roots[i], 0.35, True, 200 + 10 * i), 0.9, 0), (punch(0.55, 210 + i), 0.7, 0),
                                    (zap(0.08, 220 + i), 0.12, 0)), 0.35, 0.1, 230 + i) for i in range(5)], 0.88)
variants("hit_heavy_vol", [room(mix((chord(r, 1.0, False, 240 + 10 * i), 0.9, 0), (punch(1.1, 250 + i), 0.8, 0),
                                    (kick(0.4, 65, 150, 0.03, 0.12, 0.2, 260 + i), 0.3, 0)), 0.6, 0.12, 270 + i)
                       for i, r in enumerate([E2, A2, D2])], 0.92)

# SIREN: wooden crack with a nail ring, the thrower a home-run crack
variants("hit_light_sir", [room(mix((bat_crack(300 + i, 1 + 0.06 * (i - 2), 1.0), 0.9, 0), (punch(0.55, 310 + i), 0.75, 0)), 0.35, 0.1, 320 + i)
                           for i in range(5)], 0.88)
variants("hit_heavy_sir", [room(mix((bat_crack(330 + i, 0.85 - 0.04 * i, 1.6), 1.1, 0), (punch(1.1, 340 + i), 0.8, 0),
                                    (kick(0.4, 65, 160, 0.03, 0.12, 0.2, 350 + i), 0.3, 0)), 0.6, 0.13, 360 + i)
                           for i in range(3)], 0.92)

print("swings...")
variants("swing_light", [whoosh(0.26, 450, 2000, 2.2, 400 + i) for i in range(3)], 0.5)
variants("swing_heavy", [whoosh(0.42, 200, 1100, 1.6, 410 + i, 0.45, 1.0) for i in range(3)], 0.62)
variants("swing_light_tok", [whoosh(0.32, 220, 1200, 1.5, 420 + i, 0.45, 0.8) for i in range(3)], 0.55)
variants("swing_heavy_tok", [whoosh(0.48, 150, 900, 1.3, 430 + i, 0.5, 1.3) for i in range(2)], 0.65)
variants("swing_light_vol", [mix((whoosh(0.28, 380, 1900, 2.4, 440 + i), 1, 0),
                                 (hp(noise(0.25, 445 + i), 2500) * np.linspace(0, 1, int(0.25 * SR)) ** 2 * env(0.25, 0.2), 0.06, 0))
                             for i in range(3)], 0.52)
variants("swing_heavy_vol", [mix((whoosh(0.45, 180, 1200, 1.8, 450 + i, 0.45, 1.0), 1, 0), (zap(0.3, 455 + i), 0.06, 0.12)) for i in range(2)], 0.62)
variants("swing_light_sir", [whoosh(0.24, 600, 2800, 3.2, 460 + i, 0.5) for i in range(3)], 0.5)
variants("swing_heavy_sir", [whoosh(0.4, 300, 2000, 2.8, 470 + i, 0.5, 0.7) for i in range(2)], 0.62)

print("big moves...")
save("slam", room(mix((kick(0.4, 75, 150, 0.03, 0.12, 0.4, 500), 0.35, 0), (tom(120, 0.7, 501), 0.7, 0),
                      (bp(noise(0.8, 502), 200, 1200) * env(0.8, 0.2), 0.35, 0), (clicks(0.7, 40, 503, 500, 1800, 0.4), 0.35, 0.02),
                      (cymbal(0.9, 504, 0.8, 0.25, 6000), 0.07, 0.0)), 0.8, 0.16, 505), 0.7, 140)
t = T(1.6)
save("explosion", room(mix((kick(0.6, 65, 140, 0.03, 0.18, 0.4, 510), 0.4, 0), (bp(noise(1.6, 511), 180, 1400) * np.exp(-t / 0.4), 0.9, 0),
                           (bp(noise(1.6, 512), 1200, 5000) * np.exp(-t / 0.2), 0.25, 0), (clicks(1.2, 50, 513, 400, 1500, 0.5), 0.3, 0.03)),
                       1.0, 0.18, 514), 0.72, 120)
variants("zap", [zap(0.32, 520 + i) for i in range(3)], 0.7)
save("zap_big", room(mix((zap(0.9, 530, True), 1, 0), (chord(E2, 0.9, False, 531, 30), 0.35, 0.02), (kick(0.3, 70, 140, 0.03, 0.1, 0.2, 532), 0.25, 0)),
                     0.7, 0.14, 533), 0.7, 110)
save("block", room(mix((sum(osc(f, 0.6) * np.exp(-T(0.6) / k) for f, k in ((520, 0.3), (1340, 0.18), (2470, 0.1), (3650, 0.06))), 0.5, 0),
                       (punch(0.6, 540), 0.8, 0)), 0.4, 0.12, 541), 0.8)
save("crate_break", room(mix((bat_crack(550, 0.6, 0.0), 0.8, 0), (clicks(0.5, 60, 551, 700, 2200, 0.25), 0.6, 0.01), (punch(0.7, 552), 0.6, 0)),
                         0.4, 0.12, 553), 0.85)
save("ult_cast", room(mix((chord(E2, 1.6, False, 560, 28), 1, 0), (kick(0.5, 60, 170, 0.03, 0.15, 0.3, 561), 0.4, 0),
                          (cymbal(1.5, 562, 1.0, 0.45), 0.16, 0.01)), 1.0, 0.16, 563), 0.92)
# special charging: a guitar feedback swell
t = T(1.1)
save("charge", mix((bp(noise(1.1, 571), 200, 1200) * (t / 1.1) ** 2, 0.6, 0), (lp(noise(1.1, 570), 900) * (t / 1.1) ** 2, 0.4, 0)), 0.35, 120)
# special ready: a pinch harmonic squeal
t = T(0.8)
sq = drive(osc(1318 * (1 + 0.004 * t) * (1 + 0.015 * np.sin(2 * np.pi * 6.5 * t) * np.minimum(1, t * 4)), 0.8)
           + 0.3 * osc(2636, 0.8), 2.5) * env(0.8, 0.3, 0.01)
save("ult_ready", room(fade(lp(sq, 4000), 0.15), 0.6, 0.15, 580), 0.42)

print("movement...")
# dash / roll: a soft, low air push (no hissy "fft")
save("dash", lp(whoosh(0.3, 180, 800, 1.1, 600, 0.3, 0.5), 3000), 0.42, 110)
save("jump", lp(mix((whoosh(0.2, 200, 700, 1.1, 610, 0.3), 1, 0), (bp(noise(0.08, 611), 800, 2500) * env(0.08, 0.02), 0.15, 0)), 3000), 0.32, 110)
save("land", mix((kick(0.25, 50, 120, 0.02, 0.06, 0.0, 620), 1, 0), (lp(noise(0.12, 621), 1500) * env(0.12, 0.03), 0.6, 0)), 0.6)
variants("step", [mix((lp(noise(0.08, 630 + i), 1800 + 200 * i) * env(0.08, 0.018), 1, 0),
                      (kick(0.08, 70, 140, 0.01, 0.025, 0.0, 640 + i), 0.5, 0)) for i in range(5)], 0.45)
save("blink", mix((whoosh(0.35, 2400, 600, 2.5, 650, 0.6), 1, 0),
                  (sum(osc(f, 0.4) * env(0.4, 0.12) for f in (1760, 2217, 2637)), 0.08, 0.1)), 0.6)
save("smoke", lp(noise(0.6, 660), 1200) * env(0.6, 0.18, 0.03), 0.55)
save("throw", whoosh(0.35, 300, 1500, 2.0, 670), 0.6)
save("grab", mix((punch(0.5, 680), 0.8, 0), (bp(noise(0.25, 681), 1000, 4000) * env(0.25, 0.06, 0.01), 0.4, 0.02)), 0.75)
save("pickup", room(mix((chord(329.6, 0.4, False, 690, 1.2, False), 0.7, 0), (chord(493.9, 0.5, False, 691, 1.2, False), 0.7, 0.07)),
                    0.4, 0.14, 692), 0.6)
t = T(1.0)
save("heal", room(mix(*[(ks(f, 1.0, 0.998, 700 + i, 0.7) * env(1.0, 0.4), 0.6, 0.05 * i) for i, f in enumerate((261.6, 329.6, 392.0, 523.3))]),
                  0.8, 0.2, 704), 0.55)
t = T(0.6)
save("paint", bp(noise(0.6, 710), 2000, 7000) * (0.6 + 0.4 * np.sin(2 * np.pi * 18 * t)) * env(0.6, 0.25, 0.02), 0.45)
t = T(0.5)
save("spray", bp(noise(0.5, 720), 2500, 7000) * (0.7 + 0.3 * np.sin(2 * np.pi * 25 * t)) * env(0.5, 0.2, 0.01), 0.35)

print("match flow...")
# death: a power chord that dives down
t = T(1.4)
dive = amp(osc(82.4 * np.exp(-t * 0.6), 1.4, "saw") + osc(123.5 * np.exp(-t * 0.6), 1.4, "saw"), 18) * np.exp(-t / 0.5)
save("death", room(mix((dive, 1, 0), (kick(0.7, 38, 140, 0.04, 0.3, 0.2, 730), 0.7, 0)), 0.9, 0.16, 731), 0.8)
# respawn: a reversed cymbal swell into a clean chord
rc = cymbal(0.9, 740, 1.0, 0.4, 5000)[::-1]
save("respawn", room(mix((rc, 0.25, 0), *[(ks(f, 0.8, 0.997, 741 + i, 0.7) * env(0.8, 0.3), 0.5, 0.85 + 0.03 * i) for i, f in enumerate((164.8, 246.9, 329.6))]),
                     0.8, 0.16, 745), 0.6)
# kill: a rock stinger
save("kill", room(mix((chord(E2, 1.3, False, 750, 28), 1, 0), (kick(0.5, 60, 170, 0.03, 0.15, 0.3, 751), 0.4, 0),
                      (snare(0.4, 752), 0.5, 0), (cymbal(1.3, 753, 1.0, 0.4), 0.15, 0.005)), 0.9, 0.15, 754), 0.85)
# countdown: the drummer counts in on his sticks
save("countdown", room(mix((stick(1650, 760), 1, 0), (stick(1700, 761), 0.6, 0.004)), 0.5, 0.18, 762), 0.6)
save("go", room(mix((chord(E2, 1.2, False, 770, 28), 1, 0), (kick(0.5, 60, 170, 0.03, 0.15, 0.3, 771), 0.45, 0),
                    (cymbal(1.5, 772, 1.0, 0.5), 0.18, 0.005)), 1.0, 0.16, 773), 0.9)
# victory: a rising riff into a big open chord; defeat: falling and dark
riff = [(chord(E2, 0.25, True, 780), 0.9, 0.0), (chord(E2, 0.25, True, 781), 0.9, 0.18), (chord(G2, 0.25, True, 782), 0.9, 0.36),
        (chord(A2, 0.25, True, 783), 0.9, 0.54), (chord(B2, 1.6, False, 784, 26), 1.0, 0.72), (kick(0.7, 40, 170, 0.035, 0.3, 0.3, 785), 0.8, 0.72),
        (cymbal(1.6, 786, 1.0, 0.55), 0.18, 0.725)] + [(kick(0.3, 50, 150, 0.03, 0.12, 0.2, 787 + i), 0.5, 0.18 * i) for i in range(4)]
save("victory", room(mix(*riff), 1.0, 0.16, 790), 0.9)
dark = [(lp(chord(A2, 0.9, False, 800, 18), 2500), 0.9, 0.0), (lp(chord(G2, 0.9, False, 801, 18), 2400), 0.9, 0.55),
        (lp(chord(D2, 1.8, False, 802, 18), 2000), 1.0, 1.1), (kick(0.8, 36, 120, 0.04, 0.35, 0.1, 803), 0.6, 1.1)]
save("defeat", room(mix(*dark), 1.2, 0.2, 804), 0.85)

print("specials (R)...")
# One designed piece per hero for the whole special (cast + impact), instead of 4 sounds stacked on each other.
# TOKMAK: a tom fill during the lunge, then the slam: kick + floor tom + crash
fill = [(tom(f, 0.35, 900 + k), 0.55 + 0.1 * k, 0.07 * k) for k, f in enumerate((180, 150, 125, 105))]
boom = [(kick(0.6, 60, 170, 0.03, 0.18, 0.4, 905), 0.45, 0.34), (tom(95, 0.8, 906), 0.8, 0.34),
        (bp(noise(0.8, 907), 200, 1200) * env(0.8, 0.2), 0.3, 0.34), (cymbal(1.4, 908, 0.9, 0.5), 0.2, 0.345),
        (clicks(0.6, 30, 909, 500, 1600, 0.35), 0.25, 0.36)]
save("ult_cast_tok", room(mix(*(fill + boom)), 0.9, 0.16, 910), 0.72, 120)
# VOLTAJ: a crackling build-up, then thunder: a crack, a sub drop, a low dark chord and a rolling rumble.
# Kept below ~3 kHz apart from the first crack, so it booms instead of fizzing.
def sparks(d, seed, rate0, rate1, lo=1500, hi=4500):
    r = R(seed)
    n = int(d * SR)
    y = np.zeros(n + int(0.03 * SR))
    tt = 0.0
    while tt < d:
        k = int(tt * SR)
        L = int(r.integers(80, 600))
        y[k:k + L] += bp(r.standard_normal(L), lo, hi) * np.hanning(L) * r.uniform(0.3, 1.0) * (0.3 + 0.7 * tt / d)
        tt += 1.0 / (rate0 + (rate1 - rate0) * tt / d) * r.uniform(0.4, 1.6)
    return y


def thunder(d, seed):
    t = T(d)
    r = R(seed)
    flick = np.abs(lp(r.standard_normal(len(t)), 7)) * 40
    flick = np.clip(flick / (np.max(flick) + 1e-9), 0.15, 1.0)
    return lp(noise(d, seed + 1), 260, 4) * flick * np.exp(-t / (d * 0.35))


t = T(1.4)
sub = osc(28 + 60 * np.exp(-t / 0.12), 1.4) * np.exp(-t / 0.55)
crack = bp(noise(0.05, 921), 1200, 6000) * env(0.05, 0.008)
low = lp(chord(E2, 1.4, False, 922, 10, False), 2200)
# ult_cast_vol is NOT made here: the user picked "C: Sade vınlama" in the sound studio (Art/gen_studio.py,
# Kenney forceField_004). It lives in Resources/Audio as it is; don't regenerate it.
# SIREN: a wind-up whoosh, then a huge crack of the bat and the ball whistling away
save("ult_cast_sir", room(mix((whoosh(0.3, 200, 1400, 1.6, 930, 0.8, 0.8), 0.8, 0), (bat_crack(931, 0.7, 1.8), 1.2, 0.24),
                              (punch(1.0, 932), 0.6, 0.24), (kick(0.4, 70, 160, 0.03, 0.12, 0.2, 933), 0.25, 0.24),
                              (whoosh(0.6, 2200, 900, 3.0, 934, 0.15), 0.35, 0.27)), 0.8, 0.15, 935), 0.72, 120)

# charging R (as long as each hero's charge): Tokmak a snare roll that builds, Voltaj a feedback swell,
# Siren the bat twirling faster and faster
roll = []
tt = 0.0; k = 0
while tt < 0.95:
    roll.append((lp(snare(0.12, 940 + k, 1.05), 6000), 0.25 + 0.75 * (tt / 0.95) ** 1.5, tt))
    tt += 0.11 - 0.07 * (tt / 0.95); k += 1
save("charge_tok", mix(*roll, (lp(noise(1.0, 999), 180) * np.linspace(0, 1, int(1.0 * SR)) ** 2, 0.3, 0)), 0.5)
# Voltaj: his amp humming up (low, no whine) with sparks coming faster and faster
t = T(1.1)
hum = lp(sum(osc(55 * h, 1.1) / h for h in (1, 2, 3, 4, 6)), 500) * (t / 1.1) ** 1.3
save("charge_vol", mix((hp(hum, 100), 0.5, 0), (lp(sparks(1.05, 950, 6, 45), 4000), 0.6, 0)), 0.4, 100)
tw = []
tt = 0.0; k = 0
while tt < 0.8:
    tw.append((whoosh(0.16, 350, 1500, 2.0, 960 + k, 0.5), 0.3 + 0.7 * tt / 0.8, tt))
    tt += 0.2 - 0.12 * (tt / 0.8); k += 1
save("charge_sir", mix(*tw), 0.5)

print("ui...")
save("ui_click", mix((ks(196, 0.07, 0.9, 810, 0.4) * env(0.07, 0.02), 1, 0), (hp(noise(0.006, 811), 3000) * env(0.006, 0.0015), 0.5, 0)), 0.5)
save("ui_hover", stick(2600, 820) * 0.5, 0.3)
t = T(0.06)
save("hitmarker", osc(2400, 0.06) * np.exp(-t / 0.012) + hp(noise(0.06, 830), 4000) * np.exp(-t / 0.002) * 0.5, 0.5)

# old variants of a name we just wrote would mix in: remove them
for name in written:
    if "__" in name:
        continue
    for f in glob.glob(os.path.join(OUT, name + "__*.wav")):
        if os.path.splitext(os.path.basename(f))[0] not in written:
            os.remove(f)
            if os.path.exists(f + ".meta"):
                os.remove(f + ".meta")
print("OK", len(written))
