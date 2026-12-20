# GRAVEMOSH - Kozmetik aksesuarlar (kafa + sirt). Blender 4.5, arka planda calisir.
# blender -b --factory-startup -P cosmetics.py -- [render]
# Kafa aksesuarlari: kafa merkezi orijinde, kafa yaricapi 0.15 (Unity tarafinda kahramanin kafasina gore olceklenir).
# Sirt aksesuarlari: Socket.Back orijinde. On yuz -Y, yukari +Z (kahramanlarla ayni).
import sys, os, math
sys.path.append(os.path.dirname(__file__))
import importlib, blib
importlib.reload(blib)
from blib import *
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
DO_RENDER = "render" in ARGS

BONE = "#ddd3c0"; BONE_D = "#8a7a64"; HORN_TIP = "#2a2420"; IRON = "#3a3b44"; IRON_D = "#2b2a30"
BLACK = "#121116"; CRIMSON = "#b0122a"; CRIMSON_E = "#e0203a"; GOLD_E = "#ffd37a"; STEEL = "#9a9ca6"
WOOD = "#2b1c17"; WOOD_D = "#1c1210"; MEMBRANE = "#4a0f1c"; WING_BONE = "#151418"; VIOLET_E = "#a77bff"


def bez(p0, p1, p2, p3, t):
    u = 1 - t
    return p0 * (u ** 3) + p1 * (3 * u * u * t) + p2 * (3 * u * t * t) + p3 * (t ** 3)


def tube(points, r0, r1, mats, seg=12):
    """Chain of tapered capsules along points; mats[i] picks the colour per segment."""
    out = []
    n = len(points) - 1
    for i in range(n):
        a = r0 + (r1 - r0) * (i / n)
        b = r0 + (r1 - r0) * ((i + 1) / n)
        m = mats[min(len(mats) - 1, int(i * len(mats) / n))]
        out.append(capsule(points[i], points[i + 1], a, b, m, seg=seg, rings=8))
    return out


def membrane(pts, thick, m, name="mem"):
    """Flat polygon fan through pts (closed), given a small thickness along the face normal."""
    bm = bmesh.new()
    vs = [bm.verts.new(p) for p in pts]
    f = bm.faces.new(vs)
    bmesh.ops.recalc_face_normals(bm, faces=[f])
    ret = bmesh.ops.extrude_face_region(bm, geom=[f])
    nv = [e for e in ret["geom"] if isinstance(e, bmesh.types.BMVert)]
    n = f.normal.copy()
    bmesh.ops.translate(bm, verts=nv, vec=n * thick)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return blib._obj_from_bm(bm, name, m, smooth=False)


# ------------------------------------------------------------------ head pieces
def acc_horns():
    bone = mat(BONE); boneD = mat(BONE_D); tip = mat(HORN_TIP)
    parts = []
    for s in (1, -1):
        p0 = Vector((s * 0.085, -0.03, 0.095)); p1 = Vector((s * 0.19, -0.01, 0.16))
        p2 = Vector((s * 0.24, -0.07, 0.29)); p3 = Vector((s * 0.17, -0.15, 0.35))
        pts = [bez(p0, p1, p2, p3, i / 10) for i in range(11)]
        parts += tube(pts, 0.045, 0.004, [bone, bone, bone, boneD, boneD, tip])
        # growth rings
        for i in (2, 4):
            parts.append(torus(pts[i], 0.042 - i * 0.004, 0.006, boneD, seg=14, cseg=5,
                               rot=(0, math.atan2(pts[i + 1].x - pts[i].x, pts[i + 1].z - pts[i].z), 0)))
    return parts


def acc_thorns():
    iron = mat(IRON_D); iron2 = mat(IRON); tipm = mat(CRIMSON_E, 0.9)
    parts = [torus((0, 0, 0.085), 0.142, 0.019, iron, seg=36, cseg=8, rot=(0.08, 0, 0)),
             torus((0, 0, 0.09), 0.14, 0.016, iron2, seg=36, cseg=8, rot=(-0.07, 0.05, 0))]
    n = 11
    for i in range(n):
        a = (i + 0.5) / n * math.tau
        d = Vector((math.sin(a), -math.cos(a), 0))
        base = Vector((0, 0, 0.088)) + d * 0.142
        L = 0.085 if i % 2 == 0 else 0.06
        tipp = base + (d * 0.55 + Vector((0, 0, 1))).normalized() * L
        mid = base + (tipp - base) * 0.72
        parts.append(capsule(base, mid, 0.022, 0.01, iron2, seg=8, rings=6))
        parts.append(capsule(mid, tipp, 0.01, 0.002, tipm, seg=8, rings=6))
    return parts


