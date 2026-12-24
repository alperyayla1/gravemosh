# RUCKUS - Kahraman modelleri: TOKMAK, VOLTAJ, SIREN (Blender 4.5, arka planda calisir)
# blender -b -P heroes.py -- [render]
# Her kahraman, eklem pivotlari olan rijit parcalardan olusur; Unity'de prosedurel animasyonla oynatilir.
import sys, os, math
sys.path.append(os.path.dirname(__file__))
import importlib, blib
importlib.reload(blib)
from blib import *
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
DO_RENDER = "render" in ARGS
ONLY = [a for a in ARGS if a not in ("render",)]

JOINTS = ["Hips", "Spine", "Chest", "Neck", "Head",
          "UpperArm.R", "LowerArm.R", "Hand.R", "UpperArm.L", "LowerArm.L", "Hand.L",
          "UpperLeg.R", "LowerLeg.R", "Foot.R", "UpperLeg.L", "LowerLeg.L", "Foot.L"]
PARENT = {"Hips": None, "Spine": "Hips", "Chest": "Spine", "Neck": "Chest", "Head": "Neck",
          "UpperArm.R": "Chest", "LowerArm.R": "UpperArm.R", "Hand.R": "LowerArm.R",
          "UpperArm.L": "Chest", "LowerArm.L": "UpperArm.L", "Hand.L": "LowerArm.L",
          "UpperLeg.R": "Hips", "LowerLeg.R": "UpperLeg.R", "Foot.R": "LowerLeg.R",
          "UpperLeg.L": "Hips", "LowerLeg.L": "UpperLeg.L", "Foot.L": "LowerLeg.L"}


def mirror_name(j):
    return j.replace(".R", ".L") if j.endswith(".R") else j.replace(".L", ".R")


class Rig:
    def __init__(self, hipZ, spineZ, chestZ, neckZ, headZ, shX, shZ, ua, la, armOut, hipX, kneeZ, ankleZ):
        a = math.radians(armOut)
        a2 = math.radians(armOut * 0.6)
        P = {}
        P["Hips"] = Vector((0, 0, hipZ))
        P["Spine"] = Vector((0, 0, spineZ))
        P["Chest"] = Vector((0, 0, chestZ))
        P["Neck"] = Vector((0, 0, neckZ))
        P["Head"] = Vector((0, 0, headZ))
        sh = Vector((-shX, 0, shZ))
        el = sh + Vector((-math.sin(a) * ua, 0, -math.cos(a) * ua))
        wr = el + Vector((-math.sin(a2) * la, 0, -math.cos(a2) * la))
        P["UpperArm.R"] = sh; P["LowerArm.R"] = el; P["Hand.R"] = wr
        hp = Vector((-hipX, 0, hipZ - 0.06))
        kn = Vector((-hipX * 1.05, 0, kneeZ))
        an = Vector((-hipX * 1.05, 0, ankleZ))
        P["UpperLeg.R"] = hp; P["LowerLeg.R"] = kn; P["Foot.R"] = an
        for j in list(P.keys()):
            if j.endswith(".R"):
                v = P[j]
                P[mirror_name(j)] = Vector((-v.x, v.y, v.z))
        self.P = P
        self.parts = {j: [] for j in JOINTS}
        self.sockets = []  # (name, joint, loc)

    def add(self, joint, *objs):
        for o in objs:
            if o is not None:
                self.parts[joint].append(o)

    def sym(self, joint, *objs):
        """Add to .R joint and mirrored copy to .L joint (objects modelled on the R/-X side)."""
        for o in objs:
            if o is None:
                continue
            self.parts[joint].append(o)
            self.parts[mirror_name(joint)].append(mirror_x(o))

    def socket(self, name, joint, loc):
        self.sockets.append((name, joint, Vector(loc)))

    def build(self, hero, head=1.3, hand=1.15, foot=1.15, limb=1.15):
        root = empty("HeroRoot", (0, 0, 0))
        objs = {}
        sc = {"Head": (head, head, head)}
        for s in ("R", "L"):
            sc["Hand." + s] = (hand, hand, hand)
            sc["Foot." + s] = (foot, foot, foot)
            for l in ("UpperArm.", "LowerArm.", "UpperLeg.", "LowerLeg."):
                sc[l + s] = (limb, limb, 1.0)
        for j in JOINTS:
            ps = self.parts[j]
            if ps:
                ob = join(ps, j)
                set_pivot(ob, self.P[j])
                if j in sc:
                    s3 = sc[j]
                    ob.data.transform(Matrix.Diagonal((s3[0], s3[1], s3[2], 1.0)))
            else:
                ob = empty(j, self.P[j])
            objs[j] = ob
        for j in JOINTS:
            par = objs[PARENT[j]] if PARENT[j] else root
            parent_keep(objs[j], par)
        for (n, j, loc) in self.sockets:
            s3 = sc.get(j, (1, 1, 1))
            d = loc - self.P[j]
            empty(n, self.P[j] + Vector((d.x * s3[0], d.y * s3[1], d.z * s3[2])), objs[j], 0.05)
        root["hero"] = hero
        self.objs = objs
        self.root = root
        return root

    def pose(self, rots):
        for j, r in rots.items():
            if j in self.objs:
                self.objs[j].rotation_euler = tuple(math.radians(x) for x in r)

    def clear_pose(self):
        for ob in self.objs.values():
            ob.rotation_euler = (0, 0, 0)


# ---------------------------------------------------------------- shared palette (dark goth/rock)
LEATHER = "#2a2830"; LEATHER_D = "#1c1b20"; STEEL = "#9a9ca6"; IRON = "#3a3b44"; BONE = "#ddd3c0"
CRIMSON = "#b0122a"; CRIMSON_E = "#e0203a"; SOLE = "#0e0d10"


