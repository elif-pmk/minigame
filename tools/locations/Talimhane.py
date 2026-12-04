import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import loclib as L
import math
import bpy
import bmesh

# Talimhane - Sarayin talim avlusu (~34x22 m, duvarlar 6 m).
# Blender ekseni: +X dogu, +Y kuzey (Unity +Z). Giris kapisi guney duvarda (y=-11.4), sundurma kuzeyde.

HX, HY = 17.0, 11.0      # avlu ic yari olculeri
WALL_H = 6.0
WALL_T = 0.8


# ---------------------------------------------------------------- yardimcilar
def rot2(ang, lx, ly):
    a = math.radians(ang)
    return (lx * math.cos(a) - ly * math.sin(a), lx * math.sin(a) + ly * math.cos(a))


def lbox(name, base, ang, lx, ly, z, size, material, tilt=0.0, roll=0.0):
    """Yerel (base, ang) koordinatinda kutu. tilt: yerel x ekseni etrafinda, roll: yerel y."""
    dx, dy = rot2(ang, lx, ly)
    return L.box(name, (base[0] + dx, base[1] + dy, z), size, material, rot=(tilt, roll, ang))


def lcyl(name, base, ang, lx, ly, z, r, h, material, seg=10, rtop=None, tilt=0.0):
    dx, dy = rot2(ang, lx, ly)
    return L.cyl(name, (base[0] + dx, base[1] + dy, z), r, h, material, segments=seg,
                 radius_top=rtop, rot=(tilt, 0, ang))


def face_angle(frm, to):
    dx, dy = to[0] - frm[0], to[1] - frm[1]
    return math.degrees(math.atan2(-dx, dy))


def arch_mesh(loc, width, height, depth, thick, material):
    root = L.arch("tmp_arch", loc, width, height, depth, thick, material, pointed=True)
    bpy.context.view_layer.update()
    kids = list(root.children)
    for k in kids:
        mw = k.matrix_world.copy()
        k.parent = None
        k.matrix_world = mw
    bpy.data.objects.remove(root)
    return kids


def gate_wall(name, y_center, x_half, height, thick, gate_w, spring, material):
    """Guney duvar: ortasinda sivri kemerli gecit acik tek parca (kalin duvar)."""
    half = gate_w / 2
    pts = [(-x_half, 0), (-half, 0)]
    steps = 8
    for i in range(1, steps + 1):          # sol kavis (merkez sag ayak)
        th = math.radians(60.0 * i / steps)
        pts.append((half - gate_w * math.cos(th), spring + gate_w * math.sin(th)))
    for i in range(steps - 1, -1, -1):     # sag kavis (ayna)
        th = math.radians(60.0 * i / steps)
        pts.append((-(half - gate_w * math.cos(th)), spring + gate_w * math.sin(th)))
    pts += [(half, 0), (x_half, 0), (x_half, height), (-x_half, height)]
    # tekrarlayan tepe noktasini at
    clean = []
    for p in pts:
        if not clean or abs(clean[-1][0] - p[0]) > 1e-6 or abs(clean[-1][1] - p[1]) > 1e-6:
            clean.append(p)
    bm = bmesh.new()
    verts = [bm.verts.new((x, z, 0)) for x, z in clean]
    face = bm.faces.new(verts)
    bmesh.ops.triangulate(bm, faces=[face], quad_method="BEAUTY", ngon_method="EAR_CLIP")
    res = bmesh.ops.extrude_face_region(bm, geom=list(bm.faces))
    for v in [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]:
        v.co.z += thick
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    obj.rotation_euler = (math.pi / 2, 0, 0)   # poligon Y -> yukseklik, kalinlik -> -Y
    obj.location = (0, y_center + thick / 2, 0)
    obj.data.materials.append(L.mat(material))
    return obj


