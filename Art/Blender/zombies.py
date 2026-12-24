# GRAVEMOSH - Suru modelleri: ROADIE, DIVER, FEEDBACK, HEADLINER (Blender 4.5, arka planda calisir)
# blender -b --factory-startup -P zombies.py -- [preview=<klasor>] [isim ...]
# Fikir: konserin olu ekibi. Kahramanlarla ayni iskelet (17 kemik) kullanilir, boylece ayni animator oynatir.
import sys, os, math
sys.path.append(os.path.dirname(__file__))
import heroes
from heroes import *
from blib import *
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = next((a.split("=", 1)[1] for a in ARGS if a.startswith("preview=")), None)
ONLY = [a for a in ARGS if "=" not in a]

# palette: SKIN, SHIRT and GLOW are swapped at runtime for variety (Cosmetics.MobMaps)
SKIN = "#8f9c78"; SKIN_D = "#66724f"; SHIRT = "#2b2a33"; GLOW = "#b6ff3c"
FLESH = "#7a2430"; FLESH_D = "#4a121c"; DENIM = "#39404f"; TAPE = "#b9b4a6"; CABLE = "#121116"; RUST = "#7b4a2c"


def zombie_face(r, z, y, w, jaw=0.05, glow=GLOW, eye=0.02, skin=SKIN):
    """Sunken sockets, uneven glowing eyes, a hanging jaw with teeth."""
    sk = mat(skin); dk = mat("#17120f"); teeth = mat(BONE); fl = mat(FLESH_D)
    for s, e in ((-1, eye), (1, eye * 0.68)):
        r.add("Head", sphere((s * w * 0.42, y + 0.018, z), eye * 2.1, dk, scale=(1.15, 0.5, 1.05)),
              sphere((s * w * 0.42, y - eye * 0.75, z), e, mat(glow, 1.0), scale=(1.1, 0.7, 0.9)))
    r.add("Head", rbox((0, y + 0.012, z + 0.055), (w * 1.55, 0.05, 0.035), sk, bevel=0.014, rot=(0.25, 0.07, 0)))
    r.add("Head", rbox((0, y + 0.02, z - 0.012), (0.02, 0.02, 0.035), dk, bevel=0.005))
    zj = z - 0.1 - jaw
    r.add("Head", rbox((0.008, y + 0.035, z - 0.085 - jaw * 0.4), (w * 0.95, 0.04, 0.05 + jaw), fl, bevel=0.012),
          rbox((0.012, y + 0.02, zj), (w * 1.05, 0.085, 0.035), sk, bevel=0.015, rot=(-0.1, 0.09, 0)))
    for k in range(5):
        x = (k - 2) * w * 0.2
        r.add("Head", cone((x, y + 0.004, z - 0.075), 0.009, 0.026, teeth, seg=5, rot=(math.pi, 0, 0)))
        if k != 1:
            r.add("Head", cone((x + 0.01, y - 0.008, zj + 0.028), 0.009, 0.024, teeth, seg=5))


def ribs(r, joint, x, y, z, n, w, gap, bone, side=-1):
    """Exposed ribs over a dark hole."""
    r.add(joint, rbox((x, y + 0.02, z - gap * (n - 1) * 0.5), (w * 0.95, 0.04, gap * n + 0.02), mat(FLESH_D), bevel=0.015))
    for k in range(n):
        zz = z - k * gap
        r.add(joint, capsule((x - w * 0.5, y + 0.012, zz + 0.012), (x + w * 0.45, y - 0.012, zz - 0.006), 0.0115, 0.008, bone, seg=8, rings=5))


def claws(r, joint, hc, m, n=4, length=0.09, spread=0.022, rad=0.012, sym=False):
    for k in range(n):
        x = (k - (n - 1) / 2) * spread
        a = hc + Vector((x, -0.035, -0.025))
        c = capsule(a, a + Vector((x * 0.35, -length * 0.55, -length * 0.8)), rad, 0.003, m, seg=8, rings=5)
        (r.sym if sym else r.add)(joint, c)


def rags(r, joint, z, rx, ry, m, n=11, length=0.12, skip=()):
    for k in range(n):
        if k in skip:
            continue
        a = k * math.tau / n
        L = length * (0.7 + 0.6 * ((k * 37 % 11) / 11.0))
        r.add(joint, cone((math.cos(a) * rx, math.sin(a) * ry, z - L * 0.4), 0.042, L, m, seg=4, rot=(math.pi, 0, a)))


