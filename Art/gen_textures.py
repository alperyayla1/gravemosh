# RUCKUS - 2D cizimler: yetenek ikonlari, grafitiler, posterler, billboardlar, parcacik dokulari.
# python gen_textures.py
import os, math, random
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX = os.path.join(ROOT, "Assets", "Ruckus", "Textures")
RES = os.path.join(ROOT, "Assets", "Ruckus", "Resources")
REN = os.path.join(RES, "Renders")
FONT = r"C:\Windows\Fonts\impact.ttf"
FONT2 = r"C:\Windows\Fonts\ariblk.ttf"
os.makedirs(os.path.join(RES, "Icons"), exist_ok=True)
os.makedirs(os.path.join(TEX, "Decals"), exist_ok=True)
os.makedirs(os.path.join(RES, "FX"), exist_ok=True)
os.makedirs(os.path.join(RES, "UI"), exist_ok=True)


def hx(h, a=255):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (a,)


def font(sz, f=FONT):
    return ImageFont.truetype(f, sz)


# =========================================================== ICONS
S = 512  # supersampled


def icon_base(c1, c2):
    im = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    g = np.zeros((S, S, 4), np.uint8)
    yy, xx = np.mgrid[0:S, 0:S]
    t = (yy / S)[..., None]
    a = np.array(hx(c1), float); b = np.array(hx(c2), float)
    col = a * (1 - t) + b * t
    g[...] = col.astype(np.uint8)
    grad = Image.fromarray(g, "RGBA")
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).rounded_rectangle((16, 16, S - 16, S - 16), 90, fill=255)
    im.paste(grad, (0, 0), mask)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((16, 16, S - 16, S - 16), 90, outline=(255, 255, 255, 200), width=14)
    # gloss
    gl = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(gl).ellipse((-120, -300, S + 120, 230), fill=(255, 255, 255, 38))
    im = Image.alpha_composite(im, Image.composite(gl, Image.new("RGBA", (S, S), (0, 0, 0, 0)), mask))
    return im


def poly(d, pts, fill=(255, 255, 255, 255), outline=None, width=0):
    d.polygon([(x * S, y * S) for x, y in pts], fill=fill, outline=outline, width=width)


def star(cx, cy, r1, r2, n=8, rot=0):
    pts = []
    for i in range(n * 2):
        a = rot + i * math.pi / n
        r = r1 if i % 2 == 0 else r2
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


W = (255, 255, 255, 255)
SH = (20, 10, 40, 150)


