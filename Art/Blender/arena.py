# RUCKUS - "Kara Katedral" 2v2 arenasi + esyalar (Blender 4.5)
# blender -b --factory-startup -P arena.py -- [arena] [items] [all] [preview]
# Karanlik goth/rock: tas avlu, katedral duvari, iki konser sahnesi (dogma noktalari), demir parmaklik + mezarlik.
# Sinirli palet: koyu tas, siyah demir, kemik beyazi, kizil vurgu, sicak ates. Hicbir yerde yazi yok.
import sys, os, math, random
sys.path.append(os.path.dirname(__file__))
import importlib, blib
importlib.reload(blib)
from blib import *
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = "preview" in ARGS
rnd = random.Random(1337)

SOLID, DECO, FAR, BLOCK = [], [], [], []


def S(o):
    SOLID.append(o); return o


def D(o):
    DECO.append(o); return o


def F(o):
    FAR.append(o); return o


def B(o):
    BLOCK.append(o); return o


# ------------------------------------------------------------------ palette (dark, limited)
C = dict(
    stone="#3a3b44", stone2="#33343c", stone3="#42434c", stoneD="#26272e", stoneL="#55555e", mortar="#1c1c22",
    iron="#16161b", ironL="#2c2d34", bone="#d9cfbc", boneD="#a89e8c", wood="#2e2420", woodD="#211a17",
    cloth="#141216", clothR="#4a0f18", brass="#6e5a36", black="#0d0d10", grille="#202127", ground="#1d1e22",
    moss="#2b2f2c", candle="#e6dcc4",
)
CRIMSON = "#c4142c"
FIRE = "#ff7a26"
FIRE2 = "#ffb347"
GLASS = "#8e0f24"
MOON = "#cfd6ff"


def M(k, e=0.0):
    return mat(C[k], e)


def E(hexc, e=1.0):
    return mat(hexc, e)


markers = []


def marker(name, loc):
    markers.append(empty(name, loc, None, 0.3))


def light(color_hex, loc, rng=8, inten=3.0):
    marker("LIGHT_%s_r%d_i%d_%d" % (color_hex.lstrip('#'), int(rng), int(inten * 10), len(markers)), loc)


def rotz(o, a, pivot=(0, 0, 0)):
    p = Vector(pivot)
    o.data.transform(Matrix.Translation(p) @ Matrix.Rotation(a, 4, 'Z') @ Matrix.Translation(-p))
    return o


# ------------------------------------------------------------------ shapes
def arch_points(w, h, n=8, pointed=True):
    """Pointed (gothic) arch outline in XY plane (y = up). Bottom at y=0, width w, total height h."""
    hw = w / 2.0
    spring = h - w * 0.85 if pointed else h - hw
    spring = max(spring, 0.0)
    pts = [(-hw, 0.0), (hw, 0.0), (hw, spring)]
    if pointed:
        R = w * 0.85
        # right arc: centre at (-R+hw, spring), from angle 0 up to apex
        cx = hw - R
        apex_a = math.acos((0 - cx) / R)
        for i in range(1, n + 1):
            a = apex_a * i / n
            pts.append((cx + R * math.cos(a), spring + R * math.sin(a)))
        cx2 = -hw + R
        a0 = math.pi - apex_a
        for i in range(1, n):
            a = a0 + (math.pi - a0) * i / n
            pts.append((cx2 + R * math.cos(a), spring + R * math.sin(a)))
    else:
        for i in range(1, n):
            a = math.pi * i / n
            pts.append((hw * math.cos(a), spring + hw * math.sin(a)))
    pts.append((-hw, spring))
    return pts


def wall_shape(points, center, depth, m, rot_z=0.0, name="arch"):
    """Extrude a 2D outline (x, up) into a slab of given depth, standing upright, facing -Y."""
    ob = prism(points, -depth / 2, depth / 2, m, name=name)
    ob.data.transform(Matrix.Rotation(math.pi / 2, 4, 'X'))
    if rot_z:
        ob.data.transform(Matrix.Rotation(rot_z, 4, 'Z'))
    ob.data.transform(Matrix.Translation(Vector(center)))
    return ob


def pillar(x, y, h, r=0.62, broken=True, seed=0, solid=True):
    add = S if solid else D
    add(rbox((x, y, 0.25), (r * 2.6, r * 2.6, 0.5), M("stoneD"), bevel=0.06))
    add(rbox((x, y, 0.62), (r * 2.2, r * 2.2, 0.26), M("stone3"), bevel=0.05))
    add(cyl((x, y, 0.75 + h / 2), r, h, M("stone"), seg=8, rot=(0, 0, math.pi / 8)))
    # flutes / bands
    for k in range(3):
        D(cyl((x, y, 1.4 + k * (h - 1.0) / 3), r * 1.06, 0.12, M("stoneD"), seg=8, rot=(0, 0, math.pi / 8)))
    top = 0.75 + h
    if broken:
        r2 = random.Random(seed)
        for k in range(5):
            a = r2.uniform(0, math.tau)
            D(rock((x + math.cos(a) * r * 0.5, y + math.sin(a) * r * 0.5, top + r2.uniform(-0.05, 0.25)), r * 0.45,
                   M("stone3"), jitter=0.3, seed=seed * 11 + k, scale=(1, 1, 1.4)))
        for k in range(3):
            a = r2.uniform(0, math.tau)
            D(rock((x + math.cos(a) * 1.4, y + math.sin(a) * 1.4, 0.12), 0.25, M("stone2"), jitter=0.3, seed=seed * 7 + k))
    else:
        add(rbox((x, y, top + 0.2), (r * 2.4, r * 2.4, 0.4), M("stone3"), bevel=0.05))


