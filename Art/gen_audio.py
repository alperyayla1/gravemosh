# RUCKUS - prosedurel ses efektleri ve muzik (numpy/scipy sentez)
# python gen_audio.py
import os, math
import numpy as np
from scipy.signal import lfilter, butter
from scipy.io import wavfile

SR = 44100
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OUT = os.path.join(ROOT, "Assets", "Ruckus", "Resources", "Audio")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)


def t_(d):
    return np.arange(int(d * SR)) / SR


def env(n, a=0.005, d=0.1, s=0.0, r=0.05, sus_time=0.0):
    a_n = max(1, int(a * SR)); d_n = max(1, int(d * SR)); s_n = int(sus_time * SR); r_n = max(1, int(r * SR))
    e = np.concatenate([np.linspace(0, 1, a_n), np.linspace(1, s, d_n), np.full(s_n, s), np.linspace(s, 0, r_n)])
    if len(e) < n:
        e = np.concatenate([e, np.zeros(n - len(e))])
    return e[:n]


def expdec(n, tau):
    return np.exp(-np.arange(n) / SR / tau)


def noise(n):
    return rng.uniform(-1, 1, n)


def lp(x, fc, order=2):
    b, a = butter(order, min(fc / (SR / 2), 0.99), 'low')
    return lfilter(b, a, x)


def hp(x, fc, order=2):
    b, a = butter(order, min(fc / (SR / 2), 0.99), 'high')
    return lfilter(b, a, x)


def bp(x, lo, hi, order=2):
    b, a = butter(order, [lo / (SR / 2), min(hi / (SR / 2), 0.99)], 'band')
    return lfilter(b, a, x)


def sweep_bp(x, f0, f1, q=0.5, steps=40):
    """time-varying band-pass by chunking."""
    out = np.zeros_like(x)
    n = len(x)
    ch = max(1, n // steps)
    zi = None
    for i in range(0, n, ch):
        f = f0 + (f1 - f0) * (i / n)
        lo, hi = max(40, f * (1 - q)), min(SR / 2 * 0.95, f * (1 + q))
        b, a = butter(2, [lo / (SR / 2), hi / (SR / 2)], 'band')
        seg = x[i:i + ch]
        if zi is None or len(zi) != max(len(a), len(b)) - 1:
            zi = np.zeros(max(len(a), len(b)) - 1)
        y, zi = lfilter(b, a, seg, zi=zi)
        out[i:i + ch] = y
    return out


def sine(f, d, phase=0):
    t = t_(d)
    if np.isscalar(f):
        return np.sin(2 * np.pi * f * t + phase)
    ph = 2 * np.pi * np.cumsum(f) / SR
    return np.sin(ph + phase)


def saw(f, d):
    t = t_(d)
    if np.isscalar(f):
        ph = (f * t) % 1.0
    else:
        ph = np.cumsum(f) / SR % 1.0
    return 2 * ph - 1


def square(f, d, duty=0.5):
    t = t_(d)
    ph = (f * t) % 1.0 if np.isscalar(f) else np.cumsum(f) / SR % 1.0
    return np.where(ph < duty, 1.0, -1.0)


def glide(f0, f1, d, curve=1.0):
    n = int(d * SR)
    k = np.linspace(0, 1, n) ** curve
    return f0 * (f1 / f0) ** k


def norm(x, peak=0.9):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak


def save(name, x, peak=0.9):
    x = norm(x, peak)
    fade = min(len(x), 200)
    x[-fade:] *= np.linspace(1, 0, fade)
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (x * 32767).astype(np.int16))


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def delay(x, d, fb=0.3, wet=0.3, n_rep=4):
    out = np.copy(x)
    k = int(d * SR)
    out = np.concatenate([out, np.zeros(k * n_rep)])
    for i in range(1, n_rep + 1):
        out[k * i:k * i + len(x)] += x * (fb ** i) * wet / fb
    return out


# ------------------------------------------------------------------ SFX
def whoosh(d, f0, f1, q=0.6):
    n = int(d * SR)
    x = sweep_bp(noise(n), f0, f1, q)
    e = np.sin(np.linspace(0, np.pi, n)) ** 1.5
    return x * e


save("swing_light", whoosh(0.18, 900, 2600))
save("swing_heavy", whoosh(0.38, 300, 1400, 0.7), 0.85)
save("dash", mix(whoosh(0.3, 600, 3000, 0.8), 0.3 * hp(noise(int(0.3 * SR)), 4000) * env(int(0.3 * SR), 0.01, 0.25)))


