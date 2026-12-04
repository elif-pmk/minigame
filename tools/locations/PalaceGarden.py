import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
from collections import defaultdict
import bpy
import bmesh
import loclib as L

# Saray ic bahcesi (Chapter I) - asik kemigi oyunu.
# Ic sinirlar: x +-15, y +-12 (30x24 m). Bahce acik alani x +-12, y +-9; etrafi 3 m revak.
# Giris kapisi guney (y=-12), abinin kapisi kuzey (y=+12). Oyun alani guney-dogu (x 5..11, y -6.5..-0.5).
# Marker donusu: Blender'da marker'in yerel +Y ekseni (Unity +Z, ileri) bakis yonudur.

G = defaultdict(list)
ROOTS = defaultdict(list)


def B(g, name, loc, size, m, rot=None):
    o = L.box(name, loc, size, m, rot=rot); G[g].append(o); return o


def C(g, name, loc, r, h, m, seg=10, rtop=None, rot=None):
    o = L.cyl(name, loc, r, h, m, segments=seg, radius_top=rtop, rot=rot); G[g].append(o); return o


def S(g, name, loc, r, m, scale=(1, 1, 1), seg=8, rings=5):
    o = L.sphere(name, loc, r, m, scale=scale, segments=seg, rings=rings); G[g].append(o); return o


def A(g, name, loc, w, h, d, t, m, rot=None):
    r = L.arch(name, loc, w, h, d, t, m, segments=6, pointed=True, rot=rot); ROOTS[g].append(r); return r


def face(frm, to):
    return math.degrees(math.atan2(-(to[0] - frm[0]), to[1] - frm[1]))