def sym_draw(name, d):
    """Symbols drawn in normalized coords (0..1)."""
    def P(pts, fill=W):
        poly(d, pts, fill)

    def E(x0, y0, x1, y1, fill=W, width=0, outline=None):
        d.ellipse((x0 * S, y0 * S, x1 * S, y1 * S), fill=fill, outline=outline, width=width)

    def R(x0, y0, x1, y1, r=0.05, fill=W):
        d.rounded_rectangle((x0 * S, y0 * S, x1 * S, y1 * S), int(r * S), fill=fill)

    def L(pts, w=0.05, fill=W):
        d.line([(x * S, y * S) for x, y in pts], fill=fill, width=int(w * S), joint="curve")

    if name == "fist":
        R(0.28, 0.32, 0.72, 0.7, 0.09)
        for i in range(4):
            R(0.3 + i * 0.105, 0.26, 0.39 + i * 0.105, 0.42, 0.04)
        R(0.22, 0.44, 0.4, 0.58, 0.05)
        L([(0.36, 0.5), (0.62, 0.5)], 0.02, (0, 0, 0, 90))
        R(0.36, 0.68, 0.66, 0.8, 0.03)
    elif name == "bigfist":
        sym_draw("fist", d)
        for a in range(0, 360, 45):
            x = 0.5 + math.cos(math.radians(a)) * 0.42; y = 0.5 + math.sin(math.radians(a)) * 0.42
            L([(0.5 + math.cos(math.radians(a)) * 0.34, 0.5 + math.sin(math.radians(a)) * 0.34), (x, y)], 0.03)
    elif name == "shoulder":
        P([(0.18, 0.62), (0.5, 0.3), (0.72, 0.34), (0.82, 0.5), (0.6, 0.72), (0.3, 0.76)])
        for i in range(3):
            L([(0.08, 0.45 + i * 0.1), (0.28, 0.45 + i * 0.1)], 0.035)
    elif name == "quake":
        P([(0.1, 0.72), (0.9, 0.72), (0.9, 0.82), (0.1, 0.82)])
        P([(0.3, 0.72), (0.42, 0.55), (0.5, 0.68), (0.58, 0.5), (0.7, 0.72)])
        for a in (-1, 1):
            L([(0.5 + a * 0.12, 0.42), (0.5 + a * 0.32, 0.24)], 0.04)
        L([(0.5, 0.4), (0.5, 0.16)], 0.04)
    elif name == "meteor":
        E(0.42, 0.5, 0.78, 0.86)
        P([(0.44, 0.58), (0.12, 0.14), (0.3, 0.12), (0.56, 0.52)])
        P([(0.6, 0.5), (0.46, 0.08), (0.6, 0.1), (0.7, 0.5)])
    elif name == "rock":
        P([(0.2, 0.7), (0.26, 0.4), (0.42, 0.26), (0.66, 0.3), (0.8, 0.5), (0.76, 0.74), (0.45, 0.8)])
        L([(0.42, 0.26), (0.48, 0.5), (0.76, 0.74)], 0.025, (0, 0, 0, 110))
        L([(0.48, 0.5), (0.26, 0.6)], 0.025, (0, 0, 0, 110))
    elif name == "knife":
        P([(0.24, 0.78), (0.66, 0.22), (0.8, 0.16), (0.74, 0.32), (0.32, 0.84)])
        R(0.16, 0.74, 0.34, 0.9, 0.03)
    elif name == "dagger2":
        P([(0.2, 0.8), (0.6, 0.2), (0.72, 0.16), (0.68, 0.28), (0.28, 0.86)])
        P([(0.8, 0.8), (0.4, 0.2), (0.28, 0.16), (0.32, 0.28), (0.72, 0.86)])
    elif name == "blink":
        for i, a in enumerate((90, 160, 230)):
            E(0.14 + i * 0.12, 0.38, 0.32 + i * 0.12, 0.62, fill=(255, 255, 255, a))
        P([(0.5, 0.3), (0.86, 0.5), (0.5, 0.7), (0.58, 0.5)])
    elif name == "smoke":
        for (x, y, r) in ((0.35, 0.55, 0.17), (0.55, 0.45, 0.2), (0.68, 0.6, 0.15), (0.45, 0.65, 0.14)):
            E(x - r, y - r, x + r, y + r)
        E(0.36, 0.4, 0.46, 0.5, fill=(0, 0, 0, 120))
    elif name == "spin":
        for i in range(4):
            a = i * math.pi / 2
            pts = [(0.5 + math.cos(a + t * 1.3) * (0.1 + t * 0.32), 0.5 + math.sin(a + t * 1.3) * (0.1 + t * 0.32))
                   for t in np.linspace(0, 1, 12)]
            L(pts, 0.05)
            P([(pts[-1][0] + math.cos(a + 1.3 + 1.57) * 0.06, pts[-1][1] + math.sin(a + 1.3 + 1.57) * 0.06),
               (pts[-1][0] + math.cos(a + 1.3) * 0.1, pts[-1][1] + math.sin(a + 1.3) * 0.1),
               (pts[-1][0] - math.cos(a + 1.3 + 1.57) * 0.06, pts[-1][1] - math.sin(a + 1.3 + 1.57) * 0.06)])
    elif name == "eye_cross":
        E(0.18, 0.36, 0.82, 0.64)
        E(0.4, 0.4, 0.6, 0.6, fill=(0, 0, 0, 170))
        L([(0.2, 0.8), (0.8, 0.2)], 0.06)
    elif name == "bolt":
        P([(0.56, 0.1), (0.26, 0.56), (0.48, 0.56), (0.4, 0.9), (0.74, 0.42), (0.52, 0.42), (0.62, 0.1)])
    elif name == "orb":
        E(0.26, 0.26, 0.74, 0.74)
        E(0.34, 0.32, 0.5, 0.46, fill=(255, 255, 255, 120))
        for a in range(0, 360, 60):
            r = math.radians(a)
            L([(0.5 + math.cos(r) * 0.27, 0.5 + math.sin(r) * 0.27), (0.5 + math.cos(r + 0.3) * 0.4, 0.5 + math.sin(r + 0.3) * 0.4),
               (0.5 + math.cos(r + 0.1) * 0.46, 0.5 + math.sin(r + 0.1) * 0.46)], 0.025)
    elif name == "dashbolt":
        for i in range(3):
            L([(0.12, 0.35 + i * 0.15), (0.4, 0.35 + i * 0.15)], 0.035, (255, 255, 255, 120 + i * 60))
        P([(0.62, 0.16), (0.44, 0.52), (0.58, 0.52), (0.5, 0.86), (0.82, 0.42), (0.66, 0.42), (0.74, 0.16)])
    elif name == "storm":
        for (x, y, r) in ((0.32, 0.36, 0.14), (0.52, 0.3, 0.18), (0.7, 0.38, 0.13)):
            E(x - r, y - r, x + r, y + r)
        R(0.2, 0.34, 0.82, 0.48, 0.05)
        P([(0.44, 0.5), (0.34, 0.72), (0.44, 0.72), (0.38, 0.92), (0.58, 0.64), (0.48, 0.64), (0.54, 0.5)])
        P([(0.68, 0.5), (0.62, 0.64), (0.7, 0.64), (0.66, 0.78), (0.78, 0.6), (0.72, 0.6), (0.76, 0.5)])
    elif name == "chain":
        for i in range(3):
            E(0.18 + i * 0.2, 0.36 - i * 0.06, 0.44 + i * 0.2, 0.62 - i * 0.06, outline=W, width=int(0.06 * S), fill=None)
    elif name == "glove":
        R(0.26, 0.24, 0.74, 0.66, 0.16)
        E(0.18, 0.4, 0.38, 0.6)
        R(0.32, 0.62, 0.68, 0.84, 0.04, (255, 255, 255, 220))
        L([(0.36, 0.72), (0.64, 0.72)], 0.02, (0, 0, 0, 120))
    elif name == "uppercut":
        sym_draw("glove", d) if False else None
        R(0.36, 0.42, 0.7, 0.74, 0.12)
        E(0.3, 0.52, 0.44, 0.66)
        P([(0.5, 0.06), (0.74, 0.32), (0.58, 0.32), (0.58, 0.4), (0.42, 0.4), (0.42, 0.32), (0.26, 0.32)])
    elif name == "grab":
        R(0.22, 0.36, 0.5, 0.62, 0.08)
        for i in range(4):
            R(0.48, 0.34 + i * 0.07, 0.72 - i * 0.03, 0.39 + i * 0.07, 0.025)
        L([(0.62, 0.2), (0.82, 0.12)], 0.04)
        L([(0.66, 0.74), (0.86, 0.84)], 0.04)
        P([(0.74, 0.62), (0.92, 0.8), (0.72, 0.86)])
    elif name == "ko":
        d.text((0.5 * S, 0.52 * S), "KO", font=font(int(0.46 * S)), fill=W, anchor="mm", stroke_width=10,
               stroke_fill=(0, 0, 0, 120))
        for a in range(0, 360, 30):
            r = math.radians(a)
            L([(0.5 + math.cos(r) * 0.36, 0.5 + math.sin(r) * 0.36), (0.5 + math.cos(r) * 0.46, 0.5 + math.sin(r) * 0.46)], 0.03)
    elif name == "rhythm":
        for i in range(5):
            h = [0.2, 0.35, 0.5, 0.35, 0.25][i]
            R(0.18 + i * 0.13, 0.75 - h, 0.28 + i * 0.13, 0.75, 0.03)
        L([(0.15, 0.8), (0.85, 0.8)], 0.03)
    elif name == "blob":
        E(0.3, 0.3, 0.7, 0.7)
        for (x, y, r) in ((0.25, 0.3, 0.07), (0.74, 0.34, 0.06), (0.7, 0.74, 0.08), (0.28, 0.72, 0.05), (0.5, 0.18, 0.05)):
            E(x - r, y - r, x + r, y + r)
    elif name == "bomb":
        E(0.24, 0.32, 0.72, 0.8)
        R(0.44, 0.22, 0.58, 0.34, 0.02)
        L([(0.52, 0.22), (0.6, 0.12), (0.72, 0.14)], 0.03)
        P(star(0.76, 0.14, 0.08, 0.03, 6))
        E(0.32, 0.4, 0.44, 0.52, fill=(255, 255, 255, 110))
    elif name == "slow":
        E(0.22, 0.52, 0.78, 0.78)
        for (x, y) in ((0.3, 0.5), (0.5, 0.44), (0.7, 0.5)):
            R(x - 0.04, y - 0.2, x + 0.04, y + 0.02, 0.04)
        L([(0.2, 0.9), (0.8, 0.9)], 0.035)
    elif name == "heal":
        R(0.4, 0.18, 0.6, 0.82, 0.04)
        R(0.18, 0.4, 0.82, 0.6, 0.04)
    elif name == "spray":
        R(0.34, 0.36, 0.6, 0.86, 0.06)
        R(0.4, 0.26, 0.54, 0.38, 0.02)
        R(0.44, 0.18, 0.5, 0.28, 0.01)
        for (x, y) in ((0.64, 0.16), (0.72, 0.22), (0.78, 0.12), (0.84, 0.26), (0.7, 0.32), (0.86, 0.18)):
            E(x - 0.025, y - 0.025, x + 0.025, y + 0.025)
        L([(0.36, 0.6), (0.58, 0.6)], 0.03, (0, 0, 0, 100))
    elif name == "festival":
        P(star(0.5, 0.5, 0.42, 0.18, 8))
        E(0.36, 0.36, 0.64, 0.64, fill=(0, 0, 0, 90))
        R(0.45, 0.4, 0.55, 0.6, 0.02)
        R(0.4, 0.45, 0.6, 0.55, 0.02)
    elif name == "aura":
        for r, a in ((0.4, 90), (0.3, 150), (0.2, 255)):
            E(0.5 - r, 0.5 - r, 0.5 + r, 0.5 + r, outline=(255, 255, 255, a), width=int(0.04 * S), fill=None)
        R(0.46, 0.4, 0.54, 0.6, 0.02)
        R(0.4, 0.46, 0.6, 0.54, 0.02)
    elif name == "armor":
        P([(0.5, 0.12), (0.82, 0.24), (0.78, 0.56), (0.5, 0.88), (0.22, 0.56), (0.18, 0.24)])
        P([(0.5, 0.24), (0.7, 0.32), (0.68, 0.54), (0.5, 0.76)], (0, 0, 0, 80))
    elif name == "backstab":
        P([(0.24, 0.78), (0.66, 0.22), (0.8, 0.16), (0.74, 0.32), (0.32, 0.84)])
        E(0.56, 0.56, 0.86, 0.86, fill=(0, 0, 0, 0), outline=W, width=int(0.035 * S))
        L([(0.71, 0.6), (0.71, 0.82)], 0.035)
        L([(0.6, 0.71), (0.82, 0.71)], 0.035)
    elif name == "static":
        for i in range(4):
            a = i * math.pi / 2 + 0.4
            x, y = 0.5 + math.cos(a) * 0.3, 0.5 + math.sin(a) * 0.3
            E(x - 0.08, y - 0.08, x + 0.08, y + 0.08)
        L([(0.26, 0.4), (0.4, 0.5), (0.36, 0.6), (0.56, 0.7), (0.7, 0.58)], 0.035)
    elif name == "beam":
        R(0.1, 0.42, 0.9, 0.58, 0.08)
        R(0.1, 0.46, 0.9, 0.54, 0.04, (255, 255, 255, 255))
        for i in range(5):
            x = 0.18 + i * 0.16
            L([(x, 0.3), (x + 0.04, 0.38)], 0.025)
            L([(x, 0.7), (x + 0.04, 0.62)], 0.025)
    elif name == "paintbomb":
        sym_draw("blob", d)
    else:
        E(0.3, 0.3, 0.7, 0.7)