def spike(base, d, r, length, m):
    base = Vector(base); d = Vector(d).normalized()
    return capsule(base, base + d * length, r, 0.004, m, seg=8, rings=4)


def orient(ob, origin, u, v):
    """Map object-local x->u, y->v, z->u x v, then translate to origin."""
    u = Vector(u).normalized(); v = Vector(v).normalized(); n = u.cross(v)
    Mx = Matrix(((u.x, v.x, n.x, origin[0]), (u.y, v.y, n.y, origin[1]), (u.z, v.z, n.z, origin[2]), (0, 0, 0, 1)))
    ob.data.transform(Mx)
    return ob


def scale_pts(pts, s):
    cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
    return [(cx + (p[0] - cx) * s, cy + (p[1] - cy) * s) for p in pts]


def eyes_glow(rig, z, y, dx, glow_hex, r=0.016, socket=True, socket_hex="#0b0a0d"):
    for s in (-1, 1):
        if socket:
            rig.add("Head", sphere((s * dx, y + 0.012, z), r * 2.7, mat(socket_hex), scale=(1.25, 0.45, 1.25)))
        rig.add("Head", sphere((s * dx, y - 0.004, z), r, mat(glow_hex, 1.0), scale=(1.15, 0.6, 0.8)))


def studs(rig, joint, pts, r=0.014, m=None):
    m = m or mat(STEEL)
    for p in pts:
        rig.add(joint, sphere(p, r, m, seg=8, rings=5))


# =============================================================== TOKMAK (davulcu tank)

