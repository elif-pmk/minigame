"""PrinceRoom - Sehzadenin odasi (Chapter I sonu, gece / uyku vakti).

Kucuk bir cocuk sehzadenin saray odasi: sicak ve guvenli, ama biraz da yalniz.
Ic olcu 6 x 5.5 m (x -3..3, y 0..5.5), tavan 3.3 m, duvar 0.3 m.
 - Kapi on duvarda (y=0, x=DOOR_X), sivri Osmanli kemerli cerceve (L.arch) + kemer ici kafes; disinda kisa, los koridor.
 - Dip duvarda (y=5.5) sivri kemerli yatak nisi (y 5.8..7.1); icinde alcak sedir-yatak, yorgan, yastiklar ve
   nisin dibinde kucuk kafesli pencere (ay isigi yataga duser).
 - Dogu duvarinda buyuk kafesli pencere (gece mavisi), onunde zemine dusen soluk ay isigi.
 - Bati duvarinda yukluk (gomme dolap), nise yakin sandik + tahta kilic, halinin ucunda tekerlekli tahta at.
Blender: Z yukari, Y = Unity Z. Isaretci rot_z: 0 -> +Y'ye bakar.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
import bpy
import bmesh
import loclib as L

W = 3.0           # oda yari genisligi (ic)
D = 5.5           # oda derinligi (ic)
H = 3.3           # tavan
T = 0.3           # duvar kalinligi

DOOR_X, DOOR_W, DOOR_H = 1.6, 1.3, 2.6
DH2 = DOOR_W / 2
DOOR_SPRING = DOOR_H - DOOR_W / 2           # L.arch ile ayni hesap (1.95)

NH = 1.3          # nis yari aciklik
NR = 1.9          # nis kemer yay yaricapi (iki merkezli sivri kemer)
NS = 1.25         # nis kemerinin basladigi yukseklik
NICHE_Y0, NICHE_Y1 = D + T, 7.1             # nis ici (liner) derinligi
NWIN_W, NWIN_Z0, NWIN_Z1 = 0.4, 1.15, 2.05  # nis penceresi (yari genislik, alt, ust)

EWIN_Y0, EWIN_Y1, EWIN_Z0, EWIN_Z1 = 2.0, 3.2, 1.2, 2.5   # dogu penceresi

BAND_Z0, BAND_Z1 = 0.95, 1.15               # cini kusagi


def face_dir(dx, dy):
    """Isaretci rot_z: +Y ileri kabul, (dx,dy) yonune bakar."""
    return -math.degrees(math.atan2(dx, dy))


# ---------------------------------------------------------------------------
# Yardimcilar
# ---------------------------------------------------------------------------
def xz_solid(name, pts, y0, th, material):
    """XZ duzleminde cokgen, +Y boyunca th kalinliginda extrude. Ic bukey cokgenler icin uclenir."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y0, z)) for x, z in pts]
    f = bm.faces.new(vs)
    res = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]:
        v.co.y += th
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.triangulate(bm, faces=[fc for fc in bm.faces if len(fc.verts) > 4])
    obj = L._new_obj(name, bm)
    return L._finish_obj(obj, material)


def ogive_left(off=0.0, n=9):
    """Nis kemerinin sol yayi (x<=0), r = NR + off. Tepe noktasi tam x=0'da biter."""
    cx = NR - NH
    r = NR + off
    t_end = math.acos(cx / r)
    return [(cx - r * math.cos(t_end * i / n), NS + r * math.sin(t_end * i / n)) for i in range(n + 1)]


def ogive_full(off=0.0):
    lft = ogive_left(off)
    return lft + [(-x, z) for x, z in reversed(lft[:-1])]


def ogive_opening(off=0.0):
    """Tabandan tepeye kapali nis acikligi cokgeni."""
    return [(-NH - off, 0.0)] + ogive_full(off) + [(NH + off, 0.0)]


def ogive_band(in_off, out_off):
    inner = ogive_full(in_off)
    outer = ogive_full(out_off)
    return [(-NH - in_off, 0.0)] + inner + [(NH + in_off, 0.0), (NH + out_off, 0.0)] + \
        list(reversed(outer)) + [(-NH - out_off, 0.0)]