def make_icon(fname, sym, c1, c2):
    im = icon_base(c1, c2)
    shadow = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    sym_draw(sym, ImageDraw.Draw(shadow))
    sh = shadow.split()[3].point(lambda v: v * 0.55)
    dark = Image.new("RGBA", (S, S), (25, 10, 45, 255))
    dark.putalpha(sh)
    dark = dark.transform((S, S), Image.AFFINE, (1, 0, -10, 0, 1, -14))
    im = Image.alpha_composite(im, dark)
    im = Image.alpha_composite(im, shadow)
    im = im.resize((128, 128), Image.LANCZOS)
    im.save(os.path.join(RES, "Icons", fname + ".png"))


HERO_ICONS = {
    "Granit": ("#ff7a1a", "#7a2a00", [("P", "armor"), ("L", "fist"), ("H", "meteor"), ("Q", "shoulder"), ("E", "quake"), ("R", "rock")]),
    "Vex": ("#ff2bd6", "#3a0c4a", [("P", "backstab"), ("L", "dagger2"), ("H", "knife"), ("Q", "blink"), ("E", "smoke"), ("R", "spin")]),
    "Volt": ("#38e8ff", "#0b2a6b", [("P", "static"), ("L", "bolt"), ("H", "beam"), ("Q", "orb"), ("E", "dashbolt"), ("R", "storm")]),
    "Kobra": ("#2fe08a", "#0a4a2a", [("P", "rhythm"), ("L", "glove"), ("H", "bigfist"), ("Q", "uppercut"), ("E", "grab"), ("R", "ko")]),
    "Nova": ("#ff4f9a", "#3a1060", [("P", "aura"), ("L", "blob"), ("H", "bomb"), ("Q", "slow"), ("E", "heal"), ("R", "festival")]),
}
for hero, (c1, c2, lst) in HERO_ICONS.items():
    for slot, sym in lst:
        make_icon("Icon_%s_%s" % (hero, slot), sym, c1, c2)
