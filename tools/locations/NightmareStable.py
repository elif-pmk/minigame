"""NightmareStable — Kâbus 1: ahırın bozulmuş hali.

Kaynak plan `Stable.build()` ile aynen kurulur (aynı ölçüler, aynı işaretçiler), sonra bozulur:
  - Kâbus paleti (siyaha yakın ahşap, soluk/hastalıklı saman, mor toprak), gece.
  - Avlu boş: keçi/köpek yok; yerlerinde boş tasmalar/zincirler, yalak devrilmiş.
  - Koridor arka kapının ötesine uzar (y = 22..32.6): 3 sahte bölme çifti, alçalan tavan,
    karanlık uç duvar + yaratığın kaçtığı kara delik (MK_SpiderExit).
  - Örümcek ağları / ipek şeritler (NC_Web_*), bazı bölme kapıları ağla örülü.
  - Atlar soluk, başları yere eğik, sırtları çökük ("karabasan basmış"). Her atın sırtında MK_Perch_Horse_*.
  - Kemerli bölmedeki at ağla örtülü; kemer kan rengi çini şeritli.
  - ANNE (Mother_Stalled) kemerli bölmenin karşısındaki bölmede, sırtı koridora dönük, yemliğe iple bağlı.
  - Temizlik aletleri: Pitchfork, Lantern (tek sıcak renk), Broom, Bucket; pislik öbekleri Filth_01..08.
  - Örümcek yaratık: Spider_Root (boş, gövde altı merkez) > Spider_Body, Spider_Head, Spider_Leg_01..08,
    Spider_Forward (kökün yerel +Y'sinde 1 m). Başlangıçta Horse_01'in sırtında.

Blender koordinatları: Z yukarı, 1 birim = 1 m. Yerel +Y = Unity +Z (ileri).
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
import random

import bpy
from mathutils import Vector, Matrix

import loclib as L
import Stable as S

# ---------------------------------------------------------------- palet
CUSTOM_COLORS = {
    "nm_ground": (0.08, 0.07, 0.10),   # avlu dışı ölü toprak
    "nm_wood": (0.13, 0.10, 0.10),     # neredeyse siyah ahşap
    "nm_straw": (0.42, 0.41, 0.25),    # hastalıklı saman
}
FLAME = "nm_flame"

NM_MATS = {
    "ground": "nm_ground", "yard": "nm_violet", "road": "nm_violet",
    "stone": "stone_dark", "stone_dark": "stone_dark", "wood": "nm_wood", "wood_dark": "nm_dark",
    "roof": "nm_violet", "straw": "nm_straw", "leaf": "nm_dark", "water": "nm_dark",
    "arch": "nm_pale", "arch_trim": "nm_blood", "sack": "nm_pale", "accent": "nm_blood",
}
WEB = "nm_pale"
HORSE_C = "nm_pale"
HORSE_DARK = "nm_dark"
BRUISE = "nm_violet"

# ---------------------------------------------------------------- plan sabitleri
CH = S.CORR_HALF            # 1.6
IH = S.INNER_HALF           # 4.6
EXT_Y0 = S.BARN_L           # 22.0 — arka kapı
EXT_Y1 = 32.6               # uzantının dış ucu
EXT_STALL_YS = [24.5, 27.5, 30.5]
EXT_CEIL = [(22.0, 26.0, 3.6), (26.0, 29.0, 3.25), (29.0, 32.2, 2.9)]   # (y0, y1, tavan altı z)
HOLE = (0.9, 1.4, 2.6)      # uç duvardaki kara delik: yarı genişlik, z0, z1
TIE_BEAM_TOP = 3.57          # Stable bağ kirişi üstü (3.45 + 0.12)
TIE_BEAM_BOTTOM = 3.33

HORSE_X = CH - 0.1 + 1.55          # kaynakla aynı; sarkık baş yarım kapının üstünden koridora düşer
HORSE_BACK_Z = 1.40                 # çökük sırt üstü (ölçek 1)

MOTHER_POS = (3.55, 12.55)          # R2 bölmesi (kemerli L2'nin karşısı), yemliğe dönük
MANGER_X = IH - 0.25 - 0.225        # yemlik ön yüzü (x=4.125)

SPIDER_HIP_Z = 0.35

# Bölmeler: R2 artık annenin; Foal_02 boş R3'e taşındı. Tüm hayvanlar soluk.
def _nm_stalls():
    out = []
    for st in S.STALLS:
        d = dict(st)
        if d["id"] == "R2":
            d = dict(id="R2", side=1, y=d["y"], occupant=None, open_door=True)
        elif d["id"] == "R3":
            d = dict(id="R3", side=1, y=d["y"], occupant="foal", name="Foal_02", color=HORSE_C, open_door=True)
        elif d.get("occupant"):
            d["color"] = HORSE_C
        out.append(d)
    return out


# ---------------------------------------------------------------- geometri yardımcıları
_Z = Vector((0, 0, 1))


def _orient(o, p0, p1):
    d = Vector(p1) - Vector(p0)
    o.rotation_euler = _Z.rotation_difference(d.normalized()).to_euler()
    return o


def seg(p0, p1, r0, r1, mat, segments=6):
    """p0 -> p1 arası (konik) silindir."""
    p0, p1 = Vector(p0), Vector(p1)
    o = L.cyl("x", tuple((p0 + p1) / 2), r0, (p1 - p0).length, mat, segments=segments, radius_top=r1)
    return _orient(o, p0, p1)


def strand(p0, p1, r, mat=WEB):
    """İnce ipek tel (3 kenarlı prizma, 8 üçgen)."""
    return seg(p0, p1, r, r, mat, segments=3)


def ribbon(p0, p1, w, t, mat=WEB):
    p0, p1 = Vector(p0), Vector(p1)
    o = L.box("x", tuple((p0 + p1) / 2), (w, t, (p1 - p0).length + 0.02), mat)
    return _orient(o, p0, p1)


def web(center, u, v, radius, a0=0.0, a1=360.0, spokes=8, rings=3, rng=None, r=0.008):
    """Radyal örümcek ağı: (u, v) düzleminde merkezden ışınlar + halkalar. Döner: parça listesi."""
    rng = rng or random.Random(1)
    c, u, v = Vector(center), Vector(u).normalized(), Vector(v).normalized()
    full = abs(a1 - a0) >= 359.0
    n = spokes if full else spokes - 1
    angs = [math.radians(a0 + (a1 - a0) * i / spokes) for i in range(spokes + (0 if full else 1))]
    P = []
    tips = []
    for a in angs:
        rr = radius * rng.uniform(0.85, 1.1)
        p = c + (u * math.cos(a) + v * math.sin(a)) * rr
        tips.append(a)
        P.append(strand(c, p, r))
    for k in range(1, rings + 1):
        rk = radius * k / (rings + 0.4)
        pts = [c + (u * math.cos(a) + v * math.sin(a)) * rk * rng.uniform(0.9, 1.05) for a in angs]
        rng_pairs = range(len(pts)) if full else range(len(pts) - 1)
        for i in rng_pairs:
            P.append(strand(pts[i], pts[(i + 1) % len(pts)], r * 0.8))
    return P


def swag(p0, p1, sag, mat=WEB, n=4, w=0.035):
    """İki nokta arasında sarkan ipek şerit (katener yaklaşık)."""
    p0, p1 = Vector(p0), Vector(p1)
    pts = []
    for i in range(n + 1):
        t = i / n
        p = p0.lerp(p1, t)
        p.z -= sag * 4 * t * (1 - t)
        pts.append(p)
    return [ribbon(pts[i], pts[i + 1], w, 0.012, mat) for i in range(n)]


def _place(obj, loc, rot=(0, 0, 0), parent=None):
    obj.location = loc
    obj.rotation_euler = [math.radians(a) for a in rot]
    if parent is not None:
        obj.parent = parent
    return obj


def _bake(name, parts):
    """Parçaları birleştir, dönüşümleri mesh'e uygula; origin = (0,0,0) yerel."""
    return S._finalize(name, parts)


