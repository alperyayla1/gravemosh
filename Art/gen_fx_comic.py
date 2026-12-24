# GRAVEMOSH çizgi roman tarzı vuruş dokuları: patlama yıldızları, savurma izi, hız çizgileri, kombo penası.
# python gen_fx_comic.py  -> Assets/Ruckus/Resources/FX/fx_pow_*.png, fx_slash.png, fx_lines.png ve Resources/UI/combo_pick.png
import math
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FX = os.path.join(ROOT, "Assets", "Ruckus", "Resources", "FX")
UI = os.path.join(ROOT, "Assets", "Ruckus", "Resources", "UI")
rnd = np.random.default_rng(11)
SS = 3


def burst_pts(c, r_out, r_in, n, jag, seed):
    r = np.random.default_rng(seed)
    pts = []
    for i in range(n * 2):
        a = i * math.pi / n + r.uniform(-0.09, 0.09)
        k = r_out * r.uniform(1 - jag, 1.0) if i % 2 == 0 else r_in * r.uniform(0.9, 1.1)
        pts.append((c + math.cos(a) * k, c + math.sin(a) * k))
    return pts


def pow_star(name, ink, outer, mid, core, seed, size=256):
    """A jagged comic burst in four flat layers: ink outline, colour, light colour, white-hot core."""
    s = size * SS
    im = Image.new("RGBA", (s, s), ink + (0,))
    d = ImageDraw.Draw(im)
    c = s / 2
    base = burst_pts(c, s * 0.485, s * 0.27, 11, 0.3, seed)

    def scaled(k):
        return [(c + (x - c) * k, c + (y - c) * k) for x, y in base]

    d.polygon(scaled(1.0), fill=ink + (255,))
    # thinner than plain scaling, so the ink line keeps an even width at the tips
    d.polygon([(c + (x - c) * 0.9, c + (y - c) * 0.9) for x, y in base], fill=outer + (255,))
    d.polygon(scaled(0.68), fill=mid + (255,))
    d.polygon(scaled(0.42), fill=core + (255,))
    im.resize((size, size), Image.LANCZOS).save(os.path.join(FX, name + ".png"))


def slash(size=(512, 128)):
    """u: along the swing (head at the right), v: inner -> outer edge. Grey = tint, white streaks, broken brush tail."""
    w, h = size
    u = np.linspace(0, 1, w)[None, :].repeat(h, 0)
    v = np.linspace(0, 1, h)[:, None].repeat(w, 1)
    lanes = 26
    lane = np.clip((v * lanes).astype(int), 0, lanes - 1)
    start = rnd.uniform(0.0, 0.55, lanes) * (1 - np.abs(np.linspace(-1, 1, lanes)) * 0.3)
    alpha = np.clip((u - start[lane]) / 0.16, 0, 1)
    body = np.clip(np.sin(np.clip(v, 0, 1) * math.pi) * 3.2, 0, 1)
    alpha = alpha * body
    hot = np.clip(1.15 - np.abs(v - 0.66) / 0.17, 0, 1) * np.clip((u - 0.25) / 0.35, 0, 1)
    edge = np.clip(1 - np.abs(v - 0.93) / 0.07, 0, 1) * 0.35
    lum = np.clip(0.74 + hot * 0.6 - edge, 0, 1)
    a = (np.clip(alpha, 0, 1) * 255).astype(np.uint8)
    g = (lum * 255).astype(np.uint8)
    im = Image.fromarray(np.dstack([g, g, g, a]), "RGBA").filter(ImageFilter.GaussianBlur(0.8))
    im.transpose(Image.FLIP_TOP_BOTTOM).save(os.path.join(FX, "fx_slash.png"))


def lines(size=256):
    """Radial speed lines around an impact."""
    s = size * SS
    im = Image.new("RGBA", (s, s), (255, 255, 255, 0))
    d = ImageDraw.Draw(im)
    c = s / 2
    for i in range(20):
        a = i * math.tau / 20 + rnd.uniform(-0.1, 0.1)
        r0, r1 = s * rnd.uniform(0.24, 0.34), s * rnd.uniform(0.38, 0.49)
        wd = rnd.uniform(0.012, 0.035)
        d.polygon([(c + math.cos(a - wd) * r0, c + math.sin(a - wd) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1),
                   (c + math.cos(a + wd) * r0, c + math.sin(a + wd) * r0)], fill=(255, 255, 255, 255))
    im.resize((size, size), Image.LANCZOS).save(os.path.join(FX, "fx_lines.png"))


def pick(size=256):
    """Combo badge: a guitar pick (white, tinted in game) with an ink outline."""
    s = size * SS
    yy, xx = np.mgrid[0:s, 0:s] / s * 2 - 1

    def sdf(scale):
        scale *= 0.94
        x, y = xx / scale, (yy + 0.16) / scale
        # rounded triangle, tip down
        k = math.sqrt(3)
        r = 0.42
        px, py = np.abs(x) - r, -y + r / k
        m = px + k * py > 0
        qx = np.where(m, (px - k * py) / 2, px)
        qy = np.where(m, (-k * px - py) / 2, py)
        qx = qx - np.clip(qx, -2 * r, 0)
        return -np.sqrt(qx ** 2 + qy ** 2) * np.sign(qy) - 0.42

    ink = sdf(1.0) < 0
    body = sdf(0.9) < 0
    shine = (sdf(0.78) < 0) & (yy > 0.18 + 0.12 * xx)
    im = np.zeros((s, s, 4), np.uint8)
    im[ink] = (36, 24, 56, 255)
    im[body] = (225, 225, 225, 255)
    im[shine & body] = (255, 255, 255, 255)
    Image.fromarray(im, "RGBA").transpose(Image.FLIP_TOP_BOTTOM).resize((size, size), Image.LANCZOS).save(os.path.join(UI, "combo_pick.png"))


pow_star("fx_pow_tok", (92, 16, 34), (255, 84, 34), (255, 206, 54), (255, 255, 236), 3)
pow_star("fx_pow_vol", (22, 34, 110), (38, 150, 255), (128, 240, 255), (255, 255, 255), 8)
pow_star("fx_pow_sir", (70, 16, 104), (226, 64, 196), (255, 176, 222), (255, 255, 246), 14)
pow_star("fx_pow_mob", (26, 58, 24), (104, 190, 44), (220, 255, 96), (255, 255, 230), 21)
slash()
lines()
pick()
print("ok")
