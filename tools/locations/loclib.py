"""Ortak mekân üretim kütüphanesi (Blender bpy, headless).

Kullanım (her mekân scripti):
    import loclib as L
    L.reset()
    L.box("Floor", (0, 0, -0.1), (20, 12, 0.2), "stone_light")
    ...
    L.finish("Stable")   # -> Assets/Locations/Stable/Resources/Locations/Stable.fbx + önizleme PNG'leri

Koordinatlar Blender uzayında: Z yukarı, 1 birim = 1 metre. Zemin üstü z=0.
Unity'de: Blender X -> Unity X, Blender Y -> Unity Z, Blender Z -> Unity Y.
"""
import math
import os
import sys

import bpy
import bmesh
from mathutils import Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PREVIEW_DIR = os.environ.get("LOC_PREVIEW_DIR", os.path.join(REPO, "tools", "locations", "_previews"))

# Ortak palet (sRGB 0-1). Yeni renk gerekiyorsa mat("ad", (r,g,b)) ile ekle; isimleri tutarlı tut.
PALETTE = {
    "stone_light": (0.74, 0.70, 0.62),
    "stone_dark": (0.42, 0.40, 0.37),
    "plaster": (0.88, 0.83, 0.72),
    "wood_light": (0.62, 0.45, 0.28),
    "wood_dark": (0.33, 0.22, 0.13),
    "roof_tile": (0.60, 0.27, 0.18),
    "straw": (0.82, 0.70, 0.36),
    "grass": (0.34, 0.50, 0.24),
    "leaf": (0.22, 0.40, 0.20),
    "dirt": (0.45, 0.35, 0.25),
    "water": (0.25, 0.48, 0.58),
    "cloth_red": (0.58, 0.13, 0.13),
    "cloth_blue": (0.14, 0.26, 0.48),
    "cloth_green": (0.16, 0.38, 0.28),
    "cloth_cream": (0.90, 0.85, 0.72),
    "gold": (0.80, 0.62, 0.20),
    "iron": (0.22, 0.22, 0.24),
    "tile_turquoise": (0.16, 0.55, 0.56),
    "tile_cobalt": (0.10, 0.22, 0.55),
    "horse_brown": (0.38, 0.24, 0.14),
    "animal_white": (0.90, 0.88, 0.82),
    "animal_black": (0.12, 0.11, 0.10),
    "skin": (0.80, 0.62, 0.50),
    # kâbus paleti
    "nm_flesh": (0.52, 0.34, 0.32),
    "nm_dark": (0.07, 0.06, 0.08),
    "nm_blood": (0.35, 0.05, 0.06),
    "nm_pale": (0.70, 0.68, 0.66),
    "nm_violet": (0.20, 0.12, 0.28),
}

_mats = {}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _mats.clear()