def candle_cluster(c, n=5, seed=0, spread=0.25, hmax=0.35):
    r2 = random.Random(seed)
    c = Vector(c)
    for i in range(n):
        p = c + Vector((r2.uniform(-spread, spread), r2.uniform(-spread, spread), 0))
        h = r2.uniform(0.08, hmax)
        rr = r2.uniform(0.025, 0.045)
        D(cyl(p + Vector((0, 0, h / 2)), rr, h, M("candle"), seg=8))
        D(sphere(p + Vector((0, 0, 0.012)), rr * 1.5, M("candle"), scale=(1, 1, 0.35), seg=8, rings=4))
        D(cone(p + Vector((0, 0, h + 0.035)), rr * 0.55, 0.07, E(FIRE2, 1.0), seg=6))


def brazier(x, y, z=0.0, h=1.1, solid=True):
    add = S if solid else D
    for k in range(3):
        a = k * math.tau / 3
        add(capsule((x + math.cos(a) * 0.38, y + math.sin(a) * 0.38, z), (x + math.cos(a) * 0.15, y + math.sin(a) * 0.15, z + h - 0.2),
                    0.035, 0.03, M("iron"), seg=6, rings=4))
    add(cyl((x, y, z + h - 0.12), 0.48, 0.28, M("iron"), seg=12, r2=0.3))
    D(torus((x, y, z + h + 0.02), 0.47, 0.035, M("ironL"), seg=16, cseg=4))
    for k in range(6):
        a = k * math.tau / 6
        D(cone((x + math.cos(a) * 0.5, y + math.sin(a) * 0.5, z + h + 0.08), 0.03, 0.16, M("iron"), seg=4))
    D(sphere((x, y, z + h + 0.02), 0.36, E("#3a0a06", 0.6), scale=(1, 1, 0.3), seg=12, rings=6))
    r2 = random.Random(int(x * 13 + y * 7))
    for k in range(7):
        a = r2.uniform(0, math.tau); rr = r2.uniform(0, 0.22)
        D(cone((x + math.cos(a) * rr, y + math.sin(a) * rr, z + h + 0.25 + r2.uniform(0, 0.1)), r2.uniform(0.08, 0.14),
               r2.uniform(0.35, 0.65), E(FIRE if k % 2 else FIRE2, 1.0), seg=6))
    light(FIRE, (x, y, z + h + 0.9), 9, 2.6)
    marker("FIRE_%d" % len(markers), (x, y, z + h + 0.15))


def speaker(c, w=1.1, d=0.85, h=0.9, rot=0.0, solid=True):
    add = S if solid else D
    c = Vector(c)
    add(rotz(rbox(c + Vector((0, 0, h / 2)), (w, d, h), M("black"), bevel=0.04), rot, c))
    f = -1
    D(rotz(rbox(c + Vector((0, f * d / 2 - 0.005, h / 2)), (w * 0.86, 0.02, h * 0.84), M("grille"), bevel=0.01), rot, c))
    for (sx, sz) in ((-0.22, 0.24), (0.22, 0.24), (-0.22, -0.2), (0.22, -0.2)):
        D(rotz(cyl(c + Vector((sx * w / 1.1, f * d / 2 - 0.02, h / 2 + sz * h / 0.9)), 0.18 * w / 1.1, 0.03, M("iron"), seg=16,
                   rot=(math.pi / 2, 0, 0)), rot, c))
        D(rotz(cyl(c + Vector((sx * w / 1.1, f * d / 2 - 0.035, h / 2 + sz * h / 0.9)), 0.06 * w / 1.1, 0.02, M("ironL"), seg=10,
                   rot=(math.pi / 2, 0, 0)), rot, c))
    for (sx, sz) in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        D(rotz(rbox(c + Vector((sx * w / 2, f * d / 2, h / 2 + sz * h / 2)), (0.09, 0.09, 0.09), M("ironL"), bevel=0.015),
               rot, c))
    D(rotz(rbox(c + Vector((w * 0.36, f * d / 2 - 0.02, h * 0.93)), (0.05, 0.01, 0.025), E(CRIMSON, 1.0), bevel=0.004), rot, c))