# ---------------------------------------------------------------- atlar
def _nm_horse_parts(s, c, dark, bruise):
    P = []

    def B(loc, size, mat_, rot=None):
        P.append(L.box("p", tuple(v * s for v in loc), tuple(v * s for v in size), mat_, rot=rot))

    def C(loc, r, h, mat_, seg_=6, rt=None, rot=None):
        P.append(L.cyl("p", tuple(v * s for v in loc), r * s, h * s, mat_, segments=seg_,
                       radius_top=None if rt is None else rt * s, rot=rot))

    # gövde: arka + çökük orta + ön; sırt ortası ezik, morarmış
    B((-0.52, 0, 1.25), (0.56, 0.55, 0.62), c)
    B((0.0, 0, 1.17), (0.52, 0.56, 0.46), c)
    B((0.52, 0, 1.25), (0.56, 0.55, 0.62), c)
    B((0.58, 0, 1.25), (0.44, 0.6, 0.64), c)                  # göğüs
    B((0.0, 0, 1.405), (0.5, 0.44, 0.03), bruise)             # ezilme izi
    B((-0.3, 0, 1.565), (0.16, 0.5, 0.02), bruise)
    # bacaklar hafif açık (titrek duruş)
    for lx in (-0.6, 0.6):
        for ly in (-0.2, 0.2):
            C((lx, ly, 0.5), 0.085, 1.0, c, rt=0.065, rot=(math.copysign(4, ly), 0, 0))
            C((lx, ly * 1.05, 0.06), 0.09, 0.12, dark)
    # boyun yatay uzanmış, baş yarım kapının üstünden cansız sarkıyor
    B((1.18, 0, 1.56), (0.3, 0.27, 0.92), c, rot=(0, 82, 0))
    B((1.16, 0, 1.69), (0.09, 0.09, 0.85), dark, rot=(0, 82, 0))      # yele
    B((1.72, 0, 1.31), (0.6, 0.25, 0.27), c, rot=(0, 79, 0))         # baş
    B((1.775, 0, 1.03), (0.12, 0.21, 0.17), dark, rot=(0, 79, 0))    # burun
    for ey in (-0.08, 0.08):
        C((1.6, ey, 1.74), 0.04, 0.14, c, seg_=4, rt=0.0, rot=(0, -60, 0))  # sarkık kulak
    B((-0.86, 0, 0.95), (0.11, 0.11, 0.8), dark, rot=(0, 4, 0))    # sarkık kuyruk
    return P