# =============================================================== ROADIE: the shambler (dead stage crew)
def build_roadie():
    r = Rig(0.93, 1.07, 1.25, 1.47, 1.53, 0.21, 1.42, 0.29, 0.28, 9, 0.105, 0.52, 0.12)
    P = r.P
    skin = mat(SKIN); skinD = mat(SKIN_D); shirt = mat(SHIRT); pants = mat(DENIM); bone = mat(BONE); tape = mat(TAPE)
    cable = mat(CABLE); boot = mat("#1a1715"); steel = mat(STEEL); blood = mat(FLESH); crim = mat(CRIMSON)
    r.add("Hips", rbox((0, 0, 0.93), (0.32, 0.22, 0.17), pants, bevel=0.05),
          rbox((0, 0, 1.0), (0.335, 0.235, 0.045), mat(LEATHER_D), bevel=0.012),
          rbox((0.17, -0.03, 0.93), (0.05, 0.11, 0.13), mat(LEATHER), bevel=0.012),       # tool pouch
          capsule((0.18, -0.06, 0.97), (0.185, -0.075, 1.09), 0.012, 0.012, crim, seg=8, rings=5))  # screwdriver
    r.add("Spine", rbox((0, 0.005, 1.12), (0.29, 0.2, 0.22), shirt, bevel=0.06))
    r.add("Chest", rbox((0, 0.015, 1.33), (0.37, 0.24, 0.28), shirt, bevel=0.085, taper=(1.05, 0.95)))
    rags(r, "Spine", 1.03, 0.135, 0.098, shirt, n=12, length=0.1, skip=(8, 9))
    ribs(r, "Chest", -0.085, -0.112, 1.375, 4, 0.13, 0.038, bone)
    r.add("Chest", rbox((0.085, -0.108, 1.36), (0.085, 0.012, 0.055), tape, bevel=0.004, rot=(0, 0.12, 0)),   # crew pass
          rbox((0.085, -0.115, 1.345), (0.06, 0.006, 0.012), crim, bevel=0.002, rot=(0, 0.12, 0)))
    # a coil of cable across the chest
    for k in range(3):
        r.add("Chest", torus((0.015, 0.012, 1.3 + k * 0.012), 0.215 + k * 0.012, 0.0125, cable, seg=30, cseg=6, rot=(0.25, 0.72 + k * 0.05, 0)))
    r.add("Chest", capsule((0.16, -0.12, 1.14), (0.19, -0.13, 0.99), 0.012, 0.012, cable, seg=8, rings=5),
          cyl((0.193, -0.13, 0.965), 0.015, 0.05, steel, seg=10))
    r.sym("Chest", sphere((-0.19, 0.012, 1.42), 0.078, shirt, scale=(1.1, 1.05, 0.9)))
    r.add("Neck", capsule((0, 0.01, 1.44), (0, -0.01, 1.57), 0.052, 0.047, skin),
          torus((0, 0, 1.475), 0.062, 0.014, blood, seg=18, cseg=5))
    # head: bald on one side, headset
    r.add("Head", sphere((0, 0, 1.655), 0.122, skin, scale=(0.94, 1.02, 1.08)),
          sphere((0.03, 0.03, 1.7), 0.112, mat("#1e1a18"), scale=(0.9, 1.0, 0.86)),
          sphere((-0.07, -0.03, 1.735), 0.034, mat(FLESH), scale=(1, 1, 0.6)))
    zombie_face(r, 1.655, -0.108, 0.11, jaw=0.045)
    r.add("Head", torus((0, 0.01, 1.665), 0.133, 0.012, cable, seg=26, cseg=6, rot=(1.5708, 0, 0)),
          cyl((0.127, 0.0, 1.655), 0.042, 0.035, cable, seg=16, rot=(0, 1.5708, 0)),
          cyl((-0.127, 0.0, 1.655), 0.042, 0.035, cable, seg=16, rot=(0, 1.5708, 0)),
          capsule((0.13, -0.03, 1.63), (0.07, -0.15, 1.565), 0.006, 0.006, steel, seg=6, rings=4),
          sphere((0.068, -0.155, 1.562), 0.019, cable, seg=10, rings=7))
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["UpperArm.R"].lerp(P["LowerArm.R"], 0.62), 0.062, 0.06, shirt),
          capsule(P["UpperArm.R"].lerp(P["LowerArm.R"], 0.5), P["LowerArm.R"], 0.046, 0.042, skin))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    r.sym("LowerArm.R", capsule(el, wr, 0.044, 0.038, skin))
    r.add("LowerArm.R", *[torus(el.lerp(wr, 0.35 + k * 0.13), 0.046, 0.012, tape, seg=16, cseg=5, rot=(0.12 * (k - 1), 0.1, 0)) for k in range(4)])
    elL, wrL = P["LowerArm.L"], P["Hand.L"]
    r.add("LowerArm.L", capsule(elL.lerp(wrL, 0.45) + Vector((0, -0.03, 0)), elL.lerp(wrL, 0.85) + Vector((0, -0.036, 0)), 0.013, 0.013, bone, seg=8, rings=5),
          rbox(elL.lerp(wrL, 0.62) + Vector((0, -0.022, 0)), (0.05, 0.03, 0.12), blood, bevel=0.012))
    hc = wr + Vector((0, -0.01, -0.055))
    r.sym("Hand.R", sphere(hc, 0.05, skinD, scale=(0.9, 0.85, 1.1)))
    claws(r, "Hand.R", hc, skinD, length=0.08, sym=True)
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.088, 0.066, pants),
          rbox(P["UpperLeg.R"].lerp(P["LowerLeg.R"], 0.6) + Vector((-0.07, 0, 0)), (0.035, 0.1, 0.12), pants, bevel=0.012))
    kn, an = P["LowerLeg.R"], P["Foot.R"]
    r.sym("LowerLeg.R", capsule(kn, an + Vector((0, 0, 0.03)), 0.066, 0.055, pants),
          cyl(an + Vector((0, 0, 0.055)), 0.066, 0.15, boot, seg=16))
    r.add("LowerLeg.R", sphere(kn + Vector((0, -0.055, 0)), 0.036, blood, scale=(1.1, 0.5, 1.2)), sphere(kn + Vector((0, -0.066, 0.004)), 0.02, bone, scale=(1.1, 0.6, 1.2)))
    fx = an.x
    r.sym("Foot.R", rbox((fx, -0.045, 0.085), (0.12, 0.27, 0.1), boot, bevel=0.04), rbox((fx, -0.045, 0.025), (0.13, 0.285, 0.05), mat(SOLE), bevel=0.015))
    r.socket("Socket.Weapon", "Hand.R", hc + Vector((0, -0.08, -0.06)))
    r.socket("Socket.WeaponL", "Hand.L", P["Hand.L"] + Vector((0, -0.09, -0.11)))
    r.socket("Socket.Head", "Head", (0, 0, 1.86))
    r.socket("Socket.Back", "Chest", (0, 0.16, 1.32))
    return r