def build_tokmak():
    r = Rig(0.90, 1.08, 1.30, 1.78, 1.84, 0.44, 1.64, 0.40, 0.36, 14, 0.17, 0.50, 0.11)
    skin = mat("#cbb29c"); paint = mat("#ebe5da"); black = mat("#101013"); leather = mat(LEATHER); leatherD = mat(LEATHER_D)
    steel = mat(STEEL); iron = mat(IRON); bone = mat(BONE); crim = mat(CRIMSON); crimE = mat(CRIMSON_E, 0.9); sole = mat(SOLE)
    P = r.P
    # --- hips: leather pants + studded belt + skull buckle + chain
    r.add("Hips", rbox((0, 0, 0.93), (0.56, 0.40, 0.28), leather, bevel=0.08),
          rbox((0, 0, 1.05), (0.61, 0.44, 0.09), leatherD, bevel=0.03),
          sphere((0, -0.225, 1.055), 0.062, bone, scale=(1, 0.5, 1)),
          rbox((0, -0.235, 1.02), (0.06, 0.02, 0.03), bone, bevel=0.008))
    for s in (-1, 1):
        r.add("Hips", sphere((s * 0.022, -0.252, 1.062), 0.014, black, scale=(1, 0.5, 1.2)))
    studs(r, "Hips", [(x, -0.222, 1.05) for x in (-0.26, -0.2, -0.14, 0.14, 0.2, 0.26)], 0.016, steel)
    for k in range(6):
        a = k / 5.0
        p = Vector((-0.2 - a * 0.1, -0.2 + a * 0.12, 1.0 - math.sin(a * math.pi) * 0.12))
        r.add("Hips", torus(p, 0.022, 0.007, iron, seg=8, cseg=4, rot=(0, 1.5708 if k % 2 else 0, 0.6)))
    # --- belly (spine) bare skin with abs
    r.add("Spine", sphere((0, -0.03, 1.2), 0.3, skin, scale=(1.05, 0.86, 0.72)))
    for k in range(2):
        for s in (-1, 1):
            r.add("Spine", sphere((s * 0.06, -0.265, 1.14 + k * 0.08), 0.05, skin, scale=(1, 0.45, 0.8)))
    # --- chest: bare muscular torso + leather harness
    r.add("Chest", rbox((0, 0, 1.5), (0.80, 0.50, 0.46), skin, bevel=0.15, taper=(1.12, 1.0)))
    r.sym("Chest", sphere((-0.15, -0.17, 1.58), 0.16, skin, scale=(1.2, 0.62, 0.8)))
    for s in (-1, 1):
        r.add("Chest", rbox((0, -0.255, 1.5), (0.08, 0.03, 0.62), leatherD, bevel=0.012, rot=(0, s * 0.62, 0)))
        r.add("Chest", rbox((s * 0.22, 0.0, 1.75), (0.09, 0.6, 0.05), leatherD, bevel=0.015))
    r.add("Chest", torus((0, -0.275, 1.5), 0.05, 0.016, steel, seg=16, cseg=6, rot=(1.5708, 0, 0)))
    # spiked pauldrons
    for (sx, sz) in ((-0.38, 1.73),):
        r.sym("Chest", sphere((sx, 0.02, sz), 0.19, leather, scale=(1.15, 1.1, 0.7)),
              torus((sx, 0.02, sz - 0.05), 0.17, 0.022, iron, seg=20, cseg=6, rot=(0, 0.35, 0)))
        for (dx, dy, dz) in ((-0.5, 0.0, 1.0), (-0.9, -0.5, 0.6), (-0.9, 0.5, 0.6), (-1.0, 0, 0.15)):
            r.sym("Chest", spike((sx + dx * 0.11, 0.02 + dy * 0.12, sz + dz * 0.07), (dx, dy, dz), 0.035, 0.17, steel))
    # --- bass drum on the back (no text: skull emblem + crimson ring)
    dz = 1.47; dy0 = 0.28; dep = 0.32; R = 0.37
    dyc = dy0 + dep / 2
    r.add("Chest", cyl((0, dyc, dz), R, dep, black, seg=32, rot=(1.5708, 0, 0)),
          torus((0, dy0 + 0.01, dz), R + 0.005, 0.03, iron, seg=32, cseg=6, rot=(1.5708, 0, 0)),
          torus((0, dy0 + dep - 0.01, dz), R + 0.005, 0.03, iron, seg=32, cseg=6, rot=(1.5708, 0, 0)),
          cyl((0, dy0 + dep + 0.002, dz), R - 0.02, 0.012, mat("#17161a"), seg=32, rot=(1.5708, 0, 0)),
          torus((0, dy0 + dep + 0.01, dz), R * 0.72, 0.02, crimE, seg=32, cseg=6, rot=(1.5708, 0, 0)),
          sphere((0, dy0 + dep + 0.012, dz + 0.04), 0.12, bone, scale=(1, 0.22, 1)),
          rbox((0, dy0 + dep + 0.012, dz - 0.09), (0.13, 0.03, 0.08), bone, bevel=0.02))
    for s in (-1, 1):
        r.add("Chest", sphere((s * 0.045, dy0 + dep + 0.035, dz + 0.035), 0.033, black, scale=(1, 0.35, 1.15)))
    r.add("Chest", rbox((0, dy0 + dep + 0.035, dz - 0.03), (0.02, 0.01, 0.035), black, bevel=0.004))
    for k in range(10):
        a = k * math.tau / 10
        r.add("Chest", rbox((math.cos(a) * (R + 0.02), dyc, dz + math.sin(a) * (R + 0.02)), (0.04, 0.16, 0.04), steel, bevel=0.012))
    # --- neck + spiked collar
    r.add("Neck", capsule((0, 0, 1.70), (0, 0, 1.86), 0.13, 0.115, skin),
          torus((0, 0, 1.79), 0.135, 0.03, leatherD, seg=24, cseg=6))
    for k in range(8):
        a = k * math.tau / 8 + 0.2
        r.add("Neck", spike((math.cos(a) * 0.16, math.sin(a) * 0.16, 1.79), (math.cos(a), math.sin(a), 0.1), 0.022, 0.08, steel))
    # --- head: bald, corpse paint, long black beard, topknot
    r.add("Head", sphere((0, 0, 1.96), 0.155, paint, scale=(1, 1, 1.05)),
          rbox((0, -0.035, 1.87), (0.25, 0.22, 0.13), paint, bevel=0.06),
          rbox((0, -0.07, 1.8), (0.2, 0.15, 0.1), black, bevel=0.045),
          capsule((0, -0.12, 1.8), (0, -0.175, 1.52), 0.085, 0.03, black, sx=1.15, sy=0.62),
          torus((0, -0.162, 1.6), 0.05, 0.014, iron, seg=16, cseg=6, rot=(0.2, 0, 0)),
          torus((0, -0.17, 1.55), 0.04, 0.012, iron, seg=16, cseg=6, rot=(0.2, 0, 0)),
          sphere((0, -0.152, 1.93), 0.03, paint, scale=(1, 1, 1.2)),
          sphere((0, 0.11, 2.08), 0.055, black),
          capsule((0, 0.14, 2.07), (0, 0.24, 1.88), 0.04, 0.02, black))
    r.sym("Head", capsule((-0.015, -0.158, 1.895), (-0.1, -0.13, 1.83), 0.024, 0.014, black),
          sphere((-0.155, 0, 1.95), 0.036, paint, scale=(0.6, 1, 1.2)),
          rbox((-0.06, -0.142, 2.015), (0.085, 0.03, 0.026), black, bevel=0.01, rot=(0, 0.35, 0)),
          capsule((-0.058, -0.145, 1.95), (-0.062, -0.14, 1.86), 0.016, 0.004, black))
    eyes_glow(r, 1.965, -0.142, 0.058, CRIMSON_E, r=0.017)
    r.add("Head", rbox((0, -0.153, 1.872), (0.085, 0.014, 0.026), mat("#3a0a12"), bevel=0.008),
          rbox((0, -0.16, 1.882), (0.07, 0.008, 0.008), bone, bevel=0.002))
    # --- arms: huge, bare, spiked leather bracers
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["LowerArm.R"], 0.145, 0.115, skin),
          sphere(P["UpperArm.R"] + Vector((-0.02, 0, -0.03)), 0.165, skin, scale=(1, 1, 1.05)),
          torus(P["LowerArm.R"] + Vector((0, 0, 0.12)), 0.12, 0.018, leatherD, seg=20, cseg=5))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    mid = el.lerp(wr, 0.55)
    r.sym("LowerArm.R", capsule(el, wr, 0.115, 0.1, skin),
          cyl(mid, 0.125, 0.22, leatherD, seg=16, rot=(0, -0.15, 0)),
          torus(mid + Vector((0, 0, 0.09)), 0.125, 0.014, iron, seg=16, cseg=5),
          torus(mid + Vector((0, 0, -0.09)), 0.125, 0.014, iron, seg=16, cseg=5))
    for k in range(4):
        a = k * math.tau / 4 + 0.6
        d = Vector((math.cos(a), math.sin(a), 0))
        r.sym("LowerArm.R", spike(mid + d * 0.12, d, 0.026, 0.1, steel))
    # fists with giant spiked drum mallets
    hc = wr + Vector((-0.01, -0.02, -0.12))
    mal = [rbox(hc, (0.21, 0.23, 0.22), leatherD, bevel=0.085, seg=3)]
    for k in range(4):
        mal.append(sphere(hc + Vector((-0.1 + 0.0, -0.08 + k * 0.0, 0.06 - k * 0.04)), 0.018, steel, seg=8, rings=5))
    tip = hc + Vector((0, -0.66, 0))
    mal += [capsule(hc + Vector((0, 0.12, 0)), hc + Vector((0, -0.56, 0)), 0.042, 0.036, black),
            torus(hc + Vector((0, 0.13, 0)), 0.04, 0.014, iron, seg=12, cseg=5, rot=(1.5708, 0, 0)),
            torus(hc + Vector((0, -0.3, 0)), 0.04, 0.012, crim, seg=12, cseg=5, rot=(1.5708, 0, 0)),
            torus(hc + Vector((0, -0.36, 0)), 0.038, 0.012, crim, seg=12, cseg=5, rot=(1.5708, 0, 0)),
            sphere(tip, 0.15, bone, scale=(1, 1.08, 1)),
            torus(tip, 0.152, 0.022, crim, seg=24, cseg=6, rot=(1.5708, 0, 0))]
    for k in range(6):
        a = k * math.tau / 6
        d = Vector((math.cos(a), 0, math.sin(a)))
        mal.append(spike(tip + d * 0.13 + Vector((0, 0.04, 0)), d, 0.03, 0.11, iron))
    mal.append(spike(tip + Vector((0, -0.15, 0)), (0, -1, 0), 0.03, 0.1, iron))
    r.sym("Hand.R", *mal)
    r.socket("Socket.Weapon", "Hand.R", tip)
    r.socket("Socket.WeaponL", "Hand.L", Vector((-tip.x, tip.y, tip.z)))
    # --- legs: leather pants, steel knee caps, big boots
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.16, 0.125, leather))
    r.sym("LowerLeg.R", capsule(P["LowerLeg.R"], P["Foot.R"] + Vector((0, 0, 0.06)), 0.125, 0.11, leather),
          sphere(P["LowerLeg.R"] + Vector((0, -0.07, 0)), 0.085, steel, scale=(1, 0.6, 1.05)),
          cyl(P["Foot.R"] + Vector((0, 0, 0.14)), 0.135, 0.18, leatherD, seg=16),
          rbox(P["Foot.R"] + Vector((0, -0.13, 0.12)), (0.1, 0.02, 0.025), steel, bevel=0.008),
          rbox(P["Foot.R"] + Vector((0, -0.13, 0.19)), (0.1, 0.02, 0.025), steel, bevel=0.008))
    fx = P["Foot.R"].x
    r.sym("Foot.R", rbox((fx, -0.05, 0.1), (0.22, 0.36, 0.18), leatherD, bevel=0.07),
          rbox((fx, -0.19, 0.085), (0.21, 0.1, 0.14), steel, bevel=0.045),
          rbox((fx, -0.05, 0.022), (0.235, 0.385, 0.045), sole, bevel=0.015))
    r.socket("Socket.Head", "Head", (0, 0, 2.25))
    r.socket("Socket.Back", "Chest", (0, 0.6, 1.5))
    return r