def _make_horse(name, kind, loc, rot_z):
    s = 1.0 if kind == "horse" else 0.62
    parts = _nm_horse_parts(s, HORSE_C, HORSE_DARK, BRUISE)
    return S._finalize(name, parts, (loc[0], loc[1], 0.0), rot_z, pre=S._FACE_Y)


def _rebuild_horses(out, stalls):
    """Kaynak atları sil, kâbus atlarını aynı isimle kur. Döner: {at adı: (x, y, rot_z)}."""
    placed = {}
    for st in stalls:
        occ = st.get("occupant")
        if occ not in ("horse", "foal"):
            continue
        name = st["name"]
        old = bpy.data.objects.get(name)
        if old is not None:
            bpy.data.objects.remove(old, do_unlink=True)
        sx, y = st["side"], st["y"]
        if occ == "horse":
            ax, ay = sx * HORSE_X, y
        else:
            ax, ay = sx * (CH + 0.35 + 0.96), y + 0.6
        face = 90 * sx
        out[name] = _make_horse(name, occ, (ax, ay), face)
        placed[name] = (ax, ay, face)
    return placed


# ---------------------------------------------------------------- uzatılmış koridor
def _build_extension():
    P = []
    hw = S.BARN_W / 2
    xw = hw - S.WALL_T / 2
    ly = EXT_Y1 - EXT_Y0
    cy = (EXT_Y0 + EXT_Y1) / 2
    P.append(L.box("e", (0, cy, 0.0), (S.BARN_W - 0.1, ly, 0.08), S.m("stone_dark")))
    for sx in (-1, 1):
        P.append(L.box("e", (sx * xw, cy, 0.6), (S.WALL_T + 0.1, ly, 1.2), S.m("stone")))
        P.append(L.box("e", (sx * xw, cy, 2.4), (S.WALL_T, ly, 2.4), S.m("wood")))
        for py in (EXT_Y0 + 3.0, EXT_Y0 + 6.5, EXT_Y1 - 0.1):
            P.append(L.box("e", (sx * (hw + 0.04), py, 2.4), (0.14, 0.22, 2.4), S.m("wood_dark")))
    # tavan: düz levha + giderek alçalan asma tavanlar (koridor daralıyor hissi)
    P.append(L.box("e", (0, cy, 3.68), (S.BARN_W - 0.4, ly - 0.2, 0.16), S.m("wood_dark")))
    for y0, y1, z in EXT_CEIL[1:]:
        P.append(L.box("e", (0, (y0 + y1) / 2, (z + 3.62) / 2), (S.BARN_W - 0.8, y1 - y0, 3.62 - z), S.m("wood_dark")))
    for y0, y1, z in EXT_CEIL:
        P.append(L.box("e", (0, y0 + 0.15, z - 0.12), (S.BARN_W - 0.8, 0.2, 0.24), S.m("wood_dark")))
    # dış çatı
    P.append(L.gable_roof("e", (0, cy, S.EAVE_H), (S.BARN_W, ly, S.RIDGE_RISE * 0.85), S.m("roof"), overhang=0.3))
    # uç duvar (karanlık), üstte kara delik
    ey = EXT_Y1 - S.WALL_T / 2
    hx, hz0, hz1 = HOLE
    zt = EXT_CEIL[-1][2] + 0.75
    P.append(L.box("e", (0, ey, hz0 / 2), (S.BARN_W, S.WALL_T, hz0), "nm_dark"))
    P.append(L.box("e", (0, ey, (hz1 + zt) / 2), (S.BARN_W, S.WALL_T, zt - hz1), "nm_dark"))
    for sx in (-1, 1):
        P.append(L.box("e", (sx * (hx + (hw - hx) / 2), ey, (hz0 + hz1) / 2), (hw - hx, S.WALL_T, hz1 - hz0), "nm_dark"))
    P.append(L.box("e", (0, EXT_Y1 + 0.5, (hz0 + hz1) / 2), (2 * hx + 0.4, 1.0, hz1 - hz0 + 0.4), "nm_dark"))  # delik arkası
    # dış alınlık
    g = L.prism("e", [(-hw, 0), (hw, 0), (0, S.RIDGE_RISE * 0.85)], 0.0, S.WALL_T, S.m("wood"))
    g.rotation_euler = (math.radians(90), 0, 0)
    g.location = (0, EXT_Y1, S.EAVE_H)
    P.append(g)
    return _bake("Extension_Structure", P)


def _ceil_at(y):
    for y0, y1, z in EXT_CEIL:
        if y0 <= y < y1:
            return z
    return EXT_CEIL[-1][2]