def road_case(c, w=1.0, d=0.6, h=0.7, rot=0.0, solid=True, m="black"):
    add = S if solid else D
    c = Vector(c)
    add(rotz(rbox(c + Vector((0, 0, h / 2)), (w, d, h), M(m), bevel=0.03), rot, c))
    for sz in (0.08, h - 0.08):
        D(rotz(rbox(c + Vector((0, 0, sz)), (w + 0.02, d + 0.02, 0.05), M("ironL"), bevel=0.01), rot, c))
    for (sx, sy) in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        for sz in (0.04, h - 0.04):
            D(rotz(sphere(c + Vector((sx * w / 2, sy * d / 2, sz)), 0.05, M("ironL"), seg=8, rings=5), rot, c))


def dead_tree(x, y, h=4.5, seed=0, add=None):
    add = add or F
    r2 = random.Random(seed)
    base = Vector((x, y, 0))
    top = base + Vector((r2.uniform(-0.5, 0.5), r2.uniform(-0.5, 0.5), h))
    add(capsule(base, top, 0.22, 0.07, M("woodD"), seg=8, rings=6))

    def branch(p, d, L, r, depth):
        e = p + d * L
        add(capsule(p, e, r, r * 0.55, M("woodD"), seg=6, rings=4))
        if depth > 0:
            for k in range(2):
                nd = (d + Vector((r2.uniform(-0.8, 0.8), r2.uniform(-0.8, 0.8), r2.uniform(-0.1, 0.5)))).normalized()
                branch(e, nd, L * 0.62, r * 0.55, depth - 1)

    for k in range(4):
        t = r2.uniform(0.45, 0.9)
        p = base.lerp(top, t)
        a = r2.uniform(0, math.tau)
        d = Vector((math.cos(a), math.sin(a), r2.uniform(0.3, 0.9))).normalized()
        branch(p, d, h * 0.3, 0.07, 2)


def tombstone(x, y, rot=0.0, s=1.0, seed=0, add=None):
    add = add or D
    r2 = random.Random(seed)
    tilt = r2.uniform(-0.12, 0.12)
    kind = r2.randint(0, 2)
    c = Vector((x, y, 0))
    if kind == 0:
        o1 = rbox((0, 0, 0.45 * s), (0.6 * s, 0.16 * s, 0.9 * s), M("stoneL"), bevel=0.03)
        o2 = cyl((0, 0, 0.9 * s), 0.3 * s, 0.16 * s, M("stoneL"), seg=16, rot=(math.pi / 2, 0, 0))
        parts = [o1, o2]
    elif kind == 1:
        parts = [rbox((0, 0, 0.55 * s), (0.14 * s, 0.14 * s, 1.1 * s), M("stone3"), bevel=0.02),
                 rbox((0, 0, 0.8 * s), (0.6 * s, 0.14 * s, 0.14 * s), M("stone3"), bevel=0.02)]
    else:
        parts = [rbox((0, 0, 0.3 * s), (0.7 * s, 0.25 * s, 0.6 * s), M("stone2"), bevel=0.06, taper=(0.85, 0.9))]
    parts.append(rbox((0, 0, 0.04), (0.8 * s, 0.4 * s, 0.08), M("stoneD"), bevel=0.02))
    for o in parts:
        o.data.transform(Matrix.Rotation(tilt, 4, 'Y'))
        o.data.transform(Matrix.Rotation(rot, 4, 'Z'))
        o.data.transform(Matrix.Translation(c))
        add(o)


def chain(p0, n=10, link=0.09, add=None):
    add = add or D
    p0 = Vector(p0)
    for i in range(n):
        rot = (math.pi / 2, 0, 0) if i % 2 == 0 else (math.pi / 2, 0, math.pi / 2)
        add(torus(p0 - Vector((0, 0, i * link * 1.5)), link, link * 0.22, M("iron"), seg=8, cseg=4, rot=rot))


# ================================================================== GROUND + CENTRE
X0, X1, Y0, Y1 = -19.0, 19.0, -12.0, 12.0


def build_ground():
    S(box((0, 0, -0.52), (44, 30, 1.0), M("ground")))
    # flagstones (visual only)
    tile = 1.5
    nx = int((X1 - X0) / tile); ny = int((Y1 - Y0) / tile)
    tones = ["stone", "stone2", "stoneD", "stone2"]
    for i in range(nx):
        for j in range(ny):
            x = X0 + (i + 0.5) * tile; y = Y0 + (j + 0.5) * tile
            if x * x + y * y < 4.6 ** 2 or (abs(x) > 13.2 and abs(y) < 6.2):
                continue
            k = rnd.randint(0, 3)
            hz = rnd.uniform(-0.012, 0.008)
            D(box((x, y, -0.04 + hz), (tile - 0.07, tile - 0.07, 0.08), M(tones[k])))
    # centre dais: two steps + crimson inlay ring
    S(cyl((0, 0, 0.0), 4.6, 0.18, M("stoneD"), seg=40, bevel=0.03))
    S(cyl((0, 0, 0.09), 4.2, 0.18, M("stone3"), seg=40, bevel=0.03))
    D(torus((0, 0, 0.185), 3.3, 0.04, E(CRIMSON, 0.85), seg=56, cseg=5))
    D(torus((0, 0, 0.185), 2.2, 0.025, E(CRIMSON, 0.6), seg=48, cseg=4))
    for k in range(8):
        a = k * math.tau / 8
        D(rotz(box((math.cos(a) * 2.75, math.sin(a) * 2.75, 0.18), (1.0, 0.06, 0.012), M("mortar")), a, (math.cos(a) * 2.75, math.sin(a) * 2.75, 0)))
    marker("KOTH", (0, 0, 0.2))
    light(CRIMSON, (0, 0, 2.2), 8, 1.4)