def acc_tophat():
    blk = mat(BLACK); band = mat(CRIMSON); bone = mat(BONE); eye = mat(CRIMSON_E, 1.0)
    tilt = (0.0, 0.14, 0.0)
    parts = [cyl((0, 0, 0.118), 0.215, 0.016, blk, seg=36, rot=tilt, bevel=0.006),
             cyl((0.02, 0, 0.235), 0.118, 0.215, blk, seg=32, rot=tilt, r2=0.13, bevel=0.01),
             cyl((0.007, 0, 0.152), 0.123, 0.04, band, seg=32, rot=tilt)]
    parts.append(sphere((0.006, -0.124, 0.152), 0.03, bone, scale=(1, 0.6, 1.05)))
    for s in (1, -1):
        parts.append(sphere((0.006 + s * 0.011, -0.141, 0.157), 0.007, eye))
    return parts


def acc_halo():
    gold = mat(GOLD_E, 1.0)
    parts = []
    gap0, gap1 = math.radians(200), math.radians(245)
    pts = []
    n = 34
    for i in range(n + 1):
        a = gap1 + (math.tau - (gap1 - gap0)) * i / n
        pts.append(Vector((math.cos(a) * 0.15, math.sin(a) * 0.15, 0)))
    M = Matrix.Translation((0, 0.03, 0.29)) @ Matrix.Rotation(-0.3, 4, 'X')
    pts = [M @ p for p in pts]
    for i in range(n):
        parts.append(capsule(pts[i], pts[i + 1], 0.012, 0.012, gold, seg=8, rings=4))
    # small spikes on the ring
    for i in range(2, n, 4):
        c = pts[i]
        out = (c - (M @ Vector((0, 0, 0)))).normalized()
        parts.append(capsule(c, c + out * 0.045, 0.01, 0.002, gold, seg=6, rings=4))
    return parts


# ------------------------------------------------------------------ back pieces
def wing(s, bones_m, mem_m, joint_m=None, membrane_on=True, extra_fingers=0, rm=1.0):
    parts = []
    root = Vector((s * 0.06, 0.03, 0.02)); elbow = Vector((s * 0.30, 0.16, 0.22))
    wrist = Vector((s * 0.58, 0.22, 0.34))
    tips = [Vector((s * 0.92, 0.26, 0.20)), Vector((s * 0.86, 0.28, -0.08)), Vector((s * 0.62, 0.25, -0.26))]
    bottom = Vector((s * 0.16, 0.08, -0.24))
    parts.append(capsule(root, elbow, 0.03 * rm, 0.022 * rm, bones_m, seg=10, rings=6))
    parts.append(capsule(elbow, wrist, 0.022 * rm, 0.016 * rm, bones_m, seg=10, rings=6))
    parts.append(capsule(wrist, wrist + Vector((s * 0.03, 0, 0.09)), 0.016, 0.003, bones_m, seg=8, rings=4))  # claw
    for t in tips:
        parts.append(capsule(wrist, t, 0.012 * rm, 0.004 * rm, bones_m, seg=8, rings=5))
    for k in range(extra_fingers):
        f = (k + 1) / (extra_fingers + 1)
        a = elbow + (wrist - elbow) * f
        t = a + Vector((s * 0.18 * (1 - f) + s * 0.05, 0.05, -0.42 - 0.1 * f))
        parts.append(capsule(a, t, 0.009 * rm, 0.003 * rm, bones_m, seg=8, rings=4))
    if joint_m is not None:
        for p in (elbow, wrist):
            parts.append(sphere(p, 0.03 * rm, joint_m))
    if membrane_on:
        ring = [root, elbow, wrist, tips[0]]
        for a, b in ((tips[0], tips[1]), (tips[1], tips[2]), (tips[2], bottom)):
            mid = (a + b) * 0.5
            pull = (wrist - mid) * 0.22
            ring.append(mid + pull)
            ring.append(b)
        # fan triangles from the root so the concave scallops stay valid
        c = (root + elbow + wrist + tips[1] + bottom) / 5
        for i in range(len(ring)):
            a = ring[i]; b = ring[(i + 1) % len(ring)]
            parts.append(membrane([c, a, b], 0.008, mem_m, name="mem"))
    return parts