def _build_extension_stalls():
    """Aynı bölme ritmini tekrarlayan sahte bölmeler (içleri boş, kapılar kapalı)."""
    P = []
    straw = []
    bounds = [y - S.STALL_W / 2 for y in EXT_STALL_YS] + [EXT_STALL_YS[-1] + S.STALL_W / 2 - 0.2]
    for sx in (-1, 1):
        x = sx * CH
        for by in bounds:
            h = _ceil_at(by) - 0.05
            P.append(L.box("s", (x, by, h / 2), (0.18, 0.18, h), S.m("wood_dark")))
            P.append(L.box("s", (sx * (CH + IH) / 2, by, 0.9), (IH - CH, 0.1, 1.8), S.m("wood")))
            P.append(L.box("s", (sx * (CH + IH) / 2, by, 1.83), (IH - CH, 0.14, 0.08), S.m("wood_dark")))
        for y in EXT_STALL_YS:
            z = _ceil_at(y)
            P.append(L.box("s", (x, y, z - 0.3), (0.2, S.STALL_W + 0.2, 0.24), S.m("wood_dark")))
            cx = sx * (CH + IH) / 2
            straw.append(L.box("st", (cx, y, 0.06), (IH - CH - 0.05, S.STALL_W - 0.12, 0.04), S.m("straw")))
            P.append(L.box("s", (sx * (IH - 0.25), y + 0.7, 0.85), (0.45, 0.9, 0.3), S.m("wood_dark")))
            y0 = y - S.STALL_W / 2 + 0.09
            P.append(L.box("s", (x, y0 + 0.7, S.HALF_DOOR_H / 2), (0.1, 1.4, S.HALF_DOOR_H), S.m("wood")))
            P.append(L.box("s", (x, y0 + 0.7, S.HALF_DOOR_H), (0.16, 1.4, 0.08), S.m("wood_dark")))
            P.append(L.box("s", (x, y0 + 2.1, S.HALF_DOOR_H / 2 + 0.05), (0.08, 1.4, S.HALF_DOOR_H - 0.1), S.m("wood")))
    return _bake("Extension_Stalls", P + straw)


# ---------------------------------------------------------------- ağlar
def _build_webs(placed):
    rng = random.Random(7)
    X, Y, Zv = (1, 0, 0), (0, 1, 0), (0, 0, 1)
    ceiling, strands, doors = [], [], []
    # çatı makası üçgenlerinde ağlar (bağ kirişi + mahya dikmesi arası)
    for i, ty in enumerate([4.5, 7.5, 10.5, 13.5, 16.5, 19.8]):
        sx = 1 if i % 2 == 0 else -1
        ceiling += web((sx * 0.08, ty, TIE_BEAM_TOP), (sx, 0, 0), Zv, 1.3, 0, 90, spokes=5, rings=2, rng=rng)
    # bölme dikmesi tepelerinde köşe ağları (koridor kirişi altı)
    for sx, by in [(-1, 7.5), (1, 10.5), (-1, 13.5), (1, 16.5), (-1, 4.5), (1, 4.5)]:
        ceiling += web((sx * CH, by, 3.18), Y, Zv, 0.75, 180, 270, spokes=4, rings=2, rng=rng)
    # kirişler arası sarkan ipek şeritler (koridor üstünde çapraz)
    for y0, y1, x0, x1, sag in [(4.5, 7.5, -1.4, 0.9, 0.7), (7.5, 10.5, 1.2, -0.6, 0.55),
                                (10.5, 13.5, -0.8, 1.4, 0.8), (13.5, 16.5, 1.3, -1.2, 0.6),
                                (16.5, 19.8, -1.0, 0.4, 0.5), (1.5, 4.5, 0.8, -1.3, 0.6)]:
        ceiling += swag((x0, y0, TIE_BEAM_BOTTOM), (x1, y1, TIE_BEAM_BOTTOM), sag)
    # kirişlerden sarkan teller + bazılarının ucunda koza
    for ty in [1.5, 4.5, 7.5, 10.5, 13.5, 16.5, 19.8]:
        for k in range(3):
            x = rng.uniform(-4.2, 4.2)
            inside = abs(x) < CH + 0.2
            ln = rng.uniform(0.5, 1.2) if inside else rng.uniform(0.9, 2.0)
            top = (x, ty + rng.uniform(-0.05, 0.05), TIE_BEAM_BOTTOM)
            bot = (x + rng.uniform(-0.1, 0.1), ty + rng.uniform(-0.15, 0.15), TIE_BEAM_BOTTOM - ln)
            strands.append(strand(top, bot, 0.012))
            if k == 0 or (not inside and k == 1):
                strands.append(L.sphere("c", bot, 0.13, WEB, scale=(0.7, 0.7, 1.4), segments=6, rings=4))
    # uzantıda yoğun ağ
    for y0, y1, z in EXT_CEIL:
        for sx in (-1, 1):
            ceiling += web((sx * (IH - 0.05), y0 + 0.3, z - 0.05), (-sx, 0, 0), (0, 0, -1), 1.1, 0, 90,
                           spokes=4, rings=2, rng=rng)
    for y in (23.5, 26.5, 29.5, 31.5):
        z = _ceil_at(y)
        x = rng.uniform(-1.2, 1.2)
        strands.append(strand((x, y, z), (x, y, z - rng.uniform(0.6, 1.1)), 0.012))
    # ağla örülü bölme kapıları: Foal_01'in açık bölmesi + uzantıdaki sahte bölmeler
    door_webs = [(-1, 9.7, 1.5, 1.05), (1, 15.7, 1.9, 0.8)]          # (side, y, z, r)
    door_webs += [(-1, 24.5, 2.0, 0.95), (1, 24.5, 2.0, 0.95), (-1, 27.5, 1.9, 0.95),
                  (1, 30.5, 1.75, 0.85), (-1, 30.5, 1.75, 0.85)]
    for sx, y, z, r in door_webs:
        doors += web((sx * (CH + 0.04), y, z), Y, Zv, r, 0, 360, spokes=7, rings=2, rng=rng)
    return [_bake("NC_Web_Ceiling", ceiling), _bake("NC_Web_Strands", strands), _bake("NC_Web_Doors", doors)]