# ================================================================== NORTH: cathedral wall
def build_north_wall():
    y = 12.4
    S(box((0, y, 3.5), (44, 1.4, 7.0), M("stone2")))
    D(box((0, y - 0.72, 0.35), (44, 0.06, 0.7), M("stoneD")))           # plinth band
    D(box((0, y - 0.72, 6.6), (44, 0.12, 0.3), M("stoneD")))            # cornice
    for i in range(-4, 5):
        x = i * 4.4
        # buttress
        S(rbox((x, y - 0.95, 2.6), (0.9, 0.9, 5.2), M("stone3"), bevel=0.06, taper=(0.8, 0.7)))
        D(cone((x, y - 0.95, 5.6), 0.45, 0.9, M("stone3"), seg=4, rot=(0, 0, math.pi / 4)))
        if i == 4:
            continue
        # window niche between buttresses
        cx = x + 2.2
        D(wall_shape(arch_points(2.0, 4.2), (cx, y - 0.69, 1.6), 0.05, M("black"), name="niche"))
        D(wall_shape(arch_points(1.6, 3.8), (cx, y - 0.72, 1.8), 0.04, E(GLASS, 0.35), name="glass"))
        # lead tracery
        D(box((cx, y - 0.75, 3.1), (0.06, 0.03, 3.4), M("iron")))
        D(box((cx, y - 0.75, 3.0), (1.6, 0.03, 0.06), M("iron")))
        D(box((cx, y - 0.75, 2.2), (1.6, 0.03, 0.05), M("iron")))
        D(torus((cx, y - 0.75, 4.75), 0.32, 0.04, M("iron"), seg=16, cseg=4, rot=(math.pi / 2, 0, 0)))
        light(GLASS, (cx, y - 1.8, 3.0), 6, 0.6)
    # wall torches on some buttresses
    for x in (-13.2, 0.0, 13.2):
        D(box((x, y - 1.45, 3.0), (0.12, 0.25, 0.12), M("iron")))
        D(cyl((x, y - 1.55, 3.25), 0.09, 0.4, M("iron"), seg=8, r2=0.14))
        for k in range(3):
            D(cone((x + (k - 1) * 0.04, y - 1.55, 3.6 + k * 0.03), 0.07, 0.4, E(FIRE if k != 1 else FIRE2, 1.0), seg=6))
        light(FIRE, (x, y - 2.2, 3.7), 9, 2.2)
        marker("FIRE_%d" % len(markers), (x, y - 1.55, 3.5))


def build_cathedral():
    # far facade behind the wall
    y = 17.0
    F(box((0, y, 9), (34, 6, 18), M("stoneD")))
    for s in (-1, 1):
        tx = s * 12.5
        F(box((tx, y - 0.5, 14), (6, 7, 28), M("stone2")))
        F(cone((tx, y - 0.5, 34.5), 4.4, 13, M("stoneD"), seg=4, rot=(0, 0, math.pi / 4)))
        for k in range(4):
            a = k * math.pi / 2 + math.pi / 4
            F(cone((tx + math.cos(a) * 3.2, y - 0.5 + math.sin(a) * 3.2, 29.5), 0.6, 4, M("stone2"), seg=4))
        for zz in (9, 17, 23):
            F(wall_shape(arch_points(1.4, 3.4), (tx, y - 4.02, zz), 0.05, E(GLASS, 0.4), name="tw"))
    # gable + rose window
    gable = [(-11, 0), (11, 0), (0, 9)]
    F(wall_shape(gable, (0, y - 2.0, 18), 1.0, M("stoneD"), name="gable"))
    F(cyl((0, y - 3.05, 14.5), 4.2, 0.3, M("stone3"), seg=32, rot=(math.pi / 2, 0, 0)))
    F(cyl((0, y - 3.25, 14.5), 3.6, 0.2, E(GLASS, 0.55), seg=32, rot=(math.pi / 2, 0, 0)))
    F(torus((0, y - 3.4, 14.5), 3.6, 0.12, M("iron"), seg=32, cseg=5, rot=(math.pi / 2, 0, 0)))
    F(torus((0, y - 3.4, 14.5), 1.3, 0.1, M("iron"), seg=24, cseg=5, rot=(math.pi / 2, 0, 0)))
    for k in range(12):
        a = k * math.tau / 12
        sp = box((0, 0, 2.45), (0.1, 0.08, 2.3), M("iron"))
        sp.data.transform(Matrix.Rotation(a, 4, 'Y'))
        sp.data.transform(Matrix.Translation((0, y - 3.4, 14.5)))
        F(sp)
    light(GLASS, (0, y - 6, 14), 18, 1.6)
    # pinnacles along the roofline
    for x in range(-9, 10, 3):
        F(cone((x, y - 2.5, 18.8), 0.35, 2.2, M("stone2"), seg=4))
    # big portal arch (dark)
    F(wall_shape(arch_points(5.5, 9.0), (0, y - 3.05, 7.0), 0.1, M("black"), name="portal"))