for (n, sym, c1, c2) in (("Icon_Dash", "blink", "#9aa7ff", "#2a2f6b"), ("Icon_Block", "armor", "#c8c8d8", "#3a3a4a"),
                         ("Icon_Throw", "bomb", "#ffb347", "#6b3a00"), ("Icon_Jump", "uppercut", "#9aa7ff", "#2a2f6b")):
    make_icon(n, sym, c1, c2)
print("icons ok")


# =========================================================== GRAFFITI
def drips(d, x0, x1, ybase, color, n, rnd, maxlen=90):
    for _ in range(n):
        x = rnd.uniform(x0, x1)
        L = rnd.uniform(15, maxlen)
        w = rnd.uniform(6, 14)
        d.rounded_rectangle((x - w / 2, ybase - 10, x + w / 2, ybase + L), int(w / 2), fill=color)
        d.ellipse((x - w * 0.8, ybase + L - w * 0.8, x + w * 0.8, ybase + L + w * 0.8), fill=color)


def graffiti(fname, text, cols, outline, bg_splats, seed, w=1024, h=512, sz=230, rot=-6):
    rnd = random.Random(seed)
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for _ in range(bg_splats):
        c = hx(rnd.choice(cols), 150)
        x, y, r = rnd.uniform(80, w - 80), rnd.uniform(80, h - 80), rnd.uniform(40, 120)
        d.ellipse((x - r, y - r * 0.6, x + r, y + r * 0.6), fill=c)
        for k in range(8):
            a = rnd.uniform(0, math.tau); rr = r * rnd.uniform(1.0, 1.6); s = rnd.uniform(4, 14)
            d.ellipse((x + math.cos(a) * rr - s, y + math.sin(a) * rr * 0.6 - s, x + math.cos(a) * rr + s, y + math.sin(a) * rr * 0.6 + s), fill=c)
    f = font(sz)
    txt = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    td = ImageDraw.Draw(txt)
    td.text((w / 2 + 14, h / 2 + 16), text, font=f, anchor="mm", fill=hx("#120a20"), stroke_width=26, stroke_fill=hx("#120a20"))
    td.text((w / 2, h / 2), text, font=f, anchor="mm", fill=hx(outline), stroke_width=22, stroke_fill=hx(outline))
    # gradient fill
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).text((w / 2, h / 2), text, font=f, anchor="mm", fill=255)
    grad = np.zeros((h, w, 4), np.uint8)
    t = np.linspace(0, 1, h)[:, None]
    a = np.array(hx(cols[0]), float); b = np.array(hx(cols[1]), float)
    grad[...] = (a * (1 - t[..., None]) + b * t[..., None]).astype(np.uint8)
    gi = Image.fromarray(grad, "RGBA")
    txt.paste(gi, (0, 0), mask)
    # highlights
    hl = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ImageDraw.Draw(hl).text((w / 2 - 6, h / 2 - 8), text, font=f, anchor="mm", fill=(255, 255, 255, 70))
    hl = ImageChops.multiply(hl, Image.merge("RGBA", (mask, mask, mask, mask)))
    txt = Image.alpha_composite(txt, hl)
    bbox = mask.getbbox() or (0, 0, w, h)
    dd = ImageDraw.Draw(txt)
    drips(dd, bbox[0] + 20, bbox[2] - 20, bbox[3] - 8, hx(cols[1]), 9, rnd)
    txt = txt.rotate(rot, resample=Image.BICUBIC, center=(w / 2, h / 2))
    im = Image.alpha_composite(im, txt)
    # stars/sparkles
    d = ImageDraw.Draw(im)
    for _ in range(6):
        x, y = rnd.uniform(40, w - 40), rnd.uniform(30, h - 30)
        d.polygon(star(x, y, rnd.uniform(18, 34), 7, 4), fill=(255, 255, 255, 230))
    im.save(os.path.join(TEX, "Decals", fname + ".png"))