def _build_shroud(stalls):
    """Kemerli bölmedeki hareketsiz atın üstü ağ kozası."""
    st = next(s for s in stalls if s.get("arch"))
    sx, y = st["side"], st["y"]
    cx = sx * (IH - 1.3)
    rng = random.Random(3)
    P = [L.sphere("w", (cx, y + 0.15, 0.32), 1.0, WEB, scale=(0.7, 1.1, 0.42), segments=10, rings=6)]
    for i in range(7):
        a = rng.uniform(0, math.tau)
        base = (cx + math.cos(a) * 0.6, y + 0.15 + math.sin(a) * 0.95, 0.15)
        top = (cx + rng.uniform(-1.2, 1.2), y + rng.choice((-1.5, 1.5)), TIE_BEAM_BOTTOM)
        P.append(strand(base, top, 0.012))
    P += web((cx, y - 1.45, 1.4), (sx, 0, 0), (0, 0, 1), 1.0, 0, 360, spokes=6, rings=2, rng=rng)
    return _bake("NC_Web_Shroud", P)


# ---------------------------------------------------------------- avlu: boş tasmalar
def _build_leashes():
    P = []
    rng = random.Random(11)
    for a in S.YARD_ANIMALS:
        x, y = a["pos"]
        dog = a["kind"] == "dog"
        ang = math.radians(a["rot"])
        sx, sy = x - math.sin(ang) * 1.3, y - math.cos(ang) * 1.3   # kazık, hayvanın arkasında
        P.append(L.cyl("k", (sx, sy, 0.22), 0.05, 0.44, "nm_dark", segments=5, radius_top=0.03))
        # zincir/ip kazıktan yere sarkıp tasmaya uzanır
        cx, cy = x + rng.uniform(-0.2, 0.2), y + rng.uniform(-0.2, 0.2)
        n = 6
        for i in range(n):
            t0, t1 = i / n, (i + 1) / n
            p0 = (sx + (cx - sx) * t0, sy + (cy - sy) * t0, 0.4 * (1 - t0) ** 2 + 0.03)
            p1 = (sx + (cx - sx) * t1, sy + (cy - sy) * t1, 0.4 * (1 - t1) ** 2 + 0.03)
            if dog:
                o = L.box("c", tuple((Vector(p0) + Vector(p1)) / 2), (0.05 if i % 2 else 0.015, 0.015 if i % 2 else 0.05,
                                                                       (Vector(p1) - Vector(p0)).length), "iron")
                _orient(o, p0, p1)
                P.append(o)
            else:
                P.append(strand(p0, p1, 0.018, "nm_straw"))
        # boş tasma: yerde yatan halka
        rr = 0.13 if dog else 0.11
        for k in range(6):
            a0, a1 = k / 6 * math.tau, (k + 1) / 6 * math.tau
            p0 = (cx + math.cos(a0) * rr, cy + math.sin(a0) * rr, 0.03)
            p1 = (cx + math.cos(a1) * rr, cy + math.sin(a1) * rr, 0.03)
            o = L.box("t", tuple((Vector(p0) + Vector(p1)) / 2), (0.05, 0.015, (Vector(p1) - Vector(p0)).length + 0.02),
                      "nm_blood" if dog else "nm_straw")
            _orient(o, p0, p1)
            P.append(o)
    return _bake("NC_Yard_EmptyLeashes", P)


def _tip_trough(out):
    t = out.get("Trough")
    if t is None:
        return
    t.rotation_euler = (math.radians(100), 0, math.radians(18))
    t.location.z = 0.36


# ---------------------------------------------------------------- anne
def _build_mother():
    """Yerel +Y'ye bakar, pivot ayak dibi. Başı öne eğik, bilekleri önde birleşik."""
    P = []
    dress, scarf, skin = "cloth_cream", "nm_pale", "skin"
    P.append(L.cyl("m", (0, 0, 0.38), 0.36, 0.76, dress, segments=8, radius_top=0.24))
    P.append(L.cyl("m", (0, 0, 0.88), 0.24, 0.24, dress, segments=8, radius_top=0.165))
    P.append(L.cyl("m", (0, 0, 1.15), 0.165, 0.3, dress, segments=8, radius_top=0.185))
    P.append(L.box("m", (0, -0.01, 1.31), (0.38, 0.18, 0.08), dress))
    P.append(ribbon((0, -0.06, 1.5), (0, -0.2, 0.8), 0.32, 0.05, scarf))     # sırta inen uzun örtü
    for sx in (-1, 1):
        P.append(seg((sx * 0.2, 0.0, 1.3), (sx * 0.12, 0.12, 1.05), 0.065, 0.055, dress))
        P.append(seg((sx * 0.12, 0.12, 1.05), (sx * 0.045, 0.25, 0.88), 0.055, 0.045, dress))
        P.append(L.box("m", (sx * 0.04, 0.27, 0.84), (0.06, 0.05, 0.1), skin))
    P.append(L.cyl("m", (0, 0.05, 1.4), 0.05, 0.12, skin, segments=6, rot=(25, 0, 0)))
    P.append(L.sphere("m", (0, 0.13, 1.45), 0.105, skin, scale=(0.9, 1.0, 1.15), segments=8, rings=5, rot=(35, 0, 0)))
    P.append(L.sphere("m", (0, 0.09, 1.49), 0.125, scarf, scale=(1.0, 1.0, 1.12), segments=8, rings=5, rot=(35, 0, 0)))
    P.append(L.cyl("m", (0, -0.03, 1.28), 0.22, 0.3, scarf, segments=8, radius_top=0.1))
    return S._finalize("Mother_Stalled", P, (MOTHER_POS[0], MOTHER_POS[1], 0.0), -90)