# ================================================================== SOUTH: fence + graveyard
def build_south():
    y = -12.0
    S(box((0, y, 0.45), (44, 0.9, 0.9), M("stone3")))
    D(box((0, y, 0.93), (44, 1.0, 0.08), M("stoneD")))
    x = -21.8
    while x <= 21.8:
        D(box((x, y, 1.9), (0.05, 0.05, 1.9), M("iron")))
        D(cone((x, y, 2.95), 0.06, 0.2, M("iron"), seg=4))
        x += 0.28
    for zz in (1.25, 2.6):
        D(box((0, y, zz), (44, 0.05, 0.06), M("iron")))
    for i in range(-5, 6):
        px = i * 4.0
        S(rbox((px, y, 1.6), (0.6, 0.6, 3.2), M("stoneD"), bevel=0.04))
        D(sphere((px, y, 3.35), 0.24, M("stone3"), seg=10, rings=6))
        if i in (-4, -1, 2, 5):
            candle_cluster((px, y, 3.2), n=3, seed=i + 40, spread=0.12, hmax=0.2)
    B(box((0, y - 0.1, 4.5), (44, 0.4, 9.0), None))
    # graveyard beyond
    r2 = random.Random(7)
    for k in range(70):
        gx = r2.uniform(-24, 24); gy = r2.uniform(-31, -14.5)
        tombstone(gx, gy, r2.uniform(-0.3, 0.3), r2.uniform(0.8, 1.3), seed=k, add=F)
    for k, (tx, ty) in enumerate(((-17, -16.5), (-6, -20), (7, -17), (18, -22), (-12, -27), (13, -29), (0, -31))):
        dead_tree(tx, ty, r2.uniform(4.5, 7.5), seed=k + 3)
    # mausoleum
    mx, my = 9.5, -24
    F(box((mx, my, 2.0), (5, 4, 4), M("stone2")))
    F(wall_shape([(-3.0, 0), (3.0, 0), (0, 1.8)], (mx, my + 0, 4.0), 4.2, M("stoneD"), name="roof"))
    F(wall_shape(arch_points(1.6, 2.8), (mx, my + 2.02, 0.0), 0.05, M("black"), name="door"))
    for s in (-1, 1):
        F(cyl((mx + s * 1.6, my + 2.1, 1.9), 0.22, 3.8, M("stone3"), seg=8))
    light(GLASS, (mx, my + 3.4, 1.2), 7, 0.8)
    # hills
    for k in range(9):
        a = math.pi * (1.1 + k * 0.1)
        F(rock((math.cos(a) * 70, -40 + math.sin(a) * 20, -6), 16, M("black"), jitter=0.25, seed=k + 90, scale=(2.2, 1.2, 0.8)))
    # moon
    F(sphere((-28, -95, 48), 9, E(MOON, 1.0), seg=24, rings=16))


