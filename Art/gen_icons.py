"""GRAVEMOSH icon generator (PIL, no downloads).

Writes:
  Assets/Ruckus/Resources/Icons/Icon_<Hero>_<P|L|S|M|R>.png   ability icons (gothic plate, hero colour)
  Assets/Ruckus/Resources/Icons/Icon_Use.png, Icon_Block.png   generic HUD icons
  Assets/Ruckus/Resources/Glyphs/<name>.png                    plate-less glyphs for profile / locker / lobby

Every glyph is drawn into two masks (bone + accent) at 4x and composed with
shadow, accent glow and edge shading, then downsampled.
Run:  python Art/gen_icons.py
"""
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ICONS = os.path.join(ROOT, "Assets", "Ruckus", "Resources", "Icons")
GLYPHS = os.path.join(ROOT, "Assets", "Ruckus", "Resources", "Glyphs")
S = 1024

BONE_TOP = (252, 246, 232)
BONE_BOT = (200, 188, 170)
BONE_EDGE = (120, 108, 94)

HERO = {"Tokmak": (224, 32, 58), "Voltaj": (143, 227, 255), "Siren": (167, 123, 255)}
AMBER = (240, 180, 74)
CRIMSON = (224, 32, 58)
GREEN = (61, 255, 138)
STEEL = (170, 190, 210)


def U(v):
    return v * S / 100.0


def P(pts):
    return [(U(x), U(y)) for x, y in pts]


def rot(p, c, a):
    s, co = math.sin(a), math.cos(a)
    x, y = p[0] - c[0], p[1] - c[1]
    return (c[0] + x * co - y * s, c[1] + x * s + y * co)


class G:
    """A glyph: bone mask, accent mask, cut mask (cut removes from both)."""

    def __init__(self):
        self.m = {k: Image.new("L", (S, S), 0) for k in ("bone", "acc", "cut", "top")}

    def d(self, layer):
        return ImageDraw.Draw(self.m[layer])

    # ---------------------------------------------------------------- primitives (unit coords 0..100)
    def poly(self, pts, layer="bone", v=255):
        self.d(layer).polygon(P(pts), fill=v)

    def circle(self, c, r, layer="bone", v=255):
        self.d(layer).ellipse([U(c[0] - r), U(c[1] - r), U(c[0] + r), U(c[1] + r)], fill=v)

    def ellipse(self, c, rx, ry, layer="bone", v=255, a=0.0, n=72):
        pts = [rot((c[0] + rx * math.cos(t), c[1] + ry * math.sin(t)), c, a) for t in [i * 2 * math.pi / n for i in range(n)]]
        self.poly(pts, layer, v)

    def ring(self, c, r, w, layer="bone", v=255):
        self.d(layer).ellipse([U(c[0] - r), U(c[1] - r), U(c[0] + r), U(c[1] + r)], outline=v, width=int(U(w)))

    def line(self, p0, p1, w, layer="bone", v=255, cap=True):
        self.d(layer).line([(U(p0[0]), U(p0[1])), (U(p1[0]), U(p1[1]))], fill=v, width=int(U(w)))
        if cap:
            self.circle(p0, w / 2, layer, v)
            self.circle(p1, w / 2, layer, v)

    def polyline(self, pts, w, layer="bone", v=255):
        for i in range(len(pts) - 1):
            self.line(pts[i], pts[i + 1], w, layer, v)

    def taper(self, p0, p1, w0, w1, layer="bone", v=255, cap0=True, cap1=True):
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy) or 1
        nx, ny = -dy / L, dx / L
        pts = [(p0[0] + nx * w0 / 2, p0[1] + ny * w0 / 2), (p1[0] + nx * w1 / 2, p1[1] + ny * w1 / 2),
               (p1[0] - nx * w1 / 2, p1[1] - ny * w1 / 2), (p0[0] - nx * w0 / 2, p0[1] - ny * w0 / 2)]
        self.poly(pts, layer, v)
        if cap0:
            self.circle(p0, w0 / 2, layer, v)
        if cap1:
            self.circle(p1, w1 / 2, layer, v)

    def arc(self, c, rx, ry, a0, a1, w, layer="bone", v=255, w1=None, n=40):
        """Arc from angle a0 to a1 (degrees, 0 = right, clockwise like screen coords). Optional taper to w1."""
        w1 = w if w1 is None else w1
        pts = []
        for i in range(n + 1):
            t = math.radians(a0 + (a1 - a0) * i / n)
            pts.append((c[0] + rx * math.cos(t), c[1] + ry * math.sin(t)))
        for i in range(n):
            ww = w + (w1 - w) * i / n
            self.line(pts[i], pts[i + 1], ww, layer, v)

    def star(self, c, ro, ri, n=5, a=-90.0, layer="bone", v=255):
        pts = []
        for i in range(n * 2):
            r = ro if i % 2 == 0 else ri
            t = math.radians(a + i * 180.0 / n)
            pts.append((c[0] + r * math.cos(t), c[1] + r * math.sin(t)))
        self.poly(pts, layer, v)

    def bolt(self, x, y, w, h, layer="bone", v=255, a=0.0, flip=False):
        shape = [(0.62, 0.0), (0.14, 0.56), (0.46, 0.56), (0.30, 1.0), (0.88, 0.40), (0.54, 0.40), (0.78, 0.0)]
        if flip:
            shape = [(1 - px, py) for px, py in shape]
        c = (x + w / 2, y + h / 2)
        pts = [rot((x + px * w, y + py * h), c, math.radians(a)) for px, py in shape]
        self.poly(pts, layer, v)

    def zig(self, p0, p1, n, amp, w, layer="acc", v=255, seed=1):
        pts = [p0]
        dx, dy = p1[0] - p0[0], p1[1] - p0[1]
        L = math.hypot(dx, dy) or 1
        nx, ny = -dy / L, dx / L
        for i in range(1, n):
            t = i / n
            s = amp * (1 if (i + seed) % 2 else -1)
            pts.append((p0[0] + dx * t + nx * s, p0[1] + dy * t + ny * s))
        pts.append(p1)
        self.polyline(pts, w, layer, v)

    def plus(self, c, s, w, layer="acc", v=255):
        self.line((c[0] - s, c[1]), (c[0] + s, c[1]), w, layer, v)
        self.line((c[0], c[1] - s), (c[0], c[1] + s), w, layer, v)

    def sparkle(self, c, r, layer="acc", v=255):
        self.star(c, r, r * 0.28, 4, -90, layer, v)

    def note(self, head, stem_top, layer="bone", v=255, flag=True, hr=7.5):
        self.ellipse(head, hr, hr * 0.72, layer, v, a=-0.45)
        sx = head[0] + hr * 0.78
        self.line((sx, head[1] - 1), (sx, stem_top[1]), 3.2, layer, v, cap=False)
        if flag:
            ft = stem_top[1]
            self.poly([(sx - 1.6, ft), (sx + 1.4, ft), (sx + 12, ft + 10), (sx + 9, ft + 20), (sx + 7, ft + 12), (sx - 1.6, ft + 8)], layer, v)

    def heart(self, c, s, layer="bone", v=255):
        pts = []
        for i in range(80):
            t = i / 80 * 2 * math.pi
            x = 16 * math.sin(t) ** 3
            y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
            pts.append((c[0] + x * s / 17, c[1] + y * s / 17))
        self.poly(pts, layer, v)

    def skull(self, c, s, layer="bone", v=255):
        x, y = c
        self.circle((x, y - s * 0.15), s * 0.62, layer, v)
        self.poly([(x - s * 0.42, y + s * 0.1), (x + s * 0.42, y + s * 0.1), (x + s * 0.32, y + s * 0.62), (x - s * 0.32, y + s * 0.62)], layer, v)
        self.ellipse((x - s * 0.24, y - s * 0.08), s * 0.17, s * 0.2, "cut")
        self.ellipse((x + s * 0.24, y - s * 0.08), s * 0.17, s * 0.2, "cut")
        self.poly([(x, y + s * 0.12), (x - s * 0.08, y + s * 0.3), (x + s * 0.08, y + s * 0.3)], "cut")
        for k in (-1, 0, 1):
            self.line((x + k * s * 0.14, y + s * 0.42), (x + k * s * 0.14, y + s * 0.62), s * 0.06, "cut", cap=False)

    def shield(self, c, s, layer="bone", v=255):
        x, y = c
        pts = [(x - s, y - s * 0.95), (x + s, y - s * 0.95), (x + s, y - s * 0.1)]
        for i in range(1, 12):
            t = i / 12
            pts.append((x + s * (1 - t) * math.cos(t * 0.9), y - s * 0.1 + s * 1.15 * math.sin(t * math.pi / 2)))
        pts.append((x, y + s * 1.08))
        for i in range(11, 0, -1):
            t = i / 12
            pts.append((x - s * (1 - t) * math.cos(t * 0.9), y - s * 0.1 + s * 1.15 * math.sin(t * math.pi / 2)))
        pts.append((x - s, y - s * 0.1))
        self.poly(pts, layer, v)