def _build_mother_ropes():
    mx, my = MOTHER_POS
    # anne +X'e bakıyor: yerel (lx, ly, z) -> dünya (mx + ly, my - lx, z)
    nc = Vector((mx + 0.06, my, 1.37))          # boyun merkezi
    wrists = (mx + 0.28, my, 0.86)
    ring = Vector((MANGER_X - 0.02, my - 0.25, 0.97))
    P = []
    # boynu saran ilmek (arkadan görünür), ilmekten yemlik halkasına gergin ip
    pts = [nc + Vector((math.cos(a) * 0.15, math.sin(a) * 0.15, 0.02 * math.sin(a))) for a in
           [k / 7 * math.tau for k in range(7)]]
    for i in range(7):
        P.append(strand(pts[i], pts[(i + 1) % 7], 0.022, "nm_straw"))
    knot = nc + Vector((0.1, -0.11, 0.0))
    P.append(strand(knot, ring + Vector((0, 0, 0.03)), 0.022, "nm_straw"))
    P.append(strand(wrists, ring + Vector((0, 0.05, -0.04)), 0.02, "nm_straw"))
    P.append(L.box("r", tuple(ring), (0.03, 0.12, 0.12), "iron"))   # yemlik halkası
    return _bake("NC_Rope_Mother", P)


# ---------------------------------------------------------------- temizlik aletleri
def _build_pitchfork(name, loc, rot):
    """Dik modellenmiş yaba; origin sapın ortası."""
    P = [L.cyl("y", (0, 0, 0), 0.022, 1.5, S.m("wood"), segments=6),
         L.box("y", (0, 0, 0.78), (0.3, 0.04, 0.05), "iron")]
    for dx in (-0.13, 0.0, 0.13):
        P.append(L.cyl("y", (dx, 0, 0.97), 0.014, 0.36, "iron", segments=4, radius_top=0.003))
    obj = _bake(name, P)
    return _place(obj, loc, rot)


def _build_lantern(name, loc):
    """Fener; origin taban merkezi. Alev emission'lı (sahnedeki tek sıcak renk)."""
    P = [L.box("l", (0, 0, 0.02), (0.2, 0.2, 0.04), "iron"),
         L.cyl("l", (0, 0, 0.13), 0.05, 0.15, FLAME, segments=6, radius_top=0.0),
         L.sphere("l", (0, 0, 0.08), 0.045, FLAME, segments=6, rings=4),
         L.cyl("l", (0, 0, 0.35), 0.13, 0.1, "iron", segments=8, radius_top=0.03),
         L.box("l", (0, 0, 0.5), (0.12, 0.015, 0.015), "iron")]
    for dx in (-0.085, 0.085):
        for dy in (-0.085, 0.085):
            P.append(L.box("l", (dx, dy, 0.17), (0.02, 0.02, 0.27), "iron"))
    for dx in (-0.06, 0.06):
        P.append(L.box("l", (dx, 0, 0.45), (0.015, 0.015, 0.1), "iron"))
    obj = _bake(name, P)
    return _place(obj, loc)


def _build_broom(name, loc, rot):
    P = [L.cyl("b", (0, 0, 0.1), 0.022, 1.3, S.m("wood"), segments=6),
         L.cyl("b", (0, 0, -0.68), 0.16, 0.38, S.m("straw"), segments=6, radius_top=0.05)]
    return _place(_bake(name, P), loc, rot)


def _build_bucket(name, loc):
    P = [L.cyl("k", (0, 0, 0.16), 0.15, 0.32, S.m("wood_dark"), segments=8, radius_top=0.18),
         L.cyl("k", (0, 0, 0.29), 0.165, 0.02, "nm_violet", segments=8),
         L.box("k", (0, 0, 0.42), (0.36, 0.015, 0.015), "iron")]
    for dx in (-0.175, 0.175):
        P.append(L.box("k", (dx, 0, 0.37), (0.015, 0.015, 0.12), "iron"))
    return _place(_bake(name, P), loc)


FILTH_POS = [(-1.15, 6.3), (1.2, 6.5), (-0.3, 8.0), (1.15, 9.3),
             (0.5, 11.2), (-1.2, 15.1), (0.7, 17.4), (-0.5, 19.0)]