def star(cx, cy, r1, r2, n=8, rot=0):
    pts = []
    for i in range(n * 2):
        a = rot + i * math.pi / n
        r = r1 if i % 2 == 0 else r2
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


graffiti("graffiti1", "RUCKUS!", ["#ff2e88", "#ffe14a"], "#22e5ff", 5, 1)
graffiti("graffiti2", "KAPIŞ!", ["#3dff8a", "#22e5ff"], "#b04bff", 4, 2, sz=250, rot=5)
graffiti("graffiti3", "SOKAK BİZİM", ["#ffe14a", "#ff8a1f"], "#ff2e88", 6, 3, sz=150, rot=-3)
print("graffiti ok")


# =========================================================== POSTERS / BILLBOARDS
def load_render(name, kind="Full"):
    p = os.path.join(REN, "Hero_%s_%s.png" % (name, kind))
    return Image.open(p).convert("RGBA")


def bg_gradient(w, h, c1, c2, rays=True, seed=0):
    t = np.linspace(0, 1, h)[:, None, None]
    a = np.array(hx(c1), float); b = np.array(hx(c2), float)
    g = (a * (1 - t) + b * t).repeat(w, axis=1).astype(np.uint8)
    im = Image.fromarray(g, "RGBA")
    if rays:
        lay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
        d = ImageDraw.Draw(lay)
        cx, cy = w / 2, h * 0.55
        for i in range(18):
            a0 = i * math.tau / 18
            d.polygon([(cx, cy), (cx + math.cos(a0) * w * 2, cy + math.sin(a0) * w * 2),
                       (cx + math.cos(a0 + 0.12) * w * 2, cy + math.sin(a0 + 0.12) * w * 2)], fill=(255, 255, 255, 34))
        im = Image.alpha_composite(im, lay)
    return im