# =============================================================== VOLTAJ (gitarist)

def build_voltaj():
    r = Rig(0.97, 1.12, 1.30, 1.53, 1.59, 0.24, 1.47, 0.29, 0.27, 10, 0.115, 0.53, 0.10)
    skin = mat("#dcc6b4"); leather = mat("#232127"); tee = mat("#cfc8bb"); denim = mat("#2c303c"); black = mat("#101013")
    steel = mat(STEEL); iron = mat(IRON); bone = mat(BONE); hair = mat("#ebe8e2"); stub = mat("#3b3540"); sole = mat(SOLE)
    volt = mat("#8fe3ff", 1.0); crim = mat(CRIMSON)
    P = r.P
    # --- hips: ripped jeans + studded belt + slung bullet belt + wallet chain
    r.add("Hips", rbox((0, 0, 0.96), (0.34, 0.24, 0.22), denim, bevel=0.06),
          rbox((0, 0, 1.05), (0.36, 0.26, 0.055), black, bevel=0.015),
          rbox((0, -0.13, 1.05), (0.07, 0.015, 0.05), steel, bevel=0.008))
    studs(r, "Hips", [(x, -0.13, 1.05) for x in (-0.15, -0.11, -0.07, 0.07, 0.11, 0.15)], 0.011, steel)
    belt = rbox((0, -0.005, 0.99), (0.4, 0.29, 0.04), leather, bevel=0.012, rot=(0, 0.28, 0))
    r.add("Hips", belt)
    for k in range(7):
        x = -0.14 + k * 0.047
        z = 0.99 - x * 0.29
        r.add("Hips", capsule((x, -0.148, z - 0.03), (x, -0.148, z + 0.035), 0.011, 0.006, mat("#c9a65a")))
    for k in range(5):
        a = k / 4.0
        p = Vector((0.12 + a * 0.06, -0.11 + a * 0.2, 0.99 - math.sin(a * math.pi) * 0.1))
        r.add("Hips", torus(p, 0.016, 0.005, steel, seg=8, cseg=4, rot=(0, 1.5708 if k % 2 else 0, 0.6)))
    # --- spine: tee + open jacket hem
    r.add("Spine", rbox((0, 0, 1.17), (0.31, 0.21, 0.2), tee, bevel=0.06),
          rbox((0, 0.04, 1.15), (0.35, 0.16, 0.22), leather, bevel=0.05))
    r.sym("Spine", rbox((-0.14, -0.05, 1.15), (0.08, 0.13, 0.22), leather, bevel=0.03))
    # --- chest: tee with skull print, leather jacket, lapels, popped collar, spiked shoulders
    r.add("Chest", rbox((0, 0, 1.37), (0.41, 0.25, 0.3), tee, bevel=0.08, taper=(1.08, 1.0)),
          rbox((0, 0.05, 1.37), (0.45, 0.17, 0.32), leather, bevel=0.07, taper=(1.08, 1.0)),
          sphere((0, -0.127, 1.39), 0.045, black, scale=(1, 0.3, 1)),
          rbox((0, -0.127, 1.345), (0.05, 0.015, 0.03), black, bevel=0.008))
    for s in (-1, 1):
        r.add("Chest", sphere((s * 0.017, -0.14, 1.393), 0.013, tee, scale=(1, 0.4, 1.1)))
    r.sym("Chest", rbox((-0.16, -0.055, 1.36), (0.1, 0.15, 0.32), leather, bevel=0.03, taper=(1.15, 1.0)),
          rbox((-0.1, -0.13, 1.44), (0.07, 0.02, 0.17), leather, bevel=0.01, rot=(0, -0.45, 0)),
          rbox((-0.09, 0.07, 1.54), (0.13, 0.035, 0.1), leather, bevel=0.012, rot=(-0.35, 0, -0.35)),
          sphere((-0.23, 0.0, 1.46), 0.085, leather, scale=(1.15, 1.1, 0.75)))
    for (dx, dy) in ((-0.2, -0.04), (-0.25, 0.0), (-0.2, 0.04)):
        r.sym("Chest", spike((dx, dy, 1.51), (-0.3, dy * 4, 1), 0.016, 0.06, steel))
    studs(r, "Chest", [(-0.158, -0.132, z) for z in (1.27, 1.31, 1.35)] + [(0.158, -0.132, z) for z in (1.27, 1.31, 1.35)], 0.009, steel)
    # --- neck
    r.add("Neck", capsule((0, 0, 1.5), (0, 0, 1.62), 0.055, 0.055, skin))
    # --- head: white mohawk, shaved sides, black shades with a spark, goatee
    r.add("Head", sphere((0, 0, 1.69), 0.125, skin, scale=(0.95, 1, 1.08)),
          rbox((0, -0.03, 1.63), (0.15, 0.14, 0.09), skin, bevel=0.045),
          sphere((0, 0.008, 1.715), 0.127, stub, scale=(0.97, 1.0, 0.82)),
          sphere((0, -0.119, 1.672), 0.016, skin, scale=(1, 1, 1.25)),
          capsule((0, -0.113, 1.585), (0, -0.108, 1.565), 0.012, 0.006, black),
          rbox((0, -0.118, 1.632), (0.05, 0.012, 0.01), mat("#4a2a30"), bevel=0.004))
    for s in (-1, 1):
        r.add("Head", rbox((s * 0.048, -0.122, 1.705), (0.07, 0.018, 0.045), black, bevel=0.016),
              rbox((s * 0.105, -0.07, 1.712), (0.01, 0.1, 0.012), black, bevel=0.004))
    r.add("Head", rbox((0, -0.126, 1.715), (0.04, 0.012, 0.01), black, bevel=0.003),
          rbox((-0.03, -0.132, 1.718), (0.014, 0.004, 0.008), volt, bevel=0.002))
    r.sym("Head", sphere((-0.122, 0, 1.69), 0.028, skin, scale=(0.6, 1, 1.2)),
          rbox((-0.05, -0.115, 1.745), (0.055, 0.015, 0.012), black, bevel=0.004, rot=(0, 0.3, 0)))
    r.add("Head", torus((0.124, -0.005, 1.66), 0.016, 0.004, steel, seg=10, cseg=4, rot=(0, 1.5708, 0)))
    for i in range(7):
        y = -0.12 + i * 0.04
        hgt = 0.26 - abs(i - 2.5) * 0.03
        tilt = -0.55 + i * 0.17
        base = Vector((0, y, 1.77 - abs(i - 3) * 0.012))
        d = Vector((0, math.sin(tilt), math.cos(tilt)))
        r.add("Head", capsule(base, base + d * hgt, 0.034, 0.006, hair, seg=10, rings=6, sx=0.55))
        r.add("Head", capsule(base + d * (hgt * 0.72), base + d * hgt, 0.012, 0.004, volt, seg=8, rings=4, sx=0.55))
    # --- arms: leather sleeves, spiked wristbands, fingerless gloves
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["LowerArm.R"], 0.072, 0.06, leather))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    r.sym("LowerArm.R", capsule(el, wr, 0.06, 0.05, leather),
          cyl(wr + Vector((0, 0, 0.045)), 0.058, 0.07, black, seg=14))
    for k in range(4):
        a = k * math.tau / 4 + 0.4
        d = Vector((math.cos(a), math.sin(a), 0))
        r.sym("LowerArm.R", spike(wr + Vector((0, 0, 0.045)) + d * 0.055, d, 0.012, 0.045, steel))
    hc = wr + Vector((-0.005, -0.02, -0.07))
    r.sym("Hand.R", rbox(hc, (0.1, 0.12, 0.11), black, bevel=0.04),
          rbox(hc + Vector((0, -0.035, -0.05)), (0.095, 0.07, 0.05), skin, bevel=0.022))
    # --- Flying-V axe guitar (wings spread on X so the V faces the camera; points forward)
    U = Vector((0, -1, 0)); W = Vector((1, 0, 0))
    g = [rbox(hc + Vector((0, -0.12, 0)), (0.065, 0.5, 0.04), black, bevel=0.012)]
    for fz in (-1, 1):
        g.append(rbox(hc + Vector((0, -0.12, fz * 0.021)), (0.05, 0.5, 0.004), mat("#1e1c22"), bevel=0.001))
        for k in range(6):
            g.append(rbox(hc + Vector((0, -0.02 - k * 0.055, fz * 0.024)), (0.052, 0.004, 0.004), steel, bevel=0.0))
    head = prism([(0.0, -0.04), (0.16, -0.07), (0.2, 0.0), (0.16, 0.05), (0.0, 0.04)], -0.018, 0.018, black)
    g.append(orient(head, hc + Vector((0, 0.12, 0)), (0, 1, 0), W))
    for k in range(3):
        for s in (-1, 1):
            g.append(cyl(hc + Vector((s * 0.055, 0.15 + k * 0.035, 0)), 0.008, 0.03, steel, seg=8, rot=(0, 1.5708, 0)))
    V = [(0.0, -0.085), (0.5, -0.29), (0.56, -0.2), (0.3, -0.02), (0.3, 0.02), (0.56, 0.2), (0.5, 0.29), (0.0, 0.085)]
    o = hc + Vector((0, -0.34, 0))
    g.append(orient(prism(scale_pts(V, 1.06), -0.022, 0.022, bone), o + Vector((0, 0.012, 0)), U, W))
    g.append(orient(prism(V, -0.032, 0.032, black), o, U, W))
    for fz in (-1, 1):
        for u in (0.08, 0.17):
            g.append(rbox(o + Vector((0, -u, fz * 0.034)), (0.06, 0.03, 0.008), volt, bevel=0.004))
        g.append(rbox(o + Vector((0, -0.26, fz * 0.034)), (0.05, 0.025, 0.01), steel, bevel=0.004))
        for k in range(4):
            x = -0.018 + k * 0.012
            g.append(box(hc + Vector((x, -0.23, fz * 0.026)), (0.0025, 0.74, 0.002), volt))
    for s in (-1, 1):
        g.append(spike(o + Vector((s * 0.26, -0.52, 0)), (s * 0.4, -1, 0), 0.022, 0.12, steel))
    g.append(orient(prism([(0.3, -0.02), (0.36, 0.0), (0.3, 0.02)], -0.012, 0.012, crim), o, U, W))
    r.add("Hand.R", *g)
    r.socket("Socket.Weapon", "Hand.R", o + Vector((0, -0.3, 0)))
    r.socket("Socket.Muzzle", "Hand.R", o + Vector((0, -0.5, 0)))
    elL, wrL = P["LowerArm.L"], P["Hand.L"]
    r.socket("Socket.WeaponL", "Hand.L", wrL + Vector((0.005, -0.05, -0.08)))
    # --- legs: ripped jeans, combat boots
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.085, 0.068, denim))
    r.add("UpperLeg.L", sphere(P["UpperLeg.L"].lerp(P["LowerLeg.L"], 0.55) + Vector((0, -0.068, 0)), 0.035, skin, scale=(1.2, 0.35, 0.7)))
    r.sym("LowerLeg.R", capsule(P["LowerLeg.R"], P["Foot.R"] + Vector((0, 0, 0.05)), 0.066, 0.052, denim),
          cyl(P["Foot.R"] + Vector((0, 0, 0.12)), 0.07, 0.16, black, seg=14),
          rbox(P["Foot.R"] + Vector((0, -0.07, 0.15)), (0.06, 0.012, 0.016), steel, bevel=0.005),
          rbox(P["Foot.R"] + Vector((0, -0.07, 0.1)), (0.06, 0.012, 0.016), steel, bevel=0.005))
    r.add("LowerLeg.R", sphere(P["LowerLeg.R"] + Vector((0, -0.064, -0.01)), 0.04, skin, scale=(1.2, 0.35, 0.8)))
    fx = P["Foot.R"].x
    r.sym("Foot.R", rbox((fx, -0.05, 0.08), (0.135, 0.28, 0.15), black, bevel=0.05),
          rbox((fx, -0.05, 0.022), (0.145, 0.3, 0.045), sole, bevel=0.015),
          rbox((fx, -0.16, 0.075), (0.13, 0.06, 0.1), mat("#2a2830"), bevel=0.035))
    r.socket("Socket.Head", "Head", (0, 0, 2.02))
    r.socket("Socket.Back", "Chest", (0, 0.2, 1.4))
    return r


