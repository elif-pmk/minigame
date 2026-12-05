"""ahir.blend -> Unity FBX dışa aktarımı (Blender, headless).

Kullanım (PowerShell, repo kökünden):
    & "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Blender\\blender.exe" -b --factory-startup `
        "Assets\\MiniGames\\Harita\\Models\\Kaynak~\\ahir.blend" `
        --python "Assets\\MiniGames\\Harita\\Models\\Kaynak~\\ahir_fbx_export.py"

Masaüstündeki güncel dosyadan almak için ilk yol yerine o .blend dosyasını ver; çıktı her zaman
Assets/MiniGames/Harita/Models/ahir.fbx olur. Açılan .blend dosyası KAYDEDİLMEZ (değişiklikler sadece bellekte).

Ne yapar:
  * Prosedürel (node tabanlı) malzemeler FBX'e/Unity'ye taşınamaz; Unity hepsini gri gösterir. Script her
    malzemenin Base Color'ını küçük bir küp üzerinde bake edip ortalamasını alır ve düz renk olarak yazar.
  * Sadece görünür (view layer'da olan) MESH + EMPTY nesneler dışa aktarılır: Eski_Taslak (hariç tutulmuş
    koleksiyon), kameralar ve ışık Unity'ye gitmez. Konum_* boş nesneleri işaretçi olarak kalır.
  * Eksen/ölçek: 1 Blender metresi = 1 Unity birimi, -Z ileri / Y yukarı (tools/locations/loclib.py gibi).
    TEK FARK: bake_space_transform (Blender'daki "Apply Transform", deneysel) KAPALI. Bu dosyada neredeyse her
    mesh bir boş nesnenin (Seviye_Haritasi / Konum_* / Harita_Cevre) çocuğu; o ayar açıkken Blender boş nesneleri
    Y-yukarı uzaya çeviriyor ama çocuk mesh'lerin yerel dönüşümünü çevirmiyor ve hepsi ebeveyninin etrafında
    90° dönmüş çıkıyor. Kapalıyken eksen dönüşümünü Unity kök nesnede yapar (Seviye_Haritasi'nde X = -90 görünür).
  * Harita merkezlenir: Seviye_Haritasi (Blender'da 30, 21, -1) Unity'de (0, 0, 0)'a gelir, zemin y = 0 olur.
    Ortak FirstPersonController zemini y = 0 kabul ediyor ve oyuncuyu merkezden 85 m içinde tutuyor; harita
    (zemin 120 x 80 m) böylece tamamen bu sınırın içinde kalır.
"""
import os

import bpy
import numpy as np
from mathutils import Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_PATH = os.path.normpath(os.path.join(HERE, "..", "ahir.fbx"))
BAKE_RES = 64
ORIGIN_OBJECT = "Seviye_Haritasi"  # Unity'de (0, 0, 0)'a gelecek nesne (haritanın merkezi, zemin seviyesinde)


def _base_color_link(mat):
    """Malzemenin Principled BSDF'i ve Base Color girişine bağlı link (yoksa None)."""
    if not mat.node_tree:
        return None, None
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        return None, None
    sock = bsdf.inputs["Base Color"]
    return bsdf, (sock.links[0] if sock.is_linked else None)


def _make_bake_cube():
    vl = bpy.context.view_layer
    vl.active_layer_collection = vl.layer_collection  # aktif koleksiyon hariç tutulmuş olabilir (Eski_Taslak)
    bpy.ops.mesh.primitive_cube_add(size=3.0)
    cube = bpy.context.active_object
    cube.name = "__bake_probe"
    # Nesne koordinatları z = 0..3 aralığını kapsasın (yüksekliğe bağlı kir/leke dokuları da örneklensin)
    cube.data.transform(Matrix.Translation((0.0, 0.0, 1.5)))
    return cube