def clip(poly, a, b, c):
    """Sutherland-Hodgman: a*x + b*z <= c yari duzlemiyle kirp (dis bukey cokgen icin)."""
    out = []
    n = len(poly)
    for i in range(n):
        p, q = poly[i], poly[(i + 1) % n]
        dp = a * p[0] + b * p[1] - c
        dq = a * q[0] + b * q[1] - c
        if dp <= 0:
            out.append(p)
        if (dp < 0 < dq) or (dq < 0 < dp):
            t = dp / (dp - dq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def unparent_keep(root):
    """L.arch gibi bos koke bagli parcalari dunya konumunu koruyarak ayirir, koku siler."""
    bpy.context.view_layer.update()
    parts = []
    for ch in list(root.children):
        mw = ch.matrix_world.copy()
        ch.parent = None
        ch.matrix_world = mw
        parts.append(ch)
    bpy.data.objects.remove(root, do_unlink=True)
    return parts


def place(obj, loc, rot_deg=(0, 0, 0)):
    """Yerel (0,0,0) etrafinda kurulup birlestirilmis nesnenin pivotunu (0,0,0) yapar, sonra loc'a tasir ve dondurur.
    (Birlestirmede pivot ilk parcanin merkezinde kalir; mesh'i kaydirip pivotu dunya orijinine aliyoruz.)"""
    off = obj.location.copy()
    for v in obj.data.vertices:
        v.co = v.co + off
    obj.location = loc
    obj.rotation_euler = [math.radians(a) for a in rot_deg]
    return obj


def lattice_rect(parts, axis, plane, u0, u1, z0, z1, spacing, bar, depth, material):
    """Dikdortgen aciklik icine capraz (+-45 derece) kafes cubuklari. axis='x' -> duvar duzlemi YZ (x=plane),
    axis='y' -> duvar duzlemi XZ (y=plane). Cubuklar aciklik kenarindan 6 cm tasip duvarin icine gomulur."""
    m = 0.06
    a0, a1, b0, b1 = u0 - m, u1 + m, z0 - m, z1 + m
    for sgn in (1, -1):
        # cizgi: z - sgn*u = k
        ks = [b0 - sgn * a0, b0 - sgn * a1, b1 - sgn * a0, b1 - sgn * a1]
        kmin, kmax = min(ks), max(ks)
        k = kmin + spacing * 0.5
        while k < kmax:
            pts = []
            for u in (a0, a1):
                z = k + sgn * u
                if b0 - 1e-6 <= z <= b1 + 1e-6:
                    pts.append((u, z))
            for z in (b0, b1):
                u = (z - k) * sgn
                if a0 - 1e-6 <= u <= a1 + 1e-6:
                    pts.append((u, z))
            if len(pts) >= 2:
                pts.sort()
                (ua, za), (ub, zb) = pts[0], pts[-1]
                ln = math.hypot(ub - ua, zb - za)
                if ln > 0.05:
                    cu, cz = (ua + ub) / 2, (za + zb) / 2
                    if axis == "x":
                        parts.append(L.box("lat", (plane, cu, cz), (depth, ln, bar), material,
                                           rot=(sgn * 45, 0, 0)))
                    else:
                        parts.append(L.box("lat", (cu, plane, cz), (ln, depth, bar), material,
                                           rot=(0, -sgn * 45, 0)))
            k += spacing


def band_x(parts, x_face, inward, y0, y1):
    """Bati/dogu duvari cini kusagi. inward: +1 -> duvar yuzu x_face, oda +x tarafinda."""
    t = 0.04
    xc = x_face + inward * (t / 2 - 0.015)
    parts.append(L.box("band", (xc, (y0 + y1) / 2, (BAND_Z0 + BAND_Z1) / 2), (t, y1 - y0, BAND_Z1 - BAND_Z0), "tile_turquoise"))
    xs = x_face + inward * (0.05 / 2 - 0.015)
    parts.append(L.box("bandtop", (xs, (y0 + y1) / 2, BAND_Z1 + 0.02), (0.05, y1 - y0, 0.04), "tile_cobalt"))


def band_y(parts, y_face, inward, x0, x1):
    t = 0.04
    yc = y_face + inward * (t / 2 - 0.015)
    parts.append(L.box("band", ((x0 + x1) / 2, yc, (BAND_Z0 + BAND_Z1) / 2), (x1 - x0, t, BAND_Z1 - BAND_Z0), "tile_turquoise"))
    ys = y_face + inward * (0.05 / 2 - 0.015)
    parts.append(L.box("bandtop", ((x0 + x1) / 2, ys, BAND_Z1 + 0.02), (x1 - x0, 0.05, 0.04), "tile_cobalt"))


# ---------------------------------------------------------------------------
def build():
    # ---- malzemeler (<= 16)
    L.mat("wall_plaster", (0.80, 0.70, 0.56))
    L.mat("floor_wood", (0.38, 0.27, 0.17))
    L.mat("flame", (1.0, 0.78, 0.40), emission=4.0)
    L.mat("ember", (0.95, 0.36, 0.10), emission=3.0)
    L.mat("glow_night", (0.16, 0.22, 0.48), emission=1.6)
    L.mat("glow_moon", (0.50, 0.60, 0.90), emission=0.3)
    # palet: wood_dark, wood_light, cloth_red, cloth_blue, cloth_cream, cloth_green, tile_turquoise, tile_cobalt, gold, iron

    walls, trim, wins, glow = [], [], [], []

    # ---- zemin / tavan
    fl = [L.box("Floor", (0, 2.5, -0.1), (2 * (W + T), 9.9, 0.2), "floor_wood")]
    for i in range(-5, 6):
        fl.append(L.box("p", (i * 0.55, 2.75, 0.002), (0.025, D - 0.02, 0.004), "wood_dark"))
    L.join("Floor", fl)
    ceil = [L.box("Ceiling", (0, D / 2, H + 0.1), (2 * (W + T), D + 2 * T, 0.2), "wall_plaster")]
    for y in (0.95, 2.25, 3.55, 4.85):
        ceil.append(L.box("beam", (0, y, H - 0.1), (2 * W, 0.18, 0.2), "wood_dark"))
    ceil.append(L.box("girder", (0, D / 2, H - 0.13), (0.24, D, 0.14), "wood_dark"))
    L.join("Ceiling", ceil)

    # ---- on duvar + sivri kemerli kapi
    xl, xr = DOOR_X - DH2 - 0.03, DOOR_X + DH2 + 0.03
    walls.append(L.box("w", ((-(W + T) + xl) / 2, -T / 2, H / 2), (xl + (W + T), T, H), "wall_plaster"))
    walls.append(L.box("w", ((xr + W + T) / 2, -T / 2, H / 2), (W + T - xr, T, H), "wall_plaster"))
    fill = [(-DH2 - 0.03, DOOR_SPRING + 0.03)]
    for i in range(13):
        x = -DH2 + DOOR_W * i / 12
        fill.append((x, DOOR_SPRING + 0.03 + (DOOR_H - DOOR_SPRING) * (1 - abs(x) / DH2) ** 0.6))
    fill += [(DH2 + 0.03, DOOR_SPRING + 0.03), (DH2 + 0.03, H), (-DH2 - 0.03, H)]
    walls.append(xz_solid("w", [(DOOR_X + x, z) for x, z in fill], -T, T, "wall_plaster"))
    arch = L.arch("DoorArch", (DOOR_X, -T / 2, 0), DOOR_W, DOOR_H, T + 0.08, 0.1, "wood_dark", segments=10, pointed=True)
    trim += unparent_keep(arch)
    # kemer ici kafes (kapi kanadinin ustu): yatay kayit + dikey cubuklar
    trim.append(L.box("transom", (DOOR_X, -T / 2, DOOR_SPRING + 0.02), (DOOR_W + 0.02, 0.1, 0.06), "wood_dark"))
    for k in (-2, -1, 0, 1, 2):
        x = k * 0.22
        top = DOOR_SPRING + (DOOR_H - DOOR_SPRING) * (1 - abs(x) / DH2) ** 0.6
        hgt = top - DOOR_SPRING + 0.02
        trim.append(L.box("tymp", (DOOR_X + x, -T / 2, DOOR_SPRING + hgt / 2), (0.03, 0.04, hgt), "wood_dark"))
    trim.append(L.box("tymp", (DOOR_X, -T / 2, DOOR_SPRING + 0.32), (DOOR_W - 0.1, 0.04, 0.03), "wood_dark"))
    trim.append(L.box("sill", (DOOR_X, -T / 2, 0.015), (DOOR_W, T, 0.03), "wood_dark"))

    # ---- kapi kanadi (ayri nesne, pivot mentese; acik, odaya donuk)
    dp = [L.box("d", (DH2 - 0.01, 0, DOOR_SPRING / 2 - 0.005), (DOOR_W - 0.04, 0.06, DOOR_SPRING - 0.03), "wood_light")]
    for zc in (0.5, 1.35):
        dp.append(L.box("d", (DH2 - 0.01, 0.032, zc), (DOOR_W - 0.3, 0.02, 0.6), "wood_dark"))
        dp.append(L.box("d", (DH2 - 0.01, -0.032, zc), (DOOR_W - 0.3, 0.02, 0.6), "wood_dark"))
    dp.append(L.sphere("d", (DOOR_W - 0.17, 0.06, 1.0), 0.035, "gold", segments=8, rings=5))
    dp.append(L.sphere("d", (DOOR_W - 0.17, -0.06, 1.0), 0.035, "gold", segments=8, rings=5))
    door = L.join("Door", dp)
    place(door, (DOOR_X - DH2 + 0.01, -T / 2, 0.0), (0, 0, 80))

    # ---- koridor (kapinin disi, los)
    cx0, cx1, cy0 = DOOR_X - 1.1, DOOR_X + 1.1, -2.4
    cor = [L.box("c", (cx0 - 0.1, (cy0 - T) / 2, 1.5), (0.2, -cy0 - T, 3.0), "wall_plaster"),
           L.box("c", (cx1 + 0.1, (cy0 - T) / 2, 1.5), (0.2, -cy0 - T, 3.0), "wall_plaster"),
           L.box("c", (DOOR_X, cy0 - 0.1, 1.5), (2.6, 0.2, 3.0), "wall_plaster"),
           L.box("c", (DOOR_X, (cy0 - T) / 2, 3.0 + 0.1), (2.6, -cy0 - T + 0.4, 0.2), "wood_dark"),
           L.box("c", (DOOR_X, (cy0 - T) / 2, 0.016), (1.0, -cy0 - T - 0.1, 0.02), "cloth_red"),
           L.box("c", (cx0 + 0.035, -1.35, 1.8), (0.08, 0.12, 0.2), "gold"),
           L.box("c", (DOOR_X, cy0 + 0.02, 1.6), (0.9, 0.06, 1.2), "tile_cobalt"),
           L.box("c", (DOOR_X, cy0 + 0.05, 1.6), (0.7, 0.06, 1.0), "tile_turquoise")]
    L.join("Corridor", cor)

    # ---- bati duvari (duz) ve dogu duvari (pencereli)
    walls.append(L.box("w", (-(W + T / 2), D / 2, H / 2), (T, D + 2 * T, H), "wall_plaster"))
    ex = W + T / 2
    walls.append(L.box("w", (ex, D / 2, EWIN_Z0 / 2), (T, D + 2 * T, EWIN_Z0), "wall_plaster"))
    walls.append(L.box("w", (ex, D / 2, (EWIN_Z1 + H) / 2), (T, D + 2 * T, H - EWIN_Z1), "wall_plaster"))
    walls.append(L.box("w", (ex, (EWIN_Y0 - T) / 2, (EWIN_Z0 + EWIN_Z1) / 2), (T, EWIN_Y0 + T, EWIN_Z1 - EWIN_Z0), "wall_plaster"))
    walls.append(L.box("w", (ex, (EWIN_Y1 + D + T) / 2, (EWIN_Z0 + EWIN_Z1) / 2), (T, D + T - EWIN_Y1, EWIN_Z1 - EWIN_Z0), "wall_plaster"))
    ewy, ewz = (EWIN_Y0 + EWIN_Y1) / 2, (EWIN_Z0 + EWIN_Z1) / 2
    glow.append(L.box("g", (W + T + 0.03, ewy, ewz), (0.03, EWIN_Y1 - EWIN_Y0 + 0.2, EWIN_Z1 - EWIN_Z0 + 0.2), "glow_night"))
    lattice_rect(wins, "x", W + 0.16, EWIN_Y0, EWIN_Y1, EWIN_Z0, EWIN_Z1, 0.2, 0.03, 0.035, "wood_dark")
    for y in (EWIN_Y0 - 0.05, EWIN_Y1 + 0.05):
        wins.append(L.box("f", (W - 0.03, y, ewz), (0.08, 0.1, EWIN_Z1 - EWIN_Z0 + 0.2), "wood_dark"))
    wins.append(L.box("f", (W - 0.03, ewy, EWIN_Z1 + 0.05), (0.08, EWIN_Y1 - EWIN_Y0 + 0.2, 0.1), "wood_dark"))
    wins.append(L.box("f", (W + 0.02, ewy, EWIN_Z0 + 0.015), (0.3, EWIN_Y1 - EWIN_Y0 + 0.26, 0.05), "wood_dark"))
    # yari acik kepenkler
    for hy, rz, sy in ((EWIN_Y0 - 0.1, -30, -1), (EWIN_Y1 + 0.1, 30, 1)):
        dx, dy = -0.5, 0.866 * sy
        wins.append(L.box("s", (W - 0.08 + dx * 0.3, hy + dy * 0.3, ewz), (0.03, 0.6, EWIN_Z1 - EWIN_Z0 - 0.04), "wood_light", rot=(0, 0, rz)))

    # ---- dip duvar: sivri kemerli yatak nisi
    lft = ogive_left()
    wl = [(-(W + T), 0), (-NH, 0)] + lft + [(0, H), (-(W + T), H)]
    wr = [(-x, z) for x, z in reversed(wl)]
    walls.append(xz_solid("w", wl, D, T, "wall_plaster"))
    walls.append(xz_solid("w", wr, D, T, "wall_plaster"))
    trim.append(xz_solid("arch_frame", ogive_band(-0.015, 0.18), D - 0.08, 0.1, "tile_cobalt"))
    trim.append(xz_solid("arch_gold", ogive_band(0.18, 0.23), D - 0.05, 0.06, "gold"))
    trim.append(xz_solid("niche_liner", ogive_band(0.0, 0.12), NICHE_Y0, NICHE_Y1 - NICHE_Y0, "wall_plaster"))
    # nis dibi: penceresi olan duvar (dis bukey parcalara kirpilmis)
    op = ogive_opening(0.12)
    by0, bth = NICHE_Y1, 0.2
    walls.append(xz_solid("w", clip(op, 0, 1, NWIN_Z0), by0, bth, "wall_plaster"))
    walls.append(xz_solid("w", clip(op, 0, -1, -NWIN_Z1), by0, bth, "wall_plaster"))
    mid = clip(clip(op, 0, 1, NWIN_Z1), 0, -1, -NWIN_Z0)
    walls.append(xz_solid("w", clip(mid, 1, 0, -NWIN_W), by0, bth, "wall_plaster"))
    walls.append(xz_solid("w", clip(mid, -1, 0, -NWIN_W), by0, bth, "wall_plaster"))
    # yatak basi cini pano (nis dibi, alt)
    trim.append(L.box("headtile", (0, NICHE_Y1 - 0.005, 0.8), (2 * NH + 0.02, 0.04, 0.6), "tile_turquoise"))
    trim.append(L.box("headtile", (0, NICHE_Y1 - 0.012, 1.12), (2 * NH + 0.02, 0.05, 0.05), "tile_cobalt"))
    # nis penceresi
    glow.append(L.box("g", (0, by0 + bth + 0.03, (NWIN_Z0 + NWIN_Z1) / 2), (2 * NWIN_W + 0.2, 0.03, NWIN_Z1 - NWIN_Z0 + 0.2), "glow_night"))
    lattice_rect(wins, "y", by0 + 0.1, -NWIN_W, NWIN_W, NWIN_Z0, NWIN_Z1, 0.16, 0.025, 0.03, "wood_dark")
    for x in (-NWIN_W - 0.04, NWIN_W + 0.04):
        wins.append(L.box("f", (x, by0 - 0.025, (NWIN_Z0 + NWIN_Z1) / 2), (0.08, 0.07, NWIN_Z1 - NWIN_Z0 + 0.16), "wood_dark"))
    for z in (NWIN_Z0 - 0.04, NWIN_Z1 + 0.04):
        wins.append(L.box("f", (0, by0 - 0.025, z), (2 * NWIN_W + 0.16, 0.07, 0.08), "wood_dark"))

    # ---- cini kusagi (duvarlar)
    band_y(trim, 0.0, 1, -W + 0.015, DOOR_X - DH2 - 0.12)
    band_y(trim, 0.0, 1, DOOR_X + DH2 + 0.12, W - 0.015)
    band_y(trim, D, -1, -W + 0.015, -NH - 0.25)
    band_y(trim, D, -1, NH + 0.25, W - 0.015)
    band_x(trim, -W, 1, 0.015, 0.45)
    band_x(trim, -W, 1, 2.75, D - 0.015)
    band_x(trim, W, -1, 0.015, EWIN_Y0 - 0.12)
    band_x(trim, W, -1, EWIN_Y1 + 0.12, D - 0.015)
    # supurgelik
    for (cxx, cyy, sx, sy) in [(-(W + NH + 0.25) / 2, D - 0.005, W - NH - 0.25, 0.04),
                               ((W + NH + 0.25) / 2, D - 0.005, W - NH - 0.25, 0.04), (-W + 0.005, D / 2, 0.04, D), (W - 0.005, D / 2, 0.04, D)]:
        trim.append(L.box("base", (cxx, cyy, 0.05), (sx, sy, 0.1), "wood_dark"))

    L.join("Walls", walls)
    L.join("Trim", trim)
    L.join("Windows", wins)
    L.join("NC_WindowGlow", glow)

    # ---- zemine dusen ay isigi (sahte, NC)
    moon = []
    for k in range(5):
        moon.append(L.box("m", (2.05, 2.2 + k * 0.21, 0.009), (1.5, 0.05, 0.004), "glow_moon", rot=(0, 0, -6)))
    L.join("NC_MoonLight", moon)

    # ---- yatak (nis icinde): sedir-yatak, yorgan, yastiklar -- ayri nesneler
    bed = [L.box("b", (0, 6.42, 0.14), (2.5, 1.3, 0.28), "wood_dark"),
           L.box("b", (0, 6.42, 0.29), (2.54, 1.34, 0.03), "wood_light"),
           L.box("b", (0, 6.43, 0.375), (2.3, 1.16, 0.13), "cloth_cream")]
    L.join("Bed", bed)
    yr = [L.box("y", (0.28, 6.4, 0.465), (1.78, 1.22, 0.07), "cloth_red"),
          L.box("y", (0.28, 6.4, 0.505), (1.2, 0.7, 0.012), "cloth_cream"),
          L.box("y", (0.28, 6.4, 0.515), (0.42, 0.42, 0.012), "gold", rot=(0, 0, 45)),
          # basucunda geri katlanmis kose
          L.box("y", (-0.52, 6.25, 0.53), (0.3, 0.9, 0.06), "cloth_red", rot=(0, -12, 0)),
          L.box("y", (-0.52, 6.25, 0.565), (0.24, 0.84, 0.012), "cloth_cream", rot=(0, -12, 0))]
    L.join("Yorgan", yr)
    ys = [L.box("p", (-0.88, 6.42, 0.52), (0.4, 0.78, 0.17), "cloth_cream", rot=(0, -6, 0)),
          L.box("p", (-0.9, 6.42, 0.62), (0.3, 0.6, 0.06), "cloth_blue", rot=(0, -6, 0)),
          L.cyl("p", (0.0, 6.98, 0.55), 0.11, 2.1, "cloth_green", segments=10, rot=(0, 90, 0))]
    L.join("Yastik", ys)
    # terlikler
    sl = [L.box("t", (0.45, 5.32, 0.03), (0.11, 0.24, 0.06), "cloth_red", rot=(0, 0, 8)),
          L.box("t", (0.62, 5.3, 0.03), (0.11, 0.24, 0.06), "cloth_red", rot=(0, 0, -4))]
    L.join("NC_Slippers", sl)

    # ---- hali
    rug = [L.box("r", (0, 2.8, 0.018), (3.0, 2.6, 0.02), "cloth_red"),
           L.box("r", (0, 2.8, 0.03), (2.6, 2.2, 0.02), "cloth_blue"),
           L.box("r", (0, 2.8, 0.042), (2.2, 1.8, 0.02), "cloth_red"),
           L.box("r", (0, 2.8, 0.054), (0.8, 0.8, 0.02), "gold", rot=(0, 0, 45))]
    L.join("NC_Rug", rug)

    # ---- yukluk (gomme dolap, bati duvar)
    yk = [L.box("k", (-W + 0.28, 1.6, 1.25), (0.54, 2.2, 2.5), "wood_dark")]
    for yc in (1.05, 2.15):
        yk.append(L.box("k", (-W + 0.56, yc, 1.55), (0.03, 0.98, 1.7), "wood_light"))
        yk.append(L.box("k", (-W + 0.585, yc, 1.55), (0.03, 0.7, 1.35), "wood_dark"))
        yk.append(L.box("k", (-W + 0.56, yc, 0.38), (0.03, 0.98, 0.5), "wood_light"))
        yk.append(L.box("k", (-W + 0.6, yc + (0.38 if yc < 1.6 else -0.38), 1.25), (0.04, 0.04, 0.12), "gold"))
    yk.append(L.box("k", (-W + 0.3, 1.6, 2.53), (0.62, 2.3, 0.06), "wood_dark"))
    # yuklugun ustunde katli dosekler
    yk.append(L.box("k", (-W + 0.3, 1.25, 2.62), (0.45, 0.9, 0.12), "cloth_green"))
    yk.append(L.box("k", (-W + 0.3, 1.27, 2.735), (0.42, 0.85, 0.1), "cloth_cream"))
    L.join("Yukluk", yk)

    # ---- duvarda cocuk kaftani (askida)
    kf = [L.box("kf", (-W + 0.015, 3.5, 2.05), (0.04, 0.08, 0.06), "wood_dark"),
          # on yuzler ust uste binmesin: govde x=-2.93, etek -2.915, yenler govdenin arkasinda
          L.box("kf", (-W + 0.05, 3.5, 1.69), (0.04, 0.42, 0.57), "cloth_green"),
          L.box("kf", (-W + 0.055, 3.5, 1.27), (0.06, 0.56, 0.3), "cloth_green"),
          L.box("kf", (-W + 0.045, 3.5, 1.9), (0.03, 0.8, 0.13), "cloth_green"),
          L.box("kf", (-W + 0.075, 3.5, 1.5), (0.02, 0.44, 0.06), "gold"),
          L.box("kf", (-W + 0.075, 3.5, 1.93), (0.02, 0.14, 0.09), "cloth_cream"),
          L.box("kf", (-W + 0.075, 3.5, 1.69), (0.02, 0.03, 0.36), "gold")]
    L.join("NC_Kaftan", kf)

    # ---- sandik (nise yakin, bati)
    chx, chy = -2.58, 4.45
    ch = [L.box("c", (chx, chy, 0.2), (0.6, 1.0, 0.4), "wood_dark"),
          L.box("c", (chx, chy, 0.45), (0.62, 1.02, 0.1), "wood_light"),
          L.box("c", (chx + 0.31, chy, 0.3), (0.03, 0.14, 0.18), "gold"),
          L.box("c", (chx, chy - 0.35, 0.3), (0.63, 0.06, 0.42), "iron"),
          L.box("c", (chx, chy + 0.35, 0.3), (0.63, 0.06, 0.42), "iron"),
          # sandik ustunde katli ortu + kucuk kitap
          L.box("c", (chx, chy + 0.1, 0.53), (0.45, 0.5, 0.06), "cloth_blue"),
          L.box("c", (chx + 0.02, chy - 0.28, 0.53), (0.2, 0.26, 0.05), "cloth_red", rot=(0, 0, 10))]
    L.join("Chest", ch)

    # ---- tahta kilic (sandiga dayali) -- ayri nesne
    sw = [L.box("s", (0, 0, 0.36), (0.055, 0.016, 0.56), "wood_light"),
          L.cyl("s", (0, 0, 0.07), 0.0275, 0.04, "wood_light", segments=6),
          L.box("s", (0, 0, 0.665), (0.2, 0.04, 0.035), "wood_dark"),
          L.cyl("s", (0, 0, 0.75), 0.018, 0.14, "cloth_red", segments=6),
          L.sphere("s", (0, 0, 0.835), 0.03, "gold", segments=8, rings=5)]
    sword = L.join("WoodenSword", sw)
    place(sword, (chx + 0.47, chy - 0.15, 0.0), (0, -17, 10))

    # ---- tekerlekli tahta at (halinin ucunda) -- ayri nesne
    hs = [L.box("h", (0, 0, 0.07), (0.5, 0.2, 0.035), "wood_dark")]
    for sx in (-0.18, 0.18):
        for sy in (-0.12, 0.12):
            hs.append(L.cyl("h", (sx, sy, 0.05), 0.05, 0.03, "wood_dark", segments=10, rot=(90, 0, 0)))
    for sx in (-0.13, 0.13):
        for sy in (-0.06, 0.06):
            hs.append(L.box("h", (sx, sy, 0.17), (0.045, 0.045, 0.17), "wood_light"))
    hs.append(L.box("h", (0, 0, 0.3), (0.42, 0.17, 0.14), "wood_light"))
    hs.append(L.box("h", (0.19, 0, 0.41), (0.09, 0.11, 0.2), "wood_light", rot=(0, 25, 0)))
    hs.append(L.box("h", (0.27, 0, 0.5), (0.18, 0.1, 0.09), "wood_light", rot=(0, -20, 0)))
    hs.append(L.box("h", (0.16, 0, 0.48), (0.06, 0.04, 0.24), "cloth_red", rot=(0, 25, 0)))
    hs.append(L.box("h", (-0.03, 0, 0.38), (0.16, 0.19, 0.02), "cloth_blue"))
    hs.append(L.box("h", (-0.24, 0, 0.3), (0.05, 0.03, 0.14), "cloth_red", rot=(0, -30, 0)))
    for sy in (-0.052, 0.052):
        hs.append(L.box("h", (0.32, sy, 0.52), (0.02, 0.012, 0.02), "iron"))
    hs.append(L.box("h", (0.42, 0, 0.07), (0.32, 0.012, 0.012), "cloth_cream", rot=(0, 10, 0)))
    horse = L.join("ToyHorse", hs)
    place(horse, (0.95, 2.05, 0.064), (0, 0, -115))

    # ---- duvarda cocuk yayi (on duvar, kapinin solunda)
    bow = []
    bx, bz = -1.2, 1.75
    for i in range(8):
        a0 = math.radians(-60 + i * 15)
        a1 = math.radians(-60 + (i + 1) * 15)
        r = 0.42
        p0 = (r * math.sin(a0), (r * math.cos(a0) - r * 0.7) * 0.55)
        p1 = (r * math.sin(a1), (r * math.cos(a1) - r * 0.7) * 0.55)
        cxp, czp = (p0[0] + p1[0]) / 2, (p0[1] + p1[1]) / 2
        ln = math.hypot(p1[0] - p0[0], p1[1] - p0[1]) + 0.01
        ang = math.degrees(math.atan2(p1[1] - p0[1], p1[0] - p0[0]))
        bow.append(L.box("bw", (bx + czp, 0.05, bz + cxp), (0.03, 0.025, ln), "wood_light" if i not in (3, 4) else "cloth_red",
                         rot=(0, ang, 0)))
    bow.append(L.box("bw", (bx - 0.046, 0.05, bz), (0.006, 0.006, 0.73), "cloth_cream"))
    bow.append(L.box("bw", (bx + 0.0, 0.02, bz + 0.12), (0.05, 0.04, 0.04), "wood_dark"))
    bow.append(L.box("bw", (bx + 0.0, 0.02, bz - 0.12), (0.05, 0.04, 0.04), "wood_dark"))
    L.join("ToyBow", bow)

    # ---- alcak sehpa + mum, minder (dogu, pencere yaninda)
    tx, ty = 2.35, 4.0
    tb = [L.box("t", (tx, ty, 0.33), (0.7, 0.5, 0.04), "wood_light")]
    for sx in (-1, 1):
        for sy in (-1, 1):
            tb.append(L.box("tl", (tx + sx * 0.3, ty + sy * 0.2, 0.155), (0.05, 0.05, 0.31), "wood_dark"))
    tb += [L.cyl("cd", (tx - 0.15, ty, 0.36), 0.05, 0.02, "gold", segments=8),
           L.cyl("cd", (tx - 0.15, ty, 0.44), 0.022, 0.14, "cloth_cream", segments=6),
           L.box("bk", (tx + 0.12, ty + 0.02, 0.37), (0.2, 0.27, 0.04), "cloth_green", rot=(0, 0, -8)),
           L.box("bk", (tx + 0.12, ty + 0.02, 0.394), (0.16, 0.23, 0.008), "cloth_cream", rot=(0, 0, -8))]
    L.join("LowTable", tb)
    L.join("NC_Cushion", [L.box("m", (1.62, 4.0, 0.1), (0.6, 0.6, 0.16), "cloth_green", rot=(0, 0, 8)),
                          L.box("m", (1.62, 4.0, 0.19), (0.44, 0.44, 0.02), "gold", rot=(0, 0, 53))])

    # ---- mangal (dogu-arka kose)
    bx2, by2 = 2.45, 5.0
    br = [L.cyl("b", (bx2, by2, 0.48), 0.2, 0.18, "iron", segments=10, radius_top=0.3),
          L.cyl("b", (bx2, by2, 0.58), 0.33, 0.025, "gold", segments=10),
          L.cyl("b", (bx2, by2, 0.04), 0.24, 0.04, "iron", segments=10)]
    for k in range(3):
        a = math.radians(120 * k + 30)
        br.append(L.cyl("bl", (bx2 + 0.18 * math.cos(a), by2 + 0.18 * math.sin(a), 0.22), 0.028, 0.42, "iron", segments=6))
    L.join("Brazier", br)

    # ---- kandiller: tavanda asili, yatak yaninda duvar kandili
    flames = []
    lp = [L.cyl("lp", (0, 2.9, 2.98), 0.008, 0.64, "iron", segments=4),
          L.cyl("lp", (0, 2.9, 2.62), 0.12, 0.06, "gold", segments=10, radius_top=0.17),
          L.cyl("lp", (0, 2.9, 2.55), 0.08, 0.08, "gold", segments=10, radius_top=0.12)]
    sx3, sy3 = -2.05, D - 0.06
    lp += [L.box("sc", (sx3, D - 0.03, 1.55), (0.16, 0.08, 0.06), "gold"),
           L.box("sc", (sx3, D - 0.1, 1.6), (0.18, 0.14, 0.03), "gold"),
           L.cyl("sc", (sx3, D - 0.12, 1.65), 0.05, 0.06, "gold", segments=8, radius_top=0.07)]
    L.join("Lamps", lp)
    flames.append(L.sphere("fl", (0, 2.9, 2.72), 0.045, "flame", scale=(1, 1, 1.5), segments=6, rings=4))
    flames.append(L.sphere("fl", (sx3, D - 0.12, 1.73), 0.025, "flame", scale=(1, 1, 1.6), segments=6, rings=4))
    flames.append(L.sphere("fl", (tx - 0.15, ty, 0.54), 0.02, "flame", scale=(1, 1, 1.6), segments=6, rings=4))
    flames.append(L.cyl("fl", (bx2, by2, 0.595), 0.27, 0.02, "ember", segments=10))
    flames.append(L.sphere("fl", (cx0 + 0.09, -1.35, 1.95), 0.022, "flame", scale=(1, 1, 1.5), segments=6, rings=4))
    L.join("NC_Flames", flames)

    # ---- isaretciler
    L.marker("MK_PlayerSpawn", (DOOR_X, 0.55, 0), face_dir(-DOOR_X, 6.0 - 0.55))  # kapinin hemen ici (HaremWalk'tan kapiyi acip girilir)
    L.marker("MK_Exit", (DOOR_X, -0.2, 0), 180)
    L.marker("MK_NPC_Lala", (DOOR_X, -0.95, 0), 0)
    L.marker("MK_LalaLeave", (DOOR_X, -2.0, 0), 180)
    L.marker("MK_DoorHinge", (DOOR_X - DH2 + 0.01, -T / 2, 0), 0)
    L.marker("MK_DoorClosed", (DOOR_X, -T / 2, 1.0), 0)
    L.marker("MK_Bed", (-0.8, 6.4, 0.74), 90)
    L.marker("MK_BedLook", (0.05, NICHE_Y1, (NWIN_Z0 + NWIN_Z1) / 2), 0)
    L.marker("MK_BedApproach", (0.0, 5.0, 0), 0)
    L.marker("MK_Moon_East", (W - 0.15, (EWIN_Y0 + EWIN_Y1) / 2, EWIN_Z1 - 0.1), 0)
    L.marker("MK_MoonFloor", (1.6, 2.6, 0.0), 0)
    L.marker("MK_Moon_Niche", (0.0, NICHE_Y1 - 0.1, NWIN_Z1), 0)
    for nm, p in [("MK_Lamp_Center", (0, 2.9, 2.45)), ("MK_Lamp_Bed", (sx3, D - 0.3, 1.8)),
                  ("MK_Lamp_Candle", (tx - 0.15, ty, 0.65)), ("MK_Lamp_Brazier", (bx2, by2, 0.95)),
                  ("MK_Lamp_Corridor", (cx0 + 0.3, -1.35, 2.0))]:
        L.marker(nm, p, 0)


VIEWS = [
    ("spawn", (DOOR_X, 0.55, 1.4), (-0.2, 6.0, 1.0)),
    ("bed", (0.0, 4.4, 1.4), (-0.1, 6.6, 0.5)),
    ("bedlook", (-0.8, 6.4, 0.74), (0.05, 7.1, 1.6)),
    ("window", (0.5, 2.7, 1.4), (3.0, 2.6, 1.6)),
    ("toDoor", (-0.5, 4.6, 1.4), (DOOR_X, 0.0, 1.3)),
    ("west", (1.5, 3.0, 1.5), (-3.0, 2.6, 1.0)),
    ("corridor", (DOOR_X, 1.8, 1.4), (DOOR_X, -2.0, 1.2)),
    ("corner", (2.7, 0.3, 2.9), (-1.0, 4.5, 0.6)),
]

if __name__ == "__main__":
    L.reset()
    build()
    sc = bpy.context.scene
    for nm, loc, e, col in [("PreviewFill", (0, 2.9, 2.6), 500, (1.0, 0.75, 0.5)),
                            ("PreviewBed", (-1.8, 5.2, 1.8), 120, (1.0, 0.7, 0.45)),
                            ("PreviewMoon", (2.7, 2.6, 2.2), 150, (0.5, 0.6, 1.0))]:
        ld = bpy.data.lights.new(nm, "POINT"); ld.energy = e; ld.color = col
        lo = bpy.data.objects.new(nm, ld); sc.collection.objects.link(lo); lo.location = loc
    L.finish("PrinceRoom", extra_views=VIEWS)
    bpy.data.objects["Ceiling"].hide_render = True
    L.render_previews("PrinceRoom_cut", [("cut", (0, -3.5, 7.5), (0, 3.2, 0.3))])
    print("OBJS:", sorted(o.name for o in bpy.data.objects if o.type in ("MESH", "EMPTY")))