# =============================================================== SIREN (goth vokalist destek)

def build_siren():
    r = Rig(0.98, 1.12, 1.29, 1.51, 1.57, 0.2, 1.45, 0.27, 0.25, 8, 0.1, 0.56, 0.16)
    skin = mat("#ece2da"); hair = mat("#141118"); corset = mat("#211d26"); coat = mat("#2a2036"); violet = mat("#7a3cff", 0.55)
    violetD = mat("#3c1c6e"); tights = mat("#1f1c24"); boot = mat("#121116"); steel = mat(STEEL); iron = mat(IRON)
    black = mat("#0c0b0e"); lips = mat("#3d0f2f"); crimE = mat(CRIMSON_E, 0.9); sole = mat(SOLE)
    P = r.P
    # --- hips: layered skirt, tattered hem, coat tails
    r.add("Hips", cyl((0, 0, 0.9), 0.25, 0.24, corset, seg=24, r2=0.16),
          torus((0, 0, 0.785), 0.245, 0.014, violetD, seg=28, cseg=5),
          rbox((0, 0, 1.0), (0.3, 0.21, 0.04), black, bevel=0.012),
          rbox((0, -0.108, 1.0), (0.045, 0.012, 0.035), steel, bevel=0.006))
    for k in range(14):
        a = k * math.tau / 14
        r.add("Hips", cone((math.cos(a) * 0.235, math.sin(a) * 0.235, 0.755), 0.05, 0.09, corset, seg=4,
                           rot=(math.pi, 0, a)))
    r.sym("Hips", rbox((-0.085, 0.15, 0.72), (0.16, 0.035, 0.58), coat, bevel=0.012, rot=(0.14, 0, 0.06)),
          rbox((-0.085, 0.13, 0.72), (0.14, 0.012, 0.54), violetD, bevel=0.004, rot=(0.14, 0, 0.06)),
          rbox((-0.155, 0.04, 0.87), (0.05, 0.2, 0.3), coat, bevel=0.015))
    # --- spine: cinched corset with lacing
    r.add("Spine", rbox((0, 0, 1.13), (0.23, 0.17, 0.22), corset, bevel=0.05, taper=(1.25, 1.18)))
    # --- chest: corset bust, coat back + shoulders, flared victorian collar
    r.add("Chest", rbox((0, 0, 1.34), (0.3, 0.2, 0.24), corset, bevel=0.07, taper=(1.1, 1.05)),
          rbox((0, 0.06, 1.36), (0.34, 0.12, 0.28), coat, bevel=0.05))
    r.sym("Chest", sphere((-0.058, -0.07, 1.37), 0.068, corset, scale=(1, 0.85, 0.85)),
          sphere((-0.19, 0.01, 1.45), 0.072, coat, scale=(1.2, 1.15, 0.8)),
          rbox((-0.15, -0.06, 1.34), (0.05, 0.08, 0.27), coat, bevel=0.02),
          rbox((-0.09, 0.075, 1.6), (0.13, 0.022, 0.2), coat, bevel=0.01, rot=(-0.35, -0.42, 0)),
          rbox((-0.088, 0.062, 1.6), (0.11, 0.008, 0.18), violetD, bevel=0.003, rot=(-0.35, -0.42, 0)))
    for k in range(7):
        z = 1.05 + k * 0.045
        y = -0.087 if z < 1.24 else -0.1 - (z - 1.24) * 0.1
        joint = "Spine" if z < 1.22 else "Chest"
        for s in (-1, 1):
            r.add(joint, rbox((0, y, z), (0.06, 0.006, 0.007), violet, bevel=0.002, rot=(0, s * 0.6, 0)))
    # --- neck + choker
    r.add("Neck", capsule((0, 0, 1.47), (0, 0, 1.6), 0.045, 0.045, skin),
          torus((0, 0, 1.535), 0.05, 0.012, black, seg=20, cseg=5),
          sphere((0, -0.062, 1.525), 0.014, crimE))
    # --- head: pale, long black hair with straight bangs, violet eyes, dark lips
    r.add("Head", sphere((0, 0, 1.66), 0.12, skin, scale=(0.92, 1, 1.07)),
          rbox((0, -0.025, 1.6), (0.12, 0.11, 0.08), skin, bevel=0.04),
          sphere((0, 0.018, 1.69), 0.13, hair, scale=(1.03, 1.05, 1.0)),
          rbox((0, 0.075, 1.45), (0.25, 0.09, 0.42), hair, bevel=0.04, taper=(1.0, 1.2)),
          rbox((0, -0.112, 1.587), (0.04, 0.012, 0.016), lips, bevel=0.006),
          sphere((0, -0.112, 1.635), 0.012, skin, scale=(1, 1, 1.2)))
    for k in range(9):
        x = -0.096 + k * 0.024
        yb = -0.104 + abs(x) * 0.28
        r.add("Head", capsule((x, yb + 0.012, 1.79), (x * 1.04, yb - 0.008, 1.705), 0.024, 0.016, hair, seg=10, rings=6, sx=1.0, sy=0.6))
    r.sym("Head", rbox((-0.105, -0.02, 1.56), (0.05, 0.13, 0.27), hair, bevel=0.02),
          sphere((-0.042, -0.1, 1.664), 0.024, mat("#f6f3ee"), scale=(1.1, 0.5, 0.9)),
          sphere((-0.042, -0.111, 1.664), 0.0135, mat("#a77bff", 0.85), scale=(1, 0.6, 1.1)),
          rbox((-0.072, -0.1, 1.676), (0.04, 0.008, 0.008), black, bevel=0.002, rot=(0, -0.45, 0)),
          rbox((-0.043, -0.104, 1.695), (0.045, 0.008, 0.007), black, bevel=0.002, rot=(0, 0.2, 0)))
    # --- arms: coat sleeves, flared cuffs, pale hands
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["LowerArm.R"], 0.054, 0.046, coat))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    r.sym("LowerArm.R", capsule(el, wr + Vector((0, 0, 0.05)), 0.047, 0.045, coat),
          cyl(wr + Vector((0, 0, 0.04)), 0.075, 0.1, coat, seg=16, r2=0.05),
          torus(wr + Vector((0, 0, -0.01)), 0.073, 0.01, violet, seg=16, cseg=4))
    hc = wr + Vector((0, -0.01, -0.06))
    r.sym("Hand.R", sphere(hc, 0.05, skin, scale=(0.85, 1, 1.1)))
    # --- the slugger's bat (axis -Y from the fist): blackened wood, nails through the barrel, barbed wire, violet grip tape
    wood = mat("#3b2a22"); woodD = mat("#21160f")
    Y = lambda d: hc + Vector((0, d, 0))
    bat = [cyl(Y(0.13), 0.042, 0.035, woodD, seg=16, rot=(1.5708, 0, 0)),                 # knob
           capsule(Y(0.12), Y(-0.3), 0.025, 0.029, wood, seg=14, rings=8),               # handle
           capsule(Y(-0.28), Y(-0.6), 0.029, 0.064, wood, seg=18, rings=8),              # flare
           capsule(Y(-0.58), Y(-0.9), 0.064, 0.071, wood, seg=20, rings=10),             # barrel
           sphere(Y(-0.905), 0.071, woodD, scale=(1, 0.35, 1), seg=20, rings=8)]         # end cap
    for k in range(7):                                                                    # grip tape wraps
        bat.append(torus(Y(0.08 - k * 0.05), 0.029, 0.0075, violet, seg=14, cseg=4, rot=(1.5708 + 0.25, 0, 0)))
    for y in (-0.66, -0.8):                                                               # barbed wire
        bat.append(torus(Y(y), 0.07, 0.006, iron, seg=28, cseg=4, rot=(1.5708 + 0.18, 0, 0)))
        for k in range(6):
            a = k * math.tau / 6 + y * 3
            d = Vector((math.cos(a), 0, math.sin(a)))
            bat.append(spike(Y(y) + d * 0.068, d + Vector((0, 0.3, 0)), 0.005, 0.035, iron))
    for k in range(11):                                                                   # nails
        a = k * 2.39996
        y = -0.6 - (k / 10.0) * 0.28
        d = Vector((math.cos(a), 0, math.sin(a)))
        rr = 0.066 if y > -0.62 else 0.07
        bat.append(spike(Y(y) + d * (rr - 0.01), d, 0.0075, 0.085, steel))
    bat.append(torus(Y(-0.6), 0.066, 0.012, violet, seg=24, cseg=5, rot=(1.5708, 0, 0)))  # violet band
    r.add("Hand.R", *bat)
    r.socket("Socket.Weapon", "Hand.R", Y(-0.82))
    r.socket("Socket.Muzzle", "Hand.R", Y(-0.95))
    wrL = P["Hand.L"]
    r.socket("Socket.WeaponL", "Hand.L", wrL + Vector((0, -0.04, -0.07)))
    # --- legs: black tights, knee-high platform boots
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.072, 0.056, tights))
    kn, an = P["LowerLeg.R"], P["Foot.R"]
    r.sym("LowerLeg.R", capsule(kn, an + Vector((0, 0, 0.04)), 0.056, 0.045, tights),
          cyl(kn.lerp(an, 0.55) + Vector((0, 0, 0.0)), 0.062, 0.3, boot, seg=16, r2=0.068))
    for t in (0.35, 0.55, 0.75):
        r.sym("LowerLeg.R", rbox(kn.lerp(an, t) + Vector((0, -0.062, 0)), (0.07, 0.012, 0.016), steel, bevel=0.005))
    fx = an.x
    r.sym("Foot.R", rbox((fx, -0.04, 0.13), (0.11, 0.24, 0.1), boot, bevel=0.04),
          rbox((fx, -0.04, 0.045), (0.125, 0.27, 0.09), sole, bevel=0.02),
          rbox((fx, -0.04, 0.09), (0.127, 0.272, 0.01), violetD, bevel=0.003))
    r.socket("Socket.Head", "Head", (0, 0, 1.92))
    r.socket("Socket.Back", "Chest", (0, 0.2, 1.33))
    return r