# ---------------------------------------------------------------- bolumler
def ground_and_walls():
    L.mat("dirt_raked", (0.53, 0.42, 0.31))
    parts = []
    parts.append(L.box("g_outer", (0, 0, -0.3), (46, 36, 0.5), "grass"))
    parts.append(L.box("g_floor", (0, 0, -0.25), (35.6, 22.8, 0.5), "dirt"))
    parts.append(L.box("g_paving", (0, -12.0, 0.0), (3.6, 6.0, 0.06), "stone_light"))
    # kenar kaldirim seridi (yurume yolu, avlu icinde kapidan merkeze)
    parts.append(L.box("g_path", (0, -7.0, 0.0), (3.0, 4.0, 0.04), "stone_light"))
    ground = L.join("Ground", parts)

    w = []
    # kuzey, dogu, bati duvarlari
    w.append(L.box("w_n", (0, HY + WALL_T / 2, WALL_H / 2), (2 * HX + 2 * WALL_T, WALL_T, WALL_H), "stone_light"))
    w.append(L.box("w_e", (HX + WALL_T / 2, 0, WALL_H / 2), (WALL_T, 2 * HY, WALL_H), "stone_light"))
    w.append(L.box("w_w", (-HX - WALL_T / 2, 0, WALL_H / 2), (WALL_T, 2 * HY, WALL_H), "stone_light"))
    # guney duvar + kapi
    w.append(gate_wall("w_s", -HY - WALL_T, HX + WALL_T, WALL_H, WALL_T, 3.4, 2.2, "stone_light"))
    # taban kusagi (koyu tas)
    w.append(L.box("p_n", (0, HY + WALL_T / 2 - 0.05, 0.4), (2 * HX + 2 * WALL_T + 0.1, WALL_T + 0.2, 0.8), "stone_dark"))
    w.append(L.box("p_e", (HX + WALL_T / 2 + 0.0, 0, 0.4), (WALL_T + 0.2, 2 * HY, 0.8), "stone_dark"))
    w.append(L.box("p_w", (-HX - WALL_T / 2, 0, 0.4), (WALL_T + 0.2, 2 * HY, 0.8), "stone_dark"))
    for sx in (-1, 1):
        w.append(L.box("p_s", (sx * 10.0, -HY - WALL_T / 2, 0.4), (16.6, WALL_T + 0.2, 0.8), "stone_dark"))
    # payandalar (istinat) - kuzey ve guney ic yuz
    for x in (-12.7, 12.7):
        w.append(L.box("b_n", (x, HY - 0.25, 2.7), (0.9, 0.5, 5.4), "stone_dark"))
    for x in (-10.7, 10.7):
        w.append(L.box("b_s", (x, -HY + 0.25, 2.7), (0.9, 0.5, 5.4), "stone_dark"))
    # kapi kuleleri
    for sx in (-1, 1):
        w.append(L.cyl("t_body", (sx * 4.9, -HY - WALL_T / 2, 4.0), 1.6, 8.0, "stone_light", segments=12))
        w.append(L.cyl("t_ring", (sx * 4.9, -HY - WALL_T / 2, 8.1), 1.85, 0.3, "stone_dark", segments=12))
        w.append(L.cyl("t_roof", (sx * 4.9, -HY - WALL_T / 2, 9.35), 1.9, 2.2, "roof_tile", segments=12, radius_top=0.0))
    # mazgallar
    x = -HX + 0.6
    while x <= HX - 0.5:
        for yy in (HY + WALL_T / 2, -HY - WALL_T / 2):
            if yy < 0 and abs(x) < 7.0:   # kulelerin arasi
                continue
            w.append(L.box("m", (x, yy, WALL_H + 0.3), (0.9, 0.5, 0.6), "stone_light"))
        x += 1.8
    y = -HY + 0.9
    while y <= HY - 0.8:
        for xx in (HX + WALL_T / 2, -HX - WALL_T / 2):
            w.append(L.box("m", (xx, y, WALL_H + 0.3), (0.5, 0.9, 0.6), "stone_light"))
        y += 1.8
    walls = L.join("Walls", w)
    return ground, walls