# ================================================================== STAGES (spawn platforms, east / west)
def build_stage(side):
    s = side  # -1 west (team A), +1 east (team B)
    xin = s * 13.0
    xout = s * 19.0
    cx = (xin + xout) / 2
    H = 1.0
    S(rbox((cx, 0, H / 2), (6.0, 12.0, H), M("wood"), bevel=0.04))
    D(box((cx, 0, H + 0.005), (5.9, 11.9, 0.02), M("cloth")))
    # stage front face planks + crimson LED strip
    D(box((xin + s * -0.01, 0, H - 0.06), (0.02, 12.0, 0.04), E(CRIMSON, 1.0)))
    for k in range(-5, 6):
        D(box((xin - s * 0.01, k * 1.08, H / 2), (0.02, 0.06, H * 0.9), M("woodD")))
    # ramp
    run = 3.0
    rx0 = xin; rx1 = xin - s * run
    pts = [(rx1, 0.0), (rx0, 0.0), (rx0, H)] if s < 0 else [(rx0, 0.0), (rx1, 0.0), (rx0, H)]
    rp = prism(pts, -2.6, 2.6, M("wood"), name="ramp")
    rp.data.transform(Matrix.Rotation(math.pi / 2, 4, 'X'))
    S(rp)
    for k in range(6):
        t = (k + 0.5) / 6
        D(box((rx0 + (rx1 - rx0) * t, 0, H * (1 - t) + 0.02), (0.05, 5.2, 0.02), M("woodD")))
    # backdrop wall + curtain
    S(box((xout + s * 0.6, 0, 4.5), (1.2, 26, 9.0), M("stoneD")))
    for k in range(18):
        yy = -6.0 + k * 0.7
        D(cyl((xout - s * 0.05, yy, 3.2), 0.24, 6.2, M("clothR") if k % 2 else M("cloth"), seg=8))
    D(box((xout - s * 0.1, 0, 6.4), (0.2, 13, 0.4), M("iron")))
    # truss arch with red spot lights
    for yy in (-5.6, 5.6):
        S(box((cx + s * 1.2, yy, 3.6), (0.35, 0.35, 7.2), M("ironL")))
        for k in range(7):
            D(box((cx + s * 1.2, yy, 0.6 + k), (0.4, 0.4, 0.04), M("iron")))
    D(box((cx + s * 1.2, 0, 7.1), (0.4, 11.6, 0.35), M("ironL")))
    for yy in (-3.6, -1.2, 1.2, 3.6):
        D(cyl((cx + s * 1.2 - s * 0.1, yy, 6.65), 0.17, 0.4, M("iron"), seg=10, rot=(0, -s * 0.5, 0)))
        D(cyl((cx + s * 1.2 - s * 0.22, yy, 6.48), 0.13, 0.02, E(CRIMSON, 1.0), seg=10, rot=(0, -s * 0.5, 0)))
    light(CRIMSON, (cx - s * 0.5, -3.0, 5.2), 11, 2.6)
    light(CRIMSON, (cx - s * 0.5, 3.0, 5.2), 11, 2.6)
    for yy in (-4.8, 4.8):
        chain((cx + s * 1.2, yy * 0.75, 6.9), n=12)
    # speaker stacks on stage corners (solid cover)
    for yy in (-5.0, 5.0):
        speaker((xout - s * 1.0, yy, H), 1.2, 0.9, 1.0, rot=(math.pi / 2 if s < 0 else -math.pi / 2))
        speaker((xout - s * 1.0, yy, H + 1.0), 1.2, 0.9, 1.0, rot=(math.pi / 2 if s < 0 else -math.pi / 2))
    # drum kit (west) / amp wall + mic (east) : decoration on stage back
    if s < 0:
        dx = xout + 1.6
        D(cyl((dx, 0, H + 0.5), 0.5, 0.45, M("black"), seg=24, rot=(0, math.pi / 2, 0)))
        D(cyl((dx + 0.24, 0, H + 0.5), 0.46, 0.02, M("bone"), seg=24, rot=(0, math.pi / 2, 0)))
        D(torus((dx + 0.25, 0, H + 0.5), 0.47, 0.025, E(CRIMSON, 0.8), seg=24, cseg=4, rot=(0, math.pi / 2, 0)))
        for (yy, zz, rr) in ((-0.55, 1.05, 0.22), (0.55, 1.05, 0.22), (-0.9, 0.55, 0.28)):
            D(cyl((dx - 0.2, yy, H + zz), rr, 0.3, M("black"), seg=16))
            D(cyl((dx - 0.2, yy, H + zz + 0.16), rr, 0.015, M("bone"), seg=16))
        for (yy, zz) in ((-1.2, 1.5), (1.2, 1.6)):
            D(cyl((dx - 0.3, yy, H + zz), 0.4, 0.02, M("brass"), seg=20, rot=(0.15, 0, 0)))
            D(cyl((dx - 0.3, yy, H + zz / 2), 0.02, zz, M("iron"), seg=6))
        D(cyl((dx - 1.0, 0.0, H + 0.25), 0.25, 0.5, M("black"), seg=12))
    else:
        for yy in (-2.2, -0.9, 0.9, 2.2):
            speaker((xout - s * 0.7, yy, H), 1.2, 0.6, 1.5, rot=-math.pi / 2, solid=False)
        mx = xin + s * 1.8
        D(cyl((mx, 0, H + 0.02), 0.22, 0.04, M("iron"), seg=12))
        D(cyl((mx, 0, H + 0.8), 0.018, 1.55, M("iron"), seg=6))
        D(capsule((mx, 0, H + 1.55), (mx - s * 0.25, 0, H + 1.65), 0.015, 0.015, M("iron")))
        D(capsule((mx - s * 0.25, 0, H + 1.65), (mx - s * 0.33, 0, H + 1.67), 0.035, 0.045, M("ironL")))
    # floor wedges / monitors at stage lip
    for yy in (-3.5, 3.5):
        D(rotz(rbox((xin + s * 0.6, yy, H + 0.22), (0.7, 0.5, 0.4), M("black"), bevel=0.03, taper=(1, 0.5)), 0, (0, 0, 0)))
    candle_cluster((xin + s * 0.4, -5.4, H), n=6, seed=10 + s, hmax=0.4)
    candle_cluster((xin + s * 0.4, 5.4, H), n=6, seed=20 + s, hmax=0.4)
    light(FIRE2, (xin + s * 0.4, -5.4, H + 0.8), 4, 1.0)
    light(FIRE2, (xin + s * 0.4, 5.4, H + 0.8), 4, 1.0)
    team = "A" if s < 0 else "B"
    for i, yy in enumerate((-1.8, 1.8)):
        marker("SPAWN_%s_%d" % (team, i), (s * 16.0, yy, H + 0.1))