HEROES = {
    "Tokmak": (build_tokmak, "#e0203a", {"UpperArm.R": (-150, 15, 0), "LowerArm.R": (-50, 0, 0), "UpperArm.L": (-45, -20, 0),
                                         "LowerArm.L": (-60, 0, 0), "Chest": (6, 0, -8), "Head": (-4, 0, 6),
                                         "UpperLeg.R": (0, 10, 0), "UpperLeg.L": (0, -10, 0)}),
    "Voltaj": (build_voltaj, "#8fe3ff", {"UpperArm.R": (-25, 20, 0), "LowerArm.R": (-105, 0, 0), "UpperArm.L": (-165, -15, 0),
                                         "LowerArm.L": (-25, 0, 0), "Chest": (-4, 0, 12), "Head": (-6, 0, -8),
                                         "UpperLeg.R": (0, 8, 0), "UpperLeg.L": (6, -10, 0), "Hips": (0, 0, -8)}),
    "Siren": (build_siren, "#9b5cff", {"UpperArm.R": (-25, 25, 0), "LowerArm.R": (-80, 0, 0),
                                       "UpperArm.L": (-50, -55, 0),
                                       "LowerArm.L": (-25, 0, 0), "Head": (6, 0, -10), "Chest": (0, 0, -6), "Hips": (0, 0, 6),
                                       "UpperLeg.L": (-8, 0, 4), "LowerLeg.L": (14, 0, 0)}),
}
SCALES = {"Tokmak": dict(head=1.12, hand=1.2, foot=1.08, limb=1.05),
          "Voltaj": dict(head=1.22, hand=1.2, foot=1.1, limb=1.08),
          "Siren": dict(head=1.25, hand=1.12, foot=1.05, limb=1.0)}