def banners():
    parts = []
    cols = ["cloth_red", "cloth_blue", "cloth_green", "cloth_red"]

    def hang(i, x, y, along_x, nrm):
        c = cols[i % len(cols)]
        if along_x:  # kuzey/guney duvarda
            parts.append(L.box("bn", (x, y, 3.8), (0.9, 0.04, 2.6), c))
            parts.append(L.box("bn_rod", (x, y, 5.15), (1.15, 0.08, 0.08), "gold"))
            parts.append(L.box("bn_em", (x, y + nrm * 0.03, 4.0), (0.32, 0.03, 0.32), "gold", rot=(0, 45, 0)))
            parts.append(L.box("bn_hem", (x, y, 2.55), (0.9, 0.045, 0.14), "gold"))
        else:
            parts.append(L.box("bn", (x, y, 3.8), (0.04, 0.9, 2.6), c))
            parts.append(L.box("bn_rod", (x, y, 5.15), (0.08, 1.15, 0.08), "gold"))
            parts.append(L.box("bn_em", (x + nrm * 0.03, y, 4.0), (0.03, 0.32, 0.32), "gold", rot=(45, 0, 0)))
            parts.append(L.box("bn_hem", (x, y, 2.55), (0.045, 0.9, 0.14), "gold"))

    i = 0
    for x in (-14.6, -10.8, 10.8, 14.6):
        hang(i, x, HY - 0.04, True, -1); i += 1
    for x in (-13.5, -8.0, 8.0, 13.5):
        hang(i, x, -HY + 0.04, True, 1); i += 1
    for y in (-7.0, 7.0):
        hang(i, HX - 0.04, y, False, -1); i += 1
    for y in (1.5, 8.0):
        hang(i, -HX + 0.04, y, False, 1); i += 1
    # kule tepesi sancaklari
    for sx in (-1, 1):
        px, py = sx * 4.9, -HY - WALL_T / 2
        parts.append(L.cyl("pole", (px, py, 11.4), 0.05, 2.4, "wood_dark", segments=6))
        parts.append(L.box("pennant", (px + 0.55, py, 11.9), (1.0, 0.03, 0.55), "cloth_red"))
    return L.join("NC_Banners", parts)


def veranda():
    p = []
    # kaide / platform
    p.append(L.box("v_plat", (0, 9.1, 0.3), (18.0, 3.8, 0.6), "stone_dark"))
    p.append(L.box("v_plat_top", (0, 9.1, 0.605), (17.8, 3.6, 0.02), "stone_light"))
    # basamaklar (ortada)
    p.append(L.box("v_step1", (0, 6.85, 0.15), (5.0, 0.7, 0.3), "stone_dark"))
    p.append(L.box("v_step2", (0, 7.0, 0.30), (4.4, 0.4, 0.3), "stone_dark"))
    # direkler
    for x in (-8.2, -4.9, -1.6, 1.6, 4.9, 8.2):
        p.append(L.box("v_post", (x, 7.6, 2.35), (0.36, 0.36, 3.5), "wood_dark"))
        p.append(L.box("v_post_base", (x, 7.6, 0.75), (0.5, 0.5, 0.3), "stone_light"))
    p.append(L.box("v_beam", (0, 7.6, 3.95), (18.6, 0.34, 0.3), "wood_dark"))
    # ters yan kirisler (arka duvara)
    for x in (-8.2, -4.9, -1.6, 1.6, 4.9, 8.2):
        p.append(L.box("v_rafter", (x, 9.3, 4.05), (0.2, 3.9, 0.2), "wood_dark"))
    # egimli cati
    p.append(L.box("v_roof", (0, 9.05, 4.6), (19.8, 4.9, 0.25), "roof_tile", rot=(12.5, 0, 0)))
    p.append(L.box("v_roof_ridge", (0, 6.65, 4.0), (19.8, 0.2, 0.2), "stone_dark"))
    # onde sarkan perde (valans)
    p.append(L.box("v_valance", (0, 6.75, 3.7), (18.6, 0.04, 0.55), "cloth_red"))
    # babanin kursusu (yuksek)
    p.append(L.box("d_step", (3.0, 8.35, 0.75), (3.2, 0.5, 0.3), "stone_dark"))
    p.append(L.box("dais", (3.0, 9.8, 0.9), (3.2, 2.4, 0.6), "stone_dark"))
    p.append(L.box("dais_top", (3.0, 9.8, 1.205), (3.0, 2.2, 0.02), "cloth_red"))
    p.append(L.box("th_seat", (3.0, 10.2, 1.45), (0.9, 0.7, 0.5), "wood_dark"))
    p.append(L.box("th_cush", (3.0, 10.15, 1.74), (0.8, 0.6, 0.1), "cloth_red"))
    p.append(L.box("th_back", (3.0, 10.55, 2.15), (0.9, 0.12, 1.3), "wood_dark"))
    p.append(L.box("th_gold", (3.0, 10.48, 2.65), (0.5, 0.04, 0.3), "gold"))
    for sx in (-1, 1):
        p.append(L.box("th_arm", (3.0 + sx * 0.5, 10.15, 1.8), (0.1, 0.65, 0.12), "wood_dark"))
    p.append(L.box("d_backdrop", (3.0, 10.93, 2.25), (2.3, 0.04, 2.1), "cloth_red"))
    # sivri kemer motifi (babanin arkasinda)
    p += arch_mesh((3.0, 10.82, 1.2), 2.2, 3.2, 0.3, 0.25, "stone_light")
    # lalanin minderi + hali
    p.append(L.box("rug", (-3.6, 9.2, 0.63), (3.4, 2.4, 0.03), "cloth_red"))
    p.append(L.box("cushion", (-5.2, 10.3, 0.82), (1.6, 0.6, 0.36), "cloth_blue"))
    p.append(L.box("table", (-2.0, 10.2, 0.95), (0.9, 0.9, 0.7), "wood_dark"))
    # su testisi sundurmada
    p.append(L.cyl("jug", (-7.4, 10.3, 1.0), 0.25, 0.8, "cloth_blue", segments=8, radius_top=0.12))
    return L.join("Veranda", p)