# =============================================================== DIVER: the runner (never landed that stage dive)
def build_diver():
    r = Rig(0.9, 1.03, 1.19, 1.39, 1.45, 0.17, 1.35, 0.31, 0.33, 12, 0.085, 0.5, 0.1)
    P = r.P
    skin = mat(SKIN); skinD = mat(SKIN_D); vest = mat(SHIRT); bone = mat(BONE); pants = mat("#1d1b22"); steel = mat(STEEL)
    hair = mat("#d2ff5a", 0.35); blood = mat(FLESH); crim = mat(CRIMSON)
    r.add("Hips", rbox((0, 0, 0.9), (0.25, 0.17, 0.15), pants, bevel=0.045),
          torus((0, 0, 0.955), 0.128, 0.016, mat(LEATHER_D), seg=24, cseg=6))
    for k in range(8):
        a = k * math.tau / 8 + 0.2
        r.add("Hips", spike((math.cos(a) * 0.135, math.sin(a) * 0.105, 0.955), (math.cos(a), math.sin(a), 0), 0.012, 0.035, steel))
    # wasted waist: spine shows
    r.add("Spine", capsule((0, 0.0, 0.98), (0, 0.0, 1.17), 0.085, 0.1, skin, sx=1.1, sy=0.8),
          rbox((0, -0.07, 1.07), (0.11, 0.03, 0.11), mat(FLESH_D), bevel=0.02))
    for k in range(4):
        r.add("Spine", rbox((0, 0.075, 1.0 + k * 0.05), (0.032, 0.035, 0.028), bone, bevel=0.008))
    r.add("Chest", rbox((0, 0.01, 1.27), (0.29, 0.19, 0.24), skin, bevel=0.075, taper=(1.12, 1.0)))
    ribs(r, "Chest", 0.0, -0.088, 1.315, 5, 0.17, 0.036, bone)
    r.sym("Chest", rbox((-0.115, -0.005, 1.27), (0.09, 0.215, 0.27), vest, bevel=0.03),
          sphere((-0.165, 0.01, 1.365), 0.064, vest, scale=(1.05, 1.1, 0.85)))
    r.add("Chest", rbox((0, 0.105, 1.27), (0.25, 0.03, 0.27), vest, bevel=0.012), rbox((0, 0.123, 1.29), (0.13, 0.008, 0.13), crim, bevel=0.003, rot=(0, 0.785, 0)))
    for s in (-1, 1):
        for k in range(3):
            r.add("Chest", spike((s * (0.135 + k * 0.03), 0.01, 1.42 - k * 0.018), (s * (0.2 + k * 0.4), 0, 1), 0.016, 0.075, steel))
    r.add("Neck", capsule((0, 0, 1.36), (0, -0.02, 1.48), 0.04, 0.038, skin), torus((0, -0.005, 1.41), 0.048, 0.013, mat(LEATHER_D), seg=18, cseg=5))
    for k in range(6):
        a = k * math.tau / 6
        r.add("Neck", spike((math.cos(a) * 0.055, math.sin(a) * 0.055 - 0.005, 1.41), (math.cos(a), math.sin(a), 0.1), 0.009, 0.034, steel))
    r.add("Head", sphere((0, 0, 1.56), 0.108, skin, scale=(0.88, 1.06, 1.12)))
    zombie_face(r, 1.565, -0.103, 0.095, jaw=0.06, eye=0.018)
    # tall mohawk, glowing tips
    for k in range(8):
        t = k / 7.0
        a = -0.75 + t * 2.3
        base = Vector((0, math.sin(a) * 0.105, 1.565 + math.cos(a) * 0.115))
        d = Vector((0, math.sin(a) * 0.9 + 0.15, math.cos(a)))
        r.add("Head", capsule(base, base + d.normalized() * (0.2 - 0.09 * abs(t - 0.35)), 0.03, 0.006, hair, seg=8, rings=5, sx=0.42, sy=1.0))
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["LowerArm.R"], 0.044, 0.035, skin))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    r.sym("LowerArm.R", capsule(el, wr, 0.037, 0.03, skinD), sphere(el, 0.04, skinD), cyl(wr.lerp(el, 0.16), 0.04, 0.06, mat(LEATHER_D), seg=14))
    hc = wr + Vector((0, -0.01, -0.05))
    r.sym("Hand.R", sphere(hc, 0.045, skinD, scale=(0.95, 0.8, 1.05)))
    claws(r, "Hand.R", hc, bone, length=0.17, spread=0.025, rad=0.013, sym=True)
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.067, 0.048, pants))
    kn, an = P["LowerLeg.R"], P["Foot.R"]
    r.sym("LowerLeg.R", capsule(kn, kn.lerp(an, 0.4), 0.05, 0.05, pants), capsule(kn.lerp(an, 0.25), an, 0.036, 0.032, skin))
    fx = an.x
    r.add("Foot.R", rbox((fx, -0.04, 0.07), (0.085, 0.22, 0.09), mat(CRIMSON), bevel=0.03), rbox((fx, -0.04, 0.02), (0.095, 0.235, 0.035), mat(TAPE), bevel=0.012))
    r.add("Foot.L", rbox((-fx, -0.04, 0.045), (0.075, 0.2, 0.06), skinD, bevel=0.025))
    for k in range(4):
        r.add("Foot.L", capsule((-fx - 0.027 + k * 0.018, -0.13, 0.04), (-fx - 0.03 + k * 0.02, -0.175, 0.012), 0.011, 0.005, bone, seg=6, rings=4))
    r.socket("Socket.Weapon", "Hand.R", hc + Vector((0, -0.12, -0.12)))
    r.socket("Socket.WeaponL", "Hand.L", P["Hand.L"] + Vector((0, -0.13, -0.17)))
    r.socket("Socket.Head", "Head", (0, 0, 1.78))
    r.socket("Socket.Back", "Chest", (0, 0.13, 1.27))
    return r


