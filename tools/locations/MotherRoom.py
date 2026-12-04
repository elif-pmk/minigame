"""MotherRoom - Annenin odasi (Chapter I). Loş, sicak, huzunlu; 7x6 m ic mekan, tavan 3.5 m.

Yerlesim (Blender): oda ici x[-3.5,3.5], y[0,6], z[0,3.5]. Kapi on duvarda (y=0, x=0, 1.4 m).
Dip duvarda (y=6) sivri Osmanli kemerli nis (y 6..7.5) ve icinde sedir. Cay kosesi sag-arka (x>+1.7).
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
import bpy
import bmesh
import loclib as L

W = 3.5          # oda yari genisligi (ic)
T = 0.3          # duvar kalinligi
H = 3.5          # tavan yuksekligi
ARCH_H = 1.4     # nis yari aciklik
ARCH_R = 2.0     # sivri kemer yay yaricapi
ARCH_SPRING = 1.3


def face_dir(dx, dy):
    """Isaretci rot_z: +Y ileri kabul, (dx,dy) yonune bakar."""
    return -math.degrees(math.atan2(dx, dy))


def xz_solid(name, pts, y0, th, material):
    """XZ duzleminde cokgen, +Y boyunca th kalinliginda extrude."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y0, z)) for x, z in pts]
    f = bm.faces.new(vs)
    res = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]:
        v.co.y += th
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    obj = L._new_obj(name, bm)
    return L._finish_obj(obj, material)


def ogive_left(offset=0.0, n=8):
    cx = ARCH_R - ARCH_H
    tmax = math.acos((ARCH_R - ARCH_H) / ARCH_R)
    r = ARCH_R + offset
    return [(cx - r * math.cos(tmax * i / n), ARCH_SPRING + r * math.sin(tmax * i / n)) for i in range(n + 1)]


def full(left):
    return left + [(-x, z) for x, z in reversed(left[:-1])]


def full_nodup(left):
    # sol + sag, tepe noktalari ayri (dis egri icin)
    return left + [(-x, z) for x, z in reversed(left)]