def render_hero(name, rig, accent, pose):
    rig.pose(pose)
    bpy.context.view_layer.update()
    head = rig.objs["Head"].matrix_world.translation.z
    h = head + 0.35
    setup_render(600, 900, True, 48)
    acc = hex2rgb(accent)
    cam = add_camera((1.5 * h / 2.0, -4.3 * h / 2.0, h * 0.62), (0, 0, h * 0.49), lens=55)
    add_light('AREA', (-2.0, -2.5, 2.8), (0, 0, 1.0), 160, (1.0, 0.95, 0.9), 2.0)
    add_light('AREA', (2.5, 2.0, 2.0), (0, 0, 1.2), 260, acc, 1.2)
    add_light('AREA', (-2.5, 2.2, 1.6), (0, 0, 1.2), 160, (0.4, 0.5, 1.0), 1.2)
    render(os.path.join(RENDERS, "Hero_%s_Full.png" % name))
    # face portrait (notr poz)
    rig.clear_pose()
    bpy.context.view_layer.update()
    bpy.context.scene.render.resolution_x = 320
    bpy.context.scene.render.resolution_y = 320
    hz = rig.objs["Head"].matrix_world.translation.z + 0.08
    bpy.data.objects.remove(cam)
    add_camera((0.32, -1.25, hz + 0.05), (0, 0, hz - 0.02), lens=75)
    render(os.path.join(RENDERS, "Hero_%s_Face.png" % name))
    rig.clear_pose()


def main():
    for name, (fn, accent, pose) in HEROES.items():
        if ONLY and name not in ONLY:
            continue
        reset_scene()
        rig = fn()
        rig.build(name, **SCALES.get(name, {}))
        if DO_RENDER:
            render_hero(name, rig, accent, pose)
            for o in list(bpy.data.objects):
                if o.type in ('CAMERA', 'LIGHT'):
                    bpy.data.objects.remove(o)
        bake_all(strip=True)
        export_fbx(os.path.join(MODELS, "Heroes", "Hero_%s.fbx" % name))


if __name__ == "__main__":  # zombies.py buradan Rig ve yardimcilari alir
    main()