# =============================================================== FEEDBACK: the bloater (a blown speaker grown into his belly)
def build_feedback():
    r = Rig(0.84, 1.0, 1.24, 1.5, 1.55, 0.31, 1.42, 0.26, 0.26, 20, 0.16, 0.45, 0.12)
    P = r.P
    skin = mat(SKIN); skinD = mat(SKIN_D); shirt = mat(SHIRT); cable = mat(CABLE); steel = mat(STEEL); iron = mat(IRON)
    glow = mat(GLOW, 0.9); cone_m = mat("#26232b"); blood = mat(FLESH); pants = mat("#2f2a33"); boot = mat("#1a1715")
    r.add("Hips", sphere((0, 0.01, 0.84), 0.25, pants, scale=(1.12, 0.92, 0.72)))
    r.add("Spine", sphere((0, -0.05, 1.08), 0.35, skin, scale=(1.02, 0.98, 0.95), seg=28, rings=18))
    # the speaker: steel rim, dark cone, glowing dust cap, torn skin around it
    c = Vector((0, -0.425, 1.09)); back = (1.5708, 0, 0)
    r.add("Spine", torus(c + Vector((0, 0.03, 0)), 0.232, 0.03, blood, seg=32, cseg=8, rot=back),
          torus(c, 0.205, 0.022, steel, seg=32, cseg=8, rot=back),
          cyl(c + Vector((0, 0.05, 0)), 0.17, 0.1, cone_m, seg=32, r2=0.2, rot=back),
          torus(c, 0.15, 0.013, glow, seg=28, cseg=6, rot=back),
          sphere(c, 0.085, glow, scale=(1, 0.6, 1)))
    for k in range(8):
        a = k * math.tau / 8
        r.add("Spine", sphere(c + Vector((math.cos(a) * 0.205, -0.02, math.sin(a) * 0.205)), 0.012, iron, seg=8, rings=5))
    for k, (x, z0, z1) in enumerate(((-0.17, 0.9, 0.62), (0.05, 0.86, 0.55), (0.2, 0.92, 0.68))):  # cables spill out like guts
        r.add("Spine", capsule((x * 0.8, -0.35, z0), (x, -0.39, z1), 0.018, 0.015, cable if k != 1 else blood, seg=8, rings=5),
              cyl((x, -0.39, z1 - 0.03), 0.016, 0.06, steel, seg=10))
    r.add("Chest", rbox((0, 0.03, 1.36), (0.54, 0.36, 0.28), shirt, bevel=0.12, taper=(0.86, 0.85)))
    rags(r, "Chest", 1.25, 0.265, 0.2, shirt, n=13, length=0.13, skip=(9, 10))
    r.sym("Chest", sphere((-0.27, 0.03, 1.42), 0.115, shirt, scale=(1.0, 1.05, 0.9)))
    # boils that glow
    for (x, y, z, s) in ((-0.2, -0.16, 1.44, 0.045), (0.24, -0.12, 1.38, 0.036), (0.1, 0.24, 1.36, 0.055), (-0.14, 0.24, 1.26, 0.04)):
        r.add("Chest", sphere((x, y, z), s, mat(GLOW, 0.45), scale=(1, 0.8, 1)), torus((x, y, z), s * 0.95, s * 0.22, blood, seg=14, cseg=5, rot=(1.5708, 0, 0)))
    r.add("Neck", capsule((0, 0, 1.46), (0, -0.03, 1.58), 0.095, 0.08, skin))
    r.add("Head", sphere((0, -0.03, 1.64), 0.115, skin, scale=(1.02, 1.02, 1.0)), sphere((0, -0.035, 1.555), 0.1, skinD, scale=(1.2, 0.9, 0.55)))
    zombie_face(r, 1.65, -0.135, 0.1, jaw=0.03, eye=0.016)
    r.add("Head", torus((0, -0.03, 1.72), 0.09, 0.016, mat(CRIMSON), seg=20, cseg=5, rot=(-0.15, 0, 0)), rbox((0.1, 0.02, 1.7), (0.02, 0.05, 0.13), mat(CRIMSON), bevel=0.006, rot=(0, 0.4, 0)))
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["LowerArm.R"], 0.095, 0.078, skin))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    r.sym("LowerArm.R", capsule(el, wr, 0.08, 0.062, skinD))
    r.add("LowerArm.L", *[torus(P["LowerArm.L"].lerp(P["Hand.L"], 0.3 + 0.22 * k), 0.078, 0.013, cable, seg=18, cseg=5, rot=(0.2, 0.2 - k * 0.2, 0)) for k in range(3)])
    hc = wr + Vector((0, -0.01, -0.06))
    r.sym("Hand.R", sphere(hc, 0.07, skinD, scale=(1, 0.9, 1.05)))
    claws(r, "Hand.R", hc, skinD, length=0.08, spread=0.032, rad=0.019, sym=True)
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.125, 0.095, pants))
    kn, an = P["LowerLeg.R"], P["Foot.R"]
    r.sym("LowerLeg.R", capsule(kn, an, 0.092, 0.075, pants), cyl(an + Vector((0, 0, 0.04)), 0.09, 0.12, boot, seg=16))
    fx = an.x
    r.sym("Foot.R", rbox((fx, -0.045, 0.075), (0.16, 0.29, 0.11), boot, bevel=0.045), rbox((fx, -0.045, 0.02), (0.17, 0.3, 0.04), mat(SOLE), bevel=0.012))
    r.socket("Socket.Weapon", "Hand.R", hc + Vector((0, -0.09, -0.07)))
    r.socket("Socket.WeaponL", "Hand.L", P["Hand.L"] + Vector((0, -0.1, -0.13)))
    r.socket("Socket.Head", "Head", (0, 0, 1.86))
    r.socket("Socket.Back", "Chest", (0, 0.24, 1.34))
    return r