def _build_filth(i, x, y, rng):
    P = []
    for k in range(3):
        r = rng.uniform(0.14, 0.26)
        mat_ = ("nm_dark", "nm_violet", WEB)[k]
        P.append(L.sphere("f", (rng.uniform(-0.18, 0.18), rng.uniform(-0.18, 0.18), 0.02 + 0.015 * k), r, mat_,
                          scale=(1.2, 1.0, 0.28 if k < 2 else 0.18), segments=6, rings=4,
                          rot=(0, 0, rng.uniform(0, 90))))
    return _place(_bake(f"Filth_{i:02d}", P), (x, y, 0.0), (0, 0, rng.uniform(0, 360)))


# ---------------------------------------------------------------- örümcek yaratık
# Yerel uzay: kök = gövdenin alt merkezi, ileri = +Y. Bacaklar 01-04 sol (-X), 05-08 sağ (+X), önden arkaya.
LEG_ANGLES = [35, 72, 108, 148]            # ileriden (+Y) sapma, derece
LEG_HIP_Y = [0.40, 0.25, 0.10, -0.05]
LEG_HIP_X = 0.26
KNEE = (0.45, 1.2)                       # kalçaya göre (dışa, yukarı)
ANKLE = (0.85, -0.6)


def _leg_parts():
    """Kalça = origin, bacak yerel +X boyunca dışa uzanır."""
    sk = "skin"
    K = (KNEE[0], 0, KNEE[1])
    A = (ANKLE[0], 0, ANKLE[1])
    P = [L.sphere("g", (0, 0, 0), 0.115, "nm_flesh", segments=6, rings=4),
         seg((0, 0, 0), K, 0.115, 0.085, sk),
         L.sphere("g", K, 0.092, sk, segments=6, rings=4),
         seg(K, Vector(K).lerp(Vector(A), 0.35), 0.085, 0.1, sk),      # baldır şişkinliği
         seg(Vector(K).lerp(Vector(A), 0.35), A, 0.1, 0.05, sk),
         L.box("g", (A[0] - 0.01, 0, A[2] - 0.05), (0.11, 0.1, 0.09), sk),            # topuk
         L.box("g", (A[0] + 0.1, 0, A[2] - 0.075), (0.24, 0.11, 0.05), sk)]          # taban
    for dy in (-0.035, 0.0, 0.035):
        P.append(L.box("g", (A[0] + 0.245, dy, A[2] - 0.08), (0.05, 0.028, 0.035), sk))  # ayak parmakları
    return P


def _build_spider(loc, rot_z):
    root = L.empty("Spider_Root", loc, rot=(0, 0, rot_z))
    root.empty_display_size = 0.5
    out = {"Spider_Root": root}
    # gövde: göğüs + şişkin karın + sırtta koyu yumrular
    B = [L.sphere("b", (0, 0.2, 0.30), 0.32, "nm_dark", scale=(1.0, 1.1, 0.85), segments=10, rings=6),
         L.sphere("b", (0, -0.45, 0.50), 0.45, "nm_flesh", scale=(1.0, 1.15, 0.92), segments=10, rings=7)]
    for k, yy in enumerate((-0.2, -0.45, -0.7)):
        B.append(L.sphere("b", (0, yy, 0.9 - 0.06 * abs(k - 1)), 0.08, "nm_dark", scale=(1.6, 1.0, 0.5), segments=6, rings=4))
    body = _bake("Spider_Body", B)
    body.parent = root
    out["Spider_Body"] = body
    # baş: insan kafası, yüz silik (pivot boyun)
    H = [L.sphere("h", (0, 0.16, 0.12), 0.24, "nm_pale", scale=(0.82, 0.9, 1.05), segments=10, rings=7),
         L.sphere("h", (0, 0.13, -0.05), 0.12, "nm_pale", scale=(1.0, 1.1, 0.8), segments=6, rings=4),   # çene
         L.box("h", (0, 0.37, 0.10), (0.05, 0.07, 0.1), "nm_pale", rot=(-15, 0, 0)),                   # burun
         L.box("h", (0, 0.335, 0.0), (0.1, 0.03, 0.045), "nm_dark")]                                     # ağız
    for sx in (-1, 1):
        H.append(L.sphere("h", (sx * 0.075, 0.325, 0.17), 0.052, "nm_dark", scale=(1.2, 0.55, 0.85), segments=6, rings=4))
    head = _bake("Spider_Head", H)
    head.location = (0, 0.5, 0.35)
    head.parent = root
    out["Spider_Head"] = head
    # bacaklar
    idx = 1
    for sx in (-1, 1):
        for th, hy in zip(LEG_ANGLES, LEG_HIP_Y):
            t = math.radians(th)
            d = (sx * math.sin(t), math.cos(t))
            phi = math.degrees(math.atan2(d[1], d[0]))
            leg = S._finalize(f"Spider_Leg_{idx:02d}", _leg_parts(), (sx * LEG_HIP_X, hy, SPIDER_HIP_Z), phi)
            leg.parent = root
            out[leg.name] = leg
            idx += 1
    fwd = L.empty("Spider_Forward", (0, 1.0, 0), parent=root)
    out["Spider_Forward"] = fwd
    return out


