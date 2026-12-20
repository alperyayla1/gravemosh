# RUCKUS - Blender yardimci kutuphanesi (Blender 4.5)
# Primitifler, malzemeler, vertex-color pisirme ve FBX disa aktarma.
import bpy, bmesh, math, random, os
from mathutils import Vector, Matrix, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
MODELS = os.path.join(ROOT, "Assets", "Ruckus", "Models")
RENDERS = os.path.join(ROOT, "Assets", "Ruckus", "Resources", "Renders")


def hex2rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


_mats = {}


def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def reset_scene():
    _mats.clear()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for c in (bpy.data.meshes, bpy.data.materials, bpy.data.objects, bpy.data.cameras, bpy.data.lights):
        for b in list(c):
            c.remove(b)


# ---------------------------------------------------------------- materials


def mat(color, emit=0.0, name=None):
    """Toon render material. color = hex sRGB. emit 0..1 -> emission (also vertex alpha)."""
    key = name or ("M_%s_%03d" % (color.lstrip('#'), int(emit * 100)))
    if key in _mats:
        return _mats[key]
    m = bpy.data.materials.new(key)
    rgb = hex2rgb(color)
    m["rk_col"] = rgb
    m["rk_emit"] = float(emit)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    lin = tuple(srgb_to_lin(c) for c in rgb) + (1.0,)
    # toon: diffuse -> shader to rgb -> ramp -> multiply color -> emission shader
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diff.inputs["Color"].default_value = (1, 1, 1, 1)
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = 'CONSTANT'
    cr.elements[0].position = 0.0
    cr.elements[0].color = (0.40, 0.38, 0.55, 1)
    cr.elements[1].position = 0.22
    cr.elements[1].color = (0.76, 0.74, 0.84, 1)
    e3 = cr.elements.new(0.5)
    e3.color = (1.0, 1.0, 1.0, 1)
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type = 'RGBA'
    mul.blend_type = 'MULTIPLY'
    mul.inputs[0].default_value = 1.0
    mul.inputs[6].default_value = lin
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], mul.inputs[7])
    if emit > 0:
        add = nt.nodes.new("ShaderNodeMix")
        add.data_type = 'RGBA'
        add.blend_type = 'ADD'
        add.inputs[0].default_value = 1.0
        nt.links.new(mul.outputs[2], add.inputs[6])
        add.inputs[7].default_value = tuple(c * emit * 3.0 for c in lin[:3]) + (1,)
        nt.links.new(add.outputs[2], em.inputs[0])
    else:
        nt.links.new(mul.outputs[2], em.inputs[0])
    em.inputs[1].default_value = 1.0
    nt.links.new(em.outputs[0], out.inputs[0])
    _mats[key] = m
    return m


# ---------------------------------------------------------------- mesh helpers

def _obj_from_bm(bm, name, material, smooth=True, sharp_angle=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if material:
        me.materials.append(material)
    if smooth:
        me.shade_smooth()
        if sharp_angle is not None:
            try:
                me.set_sharp_from_angle(angle=math.radians(sharp_angle))
            except Exception:
                pass
    else:
        me.shade_flat()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def _orient_matrix(p0, p1):
    p0 = Vector(p0); p1 = Vector(p1)
    d = p1 - p0
    L = d.length
    if L < 1e-6:
        return Matrix.Translation(p0), 0.0
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return Matrix.Translation(p0) @ q.to_matrix().to_4x4(), L


def capsule(p0, p1, r0, r1=None, m=None, seg=16, rings=12, sx=1.0, sy=1.0, name="cap", twist=0.0):
    """Tapered capsule from p0 to p1. sx/sy squash the cross-section."""
    if r1 is None:
        r1 = r0
    M, L = _orient_matrix(p0, p1)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    for v in bm.verts:
        x, y, z = v.co
        if z > 1e-4:
            v.co = Vector((x * r1 * sx, y * r1 * sy, z * r1 + L))
        else:
            v.co = Vector((x * r0 * sx, y * r0 * sy, z * r0))
    if twist:
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(twist, 3, 'Z'))
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=True)


def sphere(c, r, m=None, scale=(1, 1, 1), seg=20, rings=14, name="sph", rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=r)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Euler(rot).to_matrix())
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=True)