def thump(f0, f1, d, tau, click=0.5, crunch=0.0):
    n = int(d * SR)
    body = sine(glide(f0, f1, d, 0.4), d) * expdec(n, tau)
    cl = lp(noise(n), 3000) * expdec(n, 0.012) * click
    cr = bp(noise(n), 800, 3000) * expdec(n, 0.05) * crunch
    return mix(body, cl, cr)


save("hit_light", thump(180, 60, 0.22, 0.06, 0.8, 0.3))
save("hit_heavy", mix(thump(140, 40, 0.5, 0.14, 1.0, 0.8), 0.4 * lp(noise(int(0.5 * SR)), 400) * expdec(int(0.5 * SR), 0.12)))
n = int(0.3 * SR)
save("hit_blade", mix(hp(noise(n), 3000) * expdec(n, 0.04), 0.4 * sine(3100, 0.3) * expdec(n, 0.08),
                      0.3 * sine(4700, 0.3) * expdec(n, 0.05), 0.5 * thump(220, 90, 0.3, 0.04, 0.3)))
n = int(0.4 * SR)
save("block", mix(*(sine(f, 0.4) * expdec(n, tt) * a for f, tt, a in ((620, 0.12, 1), (1480, 0.08, 0.6), (2650, 0.05, 0.4), (3900, 0.03, 0.3))),
                  0.6 * bp(noise(n), 1500, 6000) * expdec(n, 0.015)))
save("jump", sine(glide(250, 520, 0.12), 0.12) * env(int(0.12 * SR), 0.005, 0.11) * 0.6)
save("land", thump(120, 50, 0.18, 0.05, 0.4))