def mat(name, color=None, emission=0.0, roughness=0.85, metallic=0.0):
    """Düz renkli materyal döndürür (isimle önbelleklenir)."""
    if name in _mats:
        return _mats[name]
    if color is None:
        color = PALETTE[name]
    m = bpy.data.materials.new("M_" + name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    rgba = (color[0], color[1], color[2], 1.0)
    bsdf.inputs["Base Color"].default_value = rgba
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    if emission > 0:
        bsdf.inputs["Emission Color"].default_value = rgba
        bsdf.inputs["Emission Strength"].default_value = emission
    m.diffuse_color = rgba
    _mats[name] = m
    return m


def _finish_obj(obj, material, rot=None, parent=None):
    if rot:
        obj.rotation_euler = [math.radians(a) for a in rot]
    if material:
        obj.data.materials.append(mat(material) if isinstance(material, str) else material)
    if parent:
        obj.parent = parent
    return obj


def _new_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def box(name, loc, size, material, rot=None, parent=None):
    """Merkez loc, boyut size=(x,y,z) metre."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size[0]; v.co.y *= size[1]; v.co.z *= size[2]
    obj = _new_obj(name, bm)
    obj.location = loc
    return _finish_obj(obj, material, rot, parent)


def cyl(name, loc, radius, height, material, segments=10, rot=None, radius_top=None, parent=None):
    """Z ekseninde silindir/koni; merkez loc. radius_top=0 -> koni."""
    bm = bmesh.new()
    r2 = radius if radius_top is None else radius_top
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segments,
                          radius1=radius, radius2=r2, depth=height)
    obj = _new_obj(name, bm)
    obj.location = loc
    return _finish_obj(obj, material, rot, parent)


def sphere(name, loc, radius, material, scale=(1, 1, 1), segments=10, rings=6, rot=None, parent=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=radius)
    obj = _new_obj(name, bm)
    obj.location = loc
    obj.scale = scale
    return _finish_obj(obj, material, rot, parent)


def dome(name, loc, radius, material, segments=12, rings=8, parent=None):
    """Yarım küre kubbe; loc taban merkezi."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=rings, radius=radius)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -1e-4], context="VERTS")
    obj = _new_obj(name, bm)
    obj.location = loc
    return _finish_obj(obj, material, None, parent)


def prism(name, points_xy, z0, height, material, parent=None):
    """XY'de çokgen (saat yönünün tersi nokta listesi) -> z0'dan yukarı extrude."""
    bm = bmesh.new()
    verts = [bm.verts.new((x, y, z0)) for x, y in points_xy]
    face = bm.faces.new(verts)
    res = bmesh.ops.extrude_face_region(bm, geom=[face])
    for v in [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]:
        v.co.z += height
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = _new_obj(name, bm)
    return _finish_obj(obj, material, None, parent)


def gable_roof(name, loc, size, material, overhang=0.3, parent=None):
    """Beşik çatı. loc = saçak hizası merkezi, size=(x genişlik, y uzunluk, z yükseklik). Mahya Y boyunca."""
    w = size[0] / 2 + overhang
    l = size[1] / 2 + overhang
    h = size[2]
    bm = bmesh.new()
    v = [bm.verts.new(p) for p in [(-w, -l, 0), (w, -l, 0), (w, l, 0), (-w, l, 0), (0, -l, h), (0, l, h)]]
    for f in [(0, 1, 4), (2, 3, 5), (1, 2, 5, 4), (3, 0, 4, 5), (3, 2, 1, 0)]:
        bm.faces.new([v[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = _new_obj(name, bm)
    obj.location = loc
    return _finish_obj(obj, material, None, parent)


def arch(name, loc, width, height, depth, thickness, material, segments=8, pointed=True, rot=None, parent=None):
    """Kemer (iki ayak + sivri/yuvarlak kavis). loc = zemin ortası; açıklık X boyunca, derinlik Y.
    Ortak 'kemer motifi' için bunu kullan (pointed=True = Osmanlı sivri kemeri)."""
    root = empty(name, loc, rot=rot, parent=parent)
    spring = height - width / 2  # kavsin başladığı yükseklik
    spring = max(spring, height * 0.4)
    rise = height - spring
    half = width / 2
    for sx in (-1, 1):
        box(f"{name}_pier", (sx * (half + thickness / 2), 0, spring / 2), (thickness, depth, spring), material, parent=root)
    pts = []
    for i in range(segments + 1):
        t = i / segments
        a = math.pi * t
        x = -half * math.cos(a)
        z = rise * (math.sin(a) ** (0.75 if pointed else 1.0))
        if pointed:
            z = rise * (1 - abs(x) / half) ** 0.6 if half > 0 else 0
        pts.append((x, z))
    for i in range(segments):
        (x0, z0), (x1, z1) = pts[i], pts[i + 1]
        cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
        ln = math.hypot(x1 - x0, z1 - z0) + 0.02
        ang = math.degrees(math.atan2(z1 - z0, x1 - x0))
        nx, nz = -(z1 - z0), (x1 - x0)
        n = math.hypot(nx, nz) or 1
        nx, nz = nx / n, nz / n
        if nz < 0:
            nx, nz = -nx, -nz
        box(f"{name}_seg", (cx + nx * thickness / 2, 0, spring + cz + nz * thickness / 2),
            (ln, depth, thickness), material, rot=(0, -ang, 0), parent=root)
    return root


def empty(name, loc=(0, 0, 0), rot=None, parent=None):
    """Boş nesne: gruplama ya da Unity tarafı için işaretçi (spawn noktası vb.)."""
    obj = bpy.data.objects.new(name, None)
    obj.empty_display_size = 0.3
    bpy.context.scene.collection.objects.link(obj)
    obj.location = loc
    if rot:
        obj.rotation_euler = [math.radians(a) for a in rot]
    if parent:
        obj.parent = parent
    return obj


def marker(name, loc, rot_z=0.0):
    """Unity'de script'in bulacağı işaretçi. İsim 'MK_' ile başlar (ör. MK_PlayerSpawn, MK_NPC_Mother)."""
    if not name.startswith("MK_"):
        name = "MK_" + name
    return empty(name, loc, rot=(0, 0, rot_z))


def join(name, objs, parent=None):
    """Mesh nesnelerini tek nesnede birleştirir (draw call azaltmak için statik dekorda kullan)."""
    objs = [o for o in objs if o and o.type == "MESH"]
    if not objs:
        return None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = name
    if parent:
        res.parent = parent
    return res


def tri_count():
    total = 0
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.context.scene.objects:
        if o.type == "MESH":
            me = o.evaluated_get(dg).to_mesh()
            total += sum(len(p.vertices) - 2 for p in me.polygons)
    return total


def _bounds():
    mn = Vector((1e9, 1e9, 1e9)); mx = Vector((-1e9, -1e9, -1e9))
    for o in bpy.context.scene.objects:
        if o.type != "MESH":
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    return mn, mx


def _look_at(cam, target):
    d = Vector(target) - cam.location
    cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def render_previews(name, extra_views=None, night=False):
    """Önizleme PNG'leri üretir (kuşbakışı + iç göz hizası + extra_views).
    extra_views: [(etiket, (cam xyz), (hedef xyz)), ...]. Dönen değer: dosya yolları."""
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    sc = bpy.context.scene
    bpy.context.view_layer.update()
    mn, mx = _bounds()
    ctr = (mn + mx) / 2
    ext = max((mx - mn).x, (mx - mn).y, 4.0)
    # Geçici kamera/ışık (export edilmez — render sonrası silinir)
    tmp = []
    cam_data = bpy.data.cameras.new("PreviewCam"); cam_data.lens = 22
    cam = bpy.data.objects.new("PreviewCam", cam_data); sc.collection.objects.link(cam); tmp.append(cam)
    sun_d = bpy.data.lights.new("PreviewSun", "SUN"); sun_d.energy = 0.6 if night else 3.0
    sun = bpy.data.objects.new("PreviewSun", sun_d); sc.collection.objects.link(sun); tmp.append(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(35))
    world = bpy.data.worlds.new("PreviewWorld"); world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.05, 0.04, 0.08, 1) if night else (0.75, 0.82, 0.90, 1)
    bg.inputs[1].default_value = 0.6 if night else 1.0
    sc.world = world
    sc.camera = cam
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 12
    sc.cycles.use_denoising = False
    sc.cycles.device = "CPU"
    sc.render.resolution_x = 800; sc.render.resolution_y = 450
    views = [
        ("top", (ctr.x + ext * 0.55, ctr.y - ext * 0.75, mx.z + ext * 0.7), tuple(ctr)),
        ("eye", (ctr.x, mn.y + 1.0, 1.6), (ctr.x, ctr.y, 1.6)),
    ] + list(extra_views or [])
    paths = []
    for label, pos, target in views:
        cam.location = pos
        _look_at(cam, target)
        p = os.path.join(PREVIEW_DIR, f"{name}_{label}.png")
        sc.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)
    for o in tmp:
        bpy.data.objects.remove(o, do_unlink=True)
    return paths


def export_fbx(name):
    out_dir = os.path.join(REPO, "Assets", "Locations", name, "Resources", "Locations")
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, name + ".fbx")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=False, object_types={"MESH", "EMPTY"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, mesh_smooth_type="FACE", use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=False, path_mode="AUTO",
    )
    return path


def finish(name, extra_views=None, night=False, budget=15000, previews=True):
    """Üçgen sayısını yazdırır, FBX export eder, önizlemeleri render eder."""
    tris = tri_count()
    nobj = sum(1 for o in bpy.context.scene.objects if o.type == "MESH")
    path = export_fbx(name)
    print(f"[loclib] {name}: {tris} tris, {nobj} mesh objects, {len(_mats)} materials -> {path}")
    if tris > budget:
        print(f"[loclib] UYARI: üçgen bütçesi aşıldı ({tris} > {budget})")
    if previews:
        for p in render_previews(name, extra_views, night):
            print(f"[loclib] preview: {p}")
    return path