def bake_flat_colors():
    """Prosedürel Base Color'ları ortalama düz renge çevirir. {malzeme: (r, g, b)} (lineer) döndürür."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.cycles.samples = 1
    sc.render.bake.margin = 0

    targets = []
    for mat in bpy.data.materials:
        bsdf, link = _base_color_link(mat)
        if link is not None:
            targets.append((mat, bsdf, link))
    if not targets:
        return {}

    cube = _make_bake_cube()
    img = bpy.data.images.new("__bake_img", BAKE_RES, BAKE_RES, float_buffer=True)
    results = {}

    for mat, bsdf, link in targets:
        nt = mat.node_tree
        out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL" and n.is_active_output), None)
        if out is None:
            out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
        if out is None:
            continue
        old_surface = out.inputs["Surface"].links[0].from_socket if out.inputs["Surface"].is_linked else None

        # Base Color kaynağını geçici bir Emission shader'a bağlayıp EMIT bake et: tam olarak Base Color'ı verir
        emit = nt.nodes.new("ShaderNodeEmission")
        emit.inputs["Strength"].default_value = 1.0
        nt.links.new(link.from_socket, emit.inputs["Color"])
        nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.nodes.active = tex

        cube.data.materials.clear()
        cube.data.materials.append(mat)
        bpy.ops.object.select_all(action="DESELECT")
        cube.select_set(True)
        bpy.context.view_layer.objects.active = cube
        # Küpün UV açılımı dokunun sadece bir kısmını kaplar: resmi alfa = 0 ile doldur, bake edilen pikseller
        # alfa = 1 olur; ortalamayı sadece onlardan al (boş siyah pikseller rengi karartmasın).
        px = np.zeros(BAKE_RES * BAKE_RES * 4, dtype=np.float32)
        img.pixels.foreach_set(px)
        bpy.ops.object.bake(type="EMIT", use_clear=False, margin=0)
        img.pixels.foreach_get(px)
        px = px.reshape(-1, 4)
        covered = px[px[:, 3] > 0.5]
        if len(covered) == 0:
            print(f"[ahir_fbx] UYARI: {mat.name} bake edilemedi, rengi değiştirilmedi")
            nt.nodes.remove(tex)
            nt.nodes.remove(emit)
            if old_surface is not None:
                nt.links.new(old_surface, out.inputs["Surface"])
            continue
        rgb = tuple(float(v) for v in covered[:, :3].mean(axis=0))
        results[mat.name] = rgb

        # Geçici düğümleri kaldır, çıkışı eski haline getir, Base Color'ı düz renge çevir
        nt.nodes.remove(tex)
        nt.nodes.remove(emit)
        if old_surface is not None:
            nt.links.new(old_surface, out.inputs["Surface"])
        nt.links.remove(bsdf.inputs["Base Color"].links[0])
        bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        mat.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)

    mesh = cube.data
    bpy.data.objects.remove(cube, do_unlink=True)
    bpy.data.meshes.remove(mesh)
    bpy.data.images.remove(img)
    return results


def center_map():
    """Kök nesneleri kaydırır: ORIGIN_OBJECT dünya orijinine gelir. Kaydırma miktarını döndürür."""
    anchor = bpy.data.objects.get(ORIGIN_OBJECT)
    if anchor is None:
        print(f"[ahir_fbx] UYARI: {ORIGIN_OBJECT} bulunamadı, harita kaydırılmadı")
        return None
    offset = -anchor.matrix_world.translation.copy()
    for o in bpy.data.objects:
        if o.parent is None:
            o.location += offset
    bpy.context.view_layer.update()
    return offset


def export_fbx():
    os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.export_scene.fbx(
        filepath=OUT_PATH, use_selection=False, use_visible=True, object_types={"MESH", "EMPTY"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=False, mesh_smooth_type="FACE", use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=False, path_mode="AUTO",
    )


def main():
    print(f"[ahir_fbx] kaynak: {bpy.data.filepath}")
    colors = bake_flat_colors()
    for name, (r, g, b) in sorted(colors.items()):
        print(f"[ahir_fbx]   {name:20s} lineer=({r:.3f}, {g:.3f}, {b:.3f})")
    offset = center_map()
    if offset is not None:
        print(f"[ahir_fbx] harita kaydırıldı: ({offset.x:.2f}, {offset.y:.2f}, {offset.z:.2f}) (Blender ekseni)")
    vl = bpy.context.view_layer
    meshes = [o for o in vl.objects if o.type == "MESH" and o.visible_get()]
    empties = [o for o in vl.objects if o.type == "EMPTY" and o.visible_get()]
    export_fbx()
    print(f"[ahir_fbx] {len(meshes)} mesh, {len(empties)} empty, {len(colors)} malzeme düzleştirildi -> {OUT_PATH}")


main()
