"""LalaStudy - Lala'nin dershanesi / musiki ve siir odasi (Chapter II, aksam).

Oda ic olcu 8 x 7 m (x -4..4, y -3.5..3.5), tavan alti 3.8 m. Kapi guney duvarda (x=-2.5),
cumba/sedir kuzey duvarda. Blender: Z yukari, Y = Unity Z.
Marker yonu: rot_z=0 -> +Y'ye bakar (Lala'ya dogru), rot_z=180 -> -Y.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
import random
import loclib as L

W_IN, D_IN, H_IN = 8.0, 7.0, 3.8
DOOR_X, DOOR_W, DOOR_H = -2.5, 1.4, 2.4
T = 0.25  # duvar kalinligi


def flame_mat():
    return L.mat("flame", (1.0, 0.7, 0.3), emission=3.0)


def build():
    random.seed(11)
    flames = []
    # materyaller
    for n, c in [("paper", (0.93, 0.89, 0.76)), ("ink", (0.05, 0.05, 0.07)), ("rug_red", (0.50, 0.12, 0.12)),
                 ("brass", (0.72, 0.55, 0.20))]:
        L.mat(n, c)

    # ---------- KABUK ----------
    shell = []
    shell.append(L.box("Floor", (0, 0, -0.1), (8.6, 7.6, 0.2), "wood_light"))
    shell.append(L.box("Ceiling", (0, 0, 3.9), (8.6, 7.6, 0.2), "wood_dark"))
    # bati/dogu duvar
    shell.append(L.box("WallW", (-4.125, 0, 2.0), (T, 7.0, 4.0), "plaster"))
    shell.append(L.box("WallE", (4.125, 0, 2.0), (T, 7.0, 4.0), "plaster"))
    # guney duvar (kapi)
    hx = DOOR_W / 2
    xl, xr = DOOR_X - hx, DOOR_X + hx
    shell.append(L.box("WallS_L", ((-4.25 + xl) / 2, -3.625, 2.0), (xl + 4.25, T, 4.0), "plaster"))
    shell.append(L.box("WallS_R", ((xr + 4.25) / 2, -3.625, 2.0), (4.25 - xr, T, 4.0), "plaster"))
    # kapi ustu: sivri kemerin ustu dolgu (XZ profil, Y'de extrude)
    spring = DOOR_H - DOOR_W / 2
    rise = DOOR_H - spring
    pts = []
    n = 10
    for i in range(n + 1):
        x = -hx + DOOR_W * i / n
        z = spring + rise * (1 - abs(x) / hx) ** 0.6
        pts.append((DOOR_X + x, z))
    pts += [(DOOR_X + hx, 4.0), (DOOR_X - hx, 4.0)]
    # kemer altindaki dikdortgen kisim (z<spring) acik; spring ustu dolgu
    fill = L.prism("DoorFill", pts, -T / 2, T, "plaster")
    fill.rotation_euler = (math.radians(90), 0, 0)
    fill.location = (0, -3.625 + 0, 0)
    # prizmada (x, zprof, e) -> donunce (x, -e, zprof); e in [-T/2, T/2] -> y simetrik
    shell.append(fill)
    # kuzey duvar (cumba acikligi)
    shell.append(L.box("WallN_L", (-3.225, 3.625, 2.0), (2.05, T, 4.0), "plaster"))
    shell.append(L.box("WallN_R", (3.225, 3.625, 2.0), (2.05, T, 4.0), "plaster"))
    shell.append(L.box("WallN_Top", (0, 3.625, 3.45), (4.4, T, 1.1), "plaster"))
    # resim/siir latasi (duvar uzeri ahsap bant) ve supurgelik
    for nm, loc, sz in [("RailW", (-3.97, 0, 3.25), (0.06, 7.0, 0.14)), ("RailE", (3.97, 0, 3.25), (0.06, 7.0, 0.14)),
                        ("RailS", (0, -3.47, 3.25), (8.0, 0.06, 0.14)), ("RailN_L", (-3.1, 3.47, 3.25), (1.8, 0.06, 0.14)),
                        ("RailN_R", (3.1, 3.47, 3.25), (1.8, 0.06, 0.14)),
                        ("BaseW", (-3.97, 0, 0.07), (0.06, 7.0, 0.14)), ("BaseE", (3.97, 0, 0.07), (0.06, 7.0, 0.14)),
                        ("BaseS_L", (-3.6, -3.47, 0.07), (0.8, 0.06, 0.14)), ("BaseS_R", (1.2 + 0.6, -3.47, 0.07), (4.4, 0.06, 0.14))]:
        shell.append(L.box(nm, loc, sz, "wood_dark"))
    # kapi kemeri (ortak motif)
    arch = L.arch("DoorArch", (DOOR_X, -3.5, 0), DOOR_W, DOOR_H, 0.3, 0.12, "wood_dark", segments=10, pointed=True)
    # kemer parcalarini topla
    for ch in list(arch.children):
        ch.parent = None
        ch.location = ch.matrix_world.translation if False else ch.location
    # (arch'in parcalari parent'a gore konumlu; parent'i sabitleyip ayri join edelim)
    arch_parts = [c for c in L.bpy.data.objects if c.type == "MESH" and c.name.startswith("DoorArch")]
    # parent'i kaldirdigimiz icin konumlari dunya uzayina cevir
    for c in arch_parts:
        c.location = (c.location.x + DOOR_X, c.location.y - 3.5, c.location.z)
    shell += arch_parts
    L.bpy.data.objects.remove(arch, do_unlink=True)

    # ---------- TAVAN KIRISLERI ----------
    for i, y in enumerate([-2.8, -1.4, 0.0, 1.4, 2.8]):
        shell.append(L.box(f"Beam_{i}", (0, y, 3.69), (8.0, 0.2, 0.22), "wood_dark"))
    shell.append(L.box("Girder", (0, 0, 3.64), (0.28, 7.0, 0.32), "wood_dark"))
    # kirisler arasi susleme kusagi
    shell.append(L.box("CeilBand", (0, 0, 3.78), (7.9, 6.9, 0.04), "wood_light"))

    # ---------- CUMBA ----------
    bay = []
    bay.append(L.box("BayPlatform", (0, 4.025, 0.2), (4.4, 1.05, 0.4), "wood_light"))
    bay.append(L.box("BaySideW", (-2.275, 4.15, 1.5), (0.15, 0.8, 3.0), "plaster"))
    bay.append(L.box("BaySideE", (2.275, 4.15, 1.5), (0.15, 0.8, 3.0), "plaster"))
    bay.append(L.box("BayParapet", (0, 4.5, 0.45), (4.7, 0.1, 0.9), "wood_light"))
    for i, x in enumerate([-2.2, -0.73, 0.73, 2.2]):
        bay.append(L.box(f"BayPost_{i}", (x, 4.5, 1.95), (0.1, 0.1, 2.1), "wood_dark"))
    bay.append(L.box("BayLintel", (0, 4.5, 2.95), (4.7, 0.1, 0.12), "wood_dark"))
    bay.append(L.box("BayRoof", (0, 4.15, 3.07), (4.9, 1.1, 0.14), "wood_dark"))
    for i, x in enumerate([-1.465, 0.0, 1.465]):
        bay.append(L.box(f"BayRail_{i}", (x, 4.5, 1.2), (1.3, 0.03, 0.03), "wood_dark"))
    # sedir minderi ve yastiklar
    bay.append(L.box("SedirCushion", (0, 4.0, 0.45), (4.0, 0.8, 0.1), "cloth_blue"))
    for i, x in enumerate([-1.7, -0.2, 1.3]):
        bay.append(L.box(f"SedirPillow_{i}", (x, 4.3, 0.68), (0.5, 0.18, 0.36),
                         "cloth_red" if i != 1 else "cloth_cream", rot=(-12, 0, 0)))
    bay.append(L.box("SedirBolster", (1.85, 4.0, 0.62), (0.3, 0.7, 0.22), "cloth_green"))
    shell += bay
    L.join("Shell", shell)

    # ---------- HALILAR ----------
    rugs = []
    def rug(nm, cx, cy, w, d, col, inner, z0):
        rugs.append(L.box(nm + "_b", (cx, cy, z0), (w, d, 0.02), col))
        rugs.append(L.box(nm + "_i", (cx, cy, z0 + 0.008), (w - 0.3, d - 0.3, 0.02), inner))
    rug("RugMusic", -2.4, 0.2, 3.0, 3.8, "rug_red", "cloth_blue", 0.012)
    rugs.append(L.box("RugMusicDia", (-2.4, 0.2, 0.03), (1.4, 1.4, 0.02), "gold", rot=(0, 0, 45)))
    rug("RugDesk", 2.3, 0.0, 2.0, 2.6, "cloth_green", "cloth_cream", 0.012)
    rug("RugRunner", -2.5, -2.3, 1.2, 1.5, "tile_turquoise", "cloth_cream", 0.012)
    rug("RugBay", 0, 2.7, 3.4, 1.4, "rug_red", "cloth_cream", 0.012)
    L.join("NC_Rugs", rugs)

    # ---------- RAFLAR ----------
    def shelf(tag, wall, u0, width):
        def P(u, d):
            if wall == "E":
                return (3.97 - d, u)
            if wall == "S":
                return (u, -3.47 + d)
            return (u, 3.47 - d)  # N

        def B(nm, u, d, z, su, sd, sz, m):
            x, y = P(u, d)
            sx, sy = (sd, su) if wall == "E" else (su, sd)
            return L.box(nm, (x, y, z), (sx, sy, sz), m)

        fr = []
        dep, H = 0.34, 2.2
        fr.append(B("sideA", u0 - width / 2 + 0.02, dep / 2, H / 2, 0.04, dep, H, "wood_dark"))
        fr.append(B("sideB", u0 + width / 2 - 0.02, dep / 2, H / 2, 0.04, dep, H, "wood_dark"))
        fr.append(B("back", u0, 0.01, H / 2, width, 0.02, H, "wood_light"))
        levels = [0.05, 0.55, 1.0, 1.45, 1.9, 2.2]
        for k, z in enumerate(levels):
            fr.append(B("plank", u0, dep / 2, z, width, dep, 0.04, "wood_dark"))
        bk = []
        mats = ["cloth_red", "cloth_blue", "cloth_green", "cloth_cream", "gold", "wood_light", "tile_turquoise"]
        for k in range(4):
            z0 = levels[k] + 0.02
            gap = levels[k + 1] - levels[k] - 0.04
            u = u0 - width / 2 + 0.06
            uend = u0 + width / 2 - 0.06 - (random.choice([0.0, 0.0, 0.25, 0.5]))
            while True:
                bw = random.uniform(0.045, 0.085)
                if u + bw > uend:
                    break
                bh = random.uniform(gap * 0.6, gap - 0.03)
                bk.append(B("b", u + bw / 2, 0.17, z0 + bh / 2, bw * 0.92, 0.22, bh, random.choice(mats)))
                u += bw
        L.join(f"Shelf_{tag}", fr + bk)

    shelf("E", "E", 0.2, 3.6)
    shelf("S", "S", 1.7, 2.6)
    shelf("N", "N", -3.1, 1.4)

    # ---------- MUZIK KOSESI ----------
    cush = []
    cush.append(L.box("MusicCushion", (-2.4, -0.8, 0.09), (0.75, 0.75, 0.18), "cloth_red"))
    cush.append(L.box("MusicCushionTop", (-2.4, -0.8, 0.19), (0.6, 0.6, 0.03), "gold"))
    cush.append(L.box("LalaCushion", (-2.4, 1.25, 0.1), (1.0, 1.0, 0.2), "cloth_green"))
    cush.append(L.box("LalaCushionTop", (-2.4, 1.25, 0.21), (0.8, 0.8, 0.03), "gold"))
    cush.append(L.box("LalaBolster", (-2.4, 1.78, 0.45), (0.9, 0.2, 0.5), "cloth_blue", rot=(-10, 0, 0)))
    cush.append(L.box("SideCushionA", (-3.4, 0.0, 0.08), (0.5, 0.5, 0.16), "cloth_cream"))
    cush.append(L.box("SideCushionB", (-1.3, 0.2, 0.08), (0.5, 0.5, 0.16), "cloth_blue"))
    L.join("Cushions", cush)

    # --- Tambur (ayri nesne; origin govde merkezi, sap +Z, tel tahtasi +Y) ---
    tm = []
    tm.append(L.sphere("Tambur_body", (0, 0, 0), 0.21, "wood_dark", scale=(1, 0.6, 1.1), segments=12, rings=8))
    tm.append(L.cyl("Tambur_plate", (0, 0.08, 0), 0.19, 0.05, "wood_light", segments=14, rot=(90, 0, 0)))
    tm.append(L.box("Tambur_neck", (0, 0.0, 0.58), (0.04, 0.035, 0.95), "wood_dark"))
    tm.append(L.box("Tambur_board", (0, 0.027, 0.6), (0.05, 0.015, 0.8), "ink"))
    tm.append(L.box("Tambur_peg", (0, 0.0, 1.08), (0.055, 0.05, 0.16), "wood_dark", rot=(-18, 0, 0)))
    tm.append(L.box("Tambur_str1", (-0.008, 0.045, 0.45), (0.003, 0.004, 1.1), "brass"))
    tm.append(L.box("Tambur_str2", (0.008, 0.045, 0.45), (0.003, 0.004, 1.1), "brass"))
    tm.append(L.box("Tambur_rose", (0, 0.108, -0.05), (0.08, 0.004, 0.08), "ink", rot=(0, 45, 0)))
    tambur = L.join("Tambur", tm)
    tambur.location = (-2.4, -0.6, 0.62)
    tambur.rotation_euler = (0, math.radians(65), math.radians(-20))

    # --- Duvarda ud, ney, def (bati duvar x=-4) ---
    ud = []
    ud.append(L.sphere("Ud_body", (0, 0, 0), 0.24, "wood_light", scale=(0.4, 0.9, 1.15), segments=12, rings=8))
    ud.append(L.cyl("Ud_rose", (0.1, 0, 0.0), 0.06, 0.01, "ink", segments=10, rot=(0, 90, 0)))
    ud.append(L.box("Ud_neck", (0.0, 0, 0.55), (0.06, 0.06, 0.5), "wood_dark"))
    ud.append(L.box("Ud_peg", (0.0, 0, 0.88), (0.08, 0.1, 0.2), "wood_dark", rot=(0, 0, 0)))
    ud.append(L.box("Ud_pegtip", (-0.05, 0, 1.02), (0.06, 0.1, 0.1), "wood_dark", rot=(0, 25, 0)))
    ud = L.join("Ud", ud)
    ud.location = (-3.88, 0.7, 1.45)
    ud.rotation_euler = (0, 0, 0)
    ud.rotation_euler = (math.radians(8), 0, 0)

    ney = L.cyl("Ney", (-3.92, -0.7, 1.9), 0.014, 0.75, "wood_light", segments=6, rot=(0, 0, 0))
    ney.rotation_euler = (math.radians(70), 0, 0)
    ney.rotation_euler = (math.radians(-18), 0, 0)
    ney.location = (-3.92, -0.7, 1.9)
    # nay ince; yatay-diagonal asili
    ney.rotation_euler = (math.radians(0), math.radians(0), 0)
    ney.rotation_euler = (math.radians(70), 0, math.radians(0))  # dik'e yakin degil: y ekseninde yatik
    ney.rotation_euler = (math.radians(90 + 12), 0, 0)  # Y ekseni boyunca, hafif egik
    hooks = [L.box("HookA", (-3.95, -1.0, 1.9), (0.06, 0.04, 0.04), "iron"),
             L.box("HookB", (-3.95, -0.4, 1.9), (0.06, 0.04, 0.04), "iron")]

    df = []
    df.append(L.cyl("Def_ring", (0, 0, 0), 0.22, 0.05, "wood_dark", segments=16, rot=(0, 90, 0)))
    df.append(L.cyl("Def_skin", (0.0, 0, 0), 0.2, 0.054, "cloth_cream", segments=16, rot=(0, 90, 0)))
    for k in range(4):
        a = math.radians(45 + k * 90)
        df.append(L.box("Def_jingle", (0, 0.22 * math.cos(a), 0.22 * math.sin(a)), (0.03, 0.04, 0.04), "brass"))
    df = L.join("Def", df)
    df.location = (-3.9, -1.7, 1.6)

    # ---------- SIIR KOSESI ----------
    desk = []
    desk.append(L.box("DeskTop", (2.3, 0.3, 0.4), (1.0, 0.6, 0.04), "wood_dark"))
    for sx in (-1, 1):
        for sy in (-1, 1):
            desk.append(L.box("DeskLeg", (2.3 + sx * 0.44, 0.3 + sy * 0.24, 0.19), (0.05, 0.05, 0.38), "wood_dark"))
    desk.append(L.box("DeskBrace", (2.3, 0.3, 0.12), (0.84, 0.03, 0.03), "wood_dark"))
    desk.append(L.box("DeskLedge", (2.3, 0.57, 0.435), (1.0, 0.04, 0.03), "wood_dark"))
    L.join("WritingDesk", desk)

    paper = L.box("Paper", (2.3, 0.25, 0.424), (0.30, 0.40, 0.004), "paper")
    L.box("PaperBook", (1.95, 0.42, 0.46), (0.22, 0.3, 0.06), "cloth_red")  # kapali kitap (sol)
    ink = []
    ink.append(L.cyl("Inkwell_b", (2.68, 0.38, 0.47), 0.04, 0.06, "iron", segments=10))
    ink.append(L.cyl("Inkwell_i", (2.68, 0.38, 0.5), 0.025, 0.01, "ink", segments=10))
    ink = L.join("Inkwell", ink)
    pen = L.box("ReedPen", (2.62, 0.22, 0.428), (0.012, 0.2, 0.012), "wood_light", rot=(0, 0, 20))
    # mum (masada)
    L.cyl("DeskCandle", (1.95, 0.12, 0.5), 0.025, 0.14, "cloth_cream", segments=8)
    L.cyl("DeskCandleBase", (1.95, 0.12, 0.425), 0.05, 0.01, "brass", segments=8)
    flames.append(L.sphere("fl", (1.95, 0.12, 0.59), 0.022, flame_mat(), scale=(1, 1, 1.6), segments=6, rings=4))
    # yazi minderi
    L.box("WritingCushion", (2.3, -0.7, 0.07), (0.7, 0.6, 0.14), "cloth_blue")

    # ---------- DEKOR ----------
    deco = []
    # yer kuresi (kuzey-bati kose)
    deco.append(L.cyl("GlobeStand", (-3.35, 2.6, 0.45), 0.04, 0.9, "wood_dark", segments=8))
    deco.append(L.cyl("GlobeFoot", (-3.35, 2.6, 0.03), 0.22, 0.06, "wood_dark", segments=10))
    deco.append(L.sphere("Globe", (-3.35, 2.6, 1.15), 0.26, "tile_cobalt", segments=12, rings=8))
    deco.append(L.sphere("GlobeLand", (-3.28, 2.5, 1.2), 0.262, "grass", scale=(1, 1, 0.8), segments=7, rings=4))
    deco.append(L.cyl("GlobeRing", (-3.35, 2.6, 1.15), 0.31, 0.02, "brass", segments=16, rot=(70, 0, 0)))
    # usturlap (dogu-kuzey kosede kucuk masa)
    deco.append(L.cyl("TableTop", (3.3, 2.65, 0.55), 0.3, 0.04, "wood_dark", segments=8))
    deco.append(L.cyl("TableLeg", (3.3, 2.65, 0.27), 0.04, 0.54, "wood_dark", segments=6))
    deco.append(L.cyl("TableFoot", (3.3, 2.65, 0.02), 0.2, 0.04, "wood_dark", segments=8))
    deco.append(L.cyl("Astrolabe", (3.3, 2.65, 0.74), 0.17, 0.02, "brass", segments=14, rot=(75, 0, 0)))
    deco.append(L.cyl("AstrolabeDisc", (3.3, 2.64, 0.745), 0.12, 0.025, "gold", segments=12, rot=(75, 0, 0)))
    deco.append(L.box("AstrolabeRule", (3.3, 2.63, 0.75), (0.3, 0.01, 0.015), "iron", rot=(75, 0, 30)))
    # rulo fermanlar (kapi yanindaki raf ustu sepet / zeminde demet)
    for i, (x, y, z, ry) in enumerate([(3.55, -3.05, 0.14, 8), (3.7, -2.95, 0.14, -4), (3.62, -3.0, 0.32, 3)]):
        deco.append(L.cyl(f"Scroll_{i}", (x, y, z), 0.05, 0.6, "cloth_cream", segments=8, rot=(0, 90, ry)))
        deco.append(L.cyl(f"ScrollEnd_{i}", (x, y, z), 0.052, 0.04, "cloth_red", segments=8, rot=(0, 90, ry)))
    deco.append(L.cyl("ScrollBasket", (3.6, -3.0, 0.1), 0.2, 0.2, "wood_light", segments=8))
    # raf ustunde (dogu raf) fermanlar
    for i in range(3):
        deco.append(L.cyl(f"ScrollTop_{i}", (3.8, -1.2 + i * 0.12, 2.3), 0.05, 0.5, "cloth_cream", segments=8, rot=(90, 0, 0)))
    # mangal (guney-dogu kose)
    mg = [L.cyl("BrazierBowl", (3.25, -2.3, 0.45), 0.3, 0.2, "iron", segments=10, radius_top=0.38),
          L.cyl("BrazierStem", (3.25, -2.3, 0.25), 0.06, 0.4, "iron", segments=8),
          L.cyl("BrazierFoot", (3.25, -2.3, 0.04), 0.25, 0.08, "iron", segments=10),
          L.cyl("BrazierRim", (3.25, -2.3, 0.56), 0.4, 0.03, "brass", segments=10)]
    deco += mg
    flames.append(L.cyl("fl", (3.25, -2.3, 0.57), 0.3, 0.04, flame_mat(), segments=10))
    flames.append(L.sphere("fl", (3.25, -2.3, 0.62), 0.08, flame_mat(), scale=(1, 1, 1.4), segments=6, rings=4))
    # yerde sema sehpa + kandil/samdan (Lala yaninda)
    deco.append(L.cyl("StandBase", (-3.4, 1.3, 0.03), 0.12, 0.06, "brass", segments=8))
    deco.append(L.cyl("StandPole", (-3.4, 1.3, 0.55), 0.025, 1.0, "brass", segments=6))
    deco.append(L.cyl("StandCup", (-3.4, 1.3, 1.07), 0.07, 0.05, "brass", segments=8, radius_top=0.09))
    deco.append(L.cyl("StandCandle", (-3.4, 1.3, 1.17), 0.025, 0.16, "cloth_cream", segments=8))
    flames.append(L.sphere("fl", (-3.4, 1.3, 1.3), 0.025, flame_mat(), scale=(1, 1, 1.6), segments=6, rings=4))
    # tavandan sarkan kandiller
    for i, (x, y) in enumerate([(-2.4, 0.2), (2.3, 0.1), (0.0, -1.6), (0.0, 2.2)]):
        deco.append(L.cyl(f"LampChain_{i}", (x, y, 3.2), 0.008, 1.2, "iron", segments=4))
        deco.append(L.sphere(f"Lamp_{i}", (x, y, 2.55), 0.13, "brass", scale=(1, 1, 0.9), segments=8, rings=5))
        deco.append(L.cyl(f"LampCap_{i}", (x, y, 2.7), 0.05, 0.04, "brass", segments=6))
        flames.append(L.sphere("fl", (x, y, 2.55), 0.05, flame_mat(), scale=(1, 1, 1.3), segments=6, rings=4))
    # duvar kandilleri (kapi iki yani)
    for i, (x, y) in enumerate([(-3.85, -2.0), (3.85, 2.6)]):
        deco.append(L.box(f"Sconce_{i}", (x, y, 1.9), (0.08, 0.12, 0.2), "brass"))
        flames.append(L.sphere("fl", (x + (0.04 if x < 0 else -0.04), y, 2.03), 0.025, flame_mat(), scale=(1, 1, 1.5), segments=6, rings=4))
    # yazi kosesine kucuk saksi / kitap yigini
    deco.append(L.box("BookStack_a", (1.4, 1.2, 0.04), (0.3, 0.22, 0.08), "cloth_green"))
    deco.append(L.box("BookStack_b", (1.4, 1.2, 0.11), (0.27, 0.2, 0.06), "cloth_red", rot=(0, 0, 12)))
    deco.append(L.box("BookStack_c", (1.4, 1.2, 0.17), (0.25, 0.18, 0.05), "cloth_cream", rot=(0, 0, -8)))
    # pencere onunde kucuk sehpa + cay bardagi? (sedir onunde)
    deco.append(L.cyl("TeaTray", (0.6, 2.7, 0.26), 0.18, 0.02, "brass", segments=10))
    deco.append(L.cyl("TeaStand", (0.6, 2.7, 0.12), 0.1, 0.24, "wood_dark", segments=8))
    deco.append(L.cyl("TeaGlass", (0.6, 2.7, 0.32), 0.03, 0.08, "tile_turquoise", segments=8))
    L.join("Decor", deco)

    L.join("NC_Flames", flames)
    L.join("Hooks", hooks)

    # ---------- ISARETCILER ----------
    L.marker("MK_PlayerSpawn", (DOOR_X, -2.9, 0.0), 0)
    L.marker("MK_MusicSeat", (-2.4, -0.8, 0.19), 0)
    L.marker("MK_TamburHold", (-2.4, -0.15, 0.62), 0)
    L.marker("MK_WritingSeat", (2.3, -0.7, 0.14), 0)
    L.marker("MK_PaperView", (2.3, 0.25, 1.02), 0)
    L.marker("MK_NPC_Lala", (-2.4, 1.25, 0.21), 180)
    L.marker("MK_Exit", (DOOR_X, -3.4, 0.0), 0)


VIEWS = [
    ("seat_lala", (-2.4, -0.85, 1.15), (-2.4, 1.3, 1.0)),
    ("door_in", (-2.5, -3.2, 1.6), (0.5, 0.8, 1.2)),
    ("desk", (2.3, -0.9, 1.0), (2.3, 0.3, 0.4)),
    ("paperview", (2.3, 0.25, 1.02), (2.3, 0.25, 0.4)),
    ("window", (0.0, -1.5, 1.6), (0.0, 4.5, 1.5)),
    ("corner_ne", (3.8, 3.2, 3.2), (-1.5, -1.0, 0.8)),
    ("corner_sw", (-3.8, -3.2, 3.3), (1.5, 1.2, 0.8)),
    ("music_wall", (-1.0, 0.3, 1.5), (-4.0, 0.0, 1.5)),
    ("shelves", (-1.0, 0.5, 1.5), (4.0, 0.5, 1.2)),
]

if __name__ == "__main__":
    L.reset()
    build()
    L.finish("LalaStudy", extra_views=VIEWS)