def build():
    walls, trim, floor_parts, win_parts, glow, stripes = [], [], [], [], [], []
    wall_m = "wall_warm"
    L.mat("wall_warm", (0.74, 0.62, 0.47))
    L.mat("floor_wood", (0.36, 0.25, 0.15))
    L.mat("glow", (0.95, 0.82, 0.55), emission=2.2)
    L.mat("ember", (0.95, 0.35, 0.10), emission=3.0)
    L.mat("flame", (1.0, 0.80, 0.40), emission=4.0)
    L.mat("sage", (0.52, 0.60, 0.48))
    L.mat("mirror_glass", (0.55, 0.65, 0.70), roughness=0.1)
    L.mat("light_floor", (0.90, 0.75, 0.45), emission=0.35)
    L.mat("ceiling", (0.62, 0.52, 0.40))

    # ---- zemin / tavan
    fl = L.box("Floor", (0, 3.7, -0.1), (7.6, 8.0, 0.2), "floor_wood")
    for i in range(-6, 7):
        floor_parts.append(L.box("p", (i * 0.55, 3.0, 0.002), (0.025, 6.0, 0.004), "wood_dark"))
    L.join("Floor", [fl] + floor_parts)
    L.box("Ceiling", (0, 3.7, H + 0.1), (7.6, 8.0, 0.2), "ceiling")
    for y in (1.2, 2.6, 4.0, 5.4):
        trim.append(L.box("beam", (0, y, H - 0.1), (7.0, 0.2, 0.2), "wood_dark"))

    # ---- on duvar (kapi 1.4 m x 2.3 m)
    d = 0.7
    walls.append(L.box("w", (-(W + T + d) / 2 + 0.0 - 0.0, -T / 2, H / 2), (W + T - d, T, H), wall_m))
    walls.append(L.box("w", ((W + T + d) / 2, -T / 2, H / 2), (W + T - d, T, H), wall_m))
    walls.append(L.box("w", (0, -T / 2, (2.3 + H) / 2), (2 * d, T, H - 2.3), wall_m))
    for sx in (-1, 1):
        trim.append(L.box("jamb", (sx * (d + 0.05), -T / 2, 1.15), (0.12, T + 0.1, 2.3), "wood_dark"))
    trim.append(L.box("lintel", (0, -T / 2, 2.36), (2 * d + 0.34, T + 0.1, 0.14), "wood_dark"))
    trim.append(L.box("sill", (0, -T / 2, 0.02), (2 * d, T, 0.04), "stone_dark"))

    # ---- yan duvarlar (pencereli)
    def side_wall(s, windows):
        xc = s * (W + T / 2)
        walls.append(L.box("w", (xc, 3.0, 0.65), (T, 6.6, 1.3), wall_m))
        walls.append(L.box("w", (xc, 3.0, (2.6 + H) / 2), (T, 6.6, H - 2.6), wall_m))
        edges = [-0.3] + [e for yc in windows for e in (yc - 0.45, yc + 0.45)] + [6.3]
        for i in range(0, len(edges), 2):
            a, b = edges[i], edges[i + 1]
            walls.append(L.box("w", (xc, (a + b) / 2, 1.95), (T, b - a, 1.3), wall_m))
        for yc in windows:
            xi = s * W
            xp = xi - s * 0.04
            glow.append(L.box("g", (s * (W + T / 2), yc, 1.95), (0.04, 0.9, 1.3), "glow"))
            for dy in (-0.47, 0.47):
                win_parts.append(L.box("f", (xp, yc + dy, 1.95), (0.1, 0.08, 1.38), "wood_dark"))
            for z in (1.28, 2.62):
                win_parts.append(L.box("f", (xp, yc, z), (0.1, 0.94, 0.08), "wood_dark"))
            for k in range(-3, 4):
                win_parts.append(L.box("b", (xi - s * 0.02, yc + k * 0.14, 1.95), (0.04, 0.035, 1.3), "wood_dark"))
            for z in (1.63, 1.95, 2.27):
                win_parts.append(L.box("b", (xi - s * 0.02, yc, z), (0.04, 0.9, 0.035), "wood_dark"))
            # yari kapali kepenk
            win_parts.append(L.box("s", (xi - s * 0.07, yc - 0.225, 1.95), (0.04, 0.45, 1.3), "wood_light"))
    side_wall(-1, [1.7, 4.2])
    side_wall(1, [3.0])

    # ---- dip duvar: sivri kemerli nis
    lft = ogive_left()
    wl = [(-(W + T), 0), (-ARCH_H, 0)] + lft + [(0, H), (-(W + T), H)]
    wr = [(-x, z) for x, z in wl]
    walls.append(xz_solid("w", wl, 6.0, T, wall_m))
    walls.append(xz_solid("w", wr, 6.0, T, wall_m))
    inner = full(lft)
    outer = full_nodup(ogive_left(0.2))
    wf = 0.2
    band = [(-ARCH_H, 0)] + inner + [(ARCH_H, 0), (ARCH_H + wf, 0)] + list(reversed(outer)) + [(-ARCH_H - wf, 0)]
    trim.append(xz_solid("arch_frame", band, 5.92, 0.1, "tile_cobalt"))
    # kemer ustu ince altin serit
    outer2 = full_nodup(ogive_left(0.25))
    band2 = [(-ARCH_H - wf, 0)] + [] + [(ARCH_H + wf, 0), (ARCH_H + wf + 0.05, 0)] + \
        list(reversed(full_nodup(ogive_left(0.25)))) + [(-ARCH_H - wf - 0.05, 0)]
    # (altin serit: sade tutuldu, ayri nesne uretilmedi)
    liner_out = full_nodup(ogive_left(0.1))
    liner = [(-ARCH_H, 0)] + inner + [(ARCH_H, 0), (ARCH_H + 0.1, 0)] + list(reversed(liner_out)) + [(-ARCH_H - 0.1, 0)]
    trim.append(xz_solid("niche_liner", liner, 6.3, 1.2, wall_m))
    trim.append(xz_solid("niche_back", [(-ARCH_H, 0)] + inner + [(ARCH_H, 0)], 7.5, 0.2, "tile_turquoise"))
    # nis ic tabani (zemin kalinligi) ve tavan sedir ustu: floor zaten y<=7.7 kapsar
    # tile kusak (lambri)
    for (cx, ln, y, ax) in [(-(W + 0.0), 6.0, 3.0, "x"), (W, 6.0, 3.0, "x")]:
        trim.append(L.box("band", (cx - (0.01 if cx > 0 else -0.01) * 0 + (-0.01 if cx > 0 else 0.01), y, 1.0), (0.03, ln, 0.16), "tile_turquoise"))
    for sx in (-1, 1):
        trim.append(L.box("band", (sx * 2.65, 5.98, 1.0), (1.8, 0.03, 0.16), "tile_turquoise"))
        trim.append(L.box("band", (sx * 2.1, 0.02, 1.0), (2.8, 0.03, 0.16), "tile_turquoise"))
    # kemer onunde ince ust siva sit yok; kornis
    for y, ln in ((0.02, 7.0), (5.98, 7.0)):
        trim.append(L.box("cornice", (0, y, H - 0.04), (7.0, 0.06, 0.08), "wood_dark"))
    for sx in (-1, 1):
        trim.append(L.box("cornice", (sx * (W - 0.02), 3.0, H - 0.04), (0.06, 6.0, 0.08), "wood_dark"))

    L.join("Walls", walls)
    L.join("Trim", trim)
    L.join("Windows", win_parts)
    L.join("NC_WindowGlow", glow)

    # ---- isik seritleri (zeminde sahte)
    for yc in (1.7, 4.2):
        for k in range(4):
            stripes.append(L.box("l", (-2.6, yc - 0.32 + k * 0.21, 0.045), (1.8, 0.04, 0.004), "light_floor", rot=(0, 0, 8)))
    L.join("NC_LightStripes", stripes)

    # ---- sedir (nis icinde)
    sd = []
    sd.append(L.box("s", (0, 6.775, 0.2), (2.7, 1.45, 0.4), "wood_dark"))
    sd.append(L.box("s", (0, 6.78, 0.46), (2.6, 1.35, 0.12), "cloth_cream"))
    sd.append(L.box("s", (-0.95, 7.05, 0.6), (0.65, 0.4, 0.16), "cloth_red"))
    sd.append(L.box("s", (-0.55, 7.2, 0.58), (0.5, 0.25, 0.12), "tile_turquoise"))
    sd.append(L.box("s", (1.0, 6.6, 0.55), (1.0, 1.0, 0.05), "cloth_blue"))
    sd.append(L.box("s", (1.0, 6.08, 0.4), (1.0, 0.04, 0.2), "cloth_blue"))
    L.join("Sedir", sd)

    # ---- hali, minderler (NC)
    rug = [L.box("r", (0, 3.0, 0.015), (3.4, 2.6, 0.03), "cloth_red"),
           L.box("r", (0, 3.0, 0.032), (3.0, 2.2, 0.01), "cloth_blue"),
           L.box("r", (0, 3.0, 0.04), (2.5, 1.7, 0.01), "cloth_red"),
           L.box("r", (0, 3.0, 0.048), (0.9, 0.9, 0.01), "gold", rot=(0, 0, 45))]
    L.join("NC_Rug", rug)
    cu = [L.box("c", (-2.6, 3.0, 0.1), (0.65, 0.65, 0.2), "cloth_green", rot=(0, 0, 12)),
          L.box("c", (-2.55, 3.8, 0.1), (0.6, 0.6, 0.18), "cloth_red", rot=(0, 0, -8)),
          L.box("c", (-2.7, 2.3, 0.09), (0.55, 0.55, 0.16), "tile_cobalt", rot=(0, 0, 25))]
    L.join("NC_Cushions", cu)

    # ---- sandik
    ch = [L.box("c", (-3.2, 0.8, 0.2), (0.55, 1.0, 0.4), "wood_dark"),
          L.box("c", (-3.2, 0.8, 0.46), (0.55, 1.0, 0.12), "wood_light"),
          L.box("c", (-2.92, 0.8, 0.3), (0.03, 0.12, 0.2), "gold"),
          L.box("c", (-3.2, 0.45, 0.33), (0.58, 0.06, 0.4), "iron"),
          L.box("c", (-3.2, 1.15, 0.33), (0.58, 0.06, 0.4), "iron")]
    L.join("Chest", ch)

    # ---- ayna (on duvar ic yuzu)
    mr = [L.box("m", (-2.2, 0.06, 1.55), (0.7, 0.05, 1.0), "wood_dark"),
          L.box("m", (-2.2, 0.095, 1.55), (0.56, 0.02, 0.86), "mirror_glass"),
          L.box("m", (-2.2, 0.09, 2.08), (0.3, 0.05, 0.08), "gold")]
    L.join("NC_Mirror", mr)

    # ---- nakis kasnagi + tabure
    L.join("Stool", [L.cyl("st", (-2.9, 4.7, 0.2), 0.2, 0.4, "wood_light", segments=8)])
    hp = [L.cyl("h", (-2.9, 4.7, 0.52), 0.16, 0.02, "wood_light", segments=12, rot=(70, 0, 0)),
          L.cyl("h", (-2.9, 4.69, 0.525), 0.14, 0.022, "cloth_cream", segments=12, rot=(70, 0, 0)),
          L.box("h", (-2.9, 4.68, 0.53), (0.08, 0.01, 0.05), "cloth_red", rot=(70, 0, 0))]
    L.join("NC_EmbroideryHoop", hp)

    # ---- sehpa, tepsi, fincan
    tb = [L.box("t", (2.1, 5.1, 0.40), (0.9, 0.6, 0.05), "wood_light")]
    for sx in (-1, 1):
        for sy in (-1, 1):
            tb.append(L.box("tl", (2.1 + sx * 0.38, 5.1 + sy * 0.23, 0.19), (0.06, 0.06, 0.38), "wood_dark"))
    L.join("LowTable", tb)
    L.join("Tray", [L.cyl("tr", (2.1, 5.1, 0.4375), 0.22, 0.025, "gold", segments=14, radius_top=0.24)])
    cup = [L.cyl("c", (2.15, 5.1, 0.485), 0.033, 0.07, "animal_white", segments=10, radius_top=0.048),
           L.box("c", (2.2, 5.1, 0.49), (0.03, 0.01, 0.035), "animal_white"),
           L.cyl("c", (2.15, 5.1, 0.52), 0.04, 0.005, "tile_cobalt", segments=10)]
    L.join("Cup", cup)

    # ---- mangal (Brazier) ve ibrik (Kettle)
    bx, by = 3.0, 5.35
    br = [L.cyl("b", (bx, by, 0.5), 0.22, 0.2, "iron", segments=10, radius_top=0.34),
          L.cyl("b", (bx, by, 0.6), 0.30, 0.02, "ember", segments=10),
          L.cyl("b", (bx, by, 0.04), 0.26, 0.04, "iron", segments=10)]
    for k in range(3):
        a = math.radians(120 * k + 30)
        br.append(L.cyl("bl", (bx + 0.2 * math.cos(a), by + 0.2 * math.sin(a), 0.22), 0.03, 0.44, "iron", segments=6))
    L.join("Brazier", br)
    kz = 0.62 + 0.15
    kt = [L.sphere("k", (bx, by, kz), 0.17, "stone_dark", scale=(1, 1, 0.85), segments=10, rings=6),
          L.cyl("k", (bx, by, kz + 0.14), 0.07, 0.04, "stone_dark", segments=8),
          L.sphere("k", (bx, by, kz + 0.18), 0.025, "gold", segments=6, rings=4),
          L.cyl("k", (bx - 0.22, by, kz + 0.05), 0.022, 0.24, "stone_dark", segments=6, rot=(0, -50, 0), radius_top=0.012),
          L.box("k", (bx, by, kz + 0.21), (0.3, 0.025, 0.025), "iron"),
          L.box("k", (bx - 0.15, by, kz + 0.15), (0.025, 0.025, 0.14), "iron", rot=(0, 15, 0)),
          L.box("k", (bx + 0.15, by, kz + 0.15), (0.025, 0.025, 0.14), "iron", rot=(0, -15, 0))]
    L.join("Kettle", kt)

    # ---- raf ve kavanozlar
    L.join("Shelf", [L.box("sh", (2.8, 5.82, 1.5), (1.4, 0.3, 0.05), "wood_dark"),
                     L.box("sh", (2.15, 5.85, 1.42), (0.05, 0.22, 0.12), "wood_dark"),
                     L.box("sh", (3.45, 5.85, 1.42), (0.05, 0.22, 0.12), "wood_dark")])
    jars = [("Jar_Mint", 2.4, "leaf", "tile_turquoise"), ("Jar_Linden", 2.68, "straw", "wood_light"),
            ("Jar_Sage", 2.96, "sage", "cloth_cream"), ("Jar_Thyme", 3.24, "dirt", "cloth_red")]
    for nm, jx, bodyc, lidc in jars:
        parts = [L.cyl("j", (jx, 5.82, 1.525 + 0.11), 0.085, 0.22, "dirt" if False else bodyc, segments=10),
                 L.cyl("j", (jx, 5.82, 1.525 + 0.24), 0.07, 0.04, lidc, segments=10)]
        L.join(nm, parts)

    # ---- perde (NC), avize, samdan
    cur = []
    for sx in (-1, 1):
        for k in range(3):
            cur.append(L.box("cu", (sx * (1.95 + (k - 1) * 0.14), 5.88 + (0.03 if k % 2 else 0), 1.55), (0.14, 0.05, 2.2), "cloth_red" if k != 1 else "cloth_blue" if False else "cloth_red"))
        cur.append(L.box("cu", (sx * 1.95, 5.86, 2.72), (0.5, 0.06, 0.08), "wood_dark"))
        cur.append(L.box("cu", (sx * 1.65, 5.86, 1.0), (0.06, 0.1, 0.1), "gold"))
    L.join("NC_Curtain", cur)
    L.join("NC_Candelabra", [L.cyl("cd", (-2.4, 5.4, 0.04), 0.14, 0.08, "iron", segments=8),
                             L.cyl("cd", (-2.4, 5.4, 0.55), 0.025, 1.0, "iron", segments=6),
                             L.cyl("cd", (-2.4, 5.4, 1.05), 0.09, 0.03, "gold", segments=8),
                             L.cyl("cd", (-2.4, 5.4, 1.14), 0.02, 0.15, "cloth_cream", segments=6),
                             L.sphere("fl", (-2.4, 5.4, 1.25), 0.025, "flame", scale=(1, 1, 1.6), segments=6, rings=4)])
    L.join("NC_Lamp", [L.cyl("lp", (0, 3.6, 3.2), 0.008, 0.6, "iron", segments=4),
                       L.cyl("lp", (0, 3.6, 2.85), 0.1, 0.05, "gold", segments=8, radius_top=0.15),
                       L.sphere("lp", (0, 3.6, 2.76), 0.1, "flame", segments=8, rings=5, scale=(1, 1, 1.2)),
                       L.cyl("lp", (0, 3.6, 2.68), 0.07, 0.04, "gold", segments=8, radius_top=0.03)])

    # ---- kapi (menteseden donen, aralik)
    door = L.box("Door", (0, 0, 0), (1.4, 0.06, 2.2), "wood_light")
    for v in door.data.vertices:
        v.co.x += 0.7
        v.co.z += 1.1
    door.location = (-0.7, -0.18, 0)
    door.rotation_euler = (0, 0, math.radians(-85))

    # ---- isaretciler
    L.marker("MK_PlayerSpawn", (0, 0.9, 0), 0)
    L.marker("MK_NPC_Mother", (0, 6.8, 0.52), 180)
    L.marker("MK_TeaStation", (2.3, 3.95, 0), face_dir(0.5, 1.4))
    L.marker("MK_ServePoint", (0, 5.45, 0), 0)
    L.marker("MK_Exit", (0, -0.2, 0), 180)
    for nm, p in [("MK_Light_Lamp", (0, 3.6, 2.5)), ("MK_Light_Brazier", (3.0, 5.35, 1.0)),
                  ("MK_Light_Candle", (-2.4, 5.4, 1.3)), ("MK_Light_WindowL1", (-3.2, 1.7, 2.0)),
                  ("MK_Light_WindowL2", (-3.2, 4.2, 2.0)), ("MK_Light_WindowR1", (3.2, 3.0, 2.0))]:
        L.marker(nm, p, 0)


