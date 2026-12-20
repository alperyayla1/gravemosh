# RUCKUS v2 ses paketi: Kenney (CC0) efektlerinden ve OpenGameArt (CC0) metal muziklerinden oyun seslerini uretir.
# python -I gen_audio_v2.py <kenney_dir> <oga_dir> <out_dir>
import sys, os, glob
import numpy as np
import soundfile as sf

KEN, OGA, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
SR = 44100
rng = np.random.default_rng(7)


def load(rel):
    p = os.path.join(KEN, rel)
    d, sr = sf.read(p, dtype="float32", always_2d=True)
    d = d.mean(axis=1)
    if sr != SR:
        idx = np.arange(0, len(d), sr / SR)
        d = np.interp(idx, np.arange(len(d)), d).astype(np.float32)
    return d


def K(pack, name):
    return load(os.path.join("x_" + pack, "Audio", name + ".ogg"))


def mix(*parts):
    n = max(len(p) + int(o * SR) for p, g, o in parts)
    y = np.zeros(n, np.float32)
    for p, g, o in parts:
        s = int(o * SR)
        y[s:s + len(p)] += p * g
    return y


def norm(y, peak=0.85):
    m = np.max(np.abs(y)) + 1e-9
    return (y / m * peak).astype(np.float32)


def trim(y, sec, fade=0.05):
    y = y[:int(sec * SR)].copy()
    f = int(fade * SR)
    if len(y) > f:
        y[-f:] *= np.linspace(1, 0, f)
    return y


def lowpass(y, cutoff):
    a = np.exp(-2 * np.pi * cutoff / SR)
    out = np.empty_like(y); z = 0.0
    for i, v in enumerate(y):
        z = (1 - a) * v + a * z
        out[i] = z
    return out


def whoosh(dur, f0, f1, f2, gain=1.0, seed=0):
    r = np.random.default_rng(seed)
    n = int(dur * SR)
    x = r.standard_normal(n).astype(np.float32)
    t = np.linspace(0, 1, n)
    fc = np.where(t < 0.45, f0 + (f1 - f0) * (t / 0.45), f1 + (f2 - f1) * ((t - 0.45) / 0.55))
    out = np.empty(n, np.float32); lo = 0.0; lo2 = 0.0
    for i in range(n):
        a = np.exp(-2 * np.pi * fc[i] / SR)
        lo = (1 - a) * x[i] + a * lo
        b = np.exp(-2 * np.pi * fc[i] * 0.35 / SR)
        lo2 = (1 - b) * x[i] + b * lo2
        out[i] = lo - lo2
    env = np.sin(np.pi * np.clip(t, 0, 1)) ** 1.6
    return norm(out * env, 0.8 * gain)


def save(name, y, peak=0.85):
    os.makedirs(OUT, exist_ok=True)
    sf.write(os.path.join(OUT, name + ".wav"), norm(y, peak), SR, subtype="PCM_16")


def variants(name, ys, peak=0.85):
    save(name, ys[0], peak)
    for i, y in enumerate(ys[1:], 1):
        save("%s__%d" % (name, i), y, peak)


imp = lambda n: K("impact-sounds", n)
ui = lambda n: K("interface-sounds", n)
rpg = lambda n: K("rpg-audio", n)
sci = lambda n: K("sci-fi-sounds", n)

# ---- hits
variants("hit_light", [mix((imp("impactPunch_medium_%03d" % i), 1, 0), (imp("impactSoft_medium_%03d" % i), 0.5, 0)) for i in range(5)])
variants("hit_heavy", [mix((imp("impactPunch_heavy_%03d" % i), 1, 0), (imp("impactSoft_heavy_%03d" % i), 0.7, 0),
                           (sci("lowFrequency_explosion_000")[:int(0.35 * SR)], 0.35, 0)) for i in range(5)], 0.9)
variants("hit_blade", [mix((imp("impactMetal_medium_%03d" % i), 0.8, 0), (imp("impactPunch_medium_%03d" % i), 0.8, 0)) for i in range(5)])
save("block", mix((imp("impactPlate_heavy_000"), 1, 0), (imp("impactMetal_heavy_001"), 0.6, 0)))
variants("step", [imp("footstep_concrete_%03d" % i) for i in range(5)], 0.6)
save("land", mix((imp("impactSoft_heavy_001"), 1, 0), (imp("footstep_concrete_002"), 0.6, 0)), 0.7)
save("crate_break", mix((imp("impactWood_heavy_000"), 1, 0), (imp("impactPlank_medium_001"), 0.8, 0.03), (imp("impactWood_medium_002"), 0.6, 0.08)))
save("slam", mix((imp("impactPunch_heavy_002"), 1, 0), (trim(sci("lowFrequency_explosion_000"), 1.3), 0.9, 0), (imp("impactMining_001"), 0.5, 0.02)), 0.95)
save("explosion", mix((sci("explosionCrunch_000"), 1, 0), (trim(sci("lowFrequency_explosion_001"), 1.6), 0.9, 0)), 0.95)
save("grab", mix((rpg("cloth2"), 1, 0), (imp("impactSoft_medium_001"), 0.6, 0)))
save("throw", whoosh(0.35, 300, 1400, 500, 1.0, 11))
save("pickup", mix((ui("confirmation_002"), 1, 0), (rpg("metalClick"), 0.4, 0)), 0.7)
save("heal", mix((ui("maximize_006"), 0.8, 0), (sci("forceField_001"), 0.6, 0)), 0.7)

# ---- swings (synth whooshes, heavier for big weapons)
variants("swing_light", [whoosh(0.26, 500, 2200, 700, 1, s) for s in range(3)], 0.6)
variants("swing_heavy", [mix((whoosh(0.42, 180, 900, 250, 1, 10 + s), 1, 0), (rpg("chop"), 0.25, 0.25)) for s in range(3)], 0.75)

# ---- match flow: church bells for kills, countdown and the start
save("kill", trim(imp("impactBell_heavy_001"), 2.2, 0.6), 0.8)
save("death", mix((imp("impactSoft_heavy_003"), 1, 0), (trim(imp("impactBell_heavy_004"), 1.8, 0.6), 0.5, 0.05)), 0.75)
save("countdown", trim(imp("impactBell_heavy_002"), 0.9, 0.3), 0.6)
save("go", mix((trim(imp("impactBell_heavy_000"), 2.5, 0.8), 1, 0), (imp("impactMetal_heavy_002"), 0.6, 0)), 0.9)
save("respawn", mix((sci("forceField_002"), 0.8, 0), (imp("impactBell_heavy_003")[:int(0.6 * SR)], 0.3, 0)), 0.6)

# ---- UI
save("ui_click", mix((ui("click_002"), 1, 0), (rpg("metalClick"), 0.5, 0)), 0.6)
save("ui_hover", ui("tick_002"), 0.35)

# ---- music (CC0, OpenGameArt)
for src, dst in (("Short_Theme_V2.wav", "music_menu"), ("boss_battle_9_metal_loop.wav", "music_battle"),
                 ("fight_for_better_future.wav", "music_battle__1")):
    d, sr = sf.read(os.path.join(OGA, src), dtype="float32", always_2d=True)
    sf.write(os.path.join(OUT, dst + ".wav"), norm(d, 0.9), sr, subtype="PCM_16")
print("OK")
