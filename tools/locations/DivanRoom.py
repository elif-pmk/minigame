"""DivanRoom — Lord babanın kabul/divan odası (Chapter I sonu).

Uzun eksen Blender +Y: giriş (kapı) y=0'da, taht y~22.5'te.
Salon iç ölçüsü 14 (x: -7..7) x 24 (y: 0..24), tavan 8 m, ortada kubbe (tepe ~16 m).
Çocuk gözünden ezici: uzun eksen, iki sıra ağır sütun + sivri kemerli revak, uzakta 4 basamaklı platform,
arkasında salonun en baskın öğesi olan altın sivri Osmanlı kemeri (kobalt/turkuaz çini dolgu).
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import loclib as L

import math
import bpy
from mathutils import Matrix

W = 7.0        # iç yarı genişlik
LEN = 24.0     # iç uzunluk
H = 8.0        # tavan
WT = 0.6       # duvar kalınlığı
COL_X = 4.0    # sütun sıraları
COL_Y = (4.0, 8.0, 12.0, 16.0)
DOOR_HW = 1.6  # kapı açıklığı yarı genişliği (3.2 m)
DOOR_H = 4.2
PLAT_Z = 0.8   # platform üst kotu (4 basamak x 0.2)
STEP0_Y = 18.4


def M():
    """Projeye özel ek materyaller."""
    L.mat("marble", (0.66, 0.66, 0.68), roughness=0.4)
    L.mat("window_glow", (0.82, 0.88, 1.0), emission=3.0)
    L.mat("candle", (1.0, 0.82, 0.55), emission=5.0)


# ---------------------------------------------------------------- yardımcılar
def pointed_profile(width, height, z_bottom=0.0, n=10):
    """Sivri kemer iç profili (loclib.arch ile aynı formül). (x, z) listesi, CCW."""
    half = width / 2
    spring = max(height - half, height * 0.4)
    rise = height - spring
    zb = min(z_bottom, spring)
    pts = [(-half, zb), (half, zb)]
    for i in range(n + 1):
        x = half - 2 * half * i / n
        z = spring + rise * (1 - abs(x) / half) ** 0.6
        pts.append((x, z))
    # tekrarlanan köşe noktalarını ayıkla
    out = []
    for p in pts:
        if not out or abs(p[0] - out[-1][0]) + abs(p[1] - out[-1][1]) > 1e-5:
            out.append(p)
    return out


def pointed_panel(name, loc, width, height, depth, material, facing="-y", z_bottom=0.0):
    """Duvara yaslanan sivri kemer biçimli levha.
    loc = (levhanın duvara değen yüz ortası x/y, taban z). facing: levhanın baktığı yön."""
    pts = pointed_profile(width, height, z_bottom)
    o = L.prism(name, pts, 0.0, depth, material)
    rz = {"-y": 0, "+x": 90, "-x": -90, "+y": 180}[facing]
    o.rotation_euler = (math.radians(90), 0, math.radians(rz))
    o.location = loc
    return o


def arch_parts(name, loc, width, height, depth, thickness, material, rot=None, segments=8):
    """L.arch'ı çağırır, parçaları kök boş nesneden ayırır ve kökü siler (FBX'te gereksiz boş kalmasın)."""
    root = L.arch(name, loc, width, height, depth, thickness, material, segments=segments, pointed=True, rot=rot)
    bpy.context.view_layer.update()
    parts = list(root.children)
    for c in parts:
        mw = c.matrix_world.copy()
        c.parent = None
        c.matrix_world = mw
    bpy.data.objects.remove(root, do_unlink=True)
    return parts


def flip_normals(obj):
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    bm.to_mesh(obj.data)
    bm.free()


# ---------------------------------------------------------------- yapı kabuğu
def build_shell():
    p = []
    # zemin
    p.append(L.box("floor", (0, LEN / 2, -0.15), (2 * W + 2 * WT, LEN + 2 * WT, 0.3), "marble"))
    # zemin bordürü (duvar diplerinde koyu taş şerit)
    for sx in (-1, 1):
        p.append(L.box("fl_b", (sx * (W - 0.3), LEN / 2, 0.01), (0.6, LEN, 0.02), "stone_dark"))
    # yan duvarlar
    for sx in (-1, 1):
        p.append(L.box("wall_side", (sx * (W + WT / 2), LEN / 2, (H + 0.4) / 2), (WT, LEN + 2 * WT, H + 0.4), "plaster"))
    # arka duvar
    p.append(L.box("wall_back", (0, LEN + WT / 2, (H + 0.4) / 2), (2 * W, WT, H + 0.4), "plaster"))
    # giriş duvarı (kapı boşluğu ile)
    seg_w = W - DOOR_HW
    for sx in (-1, 1):
        p.append(L.box("wall_front", (sx * (DOOR_HW + seg_w / 2), -WT / 2, (H + 0.4) / 2), (seg_w, WT, H + 0.4), "plaster"))
    p.append(L.box("lintel", (0, -WT / 2, (DOOR_H + H + 0.4) / 2), (2 * DOOR_HW, WT, H + 0.4 - DOOR_H), "plaster"))
    # eşik
    p.append(L.box("threshold", (0, -WT / 2, 0.02), (2 * DOOR_HW, WT, 0.04), "stone_dark"))

    # tavan: ortada 8x8 kubbe boşluğu (x -4..4, y 8..16)
    T = 0.4
    zc = H + T / 2
    # (duvarlarla hacim/yüz çakışması olmasın: tavan sadece iç alanı kapatır)
    p.append(L.box("ceil_s", (0, 4.0, zc), (2 * W, 8.0, T), "plaster"))
    p.append(L.box("ceil_n", (0, 20.0, zc), (2 * W, 8.0, T), "plaster"))
    for sx in (-1, 1):
        p.append(L.box("ceil_side", (sx * (COL_X + (W - COL_X) / 2), 12.0, zc), (W - COL_X, 8.0, T), "plaster"))
    # kasnak (drum) z 8..10.3, iç yüzü boşluk kenarında; turkuaz çini
    DR0, DR1 = H + T, 10.3  # tavan döşemesiyle çakışmasın
    dz = (DR0 + DR1) / 2
    dh = DR1 - DR0
    for sx in (-1, 1):
        p.append(L.box("drum_x", (sx * (COL_X + 0.2), 12.0, dz), (0.4, 8.8, dh), "tile_turquoise"))
    for sy in (-1, 1):
        p.append(L.box("drum_y", (0, 12.0 + sy * 4.2, dz), (8.0, 0.4, dh), "tile_turquoise"))
    # kasnak üstü altın şerit
    for sx in (-1, 1):
        p.append(L.box("drum_gold", (sx * (COL_X - 0.04), 12.0, DR1 - 0.1), (0.08, 8.0, 0.12), "gold"))
        p.append(L.box("drum_gold", (0, 12.0 + sx * (4.0 - 0.04), DR1 - 0.1), (8.0, 0.08, 0.12), "gold"))
    # kare -> daire geçiş tablası (z 10.3..10.6), kubbe bunun üstünde
    R = 5.9
    for sx in (-1, 1):
        p.append(L.box("pend_x", (sx * (COL_X + (R + 0.3 - COL_X) / 2), 12.0, DR1 + 0.15), (R + 0.3 - COL_X, 2 * (R + 0.3), 0.3), "tile_cobalt"))
        p.append(L.box("pend_y", (0, 12.0 + sx * (4.0 + (R + 0.3 - 4.0) / 2), DR1 + 0.15), (8.0, R + 0.3 - 4.0, 0.3), "tile_cobalt"))

    # kirişler: sütun hizasında boyuna arşitravlar + enine kirişler
    for sx in (-1, 1):
        p.append(L.box("architrave", (sx * COL_X, LEN / 2, H - 0.2), (0.7, LEN, 0.4), "stone_dark"))
    for y in (4.0, 20.0):
        p.append(L.box("beam", (0, y, H - 0.2), (2 * W, 0.5, 0.4), "stone_dark"))
    for y in (8.0, 16.0):
        p.append(L.box("beam", (0, y, H - 0.2), (2 * W, 0.5, 0.4), "stone_dark"))
    for sx in (-1, 1):
        p.append(L.box("beam", (sx * (COL_X + (W - COL_X) / 2), 12.0, H - 0.2), (W - COL_X, 0.5, 0.4), "stone_dark"))

    # çini kuşaklar (alt: turkuaz z 0.9-2.1 + kobalt + altın çizgi) ve üst kitabe kuşağı (kobalt z 7.0-7.5)
    def band(cx, cy, sx_, sy_, z0, z1, m):
        p.append(L.box("band", (cx, cy, (z0 + z1) / 2), (sx_, sy_, z1 - z0), m))

    for sx in (-1, 1):
        x = sx * (W - 0.03)
        band(x, LEN / 2, 0.06, LEN, 0.9, 2.1, "tile_turquoise")
        band(sx * (W - 0.04), LEN / 2, 0.08, LEN, 2.1, 2.26, "tile_cobalt")
        band(sx * (W - 0.05), LEN / 2, 0.1, LEN, 2.26, 2.31, "gold")
        band(x, LEN / 2, 0.06, LEN, 7.0, 7.5, "tile_cobalt")
        band(sx * (W - 0.04), LEN / 2, 0.08, LEN, 6.95, 7.0, "gold")
    # arka duvar
    band(0, LEN - 0.03, 2 * W, 0.06, 0.9, 2.1, "tile_turquoise")
    band(0, LEN - 0.04, 2 * W, 0.08, 2.1, 2.26, "tile_cobalt")
    band(0, LEN - 0.03, 2 * W, 0.06, 7.0, 7.5, "tile_cobalt")
    # giriş duvarı (kapı boşluğunu atlayarak)
    for sx in (-1, 1):
        cx = sx * (DOOR_HW + 0.4 + (W - DOOR_HW - 0.4) / 2)
        wseg = W - DOOR_HW - 0.4
        band(cx, 0.03, wseg, 0.06, 0.9, 2.1, "tile_turquoise")
        band(cx, 0.04, wseg, 0.08, 2.1, 2.26, "tile_cobalt")
    band(0, 0.03, 2 * W, 0.06, 7.0, 7.5, "tile_cobalt")
    return L.join("Hall_Shell", p)


def build_dome():
    R = 5.9
    d = L.dome("Hall_Dome", (0, 12.0, 10.6), R, "tile_cobalt", segments=16, rings=8)
    flip_normals(d)  # içeriden görülür (Unity backface culling)
    # tepe göz (altın madalyon), içten
    g = L.cyl("dome_oculus", (0, 12.0, 10.6 + R - 0.12), 0.9, 0.1, "gold", segments=12)
    return L.join("Hall_Dome", [d, g])


# ---------------------------------------------------------------- sütunlar + revak
def build_colonnade():
    p = []
    for sx in (-1, 1):
        x = sx * COL_X
        for y in COL_Y:
            p.append(L.box("plinth", (x, y, 0.3), (1.1, 1.1, 0.6), "stone_dark"))
            p.append(L.box("plinth2", (x, y, 0.7), (0.95, 0.95, 0.2), "stone_dark"))
            p.append(L.cyl("shaft", (x, y, 0.8 + 3.0), 0.42, 6.0, "stone_light", segments=12))
            p.append(L.cyl("ring", (x, y, 1.2), 0.46, 0.12, "gold", segments=12))
            p.append(L.cyl("ring", (x, y, 6.5), 0.46, 0.12, "gold", segments=12))
            p.append(L.box("cap1", (x, y, 6.95), (0.9, 0.9, 0.3), "stone_dark"))
            p.append(L.box("cap2", (x, y, 7.4), (1.1, 1.1, 0.4), "stone_dark"))
        # revak kemerleri (sütunlar arası, uzun ekseni vurgular)
        for i in range(len(COL_Y) - 1):
            yc = (COL_Y[i] + COL_Y[i + 1]) / 2
            p += arch_parts("arcade", (x, yc, 0), 3.2, 6.8, 0.5, 0.4, "stone_light", rot=(0, 0, 90))
        # revak kemer üstü (kemer ile arşitrav arasını kapatan aynalık bandı) -- kobalt çini
        for i in range(len(COL_Y) - 1):
            yc = (COL_Y[i] + COL_Y[i + 1]) / 2
            p.append(L.box("arc_rim", (x, yc, 7.25), (0.3, 3.2, 0.1), "gold"))
    return L.join("Colonnade", p)


# ---------------------------------------------------------------- platform, taht kemeri, tahtlar
def build_platform():
    p = []
    for k in range(4):
        y0 = STEP0_Y + 0.4 * k
        ln = LEN - y0
        p.append(L.box("step", (0, y0 + ln / 2, 0.2 * k + 0.1), (10.4, ln, 0.2), "stone_light"))
        p.append(L.box("nosing", (0, y0 + 0.03, 0.2 * k + 0.19), (10.4, 0.06, 0.03), "gold"))
        # halı basamaklardan çıkar
        p.append(L.box("stepcarpet", (0, y0 + 0.2, 0.2 * (k + 1) + 0.015), (2.2, 0.42, 0.03), "cloth_red"))
    # platform üstü halı (tahta kadar)
    p.append(L.box("platcarpet", (0, 20.8, PLAT_Z + 0.015), (2.2, 2.0, 0.03), "cloth_red"))
    return L.join("ThronePlatform", p)


def build_throne_arch():
    p = []
    z0 = PLAT_Z
    AW, AH = 5.0, 6.6   # iç açıklık
    # çini dolgu (kobalt), duvar yüzünde
    p.append(pointed_panel("fill", (0, LEN, z0), AW + 0.2, AH + 0.1, 0.08, "tile_cobalt"))
    # iç turkuaz sivri pano
    p.append(pointed_panel("fill2", (0, LEN - 0.08, z0 + 1.6), 3.4, 4.6, 0.05, "tile_turquoise"))
    # en içte kobalt sivri niş + altın madalyon
    p.append(pointed_panel("fill3", (0, LEN - 0.13, z0 + 2.4), 1.8, 3.0, 0.04, "tile_cobalt"))
    p.append(L.cyl("medallion", (0, LEN - 0.2, z0 + 4.7), 0.45, 0.06, "gold", segments=12, rot=(90, 0, 0)))
    # altın kemer (salonun en baskın öğesi)
    p += arch_parts("gold_arch", (0, LEN - 0.3, z0), AW, AH, 0.6, 0.5, "gold", segments=10)
    # ikinci ince iç kemer çizgisi (turkuaz), dolgu ile altın arasında
    p += arch_parts("inner_line", (0, LEN - 0.12, z0), AW - 0.3, AH - 0.2, 0.1, 0.15, "tile_turquoise", segments=10)
    # alınlık çerçevesi (alfiz): dikdörtgen kobalt/altın çerçeve + turkuaz köşelikler
    for sx in (-1, 1):
        p.append(L.box("alfiz_v", (sx * 3.35, LEN - 0.06, (z0 + 7.75) / 2), (0.3, 0.12, 7.75 - z0), "tile_cobalt"))
        p.append(L.box("alfiz_vg", (sx * 3.17, LEN - 0.08, (z0 + 7.6) / 2), (0.06, 0.14, 7.6 - z0), "gold"))
    p.append(L.box("alfiz_h", (0, LEN - 0.06, 7.65), (7.0, 0.12, 0.3), "tile_cobalt"))
    p.append(L.box("alfiz_hg", (0, LEN - 0.08, 7.47), (6.4, 0.14, 0.06), "gold"))
    p.append(L.box("spandrel", (0, LEN - 0.03, (z0 + 4.0 + 7.5) / 2), (6.4, 0.06, 7.5 - z0 - 4.0), "tile_turquoise"))
    # kemer tepesinde alem (hilal)
    p.append(L.cyl("alem", (0, LEN - 0.35, 7.62), 0.12, 0.25, "gold", segments=8))
    return L.join("ThroneArch", p)


def build_father_throne():
    """Geniş sedir-taht (babanın). Merkez (0, 22.6)."""
    p = []
    cx, cy = 0.0, 22.6
    z = PLAT_Z
    p.append(L.box("dais", (cx, cy, z + 0.075), (3.6, 2.0, 0.15), "stone_dark"))
    p.append(L.box("dais_g", (cx, cy, z + 0.155), (3.64, 2.04, 0.02), "gold"))
    z += 0.16
    p.append(L.box("base", (cx, cy, z + 0.22), (3.0, 1.5, 0.44), "wood_dark"))
    p.append(L.box("base_g", (cx, cy - 0.76, z + 0.22), (3.0, 0.04, 0.12), "gold"))
    for sx in (-1, 1):
        p.append(L.box("leg", (cx + sx * 1.42, cy - 0.7, z + 0.2), (0.22, 0.24, 0.4), "gold"))
    z += 0.44
    p.append(L.box("cushion", (cx, cy - 0.04, z + 0.07), (2.66, 1.24, 0.14), "cloth_red"))
    p.append(L.box("backrest", (cx, cy + 0.68, z + 0.6), (3.0, 0.14, 1.2), "wood_dark"))
    p.append(L.box("backrest_g", (cx, cy + 0.6, z + 1.22), (3.04, 0.2, 0.08), "gold"))
    p.append(L.box("backpanel", (cx, cy + 0.6, z + 0.62), (2.4, 0.04, 0.9), "cloth_red"))
    for i, xx in enumerate((-1.0, 0.0, 1.0)):
        p.append(L.box("backcush", (cx + xx, cy + 0.45, z + 0.4), (0.85, 0.25, 0.55), "cloth_cream" if i != 1 else "cloth_red"))
    for sx in (-1, 1):
        p.append(L.box("arm", (cx + sx * 1.42, cy, z + 0.3), (0.16, 1.4, 0.6), "wood_dark"))
        p.append(L.box("arm_g", (cx + sx * 1.42, cy, z + 0.62), (0.2, 1.44, 0.05), "gold"))
        p.append(L.sphere("finial", (cx + sx * 1.42, cy - 0.7, z + 0.7), 0.09, "gold", segments=8, rings=4))
    return L.join("Throne_Father", p)


def build_emperor_seat():
    """İmparatorun koltuğu: tahtın yanında, daha yüksek, altın, sayvanlı (baldaken)."""
    p = []
    cx, cy = 3.45, 22.35
    z = PLAT_Z
    p.append(L.box("dais", (cx, cy, z + 0.13), (1.9, 1.9, 0.26), "stone_light"))
    p.append(L.box("dais_g", (cx, cy, z + 0.265), (1.94, 1.94, 0.03), "gold"))
    z += 0.28
    p.append(L.box("seat", (cx, cy, z + 0.25), (1.1, 0.95, 0.5), "gold"))
    p.append(L.box("cushion", (cx, cy - 0.03, z + 0.57), (1.0, 0.85, 0.14), "cloth_blue"))
    p.append(L.box("back", (cx, cy + 0.42, z + 1.2), (1.1, 0.12, 1.4), "gold"))
    p.append(pointed_panel("back_top", (cx, cy + 0.48, z + 1.9), 1.1, 0.9, 0.12, "gold", z_bottom=0.0))
    p.append(L.box("back_pad", (cx, cy + 0.34, z + 1.15), (0.8, 0.04, 1.0), "cloth_blue"))
    for sx in (-1, 1):
        p.append(L.box("arm", (cx + sx * 0.5, cy - 0.02, z + 0.78), (0.1, 0.85, 0.1), "gold"))
        p.append(L.box("armpost", (cx + sx * 0.5, cy - 0.4, z + 0.64), (0.08, 0.08, 0.28), "gold"))
    # baldaken: 4 altın direk + mavi örtü + küçük altın kubbe + alem
    zt = z + 2.9
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(L.cyl("post", (cx + sx * 0.85, cy + sy * 0.85, z + 1.45), 0.05, 2.9, "gold", segments=6))
    p.append(L.box("canopy", (cx, cy, zt + 0.08), (1.95, 1.95, 0.16), "cloth_blue"))
    p.append(L.box("canopy_g", (cx, cy, zt + 0.0), (2.0, 2.0, 0.05), "gold"))
    for sx in (-1, 1):  # saçak (lambrekin)
        p.append(L.box("valance", (cx + sx * 0.97, cy, zt - 0.12), (0.03, 1.95, 0.25), "cloth_blue"))
        p.append(L.box("valance", (cx, cy + sx * 0.97, zt - 0.12), (1.95, 0.03, 0.25), "cloth_blue"))
    p.append(L.dome("cdome", (cx, cy, zt + 0.16), 0.75, "gold", segments=10, rings=4))
    p.append(L.cyl("alem", (cx, cy, zt + 0.16 + 0.75 + 0.15), 0.05, 0.3, "gold", segments=6))
    p.append(L.sphere("alem_b", (cx, cy, zt + 0.16 + 0.75 + 0.35), 0.1, "gold", segments=8, rings=4))
    return L.join("Seat_Emperor", p)


# ---------------------------------------------------------------- halı, pencereler, sancak, panopli, sedir
def build_carpet():
    p = [L.box("carpet", (0, (0.3 + STEP0_Y) / 2, 0.015), (2.2, STEP0_Y - 0.3, 0.03), "cloth_red")]
    for sx in (-1, 1):
        p.append(L.box("carpet_b", (sx * 0.98, (0.3 + STEP0_Y) / 2, 0.032), (0.1, STEP0_Y - 0.3, 0.004), "gold"))
    p.append(L.box("carpet_e", (0, 0.36, 0.032), (2.0, 0.08, 0.004), "gold"))
    return L.join("Carpet", p)


def window(p, x_face, y, facing):
    """Yan duvarda yüksek kafesli sivri pencere (dışarıdan ışık izlenimi: soğuk ışıklı pano)."""
    sx = 1 if facing == "+x" else -1
    p.append(pointed_panel("win_frame", (x_face, y, 4.2), 1.7, 2.9, 0.05, "stone_dark", facing=facing))
    p.append(pointed_panel("win_glow", (x_face + sx * 0.05, y, 4.35), 1.3, 2.6, 0.03, "window_glow", facing=facing))
    xb = x_face + sx * 0.1
    for dy in (-0.33, 0.0, 0.33):
        p.append(L.box("lat_v", (xb, y + dy, 5.45), (0.04, 0.05, 2.2), "iron"))
    for zz in (4.9, 5.5, 6.1):
        p.append(L.box("lat_h", (xb, y, zz), (0.04, 1.3, 0.05), "iron"))
    p.append(L.box("sill", (x_face + sx * 0.12, y, 4.2), (0.24, 1.8, 0.08), "stone_dark"))


def build_windows():
    p = []
    for y in (2.0, 6.0, 10.0, 14.0, 18.0, 22.0):
        window(p, -W, y, "+x")
        window(p, W, y, "-x")
    # kasnak pencereleri (kubbe altından ışık)
    for t in (-2.5, 0.0, 2.5):
        p.append(L.box("dwin", (-COL_X + 0.02, 12.0 + t, 9.2), (0.06, 0.9, 1.3), "window_glow"))
        p.append(L.box("dwin", (COL_X - 0.02, 12.0 + t, 9.2), (0.06, 0.9, 1.3), "window_glow"))
        p.append(L.box("dwin", (t, 8.02, 9.2), (0.9, 0.06, 1.3), "window_glow"))
        p.append(L.box("dwin", (t, 15.98, 9.2), (0.9, 0.06, 1.3), "window_glow"))
    return L.join("Windows", p)


def banner(p, x, y, facing):
    """Duvara asılı uzun sancak; facing ±y (arka/ön duvar)."""
    sy = -1 if facing == "-y" else 1
    yy = y + sy * 0.05
    p.append(L.box("rod", (x, y + sy * 0.12, 7.05), (1.5, 0.06, 0.06), "gold"))
    p.append(L.box("cloth", (x, yy, 4.75), (1.2, 0.04, 4.5), "cloth_red"))
    p.append(L.box("hem", (x, yy + sy * 0.01, 2.55), (1.2, 0.05, 0.1), "gold"))
    # kuyruk (iki sivri uç)
    for sx in (-1, 1):
        p.append(L.box("tail", (x + sx * 0.3, yy, 2.2), (0.42, 0.04, 0.8), "cloth_red", rot=(0, sx * -10, 0)))
    # hilal-yıldız amblemi (altın disk + kırmızı kesik)
    p.append(L.cyl("emb", (x, yy + sy * 0.03, 5.6), 0.32, 0.03, "gold", segments=12, rot=(90, 0, 0)))
    p.append(L.cyl("emb2", (x + 0.1, yy + sy * 0.05, 5.62), 0.26, 0.03, "cloth_red", segments=12, rot=(90, 0, 0)))


def build_banners():
    p = []
    for sx in (-1, 1):
        banner(p, sx * 5.4, LEN, "-y")
        banner(p, sx * 4.6, 0.0, "+y")
    return L.join("NC_Banners", p)


def panoply(p, x_face, y, facing):
    """Kalkan + çapraz mızrak + çapraz kılıç (miras = savaş)."""
    sx = 1 if facing == "+x" else -1
    zc = 3.35
    for a in (28, -28):
        p.append(L.box("spear", (x_face + sx * 0.06, y, zc + 0.2), (0.05, 0.05, 3.0), "wood_dark", rot=(a, 0, 0)))
        # mızrak ucu
        dy = -math.sin(math.radians(a)) * 1.55
        dz = 0.2 + math.cos(math.radians(a)) * 1.55
        p.append(L.box("spearhead", (x_face + sx * 0.06, y + dy, zc + dz), (0.06, 0.1, 0.3), "iron", rot=(a, 0, 0)))
    for a in (55, -55):
        p.append(L.box("sword", (x_face + sx * 0.1, y, zc - 0.1), (0.03, 0.08, 1.3), "iron", rot=(a, 0, 0)))
    p.append(L.cyl("shield", (x_face + sx * 0.16, y, zc), 0.5, 0.08, "iron", segments=12, rot=(0, 90, 0)))
    p.append(L.cyl("shield_rim", (x_face + sx * 0.15, y, zc), 0.54, 0.05, "gold", segments=12, rot=(0, 90, 0)))
    p.append(L.sphere("boss", (x_face + sx * 0.21, y, zc), 0.12, "gold", segments=8, rings=4))
    p.append(L.box("helm_shelf", (x_face + sx * 0.12, y, zc + 0.95), (0.24, 0.5, 0.05), "wood_dark"))
    p.append(L.dome("helm", (x_face + sx * 0.14, y, zc + 0.98), 0.18, "iron", segments=8, rings=4))
    p.append(L.cyl("helm_spike", (x_face + sx * 0.14, y, zc + 1.22), 0.03, 0.14, "iron", segments=6, radius_top=0.0))


def build_panoplies():
    p = []
    for y in (6.0, 10.0, 14.0):
        panoply(p, -W, y, "+x")
        panoply(p, W, y, "-x")
    return L.join("Panoplies", p)


def build_sedirs():
    """Duvar boyu vezir sedirleri (revak arkasındaki bölmelerde)."""
    p = []
    for sx in (-1, 1):
        for y in (6.0, 10.0, 14.0):
            xc = sx * (W - 0.45)
            p.append(L.box("sedir", (xc, y, 0.18), (0.9, 3.0, 0.36), "wood_dark"))
            p.append(L.box("sedir_c", (xc, y, 0.42), (0.86, 2.96, 0.12), "cloth_blue"))
            p.append(L.box("sedir_g", (sx * (W - 0.9), y, 0.36), (0.03, 3.0, 0.04), "gold"))
            for dy in (-1.0, 0.0, 1.0):
                p.append(L.box("sedir_b", (sx * (W - 0.15), y + dy, 0.75), (0.22, 0.9, 0.55), "cloth_cream"))
    return L.join("Sedirs", p)


def candelabrum(p, x, y, z0=0.0, h=2.0):
    p.append(L.cyl("cb_base", (x, y, z0 + 0.06), 0.28, 0.12, "gold", segments=8, radius_top=0.2))
    p.append(L.cyl("cb_stem", (x, y, z0 + h / 2), 0.05, h, "gold", segments=6))
    p.append(L.sphere("cb_knob", (x, y, z0 + h * 0.45), 0.1, "gold", segments=8, rings=4))
    p.append(L.cyl("cb_cup", (x, y, z0 + h + 0.04), 0.16, 0.08, "gold", segments=8))
    p.append(L.cyl("cb_candle", (x, y, z0 + h + 0.28), 0.06, 0.4, "cloth_cream", segments=6))
    p.append(L.cyl("cb_flame", (x, y, z0 + h + 0.55), 0.04, 0.14, "candle", segments=6, radius_top=0.0))


def build_candelabras():
    p = []
    for sx in (-1, 1):
        candelabrum(p, sx * 2.5, 17.9)                       # basamak dibi
        candelabrum(p, sx * 2.0, 23.2, PLAT_Z, 1.8)          # taht yanları
        for y in (4.0, 8.0, 12.0, 16.0):                      # sütun yanında, sedir/revak tarafında
            candelabrum(p, sx * 5.0, y, 0.0, 1.6)
    return L.join("Candelabras", p)


def censer(p, x, y, z0=0.0):
    for a in (0, 120, 240):
        r = math.radians(a)
        p.append(L.box("leg", (x + 0.14 * math.cos(r), y + 0.14 * math.sin(r), z0 + 0.25), (0.04, 0.04, 0.5), "gold"))
    p.append(L.cyl("bowl", (x, y, z0 + 0.55), 0.24, 0.16, "gold", segments=10, radius_top=0.3))
    p.append(L.dome("lid", (x, y, z0 + 0.63), 0.26, "gold", segments=10, rings=4))
    p.append(L.cyl("lid_tip", (x, y, z0 + 0.95), 0.04, 0.14, "gold", segments=6))


def build_censers():
    p = []
    for sx in (-1, 1):
        censer(p, sx * 1.8, 14.5)
        censer(p, sx * 4.7, 20.5, PLAT_Z)  # platform kenarı
    return L.join("Censers", p)


def build_chandelier():
    p = []
    cx, cy, z = 0.0, 12.0, 5.4
    R = 1.7
    n = 8
    side = 2 * R * math.sin(math.pi / n)
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        p.append(L.box("ring", (cx + R * math.cos(math.pi / n) * math.cos(a), cy + R * math.cos(math.pi / n) * math.sin(a), z),
                       (0.08, side + 0.08, 0.1), "gold", rot=(0, 0, math.degrees(a))))
        b = 2 * math.pi * i / n
        px, py = cx + R * math.cos(b), cy + R * math.sin(b)
        p.append(L.cyl("cup", (px, py, z + 0.07), 0.09, 0.06, "gold", segments=6))
        p.append(L.cyl("cndl", (px, py, z + 0.2), 0.04, 0.22, "candle", segments=6))
    # dört kol (merkezden halkaya) + orta küre
    for i in range(4):
        a = math.pi / 4 + i * math.pi / 2
        p.append(L.box("spoke", (cx + R / 2 * math.cos(a), cy + R / 2 * math.sin(a), z), (R, 0.05, 0.05), "gold", rot=(0, 0, math.degrees(a))))
    p.append(L.sphere("bowl", (cx, cy, z - 0.1), 0.35, "gold", segments=10, rings=5))
    # zincir: kubbe tepesine kadar
    top = 10.6 + 5.9 - 0.15
    p.append(L.box("chain", (cx, cy, (z + top) / 2), (0.05, 0.05, top - z), "iron"))
    return L.join("NC_Chandelier", p)


# ---------------------------------------------------------------- kapı
def door_leaf(name, hinge_x, side):
    """side=+1: menteşe solda, kanat +x'e uzanır (Door_L). side=-1: Door_R.
    Pivot = menteşe kenarı, zeminde. Kapalıyken açıklığı tam kapatır; açık konumda içe doğru döndürülür."""
    LW = DOOR_HW - 0.06  # kanat genişliği (menteşe 0.06 içeride)
    TH = 0.14
    hy = 0.12
    hinge = (hinge_x, hy, 0.0)
    leaf = L.box(name, hinge, (LW, TH, DOOR_H - 0.02), "wood_dark")
    leaf.data.transform(Matrix.Translation((side * LW / 2, 0, (DOOR_H - 0.02) / 2)))
    parts = [leaf]
    for zz in (0.5, 1.6, 2.7, 3.8):
        parts.append(L.box("band", (hinge_x + side * LW / 2, hy, zz), (LW, TH + 0.04, 0.1), "iron"))
    # altın göbek (yıldız madalyon) her iki yüzde
    for sy in (-1, 1):
        parts.append(L.cyl("boss", (hinge_x + side * LW / 2, hy + sy * 0.09, 2.15), 0.3, 0.04, "gold", segments=10, rot=(90, 0, 0)))
    # tokmak halkası (iç yüz), serbest kenara yakın
    parts.append(L.cyl("knock", (hinge_x + side * (LW - 0.25), hy + 0.1, 1.2), 0.12, 0.04, "gold", segments=8, rot=(90, 0, 0)))
    obj = L.join(name, parts)
    bpy.context.view_layer.update()
    # join sonrası origin = ilk nesnenin (leaf) origin'i = menteşe. Açık konum: içe (+y) 85 derece.
    obj.rotation_euler = (0, 0, math.radians(side * 85))
    return obj


def build_door():
    door_leaf("Door_L", -DOOR_HW + 0.06, +1)
    door_leaf("Door_R", DOOR_HW - 0.06, -1)
    # giriş portali: iç yüzde sivri kemer + çini alınlık
    p = []
    p += arch_parts("portal", (0, 0.25, 0), 2 * DOOR_HW, DOOR_H + DOOR_HW, 0.5, 0.4, "stone_dark", segments=8)
    p.append(pointed_panel("tymp", (0, 0.0, 0), 2 * DOOR_HW, DOOR_H + DOOR_HW, 0.05, "tile_cobalt",
                           facing="+y", z_bottom=DOOR_H))
    p.append(L.box("lintel_g", (0, 0.06, DOOR_H + 0.05), (2 * DOOR_HW, 0.12, 0.1), "gold"))
    # dış yüz (koridor tarafı) basit taş çerçeve
    for sx in (-1, 1):
        p.append(L.box("jamb_out", (sx * (DOOR_HW + 0.2), -WT - 0.1, DOOR_H / 2 + 0.3), (0.4, 0.2, DOOR_H + 0.6), "stone_dark"))
    p.append(L.box("head_out", (0, -WT - 0.1, DOOR_H + 0.4), (2 * DOOR_HW + 0.8, 0.2, 0.4), "stone_dark"))
    return L.join("DoorPortal", p)


def build_vestibule():
    """Kapının dışındaki kısa giriş koridoru (kapıdan boşluk görünmesin)."""
    p = []
    y0, y1 = -WT, -WT - 4.0
    yc, ln = (y0 + y1) / 2, y0 - y1
    p.append(L.box("v_floor", (0, yc, -0.15), (5.2, ln, 0.3), "stone_dark"))
    for sx in (-1, 1):
        p.append(L.box("v_wall", (sx * 2.4, yc, 2.5), (0.4, ln, 5.0), "stone_light"))
    p.append(L.box("v_ceil", (0, yc, 5.15), (4.4, ln, 0.3), "stone_light"))
    p.append(L.box("v_end", (0, y1 - 0.2, 2.5), (5.2, 0.4, 5.3), "stone_light"))
    return L.join("Vestibule", p)


def bake_rotations():
    """Birleşik statik nesnelerde dönüşü mesh'e işle (kapılar hariç: onların dönüşü = açık konum)."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in bpy.context.scene.objects:
        if o.type == "MESH" and not o.name.startswith("Door_"):
            o.select_set(True)
            bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    bpy.ops.object.select_all(action="DESELECT")