# ================================================================== COVER inside the yard
def build_cover():
    for i, (x, y) in enumerate(((-7, 5.6), (7, -5.6), (-7, -5.6), (7, 5.6))):
        pillar(x, y, 3.6 + (i % 2) * 1.3, seed=i + 1, broken=(i % 2 == 0))
    # sarcophagi
    for s in (-1, 1):
        y = s * 8.3
        S(rbox((0, y, 0.5), (2.8, 1.25, 1.0), M("stone3"), bevel=0.05))
        D(rbox((0, y, 1.06), (3.0, 1.4, 0.14), M("stoneL"), bevel=0.04, taper=(0.96, 0.9)))
        D(rbox((0, y, 1.18), (2.2, 0.5, 0.1), M("stone2"), bevel=0.04))
        for sx in (-1.2, 1.2):
            D(rbox((sx, y, 0.5), (0.18, 1.3, 1.0), M("stoneD"), bevel=0.02))
        candle_cluster((1.1, y, 1.13), n=5, seed=30 + s, hmax=0.3)
        candle_cluster((-1.15, y + 0.3, 1.13), n=3, seed=31 + s, hmax=0.22)
        light(FIRE2, (0.8, y, 1.9), 5, 1.2)
    # speaker stacks near the ramps (mid cover)
    for ai, (x, y) in enumerate(((-11.2, 6.2), (11.2, -6.2))):
        speaker((x, y, 0), 1.1, 0.85, 1.0, rot=0.0)
        speaker((x, y, 1.0), 1.1, 0.85, 0.9, rot=0.12)
        marker("AMP_%d" % ai, (x, y - 0.9, 0.05))
    for (x, y) in ((-11.2, -6.2), (11.2, 6.2)):
        road_case((x, y, 0), 1.2, 0.8, 0.9, rot=0.3)
        road_case((x + 0.1, y, 0.9), 0.9, 0.6, 0.6, rot=-0.2, solid=False)
    # braziers
    for bi, (x, y) in enumerate(((-10.5, 10.2), (10.5, 10.2), (-10.5, -10.0), (10.5, -10.0))):
        brazier(x, y)
        marker("BRAZIER_%d" % bi, (x, y, 0.05))
    # scattered rubble
    r2 = random.Random(55)
    for k in range(26):
        D(rock((r2.uniform(-17, 17), r2.uniform(-11, 11), 0.05), r2.uniform(0.08, 0.22), M("stone2"), jitter=0.3, seed=200 + k))


# ================================================================== markers
def build_markers():
    for i, p in enumerate(((-9.5, 0, 0.2), (9.5, 0, 0.2), (0, -6.0, 0.2), (0, 6.0, 0.2))):
        marker("SPAWN_F_%d" % i, p)
    marker("HEALTH_0", (0, 10.3, 0.2))
    marker("HEALTH_1", (0, -10.3, 0.2))
    marker("RAGE_0", (0, 0, 0.35))
    throws = [("crate", (-4.2, 9.6, 0.02)), ("barrel", (4.2, -9.6, 0.02)), ("barrel", (-4.2, -9.6, 0.02)),
              ("crate", (4.2, 9.6, 0.02)), ("crate", (-9.0, -2.8, 0.02)), ("crate", (9.0, 2.8, 0.02))]
    for i, (k, p) in enumerate(throws):
        marker("THROW_%s_%d" % (k, i), p)
    light("#5a66c8", (0, 0, 14), 34, 0.55)       # cold moon fill
    light("#5a66c8", (-12, -6, 9), 18, 0.35)
    light("#5a66c8", (12, 6, 9), 18, 0.35)


def build_arena():
    reset_scene()
    for L in (SOLID, DECO, FAR, BLOCK):
        L.clear()
    markers.clear()
    build_ground()
    build_north_wall()
    build_cathedral()
    build_south()
    build_stage(-1)
    build_stage(1)
    build_cover()
    build_markers()
    solid = join(SOLID, "ENV_Solid")
    deco = join(DECO, "ENV_Deco")
    far = join(FAR, "ENV_Far")
    block = join(BLOCK, "ENV_Block")
    root = empty("Arena", (0, 0, 0))
    for o in (solid, deco, far, block):
        parent_keep(o, root)
    for m in markers:
        parent_keep(m, root)
    print("SOLID verts", len(solid.data.vertices), "DECO verts", len(deco.data.vertices), "FAR", len(far.data.vertices))
    if PREVIEW:
        preview_render()
    bake_all(strip=True)
    export_fbx(os.path.join(MODELS, "Arena", "Arena_Cathedral.fbx"))