# =============================================================== HEADLINER: the boss (carries his own tombstone)
def build_headliner():
    r = Rig(1.5, 1.72, 2.02, 2.42, 2.5, 0.44, 2.3, 0.5, 0.52, 11, 0.21, 0.84, 0.2)
    P = r.P
    skin = mat(SKIN); skinD = mat(SKIN_D); coat = mat("#231d2a"); lining = mat(CRIMSON); bone = mat(BONE); iron = mat(IRON); steel = mat(STEEL)
    glow = mat(GLOW, 1.0); stone = mat("#6d7078"); stoneD = mat("#4a4c55"); moss = mat("#4c5f34"); blood = mat(FLESH); boot = mat("#141216"); brass = mat("#a37b3a")
    r.add("Hips", rbox((0, 0, 1.5), (0.56, 0.38, 0.26), mat("#1b1920"), bevel=0.09), rbox((0, 0, 1.62), (0.6, 0.41, 0.07), mat(LEATHER_D), bevel=0.02))
    r.add("Hips", sphere((0, -0.22, 1.62), 0.085, bone, scale=(1, 0.6, 1.05)))                     # skull buckle
    for s in (-1, 1):
        r.add("Hips", sphere((s * 0.032, -0.265, 1.63), 0.02, mat("#0c0b0e")))
    r.sym("Hips", rbox((-0.17, 0.2, 1.08), (0.34, 0.06, 0.95), coat, bevel=0.02, rot=(0.16, 0, 0.05)), rbox((-0.17, 0.168, 1.08), (0.3, 0.015, 0.9), lining, bevel=0.005, rot=(0.16, 0, 0.05)),
          rbox((-0.3, 0.03, 1.2), (0.07, 0.38, 0.72), coat, bevel=0.02, rot=(0, 0.1, 0)))
    r.add("Spine", rbox((0, 0.02, 1.8), (0.46, 0.32, 0.36), skin, bevel=0.11), rbox((0, -0.13, 1.78), (0.24, 0.06, 0.26), mat(FLESH_D), bevel=0.03))
    for k in range(3):
        r.add("Spine", rbox((0, -0.13, 1.68 + k * 0.1), (0.075, 0.07, 0.06), bone, bevel=0.015))
    r.add("Chest", rbox((0, 0.05, 2.14), (0.78, 0.44, 0.5), coat, bevel=0.15, taper=(1.12, 0.95)), rbox((0, -0.15, 2.12), (0.36, 0.08, 0.42), mat(FLESH_D), bevel=0.04))
    # open rib cage with a heart that glows
    r.add("Chest", sphere((0.03, -0.17, 2.14), 0.092, glow, scale=(1, 0.8, 1.15)))
    for k in range(5):
        z = 2.3 - k * 0.075
        for s in (-1, 1):
            r.add("Chest", capsule((s * 0.2, -0.16, z + 0.035), (s * 0.045, -0.235, z - 0.02), 0.024, 0.015, bone, seg=8, rings=5))
    r.add("Chest", rbox((0, -0.215, 2.19), (0.045, 0.03, 0.34), bone, bevel=0.012))
    r.sym("Chest", rbox((-0.27, -0.16, 2.12), (0.15, 0.09, 0.52), coat, bevel=0.03, rot=(0, 0.08, 0)), rbox((-0.2, -0.2, 2.2), (0.07, 0.03, 0.34), lining, bevel=0.01, rot=(0, 0.16, 0)),
          sphere((-0.43, 0.03, 2.32), 0.2, coat, scale=(1.05, 1.05, 0.85)))
    # organ pipes grow out of his shoulders
    for s in (-1, 1):
        for k, (dx, h) in enumerate(((0.0, 0.5), (0.085, 0.4), (0.16, 0.29))):
            x = s * (0.3 + dx)
            r.add("Chest", cyl((x, 0.17, 2.4 + h * 0.5), 0.038, h, brass, seg=14), torus((x, 0.17, 2.4 + h), 0.038, 0.01, steel, seg=16, cseg=5),
                  rbox((x, 0.133, 2.47), (0.034, 0.01, 0.05), mat("#0c0b0e"), bevel=0.004))
    r.sym("Chest", spike((-0.5, -0.02, 2.42), (-0.55, -0.1, 1), 0.04, 0.2, iron), spike((-0.43, -0.12, 2.42), (-0.25, -0.5, 1), 0.035, 0.16, iron))
    r.add("Neck", capsule((0, 0, 2.38), (0, -0.05, 2.58), 0.11, 0.1, skin), torus((0, -0.02, 2.46), 0.125, 0.026, iron, seg=22, cseg=6))
    r.add("Head", sphere((0, -0.03, 2.72), 0.185, skin, scale=(0.92, 1.0, 1.12)))
    zombie_face(r, 2.73, -0.21, 0.165, jaw=0.09, eye=0.034)
    # long dead hair + a crown of broken microphones
    hair = mat("#15121a")
    r.add("Head", sphere((0, 0.03, 2.77), 0.19, hair, scale=(0.98, 1.02, 0.98)), rbox((0, 0.12, 2.42), (0.36, 0.11, 0.62), hair, bevel=0.05, taper=(0.9, 1.1)))
    r.sym("Head", rbox((-0.155, 0.0, 2.52), (0.07, 0.17, 0.46), hair, bevel=0.028), capsule((-0.12, -0.13, 2.86), (-0.17, -0.17, 2.52), 0.03, 0.012, hair, seg=8, rings=5))
    r.add("Head", torus((0, 0.0, 2.86), 0.165, 0.022, iron, seg=26, cseg=6))
    for k in range(7):
        a = -1.5708 + (k - 3) * 0.62
        d = Vector((math.cos(a), math.sin(a), 0)); b0 = Vector((0, 0, 2.86)) + d * 0.165; L = 0.17 if k % 2 else 0.24
        tip = b0 + Vector((d.x * 0.3, d.y * 0.3, 1)).normalized() * L
        r.add("Head", capsule(b0, tip, 0.017, 0.013, steel, seg=8, rings=5), sphere(tip, 0.036, iron, seg=12, rings=8), torus(tip, 0.036, 0.006, steel, seg=14, cseg=4))
    r.sym("UpperArm.R", capsule(P["UpperArm.R"], P["LowerArm.R"], 0.135, 0.11, coat))
    el, wr = P["LowerArm.R"], P["Hand.R"]
    r.sym("LowerArm.R", capsule(el, wr, 0.105, 0.085, skinD), cyl(el.lerp(wr, 0.12), 0.145, 0.16, coat, seg=18, r2=0.12), cyl(el.lerp(wr, 0.78), 0.1, 0.13, iron, seg=16))
    for k in range(5):
        a = k * math.tau / 5
        r.sym("LowerArm.R", spike(el.lerp(wr, 0.78) + Vector((math.cos(a) * 0.095, math.sin(a) * 0.095, 0)), (math.cos(a), math.sin(a), 0), 0.022, 0.08, steel))
    hc = wr + Vector((0, -0.01, -0.1))
    r.sym("Hand.R", sphere(hc, 0.105, skinD, scale=(0.95, 1, 1.05)))
    # weapon along -Y from the fist: an iron pole with a tombstone on the end
    Y = lambda d: hc + Vector((0, d, 0))
    r.add("Hand.R", capsule(Y(0.42), Y(-1.0), 0.032, 0.036, iron, seg=12, rings=6), sphere(Y(0.44), 0.055, steel))
    slab = [(-0.27, 0.0), (0.27, 0.0), (0.27, 0.44)] + [(0.27 * math.cos(a), 0.44 + 0.27 * math.sin(a)) for a in (0.5, 1.05, 1.5708, 2.09, 2.64)] + [(-0.27, 0.44)]
    for (sc, z0, z1, m) in ((1.0, -0.075, 0.075, stone), (0.84, -0.09, 0.09, stoneD)):
        ob = prism(scale_pts(slab, sc), z0, z1, m)
        orient(ob, Y(-0.82), (0, 0, 1), (0, -1, 0))
        r.add("Hand.R", ob)
    for (u, v, w, h) in ((0, 0.47, 0.05, 0.26), (0, 0.52, 0.17, 0.05)):                             # carved cross
        for sd in (-1, 1):
            r.add("Hand.R", rbox(hc + Vector((sd * 0.092, -0.82 - v, u)), (0.02, h, w), glow if sd < 0 else stone, bevel=0.005))
    r.add("Hand.R", rock(Y(-0.95) + Vector((0.02, 0, 0.22)), 0.08, moss, seed=3), rock(Y(-1.3) + Vector((-0.02, 0, -0.2)), 0.07, moss, seed=5),
          *[torus(Y(-0.86 - 0.07 * k), 0.11, 0.014, steel, seg=16, cseg=5, rot=(1.5708, 0.3 * (k - 1), 0)) for k in range(3)])
    hL = P["Hand.L"] + Vector((0, -0.01, -0.1))
    claws(r, "Hand.L", hL, bone, length=0.24, spread=0.05, rad=0.026)
    r.sym("UpperLeg.R", capsule(P["UpperLeg.R"], P["LowerLeg.R"], 0.165, 0.12, mat("#1b1920")))
    kn, an = P["LowerLeg.R"], P["Foot.R"]
    r.sym("LowerLeg.R", capsule(kn, an, 0.12, 0.095, boot), cyl(kn.lerp(an, 0.5), 0.13, 0.42, boot, seg=18, r2=0.125), sphere(kn + Vector((0, -0.09, 0.02)), 0.085, bone, scale=(1, 0.65, 1.1)))
    for t in (0.35, 0.6, 0.85):
        r.sym("LowerLeg.R", rbox(kn.lerp(an, t) + Vector((0, -0.125, 0)), (0.13, 0.025, 0.035), steel, bevel=0.008))
    fx = an.x
    r.sym("Foot.R", rbox((fx, -0.08, 0.13), (0.23, 0.46, 0.18), boot, bevel=0.07), rbox((fx, -0.08, 0.035), (0.25, 0.49, 0.07), mat(SOLE), bevel=0.02))
    r.socket("Socket.Weapon", "Hand.R", Y(-1.25))
    r.socket("Socket.WeaponL", "Hand.L", hL + Vector((0, -0.12, -0.16)))
    r.socket("Socket.Head", "Head", (0, 0, 3.05))
    r.socket("Socket.Back", "Chest", (0, 0.28, 2.1))
    return r


