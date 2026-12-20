# GRAVEMOSH - UI gorselleri: logo + lig amblemleri (PIL)
# python gen_ui.py <Resources/UI klasoru> <PirataOne.ttf>
import sys, math, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops

OUT = sys.argv[1]
FONT = sys.argv[2]
S = 4  # supersampling


def grad(size, top, bot):
    w, h = size
    g = Image.new("RGBA", size)
    px = g.load()
    for y in range(h):
        t = y / max(1, h - 1)
        c = tuple(int(top[i] + (bot[i] - top[i]) * t) for i in range(3)) + (255,)
        for x in range(w):
            px[x, y] = c
    return g


def hexc(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def scale(c, k):
    return tuple(max(0, min(255, int(v * k))) for v in c)


# ------------------------------------------------------------------ logo
def logo():
    size = 330 * S
    font = ImageFont.truetype(FONT, size)
    text = "GRAVEMOSH"
    bb = font.getbbox(text)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    pad = 70 * S
    W, H = tw + pad * 2, th + pad * 2 + 70 * S
    mask = Image.new("L", (W, H), 0)
    d = ImageDraw.Draw(mask)
    ox, oy = pad - bb[0], pad - bb[1]
    d.text((ox, oy), text, font=font, fill=255)
    img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    # crimson glow
    glow = mask.filter(ImageFilter.GaussianBlur(26 * S))
    gl = Image.new("RGBA", (W, H), (200, 18, 42, 0))
    gl.putalpha(glow.point(lambda v: int(v * 0.85)))
    img = Image.alpha_composite(img, gl)
    # dark outline
    outl = mask.filter(ImageFilter.MaxFilter(1 + 2 * (5 * S // 2) | 1))
    ol = Image.new("RGBA", (W, H), (10, 8, 12, 255))
    ol.putalpha(outl)
    img = Image.alpha_composite(img, ol)
    # bone gradient fill
    fill = grad((W, H), hexc("f3ead8"), hexc("8f826c"))
    fill.putalpha(mask)
    img = Image.alpha_composite(img, fill)
    # crimson rule with a diamond
    d2 = ImageDraw.Draw(img)
    ry = oy + bb[3] + 34 * S
    cx = W // 2
    d2.rectangle([pad, ry - 3 * S, W - pad, ry + 3 * S], fill=(176, 18, 42, 255))
    r = 16 * S
    d2.polygon([(cx, ry - r), (cx + r, ry), (cx, ry + r), (cx - r, ry)], fill=(224, 32, 58, 255), outline=(10, 8, 12, 255))
    for sx in (-1, 1):
        x = cx + sx * (r + 20 * S)
        d2.polygon([(x, ry - 7 * S), (x + 7 * S, ry), (x, ry + 7 * S), (x - 7 * S, ry)], fill=(176, 18, 42, 255))
    img = img.resize((W // S, H // S), Image.LANCZOS)
    bbox = img.getbbox()
    img = img.crop((max(0, bbox[0] - 8), max(0, bbox[1] - 8), min(img.width, bbox[2] + 8), min(img.height, bbox[3] + 8)))
    img.save(os.path.join(OUT, "Logo.png"))
    print("logo", img.size)


# ------------------------------------------------------------------ rank emblems
N = 256 * S
C = N / 2


def P(x, y):
    return (C + x * N, C + y * N)


def shield_pts(w=0.33, top=-0.34, mid=0.02, bot=0.42):
    pts = [P(-w, top), P(-w * 0.35, top - 0.03), P(0, top + 0.01), P(w * 0.35, top - 0.03), P(w, top), P(w, mid)]
    for i in range(1, 13):
        t = i / 12
        x = (1 - t) ** 2 * w + 2 * (1 - t) * t * (w * 0.95) + t * t * 0
        y = (1 - t) ** 2 * mid + 2 * (1 - t) * t * (bot - 0.08) + t * t * bot
        pts.append(P(x, y))
    for i in range(11, 0, -1):
        t = i / 12
        x = (1 - t) ** 2 * w + 2 * (1 - t) * t * (w * 0.95)
        y = (1 - t) ** 2 * mid + 2 * (1 - t) * t * (bot - 0.08) + t * t * bot
        pts.append(P(-x, y))
    pts.append(P(-w, mid))
    return pts


def tomb_pts():
    pts = [P(-0.27, 0.4), P(0.27, 0.4), P(0.27, -0.1)]
    for i in range(1, 20):
        a = math.pi * i / 20
        pts.append(P(0.27 * math.cos(a), -0.1 - 0.27 * math.sin(a)))
    pts.append(P(-0.27, -0.1))
    return pts


def crystal_pts():
    return [P(0, -0.46), P(0.26, -0.18), P(0.3, 0.08), P(0, 0.46), P(-0.3, 0.08), P(-0.26, -0.18)]


def wing_polys(span, rise, feathers):
    polys = []
    for s in (-1, 1):
        for i in range(feathers):
            t = i / max(1, feathers - 1)
            root = (s * 0.22, -0.12 + t * 0.22)
            tip = (s * (0.25 + span * (1 - t * 0.45)), -0.12 - rise * (1 - t) + t * 0.26)
            nx, ny = -(tip[1] - root[1]), (tip[0] - root[0])
            L = math.hypot(nx, ny) or 1
            wdt = 0.05 - t * 0.012
            nx, ny = nx / L * wdt, ny / L * wdt
            polys.append([P(root[0] + nx, root[1] + ny), P(tip[0], tip[1]), P(root[0] - nx, root[1] - ny)])
    return polys


def crown_pts():
    pts = [P(-0.24, -0.33), P(-0.27, -0.55), P(-0.14, -0.42), P(0, -0.6), P(0.14, -0.42), P(0.27, -0.55), P(0.24, -0.33)]
    return pts


def skull(d, col, dark, k=1.0, y0=0.02):
    r = 0.13 * k
    cx, cy = 0, y0
    d.ellipse([P(cx - r, cy - r * 1.05), P(cx + r, cy + r * 0.85)], fill=col)
    d.rounded_rectangle([P(cx - r * 0.62, cy + r * 0.5), P(cx + r * 0.62, cy + r * 1.25)], radius=int(0.03 * N * k), fill=col)
    for sx in (-1, 1):
        ex = cx + sx * r * 0.42
        d.ellipse([P(ex - r * 0.3, cy - r * 0.1), P(ex + r * 0.3, cy + r * 0.42)], fill=dark)
    d.polygon([P(cx, cy + r * 0.45), P(cx + r * 0.13, cy + r * 0.7), P(cx - r * 0.13, cy + r * 0.7)], fill=dark)
    for i in (-1, 0, 1):
        x = cx + i * r * 0.24
        d.line([P(x, cy + r * 0.92), P(x, cy + r * 1.22)], fill=dark, width=int(0.012 * N * k))


def crossed_bones(d, col, dark):
    for s in (-1, 1):
        a, b = (-0.2 * s, -0.2), (0.2 * s, 0.24)
        d.line([P(*a), P(*b)], fill=dark, width=int(0.075 * N))
        d.line([P(*a), P(*b)], fill=col, width=int(0.05 * N))
        for (x, y) in (a, b):
            for o in (-1, 1):
                d.ellipse([P(x + o * 0.03 - 0.035, y - 0.035), P(x + o * 0.03 + 0.035, y + 0.035)], fill=col, outline=dark, width=int(0.008 * N))


def draw_shape(base, pts, top, bot, outline=(12, 10, 14)):
    m = Image.new("L", (N, N), 0)
    ImageDraw.Draw(m).polygon(pts, fill=255)
    o = m.filter(ImageFilter.MaxFilter(1 + 2 * (6 * S // 2) | 1))
    ol = Image.new("RGBA", (N, N), outline + (255,))
    ol.putalpha(o)
    base = Image.alpha_composite(base, ol)
    g = grad((N, N), top, bot)
    g.putalpha(m)
    base = Image.alpha_composite(base, g)
    # inner bevel highlight
    inner = m.filter(ImageFilter.MinFilter(1 + 2 * (5 * S // 2) | 1))
    rim = ImageChops.subtract(m, inner)
    hl = Image.new("RGBA", (N, N), scale(top, 1.25) + (0,))
    hl.putalpha(rim.point(lambda v: int(v * 0.55)))
    return Image.alpha_composite(base, hl)


TIERS = [
    ("Grave", "8c998c"), ("Bone", "e2d6ba"), ("Iron", "9aa0ab"), ("Silver", "d8e2f2"),
    ("Gold", "ffc74d"), ("Obsidian", "9a66f2"), ("Crown", "f0263f"),
]


def emblem(i):
    col = hexc(TIERS[i][1])
    top, bot = scale(col, 1.05), scale(col, 0.42)
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    # back glow for high tiers
    if i >= 4:
        gm = Image.new("L", (N, N), 0)
        ImageDraw.Draw(gm).ellipse([P(-0.42, -0.42), P(0.42, 0.42)], fill=255)
        gm = gm.filter(ImageFilter.GaussianBlur(28 * S))
        gl = Image.new("RGBA", (N, N), col + (0,))
        gl.putalpha(gm.point(lambda v: int(v * (0.55 if i < 6 else 0.8))))
        img = Image.alpha_composite(img, gl)
    # wings
    if i >= 3:
        span = 0.17 + (i - 3) * 0.04
        for poly in wing_polys(span, 0.08 + (i - 3) * 0.04, 3 + (i - 3)):
            img = draw_shape(img, poly, scale(col, 0.95), scale(col, 0.5))
    if i == 6:
        img = draw_shape(img, crown_pts(), hexc("ffd56a"), hexc("a86a10"))
    if i == 4:
        img = draw_shape(img, [P(-0.05, -0.36), P(0, -0.52), P(0.05, -0.36)], top, bot)
    if i == 0:
        shape = tomb_pts()
    elif i == 5:
        shape = crystal_pts()
    else:
        shape = shield_pts()
    img = draw_shape(img, shape, top, bot)
    d = ImageDraw.Draw(img)
    dark = scale(col, 0.22) + (255,)
    light = scale(col, 1.2) + (255,)
    if i == 0:
        d.rectangle([P(-0.025, -0.2), P(0.025, 0.2)], fill=dark)
        d.rectangle([P(-0.11, -0.1), P(0.11, -0.05)], fill=dark)
    elif i == 1:
        crossed_bones(d, light, dark)
    else:
        skull(d, light if i != 6 else (255, 236, 210, 255), dark, 1.0 if i < 5 else 1.1)
    if i == 5:  # facets
        for a, b in ((P(0, -0.46), P(0, 0.46)), (P(-0.26, -0.18), P(0.26, -0.18))):
            d.line([a, b], fill=scale(col, 1.3) + (90,), width=2 * S)
        skull(d, (235, 220, 255, 255), dark, 1.0, 0.04)
    if i == 6:
        for x in (-0.27, 0, 0.27):
            y = -0.55 if x else -0.6
            d.ellipse([P(x - 0.025, y - 0.025), P(x + 0.025, y + 0.025)], fill=(255, 60, 80, 255), outline=(12, 10, 14, 255), width=S * 2)
    img = img.resize((256, 256), Image.LANCZOS)
    img.save(os.path.join(OUT, "Rank_%d.png" % i))


logo()
for i in range(7):
    emblem(i)
sheet = Image.new("RGBA", (256 * 7, 256), (30, 28, 34, 255))
for i in range(7):
    sheet.alpha_composite(Image.open(os.path.join(OUT, "Rank_%d.png" % i)), (i * 256, 0))
if len(sys.argv) > 3:
    sheet.save(sys.argv[3])
print("ranks ok")