def preview_render():
    setup_render(1600, 900, False, 16)
    sc = bpy.context.scene
    sc.render.use_freestyle = False
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.02, 0.035, 1)
    if "ENV_Block" in bpy.data.objects:
        bpy.data.objects["ENV_Block"].hide_render = True
    add_light('SUN', (10, -10, 20), (0, 0, 0), 1.2, (0.7, 0.75, 1.0))
    cam = add_camera((0, -9, 42), (0, 0.5, 0), lens=22)
    render(os.path.join(ROOT, "Art", "arena_preview_top.png"))
    bpy.data.objects.remove(cam)
    add_camera((6, -10.5, 3.2), (-8, 4, 1.2), lens=24)
    render(os.path.join(ROOT, "Art", "arena_preview.png"))


# ================================================================== SEPARATE PROPS

def build_items():
    # Crate -> black road case
    reset_scene()
    road_case((0, 0, 0), 0.95, 0.95, 0.85, solid=False)
    D(rbox((0, -0.48, 0.42), (0.3, 0.02, 0.1), M("ironL"), bevel=0.01))
    D(rbox((0, -0.49, 0.6), (0.18, 0.02, 0.12), E(CRIMSON, 0.7), bevel=0.005))
    join(DECO, "Crate"); DECO.clear()
    bake_all(); export_fbx(os.path.join(MODELS, "Props", "Prop_Crate.fbx"))
    # Barrel -> rusty black oil drum with crimson band
    reset_scene()
    parts = [cyl((0, 0, 0.5), 0.36, 1.0, M("black"), seg=20, bevel=0.02)]
    for z in (0.2, 0.8):
        parts.append(torus((0, 0, z), 0.365, 0.025, M("ironL"), seg=20, cseg=4))
    parts.append(cyl((0, 0, 0.5), 0.364, 0.16, E(CRIMSON, 0.4), seg=20))
    parts.append(cyl((0, 0, 1.0), 0.3, 0.02, M("iron"), seg=20))
    parts.append(cyl((0.18, 0, 1.01), 0.05, 0.03, M("ironL"), seg=8))
    join(parts, "Barrel")
    bake_all(); export_fbx(os.path.join(MODELS, "Props", "Prop_Barrel.fbx"))
    # Health -> blood vial
    reset_scene()
    parts = [cyl((0, 0, 0.25), 0.16, 0.42, E("#8a0a1a", 0.9), seg=16),
             sphere((0, 0, 0.05), 0.18, E("#8a0a1a", 0.9), scale=(1, 1, 0.6), seg=16, rings=8),
             cyl((0, 0, 0.5), 0.07, 0.12, M("bone"), seg=12),
             cyl((0, 0, 0.58), 0.08, 0.06, M("woodD"), seg=12),
             torus((0, 0, 0.44), 0.12, 0.02, M("ironL"), seg=16, cseg=4),
             torus((0, 0, 0.12), 0.17, 0.02, M("ironL"), seg=16, cseg=4)]
    join(parts, "HealthKit")
    bake_all(); export_fbx(os.path.join(MODELS, "Props", "Pickup_Health.fbx"))
    # Rage -> skull with burning eyes
    reset_scene()
    bone = M("bone")
    parts = [sphere((0, 0, 0.1), 0.25, bone, scale=(0.9, 1.0, 0.95), seg=20, rings=14),
             rbox((0, -0.08, -0.1), (0.3, 0.22, 0.18), bone, bevel=0.07),
             rbox((0, -0.12, -0.24), (0.22, 0.14, 0.08), M("boneD"), bevel=0.03)]
    for s in (-1, 1):
        parts.append(sphere((s * 0.09, -0.2, 0.06), 0.065, M("black"), scale=(1, 0.6, 1.1), seg=12, rings=8))
        parts.append(sphere((s * 0.09, -0.235, 0.06), 0.035, E(CRIMSON, 1.0), seg=10, rings=6))
    parts.append(cone((0, -0.25, -0.05), 0.035, 0.06, M("black"), seg=3, rot=(math.pi, 0, 0)))
    for k in range(5):
        parts.append(box(((k - 2) * 0.045, -0.2, -0.2), (0.03, 0.02, 0.05), M("bone")))
    for k in range(5):
        a = k * math.tau / 5
        parts.append(cone((math.cos(a) * 0.12, math.sin(a) * 0.12, 0.38), 0.06, 0.25, E(CRIMSON, 1.0), seg=5))
    join(parts, "RageCrystal")
    bake_all(); export_fbx(os.path.join(MODELS, "Props", "Pickup_Rage.fbx"))


if "items" in ARGS or "all" in ARGS:
    build_items()
if "arena" in ARGS or "all" in ARGS or "preview" in ARGS:
    build_arena()
