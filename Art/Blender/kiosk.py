# GRAVEMOSH - takviye kulubesi (Blender 4.5). Cikti: Models/Props/Prop_Kiosk.fbx (merkez zeminde, +Z yukari)
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from blib import *

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def build():
    wood = mat("#5a3a2c"); woodD = mat("#35221d"); red = mat("#b01a2c"); cream = mat("#cfc3ac"); gold = mat("#8a6a34")
    ink = mat("#1a1720"); violet = mat("#3a3048"); steel = mat("#5c6270"); hot = mat("#ffd76a", 0.8); bone = mat("#d9cfbc")
    p = []
    # plinth + booth body: planks, corner posts
    p.append(rbox((0, 0, 0.09), (1.9, 1.9, 0.18), steel, bevel=0.05))
    p.append(rbox((0, 0, 0.68), (1.52, 1.52, 1.0), woodD, bevel=0.03))
    for side in range(4):
        M = Matrix.Rotation(side * math.pi / 2, 4, 'Z')
        face = []
        for k in range(6):
            face.append(rbox((-0.62 + k * 0.248, -0.78, 0.66), (0.226, 0.07, 0.92), wood if k % 2 else mat("#664433"), bevel=0.018))
        # counter with a brass rail, a skull badge under it
        face.append(rbox((0, -0.86, 1.2), (1.72, 0.3, 0.1), cream, bevel=0.03))
        face.append(rbox((0, -1.0, 1.14), (1.6, 0.05, 0.05), gold, bevel=0.012))
        face.append(sphere((0, -0.83, 0.74), 0.2, bone, scale=(1, 0.45, 0.92)))
        face.append(rbox((0, -0.86, 0.57), (0.2, 0.1, 0.13), bone, bevel=0.03))
        for s in (-1, 1):
            face.append(sphere((0.075 * s, -0.915, 0.75), 0.056, ink, scale=(1, 0.5, 1.1)))
            face.append(sphere((0.38 * s, -0.83, 0.96), 0.035, gold))
        face.append(cone((0, -0.925, 0.665), 0.028, 0.05, ink, seg=6, rot=(math.radians(8), 0, 0)))
        # awning: striped, scalloped
        for k in range(8):
            x = -0.8225 + k * 0.235
            c = red if k % 2 == 0 else cream
            face.append(rbox((x, -0.98, 2.06), (0.235, 0.52, 0.05), c, bevel=0.012, rot=(math.radians(24), 0, 0)))
            face.append(cyl((x, -1.2, 1.93), 0.117, 0.045, c, seg=14, rot=(math.radians(90), 0, 0), bevel=0.01))
        for s in (-1, 1):
            face.append(cyl((0.76 * s, -0.76, 1.65), 0.055, 0.9, violet, seg=10))
            face.append(sphere((0.93 * s, -1.05, 1.83), 0.06, hot))
        for o in face:
            o.data.transform(M @ o.matrix_world if False else M)
        p += face
    # inside glow, flat roof you can stand on, marquee frame that holds the four signs
    p.append(rbox((0, 0, 1.62), (1.15, 1.15, 0.8), ink, bevel=0.05))
    p.append(rbox((0, 0, 2.2), (1.86, 1.86, 0.14), violet, bevel=0.04))
    p.append(rbox((0, 0, 2.28), (1.6, 1.6, 0.06), mat("#2a2530"), bevel=0.02))
    p.append(rbox((0, 0, 2.62), (0.86, 0.86, 0.68), ink, bevel=0.06))
    for z in (2.33, 2.95):
        p.append(rbox((0, 0, z), (0.98, 0.98, 0.08), gold, bevel=0.025))
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(cyl((0.44 * sx, 0.44 * sy, 2.64), 0.05, 0.6, gold, seg=10))
            p.append(cone((0.44 * sx, 0.44 * sy, 3.07), 0.07, 0.2, gold, seg=8))
    return join(p, "Kiosk")


reset_scene()
root = empty("HeroRoot", (0, 0, 0))
ob = build()
parent_keep(ob, root)
print("TRIS", len(ob.data.polygons))
if "render" in ARGS:
    setup_render(520, 560, True, 24)
    add_camera((4.2, -6.4, 3.6), (0, 0, 1.5), lens=48)
    add_light('SUN', (3, -5, 7), (0, 0, 0), 3.0, (1.0, 0.95, 0.86), 1.0)
    render(ARGS[ARGS.index("render") + 1])
    for o in list(bpy.data.objects):
        if o.type in ('CAMERA', 'LIGHT'):
            bpy.data.objects.remove(o)
bake_all(strip=True)
export_fbx(os.path.join(MODELS, "Props", "Prop_Kiosk.fbx"))