MOBS = {
    "Roadie": (build_roadie, dict(head=1.18, hand=1.15, foot=1.05, limb=1.05)),
    "Diver": (build_diver, dict(head=1.18, hand=1.1, foot=1.05, limb=1.05)),
    "Feedback": (build_feedback, dict(head=1.1, hand=1.1, foot=1.05, limb=1.05)),
    "Headliner": (build_headliner, dict(head=1.12, hand=1.05, foot=1.05, limb=1.05)),
}
STANCE = {"UpperArm.R": (-55, 8, 0), "LowerArm.R": (-35, 0, 0), "UpperArm.L": (-70, -10, 0), "LowerArm.L": (-20, 0, 0),
          "Spine": (12, 0, 0), "Chest": (10, 0, 6), "Head": (-14, 0, 8), "UpperLeg.R": (-14, 4, 0), "LowerLeg.R": (18, 0, 0), "UpperLeg.L": (10, -4, 0)}


def lights(z):
    add_light('AREA', (-2.0, -2.5, z + 1.8), (0, 0, z), 170, (1.0, 0.95, 0.9), 2.0)
    add_light('AREA', (2.5, 2.0, z + 1.0), (0, 0, z), 260, hex2rgb(GLOW), 1.2)
    add_light('AREA', (-2.5, 2.2, z + 0.6), (0, 0, z), 160, (0.4, 0.5, 1.0), 1.2)