def rbox(c, size, m=None, bevel=0.03, seg=2, rot=(0, 0, 0), name="box", smooth=True, taper=None):
    """Rounded box. size = full extents. taper=(tx,ty) scales the top face."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if taper:
        for v in bm.verts:
            if v.co.z > 0:
                v.co.x *= taper[0]
                v.co.y *= taper[1]
    if bevel > 0:
        bv = min(bevel, min(size) * 0.49)
        bmesh.ops.bevel(bm, geom=list(bm.verts) + list(bm.edges), offset=bv, segments=seg,
                        profile=0.5, affect='EDGES', clamp_overlap=True)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Euler(rot).to_matrix())
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=smooth, sharp_angle=50)


def box(c, size, m=None, rot=(0, 0, 0), name="b"):
    return rbox(c, size, m, bevel=0, rot=rot, name=name, smooth=False)


def cyl(c, r, depth, m=None, seg=20, rot=(0, 0, 0), name="cyl", r2=None, bevel=0.0, smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r,
                          radius2=(r if r2 is None else r2), depth=depth)
    if bevel > 0:
        edges = [e for e in bm.edges if not e.is_boundary and abs(e.verts[0].co.z - e.verts[1].co.z) < 1e-5]
        try:
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, profile=0.5, affect='EDGES', clamp_overlap=True)
        except Exception:
            pass
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Euler(rot).to_matrix())
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=smooth, sharp_angle=40)


def cone(c, r, depth, m=None, seg=12, rot=(0, 0, 0), name="cone", r2=0.0):
    return cyl(c, r, depth, m, seg=seg, rot=rot, name=name, r2=r2, smooth=True)


def torus(c, R, r, m=None, seg=24, cseg=10, rot=(0, 0, 0), name="tor"):
    bm = bmesh.new()
    verts = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        row = []
        for j in range(cseg):
            b = 2 * math.pi * j / cseg
            x = (R + r * math.cos(b)) * math.cos(a)
            y = (R + r * math.cos(b)) * math.sin(a)
            z = r * math.sin(b)
            row.append(bm.verts.new((x, y, z)))
        verts.append(row)
    for i in range(seg):
        for j in range(cseg):
            a = verts[i][j]; b = verts[(i + 1) % seg][j]
            cc = verts[(i + 1) % seg][(j + 1) % cseg]; d = verts[i][(j + 1) % cseg]
            bm.faces.new((a, b, cc, d))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Euler(rot).to_matrix())
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=True)


def rock(c, r, m=None, jitter=0.25, seed=0, scale=(1, 1, 1), subdiv=1, name="rock"):
    rnd = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
    for v in bm.verts:
        v.co *= 1.0 + rnd.uniform(-jitter, jitter)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=False)


def prism(points2d, z0, z1, m=None, name="prism", axis='Z'):
    """Extrude a 2D polygon (x,y) between z0..z1. axis X/Y rotates so extrusion is along that axis."""
    bm = bmesh.new()
    bot = [bm.verts.new((p[0], p[1], z0)) for p in points2d]
    top = [bm.verts.new((p[0], p[1], z1)) for p in points2d]
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(top)
    n = len(points2d)
    for i in range(n):
        bm.faces.new((bot[i], bot[(i + 1) % n], top[(i + 1) % n], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _obj_from_bm(bm, name, m, smooth=False)


def quad(c, w, h, m=None, rot=(0, 0, 0), name="quad"):
    bm = bmesh.new()
    vs = [bm.verts.new(v) for v in ((-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2))]
    bm.faces.new(vs)
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Euler(rot).to_matrix())
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return _obj_from_bm(bm, name, m, smooth=False)


def mirror_x(ob):
    """Duplicate object mirrored across X=0 (world)."""
    me = ob.data.copy()
    me.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
    me.flip_normals()
    o2 = bpy.data.objects.new(ob.name + "_m", me)
    bpy.context.scene.collection.objects.link(o2)
    return o2


def join(objs, name):
    objs = [o for o in objs if o is not None]
    if not objs:
        return None
    target = objs[0]
    if len(objs) > 1:
        with bpy.context.temp_override(active_object=target, object=target,
                                       selected_objects=objs, selected_editable_objects=objs):
            bpy.ops.object.join()
    target.name = name
    target.data.name = name
    return target


def set_pivot(ob, pivot):
    pivot = Vector(pivot)
    ob.data.transform(Matrix.Translation(-pivot))
    ob.location = pivot


def world_loc(ob):
    """World location for unrotated/unscaled hierarchies (no depsgraph needed)."""
    v = Vector(ob.location)
    p = ob.parent
    while p is not None:
        v += Vector(p.location)
        p = p.parent
    return v


def parent_keep(child, parent):
    w = world_loc(child)
    child.parent = parent
    child.matrix_parent_inverse = Matrix.Identity(4)
    child.location = w - world_loc(parent)


def empty(name, loc, parent=None, size=0.1):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = size
    e.location = Vector(loc)
    bpy.context.scene.collection.objects.link(e)
    if parent is not None:
        parent_keep(e, parent)
    return e


# ---------------------------------------------------------------- vertex color bake / export

def bake_vertex_colors(ob, strip=True):
    me = ob.data
    if not me.materials:
        return
    if "Col" in me.color_attributes:
        me.color_attributes.remove(me.color_attributes["Col"])
    attr = me.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
    for poly in me.polygons:
        mt = me.materials[poly.material_index] if poly.material_index < len(me.materials) else None
        if mt is None or "rk_col" not in mt:
            c = (0.8, 0.8, 0.8, 0.0)
        else:
            r, g, b = mt["rk_col"]
            c = (r, g, b, float(mt["rk_emit"]))
        for li in poly.loop_indices:
            attr.data[li].color_srgb = c
    me.color_attributes.active_color = attr
    try:
        me.color_attributes.render_color_index = me.color_attributes.find("Col")
    except Exception:
        pass
    if strip:
        me.materials.clear()


def bake_all(strip=True):
    for ob in bpy.data.objects:
        if ob.type == 'MESH':
            bake_vertex_colors(ob, strip)


def export_fbx(path, objects=None):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    if objects is not None:
        for o in bpy.data.objects:
            o.select_set(False)
        for o in objects:
            o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=objects is not None,
        object_types={'EMPTY', 'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y',
        bake_space_transform=False,
        use_mesh_modifiers=True,
        mesh_smooth_type='OFF',
        colors_type='SRGB',
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='AUTO',
    )
    print("EXPORTED", path)


# ---------------------------------------------------------------- render helpers

def setup_render(w, h, transparent=True, samples=32):
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try:
            sc.render.engine = eng
            break
        except Exception:
            continue
    sc.render.resolution_x = w
    sc.render.resolution_y = h
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = transparent
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    try:
        sc.eevee.taa_render_samples = samples
    except Exception:
        pass
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.render.use_freestyle = True
    sc.render.line_thickness_mode = 'ABSOLUTE'
    sc.render.line_thickness = 2.2
    vl = sc.view_layers[0]
    vl.use_freestyle = True
    fs = vl.freestyle_settings
    if fs.linesets:
        ls = fs.linesets[0]
    else:
        ls = fs.linesets.new("Outline")
    ls.select_by_visibility = True
    ls.select_silhouette = True
    ls.select_border = True
    ls.select_crease = False
    if ls.linestyle is None:
        ls.linestyle = bpy.data.linestyles.new("LS")
    ls.linestyle.color = (0.04, 0.03, 0.07)
    ls.linestyle.thickness = 2.4
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.05, 0.04, 0.09, 1)
        bg.inputs[1].default_value = 0.4


def add_camera(loc, target, lens=50, ortho=None):
    cam = bpy.data.cameras.new("Cam")
    cam.lens = lens
    if ortho:
        cam.type = 'ORTHO'
        cam.ortho_scale = ortho
    co = bpy.data.objects.new("Cam", cam)
    bpy.context.scene.collection.objects.link(co)
    co.location = Vector(loc)
    d = Vector(target) - Vector(loc)
    co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = co
    return co


def add_light(kind, loc, target, energy, color=(1, 1, 1), size=1.0):
    ld = bpy.data.lights.new("L", kind)
    ld.energy = energy
    ld.color = color
    if kind == 'AREA':
        ld.size = size
    lo = bpy.data.objects.new("L", ld)
    bpy.context.scene.collection.objects.link(lo)
    lo.location = Vector(loc)
    d = Vector(target) - Vector(loc)
    lo.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    return lo


def render(path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDERED", path)
