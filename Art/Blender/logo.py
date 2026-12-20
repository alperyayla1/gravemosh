# RUCKUS - logo render (Blender)
import sys, os, math
sys.path.append(os.path.dirname(__file__))
import blib
from blib import *

reset_scene()
impact = None
for fp in (r"C:\Windows\Fonts\impact.ttf", r"C:\Windows\Fonts\ariblk.ttf"):
    if os.path.exists(fp):
        impact = bpy.data.fonts.load(fp)
        break


def text(body, size, z, offset, extrude, m, depth_y, shear=0.18, name="t"):
    cu = bpy.data.curves.new(name, 'FONT')
    cu.body = body
    cu.size = size
    cu.extrude = extrude
    cu.offset = offset
    cu.shear = shear
    cu.align_x = 'CENTER'
    cu.align_y = 'CENTER'
    cu.space_character = 1.04
    if impact:
        cu.font = impact
    ob = bpy.data.objects.new(name, cu)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(m)
    ob.rotation_euler = (math.radians(90), 0, 0)
    ob.location = (0, depth_y, z)
    return ob


setup_render(1400, 560, True, 64)
bpy.context.scene.render.use_freestyle = False
dark = mat("#170c2b")
pink = mat("#ff2e88", 1.0)
yel = mat("#ffe14a", 0.25)
cyan = mat("#22e5ff", 1.0)
def ring(body, size, z, rad, m, y, n=16, dx=0.0, dz=0.0, shear=0.18):
    for i in range(n):
        a = i * math.tau / n
        o = text(body, size, z + dz + math.sin(a) * rad, 0.0, 0.02, m, y, shear=shear, name="r")
        o.location.x = dx + math.cos(a) * rad

for k in range(5):
    ring("RUCKUS", 2.0, 0.45, 0.13, dark, 0.4 + k * 0.05, n=20, dx=0.03 * k, dz=-0.035 * k)
ring("RUCKUS", 2.0, 0.45, 0.075, pink, 0.15, n=20)
text("RUCKUS", 2.0, 0.45, 0.0, 0.06, yel, 0.0, name="front")
ring("SOKAK  KAPIŞMASI", 0.42, -0.95, 0.04, dark, 0.1, n=12, shear=0.1)
text("SOKAK  KAPIŞMASI", 0.42, -0.95, 0.0, 0.03, cyan, 0.0, shear=0.1, name="sub")
add_camera((0, -10, 0.0), (0, 0, 0.0), ortho=6.2)
add_light('SUN', (-3, -6, 6), (0, 0, 0), 3.0, (1, 0.95, 0.9))
add_light('SUN', (4, -3, -2), (0, 0, 0), 1.5, (1.0, 0.4, 0.8))
render(os.path.join(ROOT, "Assets", "Ruckus", "Resources", "UI", "Logo.png"))