for name, (fn, sc) in MOBS.items():
    if ONLY and name not in ONLY:
        continue
    reset_scene()
    rig = fn()
    rig.build(name, **sc)
    bpy.context.view_layer.update()
    hz = rig.objs["Head"].matrix_world.translation.z
    if PREVIEW:
        rig.pose(STANCE)
        bpy.context.view_layer.update()
        setup_render(480, 720, False, 16)
        h = hz + 0.4
        cam = add_camera((1.6 * h / 2.0, -4.3 * h / 2.0, h * 0.62), (0, -0.1, h * 0.49), lens=50)
        lights(h * 0.5)
        render(os.path.join(PREVIEW, "mob_%s.png" % name))
        bpy.data.objects.remove(cam)
        rig.clear_pose()
    # face for the kill feed and the boss bar
    bpy.context.view_layer.update()
    setup_render(320, 320, True, 24)
    k = 1.75 if name == "Headliner" else 1.0
    fz = hz + 0.1 * k
    add_camera((0.32 * k, -1.35 * k, fz + 0.05), (0, 0, fz), lens=75 if name != "Diver" else 62)
    if not PREVIEW:
        lights(fz - 0.6)
    render(os.path.join(RENDERS, "Hero_%s_Face.png" % name))
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT'):
            bpy.data.objects.remove(o)
    bake_all(strip=True)
    export_fbx(os.path.join(MODELS, "Heroes", "Hero_%s.fbx" % name))