def acc_batwings():
    bones = mat(WING_BONE); mem = mat(MEMBRANE)
    return wing(1, bones, mem) + wing(-1, bones, mem) + [sphere((0, 0.03, 0.02), 0.06, bones, scale=(1.4, 0.6, 1))]


def acc_bonewings():
    bone = mat(BONE); glow = mat(VIOLET_E, 0.9)
    return (wing(1, bone, None, glow, membrane_on=False, extra_fingers=3, rm=1.8) +
            wing(-1, bone, None, glow, membrane_on=False, extra_fingers=3, rm=1.8) +
            [sphere((0, 0.03, 0.02), 0.06, bone, scale=(1.4, 0.6, 1))])


def acc_coffin():
    wood = mat(WOOD); woodD = mat(WOOD_D); steel = mat(STEEL); iron = mat(IRON); eye = mat(CRIMSON_E, 0.9)
    pts = [(0.0, 0.46), (0.11, 0.43), (0.18, 0.22), (0.1, -0.46), (-0.1, -0.46), (-0.18, 0.22), (-0.11, 0.43)]
    # prism in XY extruded along Z, then rotate so the outline stands in XZ and depth goes along +Y
    body = prism([(p[0], p[1]) for p in pts], -0.075, 0.075, wood, name="coffin")
    body.data.transform(Matrix.Rotation(math.radians(90), 4, 'X'))
    lid = prism([(p[0] * 0.9, p[1] * 0.94) for p in pts], -0.012, 0.012, woodD, name="lid")
    lid.data.transform(Matrix.Rotation(math.radians(90), 4, 'X'))
    lid.data.transform(Matrix.Translation((0, 0.082, 0)))
    parts = [body, lid]
    parts.append(rbox((0, 0.1, 0.06), (0.05, 0.016, 0.42), steel, bevel=0.006))
    parts.append(rbox((0, 0.1, 0.17), (0.2, 0.016, 0.05), steel, bevel=0.006))
    parts.append(sphere((0, 0.11, 0.17), 0.018, eye))
    for z in (0.3, -0.25):  # straps
        parts.append(rbox((0, -0.005, z), (0.4 - abs(z) * 0.2, 0.17, 0.025), iron, bevel=0.006))
    for x in (0.13, -0.13):
        for z in (0.33, -0.36):
            parts.append(sphere((x * (0.6 if z < 0 else 1), 0.09, z), 0.012, steel))
    for o in parts:
        o.data.transform(Matrix.Translation((0, 0.06, -0.02)))
    return parts


ACCS = {"Acc_Horns": acc_horns, "Acc_Thorns": acc_thorns, "Acc_TopHat": acc_tophat, "Acc_Halo": acc_halo,
        "Acc_BatWings": acc_batwings, "Acc_Coffin": acc_coffin, "Acc_BoneWings": acc_bonewings}


def build(name, fn):
    reset_scene()
    root = empty("HeroRoot", (0, 0, 0))
    parts = fn()
    ob = join(parts, name)
    parent_keep(ob, root)
    return root, ob


def main():
    only = [a for a in ARGS if a != "render"]
    for name, fn in ACCS.items():
        if only and name not in only:
            continue
        root, ob = build(name, fn)
        if DO_RENDER:
            setup_render(360, 360, True, 32)
            head = name in ("Acc_Horns", "Acc_Thorns", "Acc_TopHat", "Acc_Halo")
            tgt = (0, 0, 0.15) if head else (0, 0.1, 0.05)
            dist = 1.1 if head else 2.6
            add_camera((dist * 0.55, -dist, tgt[2] + dist * 0.35), tgt, lens=50)
            add_light('AREA', (-2.0, -2.5, 2.8), (0, 0, 0), 160, (1.0, 0.95, 0.9), 2.0)
            add_light('AREA', (2.5, 2.0, 2.0), (0, 0, 0), 200, (0.9, 0.2, 0.3), 1.2)
            render(os.path.join(os.environ.get("ACC_PREVIEW", "."), name + ".png"))
            for o in list(bpy.data.objects):
                if o.type in ('CAMERA', 'LIGHT'):
                    bpy.data.objects.remove(o)
        bake_all(strip=True)
        export_fbx(os.path.join(MODELS, "Cosmetics", name + ".fbx"))


main()