def outlined(d, xy, text, f, fill, stroke="#120a20", sw=8, anchor="mm"):
    d.text((xy[0] + sw * 0.6, xy[1] + sw * 0.8), text, font=f, anchor=anchor, fill=hx(stroke), stroke_width=sw, stroke_fill=hx(stroke))
    d.text(xy, text, font=f, anchor=anchor, fill=hx(fill), stroke_width=sw, stroke_fill=hx(stroke))


def poster(fname, hero, title, sub, c1, c2, tc):
    w, h = 512, 768
    im = bg_gradient(w, h, c1, c2)
    r = load_render(hero).resize((480, 720), Image.LANCZOS)
    im.alpha_composite(r, (16, 90))
    d = ImageDraw.Draw(im)
    outlined(d, (w / 2, 70), title, font(84), tc)
    outlined(d, (w / 2, h - 52), sub, font(44), "#ffffff", sw=6)
    d.rectangle((0, 0, w - 1, h - 1), outline=hx("#ffffff"), width=10)
    im.save(os.path.join(TEX, "Decals", fname + ".png"))


poster("poster1", "Volt", "VOLT ENERJİ", "ŞARJINI AL!", "#0b1a4a", "#2a7bd6", "#38e8ff")
poster("poster2", "Nova", "NOVA SPRAY", "RENGİNİ BUL", "#3a1060", "#ff4f9a", "#ffe14a")
poster("poster3", "Kobra", "KOBRA", "GECE MAÇI - 22:00", "#0a3a22", "#2fe08a", "#ffe14a")