def duel_ring():
    L.mat("dirt_raked", (0.53, 0.42, 0.31))
    a = L.cyl("ring_out", (0, 0, 0.01), 4.2, 0.02, "stone_dark", segments=32)
    b = L.cyl("ring_in", (0, 0, 0.018), 3.9, 0.03, "dirt_raked", segments=32)
    c = L.cyl("ring_mid", (0, 0, 0.022), 0.25, 0.03, "stone_dark", segments=10)
    return L.join("NC_DuelRing", [a, b, c])


def lane_marks():
    p = []
    p.append(L.box("shoot_line", (-14.4, -7.0, 0.012), (0.14, 5.2, 0.025), "cloth_cream"))
    p.append(L.box("shoot_line2", (-14.8, -7.0, 0.012), (0.08, 5.2, 0.025), "stone_dark"))
    for x, y in ((-3, -8.6), (4, -7.0), (10, -5.4)):
        p.append(L.box("dist_line", (x - 1.0, y, 0.012), (0.1, 1.8, 0.025), "cloth_cream"))
    return L.join("NC_LaneMarks", p)


def archery_target(idx, x, y):
    parts = []
    # taban/ayak (ilk parca: pivot taban)
    parts.append(L.box("foot_a", (x + 0.2, y - 0.55, 0.06), (1.3, 0.12, 0.12), "wood_dark"))
    parts.append(L.box("foot_b", (x + 0.2, y + 0.55, 0.06), (1.3, 0.12, 0.12), "wood_dark"))
    for sy in (-0.5, 0.5):
        parts.append(L.box("leg", (x + 0.2, y + sy, 0.8), (0.12, 0.12, 1.5), "wood_dark"))
    parts.append(L.box("brace", (x + 0.2, y, 0.7), (0.08, 1.0, 0.08), "wood_dark"))
    # hasir kalkan + halkalar (atis cizgisine, -x yonune bakar)
    cz = 1.35
    layers = [(0.68, "straw", 0.16), (0.5, "cloth_red", 0.02), (0.34, "cloth_cream", 0.02),
              (0.2, "cloth_red", 0.02), (0.07, "gold", 0.02)]
    for i, (r, m, t) in enumerate(layers):
        cx = x if i == 0 else x - 0.075 - 0.012 * i
        parts.append(L.cyl("ring", (cx, y, cz), r, t, m, segments=14, rot=(0, 90, 0)))
    parts.append(L.box("rim", (x + 0.04, y, cz + 0.72), (0.1, 0.5, 0.06), "wood_dark"))
    return L.join(f"ArcheryTarget_{idx:02d}", parts)


def backstop():
    p = []
    p.append(L.box("hay_main", (15.3, -7.0, 1.3), (1.2, 7.4, 2.6), "straw"))
    for i, yy in enumerate((-9.6, -8.0, -6.4, -4.8)):
        p.append(L.box("hay_bale", (14.55, yy, 0.45), (0.4, 1.4, 0.9), "straw"))
    for yy in (-10.5, -3.5):
        p.append(L.box("hay_post", (15.3, yy, 1.5), (0.3, 0.3, 3.0), "wood_dark"))
    p.append(L.box("hay_cap", (15.3, -7.0, 2.7), (1.5, 7.9, 0.15), "wood_dark"))
    for z in (0.7, 1.5, 2.2):
        p.append(L.box("hay_tie", (14.67, -7.0, z), (0.04, 7.4, 0.07), "wood_light"))
    return L.join("ArrowBackstop", p)