def ring(name, cx, cy, r_in, r_out, z0, h, mat, segs=28):
    bm = bmesh.new()
    top_o = [bm.verts.new((cx + r_out * math.cos(2 * math.pi * i / segs), cy + r_out * math.sin(2 * math.pi * i / segs), z0 + h)) for i in range(segs)]
    top_i = [bm.verts.new((cx + r_in * math.cos(2 * math.pi * i / segs), cy + r_in * math.sin(2 * math.pi * i / segs), z0 + h)) for i in range(segs)]
    bot_o = [bm.verts.new((cx + r_out * math.cos(2 * math.pi * i / segs), cy + r_out * math.sin(2 * math.pi * i / segs), z0)) for i in range(segs)]
    bot_i = [bm.verts.new((cx + r_in * math.cos(2 * math.pi * i / segs), cy + r_in * math.sin(2 * math.pi * i / segs), z0)) for i in range(segs)]
    for i in range(segs):
        j = (i + 1) % segs
        bm.faces.new([top_o[i], top_o[j], top_i[j], top_i[i]])
        bm.faces.new([bot_o[i], bot_i[i], bot_i[j], bot_o[j]])
        bm.faces.new([top_o[i], bot_o[i], bot_o[j], top_o[j]])
        bm.faces.new([top_i[i], top_i[j], bot_i[j], bot_i[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = L._new_obj(name, bm)
    return L._finish_obj(obj, mat)


def bake_join(name, g):
    """Grubu tek nesneye birlestirir (arch alt nesneleri dahil)."""
    bpy.context.view_layer.update()
    objs = list(G[g])
    for root in ROOTS[g]:
        for ch in list(root.children):
            mw = ch.matrix_world.copy()
            ch.parent = None
            ch.matrix_world = mw
            objs.append(ch)
        bpy.data.objects.remove(root, do_unlink=True)
    objs = [o for o in objs if o.type == "MESH"]
    if not objs:
        return None
    return L.join(name, objs)


def bench(x, y, rot=0.0, g="Decor"):
    B(g, "bench_seat", (x, y, 0.45), (1.7, 0.5, 0.1), "stone_light", rot=(0, 0, rot))
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    for sx in (-0.65, 0.65):
        B(g, "bench_leg", (x + sx * c, y + sx * s, 0.2), (0.15, 0.45, 0.4), "stone_dark", rot=(0, 0, rot))


def build():
    L.mat("flower_pink", (0.85, 0.40, 0.55))

    # ---------------- Zemin ----------------
    g = L.box("Ground_Grass", (0, 0, -0.53), (34, 28, 1.0), "grass")
    # Yollar (ust z=0)
    P = "Paths"
    B(P, "path_main", (0, 0, -0.05), (2.2, 18.0, 0.1), "stone_light")
    B(P, "path_east", (3.1, -3.5, -0.05), (4.2, 1.2, 0.1), "stone_light")
    B(P, "path_west", (-5.5, 3.0, -0.05), (5.0, 1.2, 0.1), "stone_light")
    B(P, "path_gate", (0, -13.0, -0.05), (2.6, 2.0, 0.1), "stone_light")
    C(P, "plaza", (0, 3.0, -0.04), 3.7, 0.1, "stone_light", seg=20)
    # Revak zeminleri
    B(P, "floor_N", (0, 10.375, -0.05), (30.0, 3.25, 0.1), "stone_dark")
    B(P, "floor_S", (0, -10.375, -0.05), (30.0, 3.25, 0.1), "stone_dark")
    B(P, "floor_E", (13.425, 0, -0.05), (3.15, 17.5, 0.1), "stone_dark")
    B(P, "floor_W", (-13.425, 0, -0.05), (3.15, 17.5, 0.1), "stone_dark")
    # Oyun alani (ust tam z=0)
    L.box("PlayArea_Dirt", (8.0, -3.5, -0.05), (6.0, 6.0, 0.1), "dirt")

    # ---------------- Dis duvarlar ----------------
    W = "Walls"
    B(W, "wall_N", (0, 12.3, 3.75), (31.2, 0.6, 8.5), "plaster")
    B(W, "wall_S_L", (-8.4, -12.3, 3.75), (14.4, 0.6, 8.5), "plaster")
    B(W, "wall_S_R", (8.4, -12.3, 3.75), (14.4, 0.6, 8.5), "plaster")
    B(W, "wall_S_top", (0, -12.3, 5.2), (2.4, 0.6, 5.6), "plaster")  # lento (2.4 m ustu)
    B(W, "wall_E", (15.3, 0, 3.75), (0.6, 25.2, 8.5), "plaster")
    B(W, "wall_W", (-15.3, 0, 3.75), (0.6, 25.2, 8.5), "plaster")
    # korniş
    B(W, "cornice_N", (0, 12.2, 8.0), (32.0, 0.9, 0.4), "stone_dark")
    B(W, "cornice_S", (0, -12.2, 8.0), (32.0, 0.9, 0.4), "stone_dark")
    B(W, "cornice_E", (15.2, 0, 8.0), (0.9, 25.0, 0.4), "stone_dark")
    B(W, "cornice_W", (-15.2, 0, 8.0), (0.9, 25.0, 0.4), "stone_dark")
    # Revak ici lambri (turkuaz) - kapi acikliklari birakilarak
    B(W, "dado_N", (0, 11.97, 0.6), (30.0, 0.06, 1.2), "tile_turquoise")
    B(W, "dado_S_L", (-8.1, -11.97, 0.6), (13.8, 0.06, 1.2), "tile_turquoise")
    B(W, "dado_S_R", (8.1, -11.97, 0.6), (13.8, 0.06, 1.2), "tile_turquoise")
    B(W, "dado_E", (14.97, 0, 0.6), (0.06, 24.0, 1.2), "tile_turquoise")
    B(W, "dado_W", (-14.97, 0, 0.6), (0.06, 24.0, 1.2), "tile_turquoise")
    # ust friz
    B(W, "band_N", (0, 11.97, 5.35), (30.0, 0.06, 0.5), "tile_cobalt")
    B(W, "band_S", (0, -11.97, 5.35), (30.0, 0.06, 0.5), "tile_cobalt")
    B(W, "band_E", (14.97, 0, 5.35), (0.06, 24.0, 0.5), "tile_cobalt")
    B(W, "band_W", (-14.97, 0, 5.35), (0.06, 24.0, 0.5), "tile_cobalt")
    # ust pencereler
    for x in (-12, -6, 0, 6, 12):
        B(W, "win_N", (x, 11.95, 6.5), (0.9, 0.1, 1.5), "wood_dark")
        B(W, "win_S", (x, -11.95, 6.5), (0.9, 0.1, 1.5), "wood_dark")
    for y in (-6, 0, 6):
        B(W, "win_E", (14.95, y, 6.5), (0.1, 0.9, 1.5), "wood_dark")
        B(W, "win_W", (-14.95, y, 6.5), (0.1, 0.9, 1.5), "wood_dark")
    # Giris kapisi cercevesi (sivri kemer)
    A(W, "gate_arch", (0, -11.85, 0), 2.4, 3.6, 0.6, 0.35, "stone_light")

    # ---------------- Revaklar ----------------
    R = "Arcades"
    AW, AH, AD, AT = 2.3, 3.4, 0.5, 0.35
    for i in range(-4, 5):
        x = i * 3.0
        A(R, "arc_N", (x, 9.0, 0), AW, AH, AD, AT, "stone_light")
        if i != 0:
            A(R, "arc_S", (x, -9.0, 0), AW, AH, AD, AT, "stone_light")
    for j in (-7.5, -4.5, -1.5, 1.5, 4.5, 7.5):
        A(R, "arc_E", (12.0, j, 0), AW, AH, AD, AT, "stone_light", rot=(0, 0, 90))
        A(R, "arc_W", (-12.0, j, 0), AW, AH, AD, AT, "stone_light", rot=(0, 0, 90))
    # Kemer ustu kirisleri ve cati
    B(R, "beam_N", (0, 9.0, 4.125), (30.0, 0.6, 0.75), "stone_light")
    B(R, "beam_S", (0, -9.0, 4.125), (30.0, 0.6, 0.75), "stone_light")
    B(R, "beam_E", (12.0, 0, 4.125), (0.6, 18.0, 0.75), "stone_light")
    B(R, "beam_W", (-12.0, 0, 4.125), (0.6, 18.0, 0.75), "stone_light")
    B(R, "roof_N", (0, 10.35, 4.65), (30.0, 3.3, 0.3), "roof_tile")
    B(R, "roof_S", (0, -10.35, 4.65), (30.0, 3.3, 0.3), "roof_tile")
    B(R, "roof_E", (13.35, 0, 4.65), (3.3, 17.4, 0.3), "roof_tile")
    B(R, "roof_W", (-13.35, 0, 4.65), (3.3, 17.4, 0.3), "roof_tile")

    # ---------------- Fiskiyeli havuz (0, 3) ----------------
    F = "Fountain"
    fx, fy = 0.0, 3.0
    C(F, "pool_floor", (fx, fy, 0.15), 2.5, 0.3, "stone_dark", seg=14)
    n = 14
    for i in range(n):
        a = 2 * math.pi * i / n
        B(F, "pool_rim", (fx + 2.35 * math.cos(a), fy + 2.35 * math.sin(a), 0.3), (1.15, 0.4, 0.6), "stone_light",
          rot=(0, 0, math.degrees(a) + 90))
    C(F, "pedestal", (fx, fy, 0.75), 0.35, 1.1, "stone_light", seg=8)
    C(F, "bowl", (fx, fy, 1.45), 0.3, 0.4, "stone_light", seg=10, rtop=1.0)
    C(F, "finial", (fx, fy, 1.95), 0.12, 0.6, "stone_light", seg=6)
    water = C("Water", "NC_Water", (fx, fy, 0.37), 2.15, 0.06, "water", seg=14)
    jet = C("Water", "NC_FountainJet", (fx, fy, 2.4), 0.09, 0.9, "water", seg=6, rtop=0.02)

    # ---------------- Koşk / kameriye (-8.5, 5.8) ----------------
    K = "Kiosk"
    kx, ky = -8.5, 5.8
    B(K, "kiosk_floor", (kx, ky, 0.15), (4.4, 4.4, 0.3), "stone_light")
    B(K, "kiosk_step", (kx, ky - 2.4, 0.075), (1.8, 0.5, 0.15), "stone_light")
    for sx in (-1, 1):
        for sy in (-1, 1):
            B(K, "kiosk_post", (kx + sx * 1.9, ky + sy * 1.9, 1.65), (0.25, 0.25, 2.7), "wood_dark")
    B(K, "kiosk_beam_x1", (kx, ky - 1.9, 3.1), (4.2, 0.25, 0.25), "wood_dark")
    B(K, "kiosk_beam_x2", (kx, ky + 1.9, 3.1), (4.2, 0.25, 0.25), "wood_dark")
    B(K, "kiosk_beam_y1", (kx - 1.9, ky, 3.1), (0.25, 4.2, 0.25), "wood_dark")
    B(K, "kiosk_beam_y2", (kx + 1.9, ky, 3.1), (0.25, 4.2, 0.25), "wood_dark")
    C(K, "kiosk_roof", (kx, ky, 4.1), 3.75, 1.7, "roof_tile", seg=4, rtop=0.0, rot=(0, 0, 45))
    C(K, "kiosk_finial", (kx, ky, 5.1), 0.08, 0.5, "gold", seg=6)
    B(K, "kiosk_bench_back", (kx, ky + 1.55, 0.7), (3.0, 0.4, 0.1), "wood_dark")
    B(K, "kiosk_bench_back_leg1", (kx - 1.3, ky + 1.55, 0.5), (0.1, 0.35, 0.4), "wood_dark")
    B(K, "kiosk_bench_back_leg2", (kx + 1.3, ky + 1.55, 0.5), (0.1, 0.35, 0.4), "wood_dark")

    # ---------------- Tasbankler ----------------
    D = "Decor"
    bench(11.3, -3.5, 90)
    bench(-3.4, 7.0, 0)
    bench(3.4, 7.0, 0)
    bench(-10.8, -1.0, 90)
    bench(-3.5, -8.0, 0)
    bench(11.3, 4.5, 90)

    # ---------------- Cicek tarhalari (NC) ----------------
    def bed(name, cx, cy, sx, sy, colors, cols, rows):
        B(D, "bedwall", (cx, cy, 0.125), (sx, sy, 0.25), "stone_dark")
        B(D, "beddirt", (cx, cy, 0.27), (sx - 0.2, sy - 0.2, 0.04), "dirt")
        k = 0
        for i in range(cols):
            for j in range(rows):
                px = cx - (sx - 0.7) / 2 + (sx - 0.7) * (i / max(cols - 1, 1))
                py = cy - (sy - 0.7) / 2 + (sy - 0.7) * (j / max(rows - 1, 1))
                o = L.cyl("fl", (px, py, 0.42), 0.09, 0.2, colors[k % len(colors)], segments=5, radius_top=0.04)
                G["Flowers"].append(o)
                s = L.cyl("stem", (px, py, 0.33), 0.02, 0.15, "leaf", segments=4)
                G["Flowers"].append(s)
                k += 1

    bed("A", 7.0, 6.0, 5.0, 1.6, ["cloth_red", "flower_pink"], 7, 2)
    bed("B", -4.5, -5.6, 3.6, 1.4, ["gold", "cloth_red", "flower_pink"], 5, 2)
    bed("C", -10.4, -4.8, 1.4, 3.6, ["cloth_blue", "cloth_cream", "gold"], 2, 5)
    bed("D", 4.5, 8.0, 3.0, 1.2, ["flower_pink", "gold"], 4, 2)

    # ---------------- Agaclar ----------------
    T = "Trunks"
    for (x, y) in [(-3.0, -0.2), (5.8, 3.4), (-10.5, -8.0), (-6.5, -8.0)]:
        C(T, "trunk", (x, y, 1.1), 0.18, 2.2, "wood_dark", seg=6)
        S("Foliage", "canopy", (x, y, 3.0), 1.7, "leaf", scale=(1, 1, 0.85))
        S("Foliage", "canopy2", (x + 0.7, y + 0.3, 3.5), 1.1, "leaf")
        for (dx, dy, dz) in [(0.9, -1.2, 2.6), (-1.1, 0.8, 2.8), (0.2, 1.4, 3.0)]:
            fr = L.box("fruit", (x + dx, y + dy, dz), (0.2, 0.2, 0.2), "cloth_red")
            G["Foliage"].append(fr)
    for (x, y) in [(-3.0, -8.0), (3.0, -8.0), (-11.0, 1.5), (-11.0, 8.0), (10.8, 2.2), (10.8, 8.0), (11.0, -8.0)]:
        C(T, "trunk", (x, y, 0.3), 0.15, 0.6, "wood_dark", seg=6)
        C("Foliage", "cypress", (x, y, 3.35), 0.75, 5.5, "leaf", seg=8, rtop=0.05)

    # ---------------- Lala'nin golgeli noktasi ----------------
    rug = L.box("NC_Rug", (8.0, -10.4, 0.01), (2.6, 1.8, 0.02), "cloth_red")
    L.box("NC_RugBorder", (8.0, -10.4, 0.005), (2.9, 2.1, 0.01), "gold")

    # ---------------- Oyun cizgileri (NC) ----------------
    cc = (8.0, -2.0)
    ring("NC_PlayCircle", cc[0], cc[1], 0.95, 1.05, 0.0, 0.02, "cloth_cream")
    L.box("NC_ThrowLine", (8.0, -5.0, 0.01), (3.0, 0.1, 0.02), "cloth_cream")

    # ---------------- Abinin kapisi (kuzey) ----------------
    A("BrotherFrame", "brother_arch", (0, 11.75, 0), 1.6, 3.0, 0.4, 0.3, "stone_light")
    L.box("Door_BrotherElder", (0, 11.94, 1.15), (1.5, 0.1, 2.3), "wood_dark")

    # ---------------- Asik kemigi ----------------
    kb = []
    kb.append(L.box("kb_waist", (0, 0, 0), (0.05, 0.035, 0.03), "cloth_cream"))
    kb.append(L.box("kb_end1", (-0.035, 0, 0), (0.03, 0.05, 0.045), "cloth_cream"))
    kb.append(L.box("kb_end2", (0.035, 0, 0), (0.03, 0.05, 0.045), "cloth_cream"))
    kb.append(L.box("kb_ridge", (0, 0, 0.02), (0.06, 0.02, 0.012), "cloth_cream"))
    k = L.join("Knucklebone", kb)
    k.location = (5.6, -5.8, 0.0225)
    bpy.context.view_layer.update()
    # Origin merkezde: join sonrasi nesne origin'i ilk kutunun (0,0,0) orijini -> zaten merkez.

    # ---------------- Gruplari birlestir ----------------
    bake_join("Paths", "Paths")
    bake_join("Walls", "Walls")
    bake_join("Arcades", "Arcades")
    bake_join("Fountain", "Fountain")
    bake_join("Kiosk", "Kiosk")
    bake_join("Decor", "Decor")
    bake_join("Trunks", "Trunks")
    bake_join("NC_Foliage", "Foliage")
    bake_join("NC_Flowers", "Flowers")
    bake_join("NC_FountainWater", "Water")
    # Kardes kapisi cercevesi Walls'a eklenmedi; ayri grup:
    bake_join("BrotherDoorFrame", "BrotherFrame")

    # ---------------- Isaretciler ----------------
    sp = (0.0, -10.6, 0.0)
    tp = (8.0, -5.6, 0.0)
    L.marker("MK_PlayerSpawn", sp, face(sp, (0, 0)))
    L.marker("MK_ThrowPoint", tp, face(tp, (cc[0], cc[1])))
    L.marker("MK_CircleCenter", (cc[0], cc[1], 0.0))
    for nm, p in [("MK_NPC_Sibling", (9.8, -3.3)), ("MK_NPC_Child_01", (6.1, -1.8)),
                  ("MK_NPC_Child_02", (8.6, -0.7)), ("MK_NPC_Child_03", (6.3, -3.9))]:
        L.marker(nm, (p[0], p[1], 0.0), face(p, cc))
    L.marker("MK_NPC_Lala", (8.0, -10.4, 0.0), face((8.0, -10.4), (8.0, -2.0)))
    L.marker("MK_NPC_BrotherElder_Enter", (0.0, 10.6, 0.0), face((0, 10.6), (0, 0)))
    L.marker("MK_Exit", (0.0, -12.0, 0.0), face((0, -12.0), (0, 0)))


if __name__ == "__main__":
    L.reset()
    build()
    L.finish("PalaceGarden", extra_views=[
        ("throw_eye", (8.0, -5.6, 1.6), (8.0, -2.0, 0.6)),
        ("spawn_eye", (0.0, -10.6, 1.6), (0.0, 6.0, 1.8)),
        ("lala_view", (8.0, -4.0, 1.6), (8.0, -10.5, 1.4)),
        ("corner_hi", (13.5, -10.5, 3.2), (-5.0, 4.0, 1.5)),
        ("kiosk_eye", (-2.0, 0.0, 1.6), (-8.5, 5.8, 1.6)),
    ])