# ==================================================================== composition
def solid(rgb, mask):
    im = Image.new("RGBA", mask.size, rgb + (255,))
    im.putalpha(mask)
    return im


def vgrad(top, bot, size=S):
    g = Image.new("RGB", (1, 256))
    for i in range(256):
        t = i / 255
        g.putpixel((0, i), tuple(int(top[k] + (bot[k] - top[k]) * t) for k in range(3)))
    return g.resize((size, size))


def scale_mask(m, k):
    return m.point(lambda p: int(p * k))


def shade(base_mask, top, bot, edge):
    """Fill a mask with a vertical gradient and a darker rim (reads at small sizes)."""
    fill = vgrad(top, bot).convert("RGBA")
    fill.putalpha(base_mask)
    inner = base_mask.filter(ImageFilter.MinFilter(9))
    rim = ImageChops.subtract(base_mask, inner)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    out.alpha_composite(fill)
    out.alpha_composite(solid(edge, scale_mask(rim, 0.8)))
    return out


def mul(c, k):
    return tuple(max(0, min(255, int(v * k))) for v in c)


def mix(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


def glyph_layers(g, accent, out, glow=1.0, shadow=True):
    bone = ImageChops.subtract(g.m["bone"], g.m["cut"])
    acc = ImageChops.subtract(g.m["acc"], g.m["cut"])
    top = g.m["top"]
    allm = ImageChops.lighter(ImageChops.lighter(bone, acc), top)
    if shadow:
        sh = allm.filter(ImageFilter.GaussianBlur(U(1.4)))
        shimg = Image.new("L", (S, S), 0)
        shimg.paste(sh, (0, int(U(1.3))))
        out.alpha_composite(solid((0, 0, 0), scale_mask(shimg, 0.9)))
    if glow > 0:
        gl = ImageChops.lighter(acc, scale_mask(bone, 0.25)).filter(ImageFilter.GaussianBlur(U(3.2)))
        out.alpha_composite(solid(accent, scale_mask(gl, glow)))
    out.alpha_composite(shade(bone, BONE_TOP, BONE_BOT, BONE_EDGE))
    out.alpha_composite(shade(acc, mix(accent, (255, 255, 255), 0.35), mul(accent, 0.85), mul(accent, 0.45)))
    if top.getbbox():
        out.alpha_composite(shade(top, BONE_TOP, BONE_BOT, BONE_EDGE))
    return out


def plate(accent):
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    m, c = 2.5, 13
    shape = [(m + c, m), (100 - m - c, m), (100 - m, m + c), (100 - m, 100 - m - c), (100 - m - c, 100 - m), (m + c, 100 - m), (m, 100 - m - c), (m, m + c)]
    mask = Image.new("L", (S, S), 0)
    ImageDraw.Draw(mask).polygon(P(shape), fill=255)
    bg = vgrad((34, 24, 30), (10, 8, 11)).convert("RGBA")
    bg.putalpha(mask)
    img.alpha_composite(bg)
    # hero-colour glow from the centre, a touch lower
    glow = Image.new("L", (S, S), 0)
    ImageDraw.Draw(glow).ellipse([U(14), U(20), U(86), U(92)], fill=120)
    glow = ImageChops.multiply(glow.filter(ImageFilter.GaussianBlur(U(12))), mask)
    img.alpha_composite(solid(mul(accent, 0.75), glow))
    # vignette edge
    edge = ImageChops.subtract(mask, mask.filter(ImageFilter.MinFilter(61)).filter(ImageFilter.GaussianBlur(U(3))))
    img.alpha_composite(solid((0, 0, 0), scale_mask(edge, 0.7)))
    d = ImageDraw.Draw(img)
    frame = mix(accent, BONE_BOT, 0.55)
    d.polygon(P(shape), outline=frame + (255,), width=int(U(1.5)))
    m2, c2 = 6.5, 11.5
    inner = [(m2 + c2, m2), (100 - m2 - c2, m2), (100 - m2, m2 + c2), (100 - m2, 100 - m2 - c2), (100 - m2 - c2, 100 - m2), (m2 + c2, 100 - m2), (m2, 100 - m2 - c2), (m2, m2 + c2)]
    d.polygon(P(inner), outline=frame + (70,), width=int(U(0.6)))
    # studs on the chamfers
    for (x, y) in [(m + c / 2 + 0.6, m + c / 2 + 0.6), (100 - m - c / 2 - 0.6, m + c / 2 + 0.6), (m + c / 2 + 0.6, 100 - m - c / 2 - 0.6), (100 - m - c / 2 - 0.6, 100 - m - c / 2 - 0.6)]:
        r = 1.6
        d.polygon(P([(x, y - r), (x + r, y), (x, y + r), (x - r, y)]), fill=mix(accent, (255, 255, 255), 0.2) + (255,))
    return img


def save(img, path, size):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.resize((size, size), Image.LANCZOS).save(path)


def make_icon(fn, accent, path):
    g = G()
    fn(g)
    out = plate(accent)
    glyph_layers(g, accent, out)
    save(out, path, 256)


def make_glyph(fn, accent, path, size=128, glow=0.6):
    g = G()
    fn(g)
    out = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    glyph_layers(g, accent, out, glow=glow)
    save(out, path, size)


# ==================================================================== TOKMAK
def tok_P(g):  # Drum Heart: the biggest heart, and a second jump
    g.circle((50, 66), 23)
    g.ring((50, 66), 23, 3.6, "acc")
    g.circle((50, 66), 17, "cut", 150)
    for k in range(8):
        a = math.radians(k * 45 + 22)
        g.line((50 + 19.5 * math.cos(a), 66 + 19.5 * math.sin(a)), (50 + 22 * math.cos(a), 66 + 22 * math.sin(a)), 2.2, "cut")
    g.heart((50, 67), 13, "acc")
    for y in (12, 27):
        g.poly([(30, y + 12), (50, y), (70, y + 12), (70, y + 18), (50, y + 6), (30, y + 18)])


def tok_L(g):  # Stick Combo: crossed sticks, three hit pips (the third one heavy)
    for (a, b) in [((24, 74), (72, 22)), ((76, 74), (28, 22))]:
        g.taper(a, b, 7.5, 4.2)
        mx, my = a[0] + (b[0] - a[0]) * 0.12, a[1] + (b[1] - a[1]) * 0.12
        nx, ny = a[0] + (b[0] - a[0]) * 0.24, a[1] + (b[1] - a[1]) * 0.24
        g.taper((mx, my), (nx, ny), 8.6, 8.2, "acc", cap0=False, cap1=False)
        g.circle(b, 4.6)
    g.circle((38, 86), 3.2, "acc")
    g.circle((50, 86), 3.2, "acc")
    g.circle((63, 85.5), 4.8, "acc")


def tok_S(g):  # Ground Beat: both sticks pound the floor, it cracks and rings out
    g.line((6, 72), (94, 72), 2.6)
    for (a, b) in [((16, 10), (44, 62)), ((84, 10), (56, 62))]:
        g.taper(a, b, 5.2, 7.6)
        g.circle(b, 7.2)
        mx, my = a[0] + (b[0] - a[0]) * 0.14, a[1] + (b[1] - a[1]) * 0.14
        nx, ny = a[0] + (b[0] - a[0]) * 0.27, a[1] + (b[1] - a[1]) * 0.27
        g.taper((mx, my), (nx, ny), 6.6, 6.8, "acc", cap0=False, cap1=False)
    for rx, ry, w in [(14, 4.5, 3.6), (26, 8, 3.0), (38, 11.5, 2.4)]:
        g.arc((50, 72), rx, ry, 180, 360, w, "acc")
    g.polyline([(50, 72), (46, 80), (52, 86), (48, 94)], 2.4, "acc")
    g.polyline([(40, 74), (30, 82), (24, 80)], 2.0, "acc")
    g.polyline([(60, 74), (70, 83), (78, 81)], 2.0, "acc")
    g.star((36, 30), 5.6, 2.4, 5, -90, "acc")
    g.star((50, 22), 7, 3, 5, -90, "acc")
    g.star((64, 30), 5.6, 2.4, 5, -90, "acc")


def tok_R(g):  # Final Beat: giant drumstick smashing the ground, shock rings
    g.arc((54, 66), 44, 44, 205, 245, 2.4, "bone", v=120, w1=1.2)
    g.arc((54, 66), 36, 36, 210, 240, 2.0, "bone", v=90, w1=1.0)
    g.taper((22, 10), (50, 58), 6, 9)
    g.circle((52, 61), 9.5)
    g.taper((25, 15), (31, 25), 7.4, 8.2, "acc", cap0=False, cap1=False)
    g.line((10, 74), (90, 74), 2.6)
    for rx, ry, w in [(16, 5.5, 3.6), (27, 9, 3.0), (38, 12.5, 2.6)]:
        g.arc((54, 74), rx, ry, 180, 360, w, "acc")
    g.star((54, 70), 10, 4, 8, -90, "acc")
    for x, y, sz in [(20, 62, 3), (86, 60, 3), (74, 50, 2.2), (32, 52, 2.2)]:
        g.poly([(x, y - sz), (x + sz, y + sz), (x - sz, y + sz)], "acc")


# ==================================================================== VOLTAJ
def vol_P(g):  # Widest Reach: one swing that sweeps all the way around him
    g.circle((50, 40), 8)
    g.poly([(40, 50), (60, 50), (64, 76), (36, 76)])
    g.arc((50, 56), 40, 34, 150, 410, 1.6, "acc", w1=7.0, n=60)
    t = math.radians(410)
    tip = (50 + 40 * math.cos(t), 56 + 34 * math.sin(t))
    g.poly([(tip[0] - 2, tip[1] - 6), (tip[0] + 9, tip[1] + 2), (tip[0] - 4, tip[1] + 7)], "acc")
    g.poly([(83, 26), (93, 16), (96, 22), (88, 31)])


def vol_L(g):  # Axe Riff: flying-V swung like an axe, slash trail
    g.arc((46, 58), 40, 40, 195, 300, 1.6, "acc", w1=6.0)
    g.taper((46, 58), (76, 22), 5.4, 4.4)
    g.poly([(73, 25), (80, 11), (87, 14), (79, 28)])
    g.poly([(56, 50), (12, 58), (14, 68), (37, 65), (31, 88), (42, 92)])
    g.poly([(50, 54), (24, 61), (36, 63)], "cut", 0)
    g.line((36, 60), (45, 57), 2.6, "acc")
    g.line((40, 67), (48, 63), 2.6, "acc")
    for k in range(5):
        g.line((55 + k * 4.2, 50 - k * 5), (57.5 + k * 4.2, 52 - k * 5), 1.2, "cut")


def vol_S(g):  # Lightning Lick: a short, wide fan of lightning out of the guitar head
    g.poly([(4, 46), (20, 42), (22, 50), (20, 58), (4, 54)])
    for k in range(3):
        g.circle((9 + k * 4.4, 44 - 0.4 * k), 1.6, "cut")
        g.circle((9 + k * 4.4, 56 + 0.4 * k), 1.6, "cut")
    g.poly([(22, 50), (86, 14), (92, 50), (86, 86)], "acc", 45)
    for i, ang in enumerate([-30, -15, 0, 15, 30]):
        t = math.radians(ang)
        L = 62 if i % 2 else 70
        g.zig((24, 50), (24 + L * math.cos(t), 50 + L * math.sin(t)), 5, 3.2, 3.0 if i != 2 else 3.8, "acc", seed=i)
    g.star((80, 50), 6.5, 2.8, 5, -90)


def vol_R(g):  # Sonic Boom: the amp goes off and everything around is blown away
    g.poly([(36, 34), (64, 34), (64, 66), (36, 66)])
    g.circle((50, 50), 11, "cut", 140)
    g.circle((50, 50), 7.5)
    g.circle((50, 50), 3, "acc")
    for r, w in [(24, 3.6), (33, 3.0), (42, 2.4)]:
        g.ring((50, 50), r, w, "acc")
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        p0 = (50 + 27 * math.cos(a), 50 + 27 * math.sin(a))
        p1 = (50 + 46 * math.cos(a), 50 + 46 * math.sin(a))
        g.zig(p0, p1, 3, 1.8, 2.4, "bone", seed=k)


def _ball(g, c, r, layer="bone", acc="acc"):
    g.circle(c, r, layer)
    for sgn in (-1, 1):
        g.arc((c[0] + sgn * r * 1.15, c[1]), r * 0.75, r * 0.95, 90 + sgn * 90 - 50, 90 + sgn * 90 + 50, max(1.2, r * 0.13), acc)
        for k in range(-2, 3):
            t = math.radians(90 + sgn * 90 + k * 22)
            x = c[0] + sgn * r * 1.15 + r * 0.75 * math.cos(t)
            y = c[1] + r * 0.95 * math.sin(t)
            g.line((x - r * 0.12, y), (x + r * 0.12, y), max(0.8, r * 0.07), acc, cap=False)


def _bat(g, p0, p1, w0, w1, nails=True):
    g.taper(p0, p1, w0, w1)
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    for t in (0.08, 0.16):
        a = (p0[0] + dx * t, p0[1] + dy * t)
        b = (p0[0] + dx * (t + 0.05), p0[1] + dy * (t + 0.05))
        g.taper(a, b, w0 + 1.8, w0 + 1.8, "acc", cap0=False, cap1=False)
    if nails:
        L = math.hypot(dx, dy) or 1
        nx, ny = -dy / L, dx / L
        for t, sgn in [(0.62, 1), (0.74, -1), (0.86, 1), (0.95, -1)]:
            x, y = p0[0] + dx * t, p0[1] + dy * t
            w = w0 + (w1 - w0) * t
            g.line((x + nx * sgn * w * 0.4, y + ny * sgn * w * 0.4), (x + nx * sgn * (w * 0.5 + 5), y + ny * sgn * (w * 0.5 + 5)), 1.6, "bone")


def sir_P(g):  # Guided: the ball curves into the target
    g.ring((76, 32), 13, 3.4, "acc")
    for a in (0, 90, 180, 270):
        t = math.radians(a)
        g.line((76 + 9 * math.cos(t), 32 + 9 * math.sin(t)), (76 + 18 * math.cos(t), 32 + 18 * math.sin(t)), 2.6, "acc")
    for i in range(7):
        t = i / 7
        x = 26 + 46 * t
        y = 70 - 46 * t + 26 * math.sin(t * math.pi)
        g.circle((x, y), 1.6 + t * 1.2, v=120 + int(120 * t))
    _ball(g, (24, 72), 13)


def sir_L(g):  # Bat Swing: two swings, the second one sends them flying
    g.arc((48, 60), 38, 38, 190, 300, 1.6, "acc", w1=6.4)
    _bat(g, (30, 80), (78, 22), 5.2, 11.5)
    g.circle((40, 90), 3.4, "acc")
    g.circle((54, 89), 5, "acc")


def sir_S(g):  # Trinity Ball: three guided baseballs fan out from the bat
    _bat(g, (6, 86), (36, 56), 4, 8, nails=False)
    for (c, r, k) in [((70, 22), 9, -1), ((80, 50), 9, 0), ((70, 78), 9, 1)]:
        for i in range(5):
            t = i / 5
            x = 40 + (c[0] - 40) * t
            y = 52 + (c[1] - 52) * t - k * 8 * math.sin(t * math.pi)
            g.circle((x, y), 1.2 + t * 1.4, "acc", 110 + int(140 * t))
        _ball(g, c, r)


def sir_R(g):  # Grand Slam: a huge ball that blows up
    g.star((58, 44), 40, 24, 10, -90, "acc", 150)
    _ball(g, (58, 44), 24)
    _bat(g, (8, 92), (40, 64), 4.2, 9, nails=False)
    for x, y in [(18, 30), (90, 78), (24, 56)]:
        g.sparkle((x, y), 5)


def gen_Use(g):  # E: an open gauntlet reaching to use / grab
    g.poly([(33, 50), (67, 50), (66, 74), (58, 84), (40, 84), (34, 74)])
    for x, top in [(36, 30), (45, 22), (54, 22), (63, 28)]:
        g.line((x + 0.5, 50), (x + 0.5, top), 7.4)
        g.line((x - 2.5, 40), (x + 3.5, 40), 1.0, "cut", cap=False)
    g.taper((34, 66), (20, 50), 8, 6.5)
    g.ring((50, 66), 6, 2.0, "cut", 160)
    for a in (-60, -90, -120):
        t = math.radians(a)
        g.line((50 + 32 * math.cos(t), 48 + 32 * math.sin(t)), (50 + 38 * math.cos(t), 48 + 38 * math.sin(t)), 2.6, "acc")


def gen_Evade(g):  # SHIFT: sprint forward / roll aside
    g.arc((54, 52), 26, 26, -60, 220, 5.0, "bone", w1=6.5)
    t = math.radians(-60)
    tip = (54 + 26 * math.cos(t), 52 + 26 * math.sin(t))
    g.poly([(tip[0] - 9, tip[1] - 5), (tip[0] + 8, tip[1] - 9), (tip[0] + 4, tip[1] + 9)])
    g.circle((54, 52), 9, "acc")
    for y, x0, v in [(36, 6, 140), (52, 2, 220), (68, 6, 140)]:
        g.line((x0, y), (x0 + 18, y), 3.4, "acc", v)


def gl_lock(g):
    g.arc((50, 44), 16, 18, 180, 360, 7)
    g.line((34, 44), (34, 50), 7, cap=False)
    g.line((66, 44), (66, 50), 7, cap=False)
    g.poly([(24, 48), (76, 48), (76, 86), (24, 86)])
    g.circle((50, 62), 5, "cut")
    g.poly([(47.5, 63), (52.5, 63), (54, 76), (46, 76)], "cut")


def gl_none(g):
    g.ring((50, 50), 30, 6, v=140)
    g.line((29, 71), (71, 29), 6, v=140)


def gl_skull(g):
    g.skull((50, 50), 40)


def gl_grave(g):
    g.poly([(26, 88), (26, 40), (74, 40), (74, 88)])
    g.circle((50, 40), 24)
    g.line((50, 30), (50, 64), 6, "acc", cap=False)
    g.line((40, 40), (60, 40), 6, "acc", cap=False)
    g.line((16, 90), (84, 90), 4)


def gl_assist(g):  # two linked rings: teamwork
    g.ring((38, 50), 20, 7)
    g.ring((62, 50), 20, 7, "acc")
    g.d("cut").rectangle([U(55), U(28), U(62), U(38)], fill=0)


def gl_damage(g):  # impact burst
    g.star((50, 50), 40, 18, 8, -90, "acc")
    g.star((50, 50), 22, 10, 8, -67.5)


def gl_heal(g):
    g.heart((50, 54), 38, "acc")
    g.plus((50, 50), 13, 8, "top")


def gl_mvp(g):
    g.star((50, 52), 40, 17, 5, -90, "acc")
    g.star((50, 52), 20, 8.5, 5, -90)


def gl_streak(g):  # flame
    g.poly([(50, 6), (60, 26), (68, 18), (76, 40), (80, 62), (70, 84), (50, 93), (30, 84), (20, 62), (24, 42), (33, 28), (38, 40)], "acc")
    g.poly([(50, 44), (58, 58), (62, 72), (56, 86), (44, 86), (38, 72), (42, 58)], "top")


def gl_matches(g):
    g.taper((22, 80), (74, 24), 7, 4.2)
    g.taper((78, 80), (26, 24), 7, 4.2)
    g.circle((74, 24), 5)
    g.circle((26, 24), 5)


def gl_crown(g):
    g.poly([(18, 78), (18, 36), (34, 54), (50, 26), (66, 54), (82, 36), (82, 78)], "acc")
    g.poly([(18, 70), (82, 70), (82, 80), (18, 80)])
    for x, y in [(18, 34), (50, 24), (82, 34)]:
        g.circle((x, y), 5)


def gl_hp(g):
    g.heart((50, 54), 40, "acc")


def gl_speed(g):
    for x in (24, 46, 68):
        g.poly([(x, 24), (x + 12, 24), (x + 30, 50), (x + 12, 76), (x, 76), (x + 18, 50)], "acc" if x == 68 else "bone")


def gl_armor(g):
    g.shield((50, 46), 34)
    g.shield((50, 46), 26, "cut", 110)
    g.shield((50, 50), 14, "acc")


def gl_power(g):  # damage stat: clenched spike
    g.star((50, 50), 38, 15, 6, -90, "acc")
    g.circle((50, 50), 12)


def gl_clock(g):
    g.ring((50, 52), 32, 7)
    g.line((50, 52), (50, 32), 6)
    g.line((50, 52), (64, 60), 6)
    g.poly([(40, 12), (60, 12), (60, 20), (40, 20)])


def gl_range(g):  # reach: a measured double arrow
    g.line((18, 50), (82, 50), 6, cap=False)
    g.poly([(6, 50), (24, 36), (24, 64)], "acc")
    g.poly([(94, 50), (76, 36), (76, 64)], "acc")
    for x in (34, 50, 66):
        g.line((x, 40), (x, 60), 3.4)


def gl_stun(g):  # stars circling a dazed head
    g.ellipse((50, 58), 38, 13, "bone", 255)
    g.ellipse((50, 58), 32, 8.5, "cut", 255)
    for x, y, r in [(22, 50, 11), (52, 34, 14), (80, 52, 11)]:
        g.star((x, y), r, r * 0.42, 5, -90, "acc")


def gl_charge(g):  # hold to charge: an hourglass
    g.poly([(26, 14), (74, 14), (74, 22), (26, 22)])
    g.poly([(26, 78), (74, 78), (74, 86), (26, 86)])
    g.poly([(30, 22), (70, 22), (54, 50), (70, 78), (30, 78), (46, 50)])
    g.poly([(36, 26), (64, 26), (52, 44), (48, 44)], "cut", 255)
    g.poly([(48, 56), (52, 56), (64, 74), (36, 74)], "cut", 255)
    g.poly([(40, 30), (60, 30), (51, 42), (49, 42)], "acc")
    g.poly([(49.5, 46), (50.5, 46), (50.5, 70), (49.5, 70)], "acc")
    g.poly([(38, 74), (62, 74), (56, 64), (44, 64)], "acc")


def gl_hits(g):  # a chain of hits: three slashes
    for k in range(3):
        x = 22 + k * 22
        g.taper((x + 10, 12), (x - 6, 88), 3, 9, "acc" if k == 2 else "bone")


def gl_knock(g):  # throws: knocked up and away from the impact
    cx, cy, rx, ry = 50, 86, 36, 62
    g.arc((cx, cy), rx, ry, 196, 322, 7.5, "acc", w1=4.5)
    t = math.radians(326)
    tip = (cx + rx * math.cos(t), cy + ry * math.sin(t))
    tx, ty = -rx * math.sin(t), ry * math.cos(t)
    L = math.hypot(tx, ty)
    tx, ty = tx / L, ty / L
    nx, ny = -ty, tx
    g.poly([(tip[0] + tx * 9, tip[1] + ty * 9), (tip[0] - tx * 5 + nx * 9, tip[1] - ty * 5 + ny * 9), (tip[0] - tx * 5 - nx * 9, tip[1] - ty * 5 - ny * 9)], "acc")
    g.star((18, 80), 14, 6, 6, -90)


def gl_rage(g):
    g.bolt(26, 14, 48, 74, "acc")


def gl_up(g):
    g.poly([(50, 18), (84, 56), (64, 56), (64, 84), (36, 84), (36, 56), (16, 56)], "acc")


def gl_down(g):
    g.poly([(50, 84), (84, 46), (64, 46), (64, 18), (36, 18), (36, 46), (16, 46)], "acc")


def gl_level(g):  # chevron rank
    g.poly([(18, 42), (50, 18), (82, 42), (82, 58), (50, 34), (18, 58)], "acc")
    g.poly([(18, 70), (50, 46), (82, 70), (82, 86), (50, 62), (18, 86)])


# accessory thumbnails
def acc_horns(g):
    for sgn in (-1, 1):
        g.taper((50 + sgn * 14, 74), (50 + sgn * 30, 46), 14, 9, cap1=False)
        g.taper((50 + sgn * 30, 46), (50 + sgn * 26, 22), 9, 3.5, cap0=False)
        g.circle((50 + sgn * 30, 46), 4.5)
        for k in range(3):
            y = 66 - k * 9
            x = 50 + sgn * (18 + k * 4.5)
            g.line((x - 4, y), (x + 4, y - 2), 1.4, "cut")
    g.ellipse((50, 82), 26, 7, "acc", 130)


def acc_tophat(g):
    g.poly([(32, 18), (68, 18), (66, 70), (34, 70)])
    g.ellipse((50, 72), 34, 8)
    g.poly([(33.4, 56), (66.6, 56), (66.3, 64), (33.7, 64)], "acc")
    g.ellipse((50, 18), 18, 4, "cut", 90)


def acc_thorns(g):
    g.ellipse((50, 60), 34, 12)
    g.ellipse((50, 60), 27, 7, "cut")
    for k in range(9):
        a = math.radians(180 + k * 22.5)
        x, y = 50 + 31 * math.cos(a), 60 + 10 * math.sin(a)
        g.poly([(x - 3.5, y), (x + 3.5, y), (x + 1.5 * math.cos(a), y - 20 + 2 * abs(math.cos(a)))], "acc")
    for k in range(5):
        a = math.radians(20 + k * 35)
        x, y = 50 + 31 * math.cos(a), 60 + 10 * math.sin(a)
        g.poly([(x - 3, y), (x + 3, y), (x, y + 9)], "acc")


def acc_halo(g):
    g.ellipse((50, 50), 38, 13, "acc")
    g.ellipse((50, 50), 30, 8, "cut")
    g.d("cut").polygon(P([(70, 30), (80, 30), (72, 70), (62, 70)]), fill=255)
    g.sparkle((24, 26), 7)
    g.sparkle((80, 76), 5)


def acc_coffin(g):
    pts = [(40, 10), (60, 10), (74, 30), (66, 90), (34, 90), (26, 30)]
    g.poly(pts)
    g.poly([(42, 15), (58, 15), (69, 31), (62, 85), (38, 85), (31, 31)], "cut", 110)
    g.line((50, 26), (50, 70), 6, "acc", cap=False)
    g.line((39, 40), (61, 40), 6, "acc", cap=False)


def _wing(g, sgn, bone=False):
    base = (50 + sgn * 6, 46)
    tips = [(50 + sgn * 44, 18), (50 + sgn * 46, 40), (50 + sgn * 40, 62), (50 + sgn * 28, 74)]
    if not bone:
        pts = [base, (50 + sgn * 20, 22), tips[0]]
        for i in range(1, len(tips)):
            a, b = tips[i - 1], tips[i]
            mid = ((a[0] + b[0]) / 2 - sgn * 5, (a[1] + b[1]) / 2 - 2)
            pts += [mid, b]
        pts += [(50 + sgn * 10, 64)]
        g.poly(pts, "acc")
        g.line(base, (50 + sgn * 20, 22), 3.4)
        g.line((50 + sgn * 20, 22), tips[0], 3.0)
        for t in tips[1:]:
            g.line((50 + sgn * 20, 22), t, 2.2)
    else:
        g.line(base, (50 + sgn * 20, 22), 5)
        g.line((50 + sgn * 20, 22), tips[0], 4.4)
        g.circle(tips[0], 3.4)
        for t in tips[1:]:
            g.line((50 + sgn * 20, 22), t, 3.6)
            g.circle(t, 3)
        g.circle((50 + sgn * 20, 22), 4.4, "acc")


def acc_batwings(g):
    _wing(g, -1)
    _wing(g, 1)


def acc_bonewings(g):
    _wing(g, -1, True)
    _wing(g, 1, True)
    g.circle((50, 48), 6, "acc")


# ---- items (Q) and the kiosk's super boost
def it_box(g):  # a crate over somebody's head
    g.poly([(22, 24), (50, 12), (78, 24), (78, 58), (50, 70), (22, 58)], "acc")
    g.line((22, 24), (50, 36), 3, "cut", cap=False); g.line((78, 24), (50, 36), 3, "cut", cap=False); g.line((50, 36), (50, 70), 3, "cut", cap=False)
    g.poly([(32, 71), (68, 71), (72, 90), (28, 90)])
    for x in (41, 59):
        g.circle((x, 80), 3.6, "cut")


def it_ghost(g):  # invisibility: a sheet ghost, half gone
    g.circle((50, 40), 26)
    g.poly([(24, 40), (76, 40), (76, 84), (67, 74), (58, 86), (50, 75), (42, 86), (33, 74), (24, 84)])
    for x in (41, 59):
        g.ellipse((x, 42), 5, 8, "cut")
    g.ellipse((50, 58), 5, 6, "cut")
    for k in range(4):
        g.line((12, 30 + k * 14), (20, 30 + k * 14), 3, "acc"); g.line((80, 30 + k * 14), (88, 30 + k * 14), 3, "acc")


def it_bomb(g):  # hand bomb
    g.circle((45, 60), 28)
    g.circle((36, 50), 7, "cut", 90)
    g.poly([(56, 30), (68, 42), (75, 35), (63, 23)])
    g.polyline([(69, 29), (77, 20), (86, 22)], 4)
    g.sparkle((88, 18), 10, "acc")


def it_jelly(g):  # sticky slime puddle with a trapped boot
    g.ellipse((50, 74), 40, 13, "acc")
    for x, h, w in ((26, 40, 10), (74, 34, 10), (50, 22, 15)):
        g.line((x, h), (x, 74), w, "acc")
    g.circle((44, 32), 4, "cut", 150); g.circle((56, 48), 3, "cut", 150)
    g.circle((14, 52), 4, "acc"); g.circle((88, 54), 5, "acc")
    g.ellipse((50, 74), 24, 5, "cut", 70)


def it_poison(g):  # a bottle with a skull
    g.poly([(42, 10), (58, 10), (58, 28), (42, 28)])
    g.poly([(38, 26), (62, 26), (78, 52), (78, 82), (70, 90), (30, 90), (22, 82), (22, 52)], "acc")
    g.circle((50, 58), 14, "top"); g.poly([(43, 66), (57, 66), (57, 78), (43, 78)], "top")
    g.ellipse((44, 58), 3.6, 4.6, "cut"); g.ellipse((56, 58), 3.6, 4.6, "cut")
    g.d("top").ellipse([U(40.5), U(53.5), U(47.5), U(62.5)], fill=0); g.d("top").ellipse([U(52.5), U(53.5), U(59.5), U(62.5)], fill=0)


def it_phone(g):  # call: appear next to somebody
    g.d("bone").arc([U(18), U(26), U(82), U(90)], 200, 340, fill=255, width=int(U(15)))
    g.poly([(12, 44), (32, 36), (36, 54), (17, 62)]); g.poly([(88, 44), (68, 36), (64, 54), (83, 62)])
    g.ring((50, 74), 15, 5, "acc"); g.circle((50, 74), 5, "acc")
    g.sparkle((50, 14), 8, "acc")


def gl_super(g):  # super strength: a flexing spark
    g.poly([(56, 6), (24, 54), (45, 54), (36, 94), (78, 40), (55, 40), (68, 6)], "acc")
    g.sparkle((20, 24), 9); g.sparkle((82, 72), 9)


HERO_ICONS = {
    "Tokmak": {"P": tok_P, "L": tok_L, "S": tok_S, "R": tok_R},
    "Voltaj": {"P": vol_P, "L": vol_L, "S": vol_S, "R": vol_R},
    "Siren": {"P": sir_P, "L": sir_L, "S": sir_S, "R": sir_R},
}

GLYPH_LIST = {
    "lock": (gl_lock, BONE_BOT), "none": (gl_none, BONE_BOT),
    "kills": (gl_skull, CRIMSON), "deaths": (gl_grave, CRIMSON), "assists": (gl_assist, AMBER),
    "damage": (gl_damage, CRIMSON), "heal": (gl_heal, GREEN), "mvp": (gl_mvp, AMBER),
    "streak": (gl_streak, (255, 120, 40)), "matches": (gl_matches, AMBER), "wins": (gl_crown, AMBER),
    "hp": (gl_hp, CRIMSON), "speed": (gl_speed, STEEL), "armor": (gl_armor, STEEL), "power": (gl_power, CRIMSON),
    "clock": (gl_clock, BONE_BOT), "rage": (gl_rage, CRIMSON),
    "range": (gl_range, STEEL), "stun": (gl_stun, AMBER), "charge": (gl_charge, AMBER), "hits": (gl_hits, CRIMSON), "knock": (gl_knock, CRIMSON), "up": (gl_up, GREEN), "down": (gl_down, CRIMSON), "level": (gl_level, AMBER),
    "it_box": (it_box, AMBER), "it_ghost": (it_ghost, STEEL), "it_bomb": (it_bomb, CRIMSON), "it_jelly": (it_jelly, (255, 95, 180)),
    "it_poison": (it_poison, GREEN), "it_phone": (it_phone, CRIMSON), "super": (gl_super, AMBER),
    "acc_horns": (acc_horns, CRIMSON), "acc_tophat": (acc_tophat, CRIMSON), "acc_thorns": (acc_thorns, CRIMSON),
    "acc_halo": (acc_halo, AMBER), "acc_coffin": (acc_coffin, CRIMSON), "acc_batwings": (acc_batwings, (120, 20, 34)),
    "acc_bonewings": (acc_bonewings, CRIMSON),
}


def main():
    only = sys.argv[1] if len(sys.argv) > 1 else None
    for hero, icons in HERO_ICONS.items():
        for slot, fn in icons.items():
            name = "Icon_%s_%s" % (hero, slot)
            if only and only not in name:
                continue
            make_icon(fn, HERO[hero], os.path.join(ICONS, name + ".png"))
    if not only or "Use" in only:
        make_icon(gen_Use, AMBER, os.path.join(ICONS, "Icon_Use.png"))
    if not only or "Evade" in only:
        make_icon(gen_Evade, AMBER, os.path.join(ICONS, "Icon_Evade.png"))
    for name, (fn, col) in GLYPH_LIST.items():
        if only and only not in name:
            continue
        make_glyph(fn, col, os.path.join(GLYPHS, name + ".png"))
    print("icons done")


if __name__ == "__main__":
    main()