def billboard(fname, heroes, title, sub, c1, c2, tc):
    w, h = 1024, 512
    im = bg_gradient(w, h, c1, c2)
    n = len(heroes)
    for i, hname in enumerate(heroes):
        r = load_render(hname).resize((300, 450), Image.LANCZOS)
        x = int(w / 2 - (n * 190) / 2 + i * 190 - 55)
        im.alpha_composite(r, (x, 80))
    d = ImageDraw.Draw(im)
    outlined(d, (w / 2, 70), title, font(96), tc, sw=10)
    outlined(d, (w / 2, h - 40), sub, font(44), "#ffffff", sw=6)
    d.rectangle((0, 0, w - 1, h - 1), outline=hx("#ffffff"), width=12)
    im.save(os.path.join(TEX, "Decals", fname + ".png"))


def billboard_text(fname, title, sub, c1, c2, tc, emblem):
    w, h = 1024, 512
    im = bg_gradient(w, h, c1, c2)
    d = ImageDraw.Draw(im)
    if emblem == "doner":
        d.polygon([(470, 120), (560, 120), (600, 420), (430, 420)], fill=hx("#b5651d"))
        for i in range(8):
            d.line((440 + i * 3, 150 + i * 34, 590 - i * 3, 150 + i * 34), fill=hx("#7a3d10"), width=8)
        d.rectangle((508, 60, 522, 460), fill=hx("#c0c0c8"))
    elif emblem == "cola":
        d.rounded_rectangle((440, 110, 580, 440), 40, fill=hx("#d6312b"))
        d.rectangle((470, 90, 550, 120), fill=hx("#c0c0c8"))
        outlined(d, (510, 280), "NC", font(80), "#ffffff", sw=4)
    outlined(d, (w / 2, 90), title, font(110), tc, sw=10)
    outlined(d, (w / 2, h - 50), sub, font(48), "#ffffff", sw=6)
    d.rectangle((0, 0, w - 1, h - 1), outline=hx("#ffffff"), width=12)
    im.save(os.path.join(TEX, "Decals", fname + ".png"))


billboard("billA", ["Granit", "Vex", "Volt", "Kobra", "Nova"], "RUCKUS LİGİ", "BU GECE CANLI!", "#1a0f3a", "#ff2e88", "#ffe14a")
billboard_text("billB", "NEON COLA", "SOĞUK İÇ, SICAK DÖVÜŞ", "#002a3a", "#22e5ff", "#ffffff", "cola")
billboard_text("billC", "DÖNER 24 SAAT", "USTA'NIN YERİ", "#3a1a00", "#ff8a1f", "#ffe14a", "doner")
billboard("billD", ["Granit", "Kobra"], "GRANİT vs KOBRA", "ANA ETKİNLİK", "#2a0a0a", "#ff7a1a", "#ffffff")
print("posters ok")


# =========================================================== FX TEXTURES
def save_gray(arr, name, color=(255, 255, 255)):
    a = np.clip(arr, 0, 1)
    img = np.zeros(a.shape + (4,), np.uint8)
    img[..., 0] = color[0]; img[..., 1] = color[1]; img[..., 2] = color[2]
    img[..., 3] = (a * 255).astype(np.uint8)
    Image.fromarray(img, "RGBA").save(os.path.join(RES, "FX", name + ".png"))