# ---------------------------------------------------------------- ana giriş
def build():
    """Kâbus ahırını kurar (L.reset() sonrası çağır). Döner: {isim: nesne}."""
    for n, c in CUSTOM_COLORS.items():
        L.mat(n, c)
    L.mat(FLAME, (1.0, 0.55, 0.18), emission=8.0)
    stalls = _nm_stalls()
    # avlu hayvanları yalnızca kaynak işaretçileri (MK_Feed_*) üretilsin diye kurulur, hemen silinir
    yard = [dict(a, color=HORSE_C) for a in S.YARD_ANIMALS]
    out = S.build(mats=NM_MATS, stalls=stalls, yard_animals=yard, animals=True)

    # avlu: sevilen hayvanlar gitmiş (işaretçileri kalır)
    for a in S.YARD_ANIMALS:
        o = out.pop(a["name"], None)
        if o is not None:
            bpy.data.objects.remove(o, do_unlink=True)
    out["NC_Yard_EmptyLeashes"] = _build_leashes()
    _tip_trough(out)

    # atlar: karabasan basmış
    placed = _rebuild_horses(out, stalls)
    for i, n in enumerate(["Horse_01", "Horse_02", "Horse_03", "Horse_04"]):
        x, y, r = placed[n]
        L.marker(f"MK_Perch_{n}", (x, y, HORSE_BACK_Z), rot_z=r)

    # uzatılmış koridor + ağlar
    for o in (_build_extension(), _build_extension_stalls(), _build_shroud(stalls)):
        out[o.name] = o
    for o in _build_webs(placed):
        out[o.name] = o

    # anne
    out["Mother_Stalled"] = _build_mother()
    out["NC_Rope_Mother"] = _build_mother_ropes()
    L.marker("MK_View_Mother", (0.75, MOTHER_POS[1] - 0.55, 0.0), rot_z=-90)

    # temizlik aletleri + pislik
    pf_loc = (-2.4, S.BARN_L - S.WALL_T - 0.26, 0.755)
    out["Pitchfork"] = _build_pitchfork("Pitchfork", pf_loc, (-12, 0, 0))
    L.marker("MK_PitchforkPickup", pf_loc, rot_z=0)
    ln_loc = (3.6, 19.5, 0.945)
    out["Lantern"] = _build_lantern("Lantern", ln_loc)
    L.marker("MK_LanternPickup", ln_loc, rot_z=0)
    out["Broom"] = _build_broom("Broom", (2.0, S.BARN_L - S.WALL_T - 0.24, 0.85), (-10, 0, 0))
    out["Bucket"] = _build_bucket("Bucket", (-0.9, 17.9, 0.04))
    rng = random.Random(5)
    for i, (x, y) in enumerate(FILTH_POS, 1):
        o = _build_filth(i, x, y, rng)
        out[o.name] = o

    # yaratık kiriş noktaları + kaçış
    for i, (x, y) in enumerate([(1.5, 7.5), (-1.5, 13.5), (1.5, 19.8)], 1):
        L.marker(f"MK_Perch_Beam_{i:02d}", (x, y, TIE_BEAM_TOP), rot_z=90 if x > 0 else -90)
    L.marker("MK_SpiderExit", (0.0, EXT_Y1 - 0.2, HOLE[1]), rot_z=0)

    # örümcek: Horse_01'in sırtında
    hx, hy, hr = placed["Horse_01"]
    out.update(_build_spider((hx, hy, HORSE_BACK_Z), hr))
    return out


def _preview_lights():
    """Yalnızca önizleme için (LIGHT tipi FBX'e gitmez): soğuk, sönük koridor ışıkları + fener sıcaklığı."""
    def pl(name, loc, energy, color):
        d = bpy.data.lights.new(name, "POINT")
        d.energy = energy
        d.color = color
        d.shadow_soft_size = 0.4
        o = bpy.data.objects.new(name, d)
        bpy.context.scene.collection.objects.link(o)
        o.location = loc
    for i, ly in enumerate(S.LIGHT_YS):
        pl(f"PrevCold{i}", (0.0, ly, 3.0), 140, (0.6, 0.65, 1.0))
    pl("PrevExt", (0.0, 25.0, 2.8), 40, (0.6, 0.6, 1.0))
    pl("PrevLantern", (3.6, 19.5, 1.25), 60, (1.0, 0.6, 0.25))


EXTRA_VIEWS = [
    ("overview", (24, -34, 22), (0, -2, 1)),
    ("spawn", (0, 20.5, 1.6), (0, 4, 1.4)),
    ("ext", (0, 18.5, 1.6), (0, 32, 1.4)),
    ("mother", (0.75, 12.0, 1.6), (3.6, 12.6, 1.1)),
    ("arch", (1.0, 9.6, 1.6), (-2.6, 12.0, 1.0)),
    ("spider", (1.3, 8.6, 1.6), (-3.0, 6.0, 2.0)),
    ("spider_close", (1.0, 6.0, 2.4), (-3.05, 6.0, 1.9)),
    ("horses", (0.3, 4.2, 1.6), (3.0, 8.0, 1.0)),
    ("yard", (0.5, -0.8, 1.6), (-7, -10, 0.6)),
]

if __name__ == "__main__":
    L.reset()
    build()
    if "--nolights" not in sys.argv:
        _preview_lights()
    L.finish("NightmareStable", extra_views=EXTRA_VIEWS, night=True, budget=45000)