def dummy(idx, x, y):
    base = (x, y)
    ang = face_angle(base, (0, 0))
    parts = []
    parts.append(lbox("base", base, ang, 0, 0, 0.06, (0.8, 0.8, 0.12), "wood_dark"))
    parts.append(lbox("post", base, ang, 0, 0, 0.7, (0.18, 0.18, 1.2), "wood_light"))
    parts.append(lbox("torso", base, ang, 0, 0, 1.35, (0.5, 0.3, 0.75), "wood_light"))
    parts.append(lbox("torso_band", base, ang, 0, 0, 1.25, (0.54, 0.34, 0.1), "cloth_red"))
    parts.append(lbox("arm_bar", base, ang, 0, 0, 1.6, (1.4, 0.14, 0.16), "wood_dark"))
    for sx in (-1, 1):
        parts.append(lbox("hand", base, ang, sx * 0.76, 0, 1.6, (0.2, 0.2, 0.2), "straw"))
    parts.append(lbox("neck", base, ang, 0, 0, 1.82, (0.12, 0.12, 0.12), "wood_dark"))
    d = L.sphere("head", (x, y, 2.0), 0.2, "straw", scale=(1, 1, 1.1), segments=8, rings=5)
    parts.append(d)
    # tahta kilic ve kalkan kolda
    parts.append(lbox("sword", base, ang, 0.9, 0.22, 1.7, (0.07, 0.03, 0.9), "wood_light", tilt=-70))
    return L.join(f"Dummy_{idx:02d}", parts)


def rack_bows(base, ang):
    p = []
    p.append(lbox("rk_post", base, ang, -1.1, 0, 0.9, (0.14, 0.14, 1.8), "wood_dark"))
    p.append(lbox("rk_post", base, ang, 1.1, 0, 0.9, (0.14, 0.14, 1.8), "wood_dark"))
    p.append(lbox("rk_top", base, ang, 0, 0, 1.72, (2.4, 0.14, 0.12), "wood_dark"))
    p.append(lbox("rk_shelf", base, ang, 0, 0.12, 0.65, (2.3, 0.3, 0.07), "wood_dark"))
    for lx in (-0.75, -0.35, 0.05):
        p.append(lbox("bow", base, ang, lx, 0.1, 1.05, (0.05, 0.06, 1.35), "wood_light", tilt=-8))
        p.append(lbox("bowstr", base, ang, lx, 0.14, 1.05, (0.012, 0.012, 1.25), "cloth_cream", tilt=-8))
    for lx in (0.55, 0.9):
        p.append(lcyl("quiver", base, ang, lx, 0.2, 0.95, 0.1, 0.62, "wood_light", seg=8, tilt=-6))
        p.append(lbox("arrows", base, ang, lx, 0.2, 1.3, (0.11, 0.11, 0.12), "straw"))
        p.append(lbox("qband", base, ang, lx, 0.2, 0.95, (0.22, 0.22, 0.05), "cloth_red"))
    return L.join("WeaponRack_Bows", p)


def rack_swords(base, ang):
    p = []
    p.append(lbox("rk_post", base, ang, -1.5, 0, 0.9, (0.14, 0.14, 1.8), "wood_dark"))
    p.append(lbox("rk_post", base, ang, 1.5, 0, 0.9, (0.14, 0.14, 1.8), "wood_dark"))
    p.append(lbox("rk_top", base, ang, 0, 0, 1.72, (3.2, 0.14, 0.12), "wood_dark"))
    p.append(lbox("rk_shelf", base, ang, 0, 0.12, 0.6, (3.1, 0.3, 0.07), "wood_dark"))
    for lx in (-1.15, -0.8, -0.45):
        p.append(lbox("sword", base, ang, lx, 0.1, 1.05, (0.08, 0.03, 1.0), "wood_light", tilt=-6))
        p.append(lbox("guard", base, ang, lx, 0.1, 1.55, (0.3, 0.05, 0.05), "wood_dark", tilt=-6))
        p.append(lbox("grip", base, ang, lx, 0.1, 1.68, (0.05, 0.05, 0.2), "cloth_red", tilt=-6))
    for lx in (0.35, 1.0):
        p.append(lcyl("shield", base, ang, lx, 0.12, 1.1, 0.36, 0.06, "wood_light", seg=12, tilt=90))
        p.append(lcyl("shield_rim", base, ang, lx, 0.1, 1.1, 0.38, 0.04, "iron", seg=12, tilt=90))
        p.append(lcyl("boss", base, ang, lx, 0.17, 1.1, 0.1, 0.06, "gold", seg=8, tilt=90))
    return L.join("WeaponRack_Swords", p)