def zap(d, f, jitter=40, bright=6000):
    n = int(d * SR)
    fr = f + rng.normal(0, jitter, n).cumsum() * 0.02
    fr = np.clip(fr, f * 0.5, f * 2)
    x = square(fr, d, 0.3) * 0.5 + saw(fr * 2.01, d) * 0.3 + hp(noise(n), 2000) * 0.5
    x = lp(x, bright)
    am = 0.6 + 0.4 * (rng.uniform(0, 1, n // 400 + 1).repeat(400)[:n] > 0.4)
    return x * am * env(n, 0.003, d * 0.3, 0.5, d * 0.6, 0.0)


save("zap", zap(0.22, 180))
n = int(0.9 * SR)
save("zap_big", mix(zap(0.5, 120, 80, 9000), 0.9 * lp(noise(n), 1200) * expdec(n, 0.25), 0.6 * thump(90, 30, 0.9, 0.3, 0.6)))
n = int(1.4 * SR)
save("explosion", mix(lp(noise(n), 900) * expdec(n, 0.35), 0.8 * thump(70, 25, 1.4, 0.4, 1.0),
                      0.4 * bp(noise(n), 800, 4000) * expdec(n, 0.08)))
n = int(0.9 * SR)
save("slam", mix(thump(90, 28, 0.9, 0.25, 1.2, 0.9), 0.6 * lp(noise(n), 500) * expdec(n, 0.2)))
save("blink", mix(whoosh(0.25, 4000, 600, 0.5)[::-1], 0.4 * sine(glide(900, 2400, 0.3), 0.3) * expdec(int(0.3 * SR), 0.12)))
n = int(0.8 * SR)
save("smoke", mix(hp(noise(n), 1200) * env(n, 0.02, 0.2, 0.4, 0.5, 0.1) * 0.7, thump(100, 50, 0.3, 0.08, 0.6)))


def bell(f, d, tau=0.4):
    n = int(d * SR)
    return (sine(f, d) + 0.4 * sine(f * 2.76, d) * expdec(n, tau * 0.5) + 0.2 * sine(f * 5.4, d) * expdec(n, tau * 0.25)) * expdec(n, tau) * env(n, 0.003, 0.01, 1, 0.01, d)


def seq(notes, step, d, fn):
    total = step * len(notes) + d
    out = np.zeros(int(total * SR))
    for i, f in enumerate(notes):
        if f is None:
            continue
        s = fn(f, d)
        st = int(i * step * SR)
        out[st:st + len(s)] += s
    return out


save("heal", delay(seq([523, 659, 784, 1046], 0.06, 0.5, lambda f, d: bell(f, d, 0.25)), 0.12, 0.4, 0.4, 3))
n = int(0.35 * SR)
save("paint", mix(lp(noise(n), 2500) * expdec(n, 0.05), sine(glide(400, 120, 0.35), 0.35) * expdec(n, 0.06) * 0.6,
                  0.4 * bp(noise(n), 300, 1500) * expdec(n, 0.12)))
n = int(0.6 * SR)
save("spray", hp(noise(n), 3000) * env(n, 0.02, 0.1, 0.6, 0.3, 0.2) * 0.7)
save("pickup", seq([880, 1318], 0.07, 0.3, lambda f, d: bell(f, d, 0.15)))
save("throw", whoosh(0.35, 500, 1800, 0.7))
n = int(0.6 * SR)
save("crate_break", mix(*(bp(noise(n), 400, 2500) * expdec(n, 0.03) * np.roll(np.ones(n), int(k * 0.04 * SR)) * (np.arange(n) > k * 0.04 * SR)
                          for k in range(4)), thump(160, 60, 0.4, 0.08, 0.5)))
save("ui_click", mix(sine(1800, 0.04) * expdec(int(0.04 * SR), 0.01), 0.3 * hp(noise(int(0.04 * SR)), 5000) * expdec(int(0.04 * SR), 0.004)), 0.6)
save("ui_hover", sine(1200, 0.03) * expdec(int(0.03 * SR), 0.008), 0.35)
save("countdown", sine(880, 0.18) * env(int(0.18 * SR), 0.005, 0.02, 0.8, 0.08, 0.08), 0.6)
save("go", mix(sine(1320, 0.5), 0.5 * sine(1980, 0.5), 0.3 * square(660, 0.5) * 0.3) * env(int(0.5 * SR), 0.005, 0.05, 0.7, 0.3, 0.15), 0.7)
save("kill", seq([1046, 1568], 0.08, 0.45, lambda f, d: bell(f, d, 0.2)), 0.7)
save("death", mix(saw(glide(400, 80, 0.7), 0.7) * 0.3, sine(glide(300, 60, 0.7), 0.7)) * env(int(0.7 * SR), 0.01, 0.1, 0.6, 0.5, 0.1))
save("ult_ready", delay(seq([523, 784, 1046, 1568], 0.05, 0.4, lambda f, d: bell(f, d, 0.2)), 0.1, 0.4, 0.5, 3), 0.7)
n = int(1.0 * SR)
save("ult_cast", mix(saw(glide(110, 440, 0.5), 0.5) * env(int(0.5 * SR), 0.05, 0.4, 0.3, 0.05) * 0.5,
                     np.concatenate([np.zeros(int(0.35 * SR)), thump(100, 35, 0.65, 0.2, 1.0, 0.5)])))
save("victory", delay(seq([523, 659, 784, 1046, None, 784, 1046], 0.13, 0.6, lambda f, d: mix(bell(f, d, 0.4), 0.3 * saw(f, d) * expdec(int(d * SR), 0.2))), 0.2, 0.3, 0.3, 3))
save("defeat", seq([392, 349, 311, 262], 0.22, 0.8, lambda f, d: mix(sine(f, d), 0.3 * saw(f, d)) * env(int(d * SR), 0.01, 0.2, 0.5, 0.5, 0.1)))
n = int(0.3 * SR)
save("grab", mix(lp(noise(n), 1500) * env(n, 0.005, 0.15, 0.2, 0.1, 0.05), thump(200, 100, 0.2, 0.04, 0.4)))
save("charge", sine(glide(200, 600, 1.0, 1.4), 1.0) * 0.4 + 0.2 * saw(glide(100, 300, 1.0, 1.4), 1.0) * env(int(SR), 0.2, 0.7, 0.5, 0.1), 0.5)
save("step", lp(noise(int(0.08 * SR)), 900) * expdec(int(0.08 * SR), 0.015), 0.35)
save("respawn", delay(seq([392, 523, 784], 0.07, 0.5, lambda f, d: bell(f, d, 0.3)), 0.11, 0.35, 0.35, 3), 0.6)
print("sfx ok")


# ------------------------------------------------------------------ MUSIC
def kick(d=0.4):
    n = int(d * SR)
    return sine(glide(150, 45, d, 0.3), d) * expdec(n, 0.12) + 0.3 * lp(noise(n), 2000) * expdec(n, 0.005)


def snare(d=0.3):
    n = int(d * SR)
    return 0.6 * bp(noise(n), 1500, 8000) * expdec(n, 0.08) + 0.4 * sine(glide(240, 180, d), d) * expdec(n, 0.05)


def hat(d=0.06, open_=False):
    n = int((0.25 if open_ else d) * SR)
    return hp(noise(n), 7000) * expdec(n, 0.09 if open_ else 0.015) * 0.5


def clap(d=0.3):
    n = int(d * SR)
    x = np.zeros(n)
    for k in range(3):
        st = int(k * 0.012 * SR)
        x[st:] += bp(noise(n - st), 1000, 5000) * expdec(n - st, 0.02 if k < 2 else 0.1)
    return x * 0.7


def note(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def pad(freqs, d, cutoff=1800):
    n = int(d * SR)
    x = np.zeros(n)
    for f in freqs:
        for det in (-0.08, 0.0, 0.07):
            x += saw(f * 2 ** (det / 12), d)
    x = lp(x / (len(freqs) * 3), cutoff)
    return x * env(n, d * 0.15, d * 0.2, 0.8, d * 0.3, d * 0.35)


def place(buf, s, t):
    st = int(t * SR)
    e = min(len(buf), st + len(s))
    if st < len(buf):
        buf[st:e] += s[:e - st]


def make_track(bpm, bars, chords, bassline, drums, lead, name, cutoff=1800, swing=0.0, pad_gain=0.35, lead_gain=0.25):
    beat = 60.0 / bpm
    total = bars * 4 * beat
    L = int(total * SR) + SR
    buf_d = np.zeros(L); buf_b = np.zeros(L); buf_p = np.zeros(L); buf_l = np.zeros(L)
    for bar in range(bars):
        ch = chords[bar % len(chords)]
        t0 = bar * 4 * beat
        place(buf_p, pad([note(m) for m in ch], 4 * beat, cutoff), t0)
        for i, step in enumerate(bassline):
            if step is None:
                continue
            m = ch[0] - 12 + step
            d = beat / 2 * 0.9
            s = saw(note(m), d) * 0.6 + square(note(m) / 2, d) * 0.4
            s = lp(s, 700) * env(len(s), 0.005, d * 0.5, 0.5, d * 0.4)
            place(buf_b, s, t0 + i * beat / 2)
        for i in range(16):
            tt = t0 + i * beat / 4 + (swing * beat / 4 if i % 2 else 0)
            pat = drums
            if pat["k"][i]:
                place(buf_d, kick(), tt)
            if pat["s"][i]:
                place(buf_d, snare() if pat.get("clap") is None else clap(), tt)
            if pat["h"][i]:
                place(buf_d, hat(open_=(pat["h"][i] == 2)), tt)
        if lead and bar % 2 == 1:
            for i, step in enumerate(lead):
                if step is None:
                    continue
                m = ch[0] + 12 + step
                d = beat / 2
                s = (square(note(m), d, 0.25) * 0.5 + saw(note(m) * 1.005, d) * 0.5)
                s = lp(s, 3500) * env(len(s), 0.005, d * 0.3, 0.4, d * 0.5)
                place(buf_l, s, t0 + i * beat / 2)
    buf_l = delay(buf_l, beat * 0.75, 0.35, 0.5, 3)[:L]
    out = norm(buf_d, 0.9) * 0.55 + norm(buf_b, 0.9) * 0.4 + norm(buf_p, 0.9) * pad_gain + norm(buf_l + 1e-9, 0.9) * lead_gain
    out = out[:int(total * SR)]
    # gentle soft clip
    out = np.tanh(out * 1.2)
    xf = int(0.01 * SR)
    out[:xf] *= np.linspace(0, 1, xf)
    out[-xf:] *= np.linspace(1, 0, xf)
    stereo = np.stack([out, out], 1)
    wavfile.write(os.path.join(OUT, name + ".wav"), SR, (norm(stereo, 0.85) * 32767).astype(np.int16))


X, o = 1, 0
battle_drums = dict(
    k=[1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 0],
    s=[0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0],
    h=[1, 1, 2, 1, 1, 1, 2, 1, 1, 1, 2, 1, 1, 1, 2, 1])
make_track(128, 16, [[57, 60, 64], [53, 57, 60], [55, 59, 62], [52, 55, 59]],
           [0, 0, 12, 0, 0, 12, 0, 7], battle_drums, [0, 3, 7, 10, 12, 10, 7, None], "music_battle", cutoff=2400)
menu_drums = dict(
    k=[1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0],
    s=[0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0],
    h=[1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 1], clap=True)
make_track(96, 12, [[60, 64, 67, 71], [57, 60, 64, 67], [53, 57, 60, 64], [55, 59, 62, 65]],
           [0, None, 0, None, 7, None, 5, None], menu_drums, [7, None, 4, None, 2, 0, None, None], "music_menu",
           cutoff=1400, swing=0.15, pad_gain=0.5, lead_gain=0.18)
print("music ok")