N = 256
yy, xx = np.mgrid[0:N, 0:N]
u = (xx - N / 2 + 0.5) / (N / 2); v = (yy - N / 2 + 0.5) / (N / 2)
r = np.sqrt(u * u + v * v)
save_gray(np.clip(1 - r, 0, 1) ** 2.2, "fx_glow")
save_gray(np.clip(1 - r, 0, 1) ** 0.8 * (r < 1), "fx_soft")
save_gray(np.exp(-((r - 0.82) / 0.07) ** 2), "fx_ring")
spark = np.exp(-(u / 0.95) ** 2 * 3) * np.exp(-(v / 0.08) ** 2)
save_gray(spark, "fx_streak")
ang = np.arctan2(v, u)
st = np.clip(1 - r, 0, 1) ** 1.5 * (0.35 + 0.65 * np.abs(np.cos(ang * 4)) ** 6)
save_gray(np.clip(st * 1.6, 0, 1), "fx_star")


def value_noise(n, octaves, seed, tile=True):
    rng = np.random.default_rng(seed)
    out = np.zeros((n, n))
    amp = 1.0; tot = 0
    for o in range(octaves):
        f = 4 * 2 ** o
        g = rng.random((f, f))
        xs = np.linspace(0, f, n, endpoint=False)
        x0 = np.floor(xs).astype(int); t = xs - x0
        t = t * t * (3 - 2 * t)
        x1 = (x0 + 1) % f
        a = g[x0][:, x0]; b = g[x0][:, x1]; c = g[x1][:, x0]; d = g[x1][:, x1]
        tx = t[None, :]; ty = t[:, None]
        val = (a * (1 - tx) + b * tx) * (1 - ty) + (c * (1 - tx) + d * tx) * ty
        out += val * amp; tot += amp; amp *= 0.5
    return out / tot


nz = value_noise(N, 5, 3)
smoke = np.clip(1 - r * 1.1, 0, 1) ** 1.2 * np.clip(nz * 1.6 - 0.2, 0, 1)
save_gray(np.clip(smoke * 1.5, 0, 1), "fx_smoke")
# grunge (tileable, grayscale RGB)
g = value_noise(512, 6, 11)
g2 = value_noise(512, 3, 5)
gr = np.clip(0.55 + (g - 0.5) * 0.9 + (g2 - 0.5) * 0.4, 0, 1)
img = (np.stack([gr, gr, gr, np.ones_like(gr)], -1) * 255).astype(np.uint8)
Image.fromarray(img, "RGBA").save(os.path.join(RES, "FX", "tex_grunge.png"))
# lightning strip (horizontal bolt)
W2, H2 = 512, 64
bolt = Image.new("RGBA", (W2, H2), (0, 0, 0, 0))
bd = ImageDraw.Draw(bolt)
rr = random.Random(4)
for layer, (wd, al) in enumerate(((14, 70), (7, 160), (3, 255))):
    rr.seed(4)
    pts = [(0, H2 / 2)]
    for i in range(1, 16):
        pts.append((i * W2 / 15, H2 / 2 + rr.uniform(-20, 20)))
    bd.line(pts, fill=(255, 255, 255, al), width=wd, joint="curve")
bolt = bolt.filter(ImageFilter.GaussianBlur(1.2))
bolt.save(os.path.join(RES, "FX", "fx_bolt.png"))
# paint splat
spl = Image.new("RGBA", (N, N), (0, 0, 0, 0))
sd = ImageDraw.Draw(spl)
rs = random.Random(9)
sd.ellipse((70, 70, 186, 186), fill=(255, 255, 255, 255))
for k in range(14):
    a = rs.uniform(0, math.tau); d0 = rs.uniform(50, 110); s0 = rs.uniform(8, 26)
    x, y = 128 + math.cos(a) * d0, 128 + math.sin(a) * d0
    sd.ellipse((x - s0, y - s0, x + s0, y + s0), fill=(255, 255, 255, 255))
    sd.line((128, 128, x, y), fill=(255, 255, 255, 255), width=int(s0 * 0.9))
spl.save(os.path.join(RES, "FX", "fx_splat.png"))
# ground ring for spawn/zones (with dashes)
ring = np.exp(-((r - 0.93) / 0.025) ** 2) + 0.18 * (r < 0.93) * (0.5 + 0.5 * np.cos(ang * 24) > 0.5) * np.clip((r - 0.7) / 0.23, 0, 1)
save_gray(np.clip(ring, 0, 1), "fx_zone")
print("fx ok")