def barrel(x, y):
    p = [L.cyl("barrel", (x, y, 0.48), 0.45, 0.96, "wood_light", segments=10, radius_top=0.4)]
    for z in (0.22, 0.72):
        p.append(L.cyl("band", (x, y, z), 0.47, 0.06, "iron", segments=10))
    p.append(L.cyl("water", (x, y, 0.95), 0.37, 0.03, "water", segments=10))
    p.append(L.cyl("bucket", (x + 0.9, y - 0.2, 0.15), 0.18, 0.3, "wood_dark", segments=8, radius_top=0.22))
    return L.join("WaterBarrel", p)


def bench(base, ang, length=3.0):
    p = []
    p.append(lbox("seat", base, ang, 0, 0, 0.5, (length, 0.5, 0.1), "wood_light"))
    for sx in (-1, 1):
        p.append(lbox("leg", base, ang, sx * (length / 2 - 0.25), 0, 0.23, (0.18, 0.45, 0.46), "wood_dark"))
    return p


def props():
    p = []
    p += bench((9.4, 0.0), 90, 3.2)
    p += bench((-15.4, 4.5), 90, 3.0)
    p += bench((-9.0, 5.6 + 0.0), 0, 2.4)  # sundurma onu, lalanin yani
    benches = L.join("Benches", p)

    w = []
    for (x, y) in ((-12.0, 6.0), (-11.0, 6.8), (-10.6, 5.6)):
        w.append(L.cyl("wt", (x, y, 0.2), 0.28, 0.4, "stone_dark", segments=8, radius_top=0.22))
        w.append(L.box("wt_h", (x, y, 0.45), (0.5, 0.08, 0.08), "iron"))
    w.append(L.sphere("rock", (-13.0, 5.0, 0.2), 0.45, "stone_dark", scale=(1.2, 1, 0.8), segments=8, rings=5))
    w.append(L.box("slab", (-11.3, 7.5, 0.15), (1.0, 0.7, 0.3), "stone_light", rot=(0, 0, 20)))
    weights = L.join("Weights", w)
    return benches, weights


# ---------------------------------------------------------------- ana
def build():
    ground_and_walls()
    banners()
    veranda()
    duel_ring()
    lane_marks()
    archery_target(1, -3.0, -8.6)
    archery_target(2, 4.0, -7.0)
    archery_target(3, 10.0, -5.4)
    backstop()
    dummy(1, -5.5, 3.2)
    dummy(2, 5.2, 4.4)
    dummy(3, 0.0, 5.7)
    rack_bows((-16.55, -3.6), -90)
    rack_swords((16.55, 4.6), 90)
    barrel(-16.2, -10.2)
    props()

    # tum kapali mesh'lerin normallerini disa dogru duzelt
    for o in bpy.context.scene.objects:
        if o.type == "MESH":
            bm = bmesh.new(); bm.from_mesh(o.data)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(o.data); bm.free()

    # --- isaretciler
    L.marker("MK_PlayerSpawn", (0, -9.8, 0), 0)
    L.marker("MK_ArcheryStand", (-15.0, -7.0, 0), -90)
    L.marker("MK_DuelPlayer", (-1.5, 0, 0), -90)
    L.marker("MK_DuelOpponent", (1.5, 0, 0), 90)
    L.marker("MK_NPC_BrotherElder", (6.8, 1.0, 0), 90)
    L.marker("MK_NPC_BrotherMiddle", (7.0, -1.3, 0), 90)
    L.marker("MK_NPC_Lala", (-3.0, 9.2, 0.6), 180)
    L.marker("MK_NPC_Father", (3.0, 9.9, 1.2), 180)
    L.marker("MK_Exit", (0, -11.4, 0), 180)


if __name__ == "__main__":
    L.reset()
    build()
    L.finish("Talimhane", extra_views=[
        ("gate_in", (0, -9.8, 1.6), (0, 6, 2.0)),
        ("archery", (-15.0, -7.0, 1.6), (10, -5.8, 1.3)),
        ("duel", (-1.5, 0, 1.6), (4.0, 0.5, 1.5)),
        ("from_veranda", (3.0, 9.9, 2.8), (0, -4, 0.8)),
        ("east", (-11, 1, 1.6), (12, 2, 1.8)),
        ("west", (11, -3, 1.6), (-14, 2, 1.8)),
    ])