# ---------------------------------------------------------------- işaretçiler
def markers():
    L.marker("MK_PlayerSpawn", (0.0, 1.4, 0.0), 0)            # kapının hemen içi, tahta bakar (+Y)
    L.marker("MK_NPC_Lala", (0.9, 0.7, 0.0), 0)                # oyuncunun sağ-arkası
    L.marker("MK_KneelPoint", (0.0, 17.6, 0.0), 0)            # basamak dibi, halı üstü
    L.marker("MK_NPC_BrotherElder", (-1.4, 17.7, 0.0), 0)
    L.marker("MK_NPC_BrotherMiddle", (1.4, 17.7, 0.0), 0)
    L.marker("MK_NPC_Father", (0.0, 22.5, PLAT_Z + 0.16 + 0.44 + 0.14), 180)   # taht minderi üstü, salona bakar
    L.marker("MK_NPC_Emperor", (3.45, 22.3, PLAT_Z + 0.28 + 0.5 + 0.14), 180)  # baldakenli koltuk
    L.marker("MK_NPC_Guard_01", (-3.3, 8.0, 0.0), -90)        # sütun dipleri, koridora (halıya) bakar
    L.marker("MK_NPC_Guard_02", (3.3, 8.0, 0.0), 90)
    L.marker("MK_NPC_Guard_03", (-3.3, 16.0, 0.0), -90)
    L.marker("MK_NPC_Guard_04", (3.3, 16.0, 0.0), 90)
    L.marker("MK_Exit", (0.0, -1.6, 0.0), 180)                # kapının dışı, giriş koridorunda