if __name__ == "__main__":
    L.reset()
    build()
    views = [
        ("spawn", (0, 0.5, 1.6), (0, 7, 1.0)),
        ("sedir", (0.0, 5.0, 1.6), (0, 6.9, 0.8)),
        ("tea", (0.6, 3.0, 1.6), (2.8, 5.4, 0.8)),
        ("windows", (2.6, 1.0, 1.6), (-3.5, 3.3, 1.6)),
        ("toDoor", (0, 5.6, 1.6), (0, 0, 1.4)),
        ("corner", (3.3, 0.3, 2.7), (-1.0, 5.0, 0.8)),
    ]
    # onizleme icin isik (FBX'e gitmez; export sadece MESH/EMPTY)
    sc = bpy.context.scene
    ld = bpy.data.lights.new("PreviewFill", "POINT"); ld.energy = 700
    ld.color = (1.0, 0.8, 0.55)
    lo = bpy.data.objects.new("PreviewFill", ld); sc.collection.objects.link(lo); lo.location = (0, 3.6, 2.7)
    L.finish("MotherRoom", extra_views=views)
    bpy.data.objects["Ceiling"].hide_render = True
    L.render_previews("MotherRoom_cut", [("cut2", (0, -4, 6.5), (0, 3.5, 0.5))])
    print("OBJS:", sorted(o.name for o in bpy.data.objects if o.type in ("MESH", "EMPTY")))