def preview_lights():
    """Sadece önizleme için (FBX ışık export etmez)."""
    for (x, y, z, e) in [(0, 4, 6, 600), (0, 12, 7, 1000), (0, 19, 6, 800), (-5.5, 12, 5, 250), (5.5, 12, 5, 250),
                         (0, 21, 4, 300), (0, -2.5, 3, 80)]:
        ld = bpy.data.lights.new("PrevLight", "POINT")
        ld.energy = e
        ld.shadow_soft_size = 1.0
        ld.color = (0.9, 0.93, 1.0)
        lo = bpy.data.objects.new("PrevLight", ld)
        bpy.context.scene.collection.objects.link(lo)
        lo.location = (x, y, z)


def build():
    M()
    build_shell()
    build_dome()
    build_colonnade()
    build_platform()
    build_throne_arch()
    build_father_throne()
    build_emperor_seat()
    build_carpet()
    build_windows()
    build_banners()
    build_panoplies()
    build_sedirs()
    build_candelabras()
    build_censers()
    build_chandelier()
    build_door()
    build_vestibule()
    bake_rotations()
    markers()
    preview_lights()


EYE = 1.2  # çocuk göz hizası

if __name__ == "__main__":
    L.reset()
    build()
    L.finish("DivanRoom", extra_views=[
        ("child_entrance", (0.0, 1.4, EYE), (0.0, 24.0, 4.0)),
        ("child_kneel", (0.0, 17.4, EYE), (0.6, 23.5, 3.2)),
        ("dome_up", (0.0, 10.0, EYE), (0.0, 12.5, 12.0)),
        ("side_aisle", (-5.6, 1.5, 1.6), (-5.0, 18.0, 2.5)),
        ("back_to_door", (2.0, 19.0, 2.4), (0.0, 0.0, 2.2)),
    ])
