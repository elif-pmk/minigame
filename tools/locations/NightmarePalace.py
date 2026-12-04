"""NightmarePalace — Kâbus 2: harem koridorunun bozulmuş hali + ağabey-örümcek yaratık.

Kaynak plan `HaremCorridor.build()` ile aynen kurulur (aynı oda/koridor/işaretçiler), üstüne bozulmalar eklenir:
  * kâbus paleti (mat_map), hasta yeşil fener alevleri, kan rengi şadırvan suyu
  * sarkık/eğik kemer kaplamaları, koridor boyunca alçalan tavan kütleleri + sarkıtlar
  * duvarlardan uzanan kaburgalar ve parmaklar
  * örümcek ağları (NC_Web_*), tavandan sarkan kozalar (Cocoon_01..06)
  * sedirlerde duvara dönük kefenli figürler (Shroud_01..03), devrilmiş + büyümüş tahta at
  * animasyona uygun parçalı yaratık (Spider_Root > Spider_Body / Spider_Head / Spider_Leg_01..08)

Yaratık: model yerel +Y'ye (Unity +Z = transform.forward) bakar; Spider_Root başlangıçta Z etrafında 180°
döndürülmüştür (kol A boyunca güneye, oyuncuya bakar). Spider_Forward boş nesnesi yüzün önünü işaretler.
Bacaklar: 01..04 sağ (+X yerel) önden arkaya, 05..08 sol önden arkaya; her bacağın pivotu kalça noktası.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
import random

import bpy
import bmesh
from mathutils import Vector, Matrix

import loclib as L
import HaremCorridor as H

NAME = "NightmarePalace"
CEIL = H.WALL_H  # 3.6

NM_MAP = {
    "plaster": "nm_pale",
    "stone_light": "nm_violet",
    "wood_light": "wood_dark",
    "wood_dark": "nm_dark",
    "tile_turquoise": "nm_blood",
    "tile_cobalt": "nm_blood",
    "roof_tile": "nm_flesh",
    "cloth_red": "nm_rug",
    "cloth_blue": "nm_blood",
    "cloth_green": "nm_dark",
    "cloth_cream": "nm_pale",
    "grass": "nm_rot",
    "gold": "nm_brass",
    "glow": "nm_glow",
    "mirror": "nm_dark",
}

SPIDER_START = (0.0, 25.0, 0.0)          # kol A ile kol B'nin birleştiği köşe
SAFE_ZONE = (0.0, 1.6, 0.0)              # giriş kapısının içi
PATROL = [(0.0, 5.0), (0.0, 11.0), (0.0, 19.0), (4.5, 25.5), (10.5, 25.5), (17.0, 25.5),
          (5.5, 10.8), (10.6, 18.0)]     # 01-06 koridor, 07-08 avlu
SIBLING_HIDES = ["MK_Hide_01", "MK_Hide_07", "MK_Hide_10", "MK_Hide_11", "MK_Hide_12"]
COCOON_HIDES = ["MK_Hide_01", "MK_Hide_05", "MK_Hide_08", "MK_Hide_10", "MK_Hide_13", "MK_Hide_14"]
COCOON_OFFSET = {"MK_Hide_10": (0.05, 0.0), "MK_Hide_14": (0.35, 0.0)}

HIDE = {h["id"]: h for h in H.HIDE_SPOTS}
RNG = random.Random(7)


def _mats():
    L.mat("nm_rug", (0.22, 0.03, 0.04))
    L.mat("nm_glow", (0.45, 0.95, 0.55), emission=3.0)
    L.mat("nm_brass", (0.33, 0.27, 0.13), roughness=0.6, metallic=0.4)
    L.mat("nm_rot", (0.13, 0.14, 0.09))
    L.mat("nm_web", (0.78, 0.77, 0.72), roughness=1.0, emission=0.25)
    L.mat("nm_bone", (0.80, 0.75, 0.62))
    L.mat("nm_safe", (1.0, 0.76, 0.48), emission=1.2)


# ---------------------------------------------------------------- geometri yardımcıları
def tube(mb, p0, p1, r0, r1, m, sides=6, h0=None, h1=None, rect=False, caps=True):
    """p0 -> p1 arası konik prizma (MB içine). rect=True: dikdörtgen kesit (r=yarı genişlik, h=yarı yükseklik).
    caps=False: uç kapakları yok (eklem içinde/duvara gömülü kalan uçlar için; üçgen tasarrufu)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    if d.length < 1e-5:
        return
    d.normalize()
    a = Vector((0, 0, 1)) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    n1 = d.cross(a).normalized()
    n2 = d.cross(n1).normalized()
    h0 = r0 if h0 is None else h0
    h1 = r1 if h1 is None else h1

    def cap(p, r, h):
        if rect:
            return [tuple(p + n1 * (r * sx) + n2 * (h * sy)) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
        return [tuple(p + n1 * (r * math.cos(2 * math.pi * k / sides)) + n2 * (h * math.sin(2 * math.pi * k / sides)))
                for k in range(sides)]

    if caps:
        mb.solid(cap(p0, r0, h0), cap(p1, r1, h1), m)
        return
    mi = mb._mi(m)
    a = [mb.bm.verts.new(p) for p in cap(p0, r0, h0)]
    b = [mb.bm.verts.new(p) for p in cap(p1, r1, h1)]
    n = len(a)
    for i in range(n):
        j = (i + 1) % n
        f = mb.bm.faces.new([a[i], a[j], b[j], b[i]])
        f.material_index = mi


def polyline(mb, pts, radii, m, sides=5):
    for i in range(len(pts) - 1):
        tube(mb, pts[i], pts[i + 1], radii[i], radii[i + 1], m, sides=sides, caps=False)


def set_origin(obj, p):
    """Dönüşümleri uygular, sonra nesne orijinini dünya noktası p'ye taşır (animasyon pivotu)."""
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    obj.data.transform(Matrix.Translation(-Vector(p)))
    obj.location = p
    return obj


# ---------------------------------------------------------------- örümcek ağları
class WebMesh:
    """Ağ ipliği = ince şerit (quad). Tek yüzlü şerit yalnız `n` yönünden görünür (2 üçgen);
    double=True arka yüzü de ekler (4 üçgen). Üçgen bütçesi için tüp yerine şerit."""

    def __init__(self):
        self.bm = bmesh.new()

    def ribbon(self, p0, p1, w, n, double=False):
        p0, p1, n = Vector(p0), Vector(p1), Vector(n)
        d = p1 - p0
        s = d.cross(n)
        if d.length < 1e-5 or s.length < 1e-6:
            s = d.cross(Vector((1, 0, 0)))
        s = s.normalized() * w
        q = [p0 - s, p0 + s, p1 + s, p1 - s]
        if (q[1] - q[0]).cross(q[2] - q[1]).dot(n) < 0:
            q.reverse()
        self.bm.faces.new([self.bm.verts.new(v) for v in q])
        if double:
            self.bm.faces.new([self.bm.verts.new(v) for v in reversed(q)])

    def obj(self, name):
        o = L._new_obj(name, self.bm)
        o.data.materials.append(L.mat("nm_web"))
        return o


def web_fan(wm, C, u, v, R, w=(0, 0, 0), k=0.0, nrad=6, rings=(0.4, 0.75), r=0.016, arc=math.pi / 2):
    """C'den yelpaze ağ (iki yüzlü şeritler): u..v arası açı; w*k ile köşe yelkeni bükülür."""
    C, u, v, w = Vector(C), Vector(u), Vector(v), Vector(w)
    n = u.cross(v).normalized()

    def P(th, f):
        return C + (u * math.cos(th) + v * math.sin(th)) * (R * f) + w * (k * R * f * math.sin(2 * th))

    ths = [arc * i / (nrad - 1) for i in range(nrad)]
    for th in ths:
        wm.ribbon(C, P(th, 1.0), r, n, double=True)
    for f in rings:
        f2 = [f * (1 + RNG.uniform(-0.08, 0.08)) for _ in ths]
        for i in range(nrad - 1):
            wm.ribbon(P(ths[i], f2[i]), P(ths[i + 1], f2[i + 1]), r * 0.8, n, double=True)


DOWN = (0, 0, -1)


def web_disc(wm, C, R, sag, nrad=9, rings=(0.35, 0.7, 1.0), r=0.02):
    """Tavan altında sarkık daire ağ (aşağıdan görünür tek yüzlü şeritler); merkez sag kadar aşağıda."""
    cx, cy, cz = C

    def P(th, f):
        return (cx + math.cos(th) * R * f, cy + math.sin(th) * R * f, cz - sag * (1 - f * f))

    ths = [2 * math.pi * i / nrad + RNG.uniform(-0.1, 0.1) for i in range(nrad)]
    for th in ths:
        pts = [P(th, 0.0)] + [P(th, f) for f in rings]
        for a, b in zip(pts, pts[1:]):
            wm.ribbon(a, b, r, DOWN)
    for f in rings[:-1]:
        for i in range(nrad):
            wm.ribbon(P(ths[i], f), P(ths[(i + 1) % nrad], f), r * 0.8, DOWN)


COURT_MIN, COURT_MAX = (1.8, 0.0), (19.5, 23.7)
COURT_C = ((COURT_MIN[0] + COURT_MAX[0]) / 2, (COURT_MIN[1] + COURT_MAX[1]) / 2)
COURT_RIM_Z, COURT_CENTER_Z = 3.85, 2.95


def _court_rim_t(dx, dy):
    ts = []
    if dx > 1e-6: ts.append((COURT_MAX[0] - COURT_C[0]) / dx)
    if dx < -1e-6: ts.append((COURT_MIN[0] - COURT_C[0]) / dx)
    if dy > 1e-6: ts.append((COURT_MAX[1] - COURT_C[1]) / dy)
    if dy < -1e-6: ts.append((COURT_MIN[1] - COURT_C[1]) / dy)
    return min(ts)


def court_web_z(x, y):
    dx, dy = x - COURT_C[0], y - COURT_C[1]
    if abs(dx) + abs(dy) < 1e-6:
        return COURT_CENTER_Z
    f = 1.0 / _court_rim_t(dx, dy)     # 0 merkez, 1 kenar
    return COURT_RIM_Z - (COURT_RIM_Z - COURT_CENTER_Z) * (1 - f * f)


def build_webs(objs):
    # --- avlunun üstünü kapatan dev ağ
    wm = WebMesh()
    nrad, rings = 16, (0.12, 0.26, 0.41, 0.56, 0.71, 0.86, 1.0)
    cx, cy = COURT_C
    rad = []
    for i in range(nrad):
        th = 2 * math.pi * i / nrad + RNG.uniform(-0.06, 0.06)
        dx, dy = math.cos(th), math.sin(th)
        T = _court_rim_t(dx, dy)
        pts = []
        for f in (0.0,) + rings:
            ff = f if f in (0.0, 1.0) else f * (1 + RNG.uniform(-0.05, 0.05))
            x, y = cx + dx * T * ff, cy + dy * T * ff
            pts.append((x, y, COURT_RIM_Z - (COURT_RIM_Z - COURT_CENTER_Z) * (1 - ff * ff)))
        rad.append(pts)
        for a, b in zip(pts, pts[1:]):
            wm.ribbon(a, b, 0.03, DOWN)
    for j in range(1, len(rings)):
        for i in range(nrad):
            wm.ribbon(rad[i][j], rad[(i + 1) % nrad][j], 0.022, DOWN)
    objs["NC_Web_Courtyard"] = wm.obj("NC_Web_Courtyard")

    # --- koridor: kapı köşeleri (duvar-tavan kesitinde yelpaze) + lambaları saran tavan ağları
    mb = WebMesh()
    for y in (2.55, 10.45, 14.55):                                 # kol A batı duvarı, oda kapılarının yanı
        web_fan(mb, (-1.5, y, CEIL), (0, 0, -1), (1, 0, 0), 1.0)
    for x in (9.55, 11.45, 17.45):                                 # kol B kuzey duvarı, oda kapılarının yanı
        web_fan(mb, (x, 27.0, CEIL), (0, 0, -1), (0, -1, 0), 1.0)
    for (x, y) in ((0.0, 15.5), (0.0, 25.5), (10.5, 25.5)):        # lambaları saran ağlar
        web_disc(mb, (x, y, CEIL - 0.04), 1.45, 0.3)
    # köşe yelkenleri (iki duvar + tavan)
    web_fan(mb, (-1.5, 27.0, CEIL), (1, 0, 0), (0, -1, 0), 1.3, w=(0, 0, -1), k=0.9, nrad=7)
    web_fan(mb, (19.5, 27.0, CEIL), (-1, 0, 0), (0, -1, 0), 1.2, w=(0, 0, -1), k=0.9, nrad=7)
    web_fan(mb, (-1.5, 0.0, CEIL), (1, 0, 0), (0, 1, 0), 1.1, w=(0, 0, -1), k=0.9, nrad=7)
    objs["NC_Web_Corridor"] = mb.obj("NC_Web_Corridor")

    # --- bazı saklanma noktalarının üstündeki oda köşeleri
    mb = WebMesh()
    rooms = {r["name"]: r for r in H.ROOMS}
    corners = []
    for hid in ("MK_Hide_03", "MK_Hide_06", "MK_Hide_11", "MK_Hide_12"):
        h = HIDE[hid]
        r = rooms[h["room"]]
        (cx, cy), (sx, sy) = r["center"], r["size"]
        hx, hy = h["pos"][0], h["pos"][1]
        kx = cx + (sx / 2 if hx > cx else -sx / 2)
        ky = cy + (sy / 2 if hy > cy else -sy / 2)
        corners.append(((kx, ky), (-1 if hx > cx else 1, 0, 0), (0, -1 if hy > cy else 1, 0)))
    pn = H.PRAYER_NICHE
    corners.append(((pn["min"][0], pn["max"][1]), (1, 0, 0), (0, -1, 0)))       # MK_Hide_13 üstü
    for (kx, ky), u, v in corners:
        web_fan(mb, (kx, ky, CEIL), u, v, 1.25, w=(0, 0, -1), k=0.85, nrad=7)
    objs["NC_Web_Rooms"] = mb.obj("NC_Web_Rooms")


# ---------------------------------------------------------------- mimari bozulmalar
def crooked_arch(mb, axis, c, uc, zl, zr, za, xa, t=0.14, half=1.3, outer=1.5):
    """Var olan sivri kemerin önüne eğik/sarkık kaplama (ablak: et/soluk)."""
    def z_of(u):
        if u <= xa:
            d = (xa - u) / (xa + half)
            return zl + (za - zl) * max(0.0, 1 - d) ** 0.6
        d = (u - xa) / (half - xa)
        return zr + (za - zr) * max(0.0, 1 - d) ** 0.6

    mb.wpoly(axis, c, t, [(uc - outer, 0), (uc - half, 0), (uc - half, CEIL), (uc - outer, CEIL)], "plaster")
    mb.wpoly(axis, c, t, [(uc + half, 0), (uc + outer, 0), (uc + outer, CEIL), (uc + half, CEIL)], "plaster")
    us = [-half + (xa + half) * i / 4 for i in range(4)] + [xa + (half - xa) * i / 4 for i in range(5)]
    for i in range(len(us) - 1):
        u0, u1 = us[i], us[i + 1]
        m = "roof_tile" if i % 2 == 0 else "plaster"
        mb.wpoly(axis, c, t, [(uc + u0, z_of(u0)), (uc + u1, z_of(u1)), (uc + u1, CEIL), (uc + u0, CEIL)], m)


def slab_bottom(p):
    """Rota ilerledikçe (p: 0 giriş, 1 köşe, ~1.3 çıkış) alçalan tavan kütlelerinin alt kotu."""
    return 3.45 - 0.75 * min(p, 1.3)


def ceiling_mass(mb, axis, c, uc, zb, tilt):
    """Koridoru enine kesen sarkık tavan kütlesi + sarkıtlar. Orta şerit >= 2.3 m, duvar dibi >= 1.95 m."""
    d = 0.4
    if axis == "x":   # kol A: enine X, kütle y=c
        P = lambda u, v, z: (u, c + v, z)
    else:             # kol B: enine Y, kütle x=c
        P = lambda u, v, z: (c + v, u, z)
    zl, zr = zb - tilt, zb + tilt
    cap0 = [P(uc - 1.5, -d, zl), P(uc + 1.5, -d, zr), P(uc + 1.5, -d, CEIL), P(uc - 1.5, -d, CEIL)]
    cap1 = [P(uc - 1.5, d, zl), P(uc + 1.5, d, zr), P(uc + 1.5, d, CEIL), P(uc - 1.5, d, CEIL)]
    mb.solid(cap0, cap1, "nm_dark")
    for u, tip_min, r in (((-1.2, 1.95, 0.2), (0.2, 2.3, 0.14)) if tilt > 0 else ((0.2, 2.3, 0.14), (1.2, 1.95, 0.22))):
        top = zb + tilt * (u / 1.5) + 0.05
        tip = max(tip_min, top - RNG.uniform(0.25, 0.6))
        dv = RNG.uniform(-0.2, 0.2)
        tube(mb, P(uc + u, dv, top), P(uc + u * 0.97, dv, tip), r, 0.02, "nm_violet", sides=5, caps=False)


def rib_pair(mb, axis, c, uc):
    """İki duvardan çıkıp tavanda buluşan kaburga çifti."""
    prof = [(1.62, 1.35), (1.42, 1.75), (1.3, 2.55), (0.95, 3.12), (0.4, 3.48), (0.0, 3.58)]
    radii = [0.08, 0.075, 0.068, 0.06, 0.055, 0.05]
    for s in (-1, 1):
        if axis == "x":
            pts = [(uc + s * u, c, z) for u, z in prof]
        else:
            pts = [(c, uc + s * u, z) for u, z in prof]
        polyline(mb, pts, radii, "nm_bone", sides=4)


def finger_hand(mb, wall_pt, inward, along, z):
    """Duvardan çıkan el: avuç gömülü, 4 uzun eklemli parmak içeri uzanıp aşağı kıvrılır."""
    W = Vector((wall_pt[0], wall_pt[1], z))
    n, a, up = Vector(inward), Vector(along), Vector((0, 0, 1))
    tube(mb, W - n * 0.08, W + n * 0.12, 0.17, 0.15, "nm_flesh", rect=True, h0=0.05, h1=0.045)
    for j, s in enumerate((0.95, 1.08, 0.9)):
        off = a * ((j - 1) * 0.1)
        p0 = W + n * 0.1 + off
        p1 = p0 + n * (0.2 * s) + up * 0.03 + off * 0.3
        p2 = p1 + n * (0.16 * s) - up * (0.1 * s)
        p3 = p2 + n * (0.06 * s) - up * (0.15 * s)
        p4 = p3 - up * 0.07 + n * 0.01
        polyline(mb, [p0, p1, p2, p3], [0.035, 0.03, 0.025, 0.02], "nm_flesh", sides=4)
        tube(mb, p3, p4, 0.02, 0.006, "nm_bone", sides=3, caps=False)
    tube(mb, W + n * 0.08 - a * 0.17, W + n * 0.2 - a * 0.26 - up * 0.08, 0.035, 0.025, "nm_flesh", sides=4, caps=False)  # başparmak


def build_distortions(objs):
    mb = H.MB()
    # sarkık/eğik kemer kaplamaları (oyuncunun yaklaştığı yüzde)
    for y, zl, zr, za, xa in ((6.5, 2.45, 2.2, 3.05, 0.3), (12.5, 2.15, 2.5, 3.0, -0.35),
                              (18.5, 2.4, 2.15, 2.95, 0.4), (23.85, 2.3, 2.5, 3.1, -0.2)):
        crooked_arch(mb, "x", y - 0.25, 0.0, zl, zr, za, xa)
    for x, zl, zr, za, xa in ((7.5, 2.2, 2.45, 3.0, 0.3), (13.5, 2.45, 2.2, 2.9, -0.3)):
        crooked_arch(mb, "y", x - 0.25, 25.5, zl, zr, za, xa)
    objs["Nightmare_Arches"] = mb.obj("Nightmare_Arches")

    mb = H.MB()
    # alçalan tavan kütleleri (lamba/kemer konumları atlanmış)
    for i, y in enumerate((2.0, 4.6, 8.0, 11.0, 14.0, 17.0, 20.0, 22.6)):
        ceiling_mass(mb, "x", y, 0.0, slab_bottom(y / 25.5), 0.1 * (1 if i % 2 else -1))
    for i, x in enumerate((3.2, 5.8, 9.0, 12.0, 15.0, 18.2)):
        ceiling_mass(mb, "y", x, 25.5, slab_bottom(1.0 + 0.3 * x / 19.0), 0.1 * (1 if i % 2 else -1))
    # kaburgalar (mevcut kemerlerin hemen önünde)
    for y in (6.0, 12.0, 18.1):
        rib_pair(mb, "x", y, 0.0)
    for x in (7.05, 13.05):
        rib_pair(mb, "y", x, 25.5)
    # duvarlardan uzanan eller/parmaklar
    hands = [((-1.5, 1.4), (1, 0, 0), (0, 1, 0), 1.7), ((-1.5, 19.4), (1, 0, 0), (0, 1, 0), 1.55),
             ((-1.5, 25.6), (1, 0, 0), (0, 1, 0), 1.9), ((1.5, 3.3), (-1, 0, 0), (0, 1, 0), 1.8),
             ((2.6, 27.0), (0, -1, 0), (1, 0, 0), 1.7),
             ((15.0, 27.0), (0, -1, 0), (1, 0, 0), 1.6), ((16.5, 24.0), (0, 1, 0), (1, 0, 0), 1.5)]
    for p, n, a, z in hands:
        finger_hand(mb, p, n, a, z)
    objs["Nightmare_Growths"] = mb.obj("Nightmare_Growths")

    # şadırvan: kan dolu hazne, oluktan akan kan, çevreye taşan gölcük
    fx, fy = H.COURTYARD["fountain"]
    mb = H.MB()
    tube(mb, (fx, fy, 0.74), (fx, fy, 0.8), 1.5, 1.5, "nm_blood", sides=8)
    tube(mb, (fx, fy, 1.9), (fx, fy, 1.97), 0.56, 0.56, "nm_blood", sides=8)
    for k in range(6):
        th = 2 * math.pi * k / 6
        tube(mb, (fx + 0.52 * math.cos(th), fy + 0.52 * math.sin(th), 1.93),
             (fx + 0.6 * math.cos(th), fy + 0.6 * math.sin(th), 0.8), 0.025, 0.035, "nm_blood", sides=4, caps=False)
    tube(mb, (fx + 0.2, fy - 0.3, 0.031), (fx + 0.2, fy - 0.3, 0.045), 2.5, 2.5, "nm_blood", sides=7)
    for k, ang in enumerate((0.4, 2.1, 4.3)):                               # basamaktan taşan izler
        tube(mb, (fx + 1.65 * math.cos(ang), fy + 1.65 * math.sin(ang), 0.76),
             (fx + 1.75 * math.cos(ang), fy + 1.75 * math.sin(ang), 0.05), 0.06, 0.09, "nm_blood", sides=4,
             rect=True, h0=0.015, h1=0.015)
    objs["Fountain_Blood"] = mb.obj("Fountain_Blood")


# ---------------------------------------------------------------- odalardaki figürler
def build_shrouds(objs):
    for i, rname in enumerate(("Concubine_1", "Concubine_2", "Concubine_3")):
        room = H.ROOM_BY_NAME[rname]
        parts = []
        F = H.Frame(room, parts)
        s = 0.67 if room["style"].get("hollow") else 0.42
        lx, ly = -0.7, F.hd - 0.55
        F.cyl(lx, ly, s + 0.12, 0.36, 0.24, "nm_bone", seg=8, rt=0.3)           # oturan kalça/etek
        F.cyl(lx, ly + 0.05, s + 0.48, 0.27, 0.48, "nm_bone", seg=8, rt=0.2)    # gövde (sarılı)
        F.sph(lx, ly + 0.08, s + 0.74, 0.22, "nm_bone", scale=(1.25, 0.8, 0.55))  # omuzlar
        F.cyl(lx, ly + 0.12, s + 0.86, 0.07, 0.12, "nm_bone", seg=6)            # boyun
        F.sph(lx, ly + 0.17, s + 0.99, 0.14, "nm_bone", scale=(1.0, 1.05, 1.15))  # duvara eğik baş (yüz duvarda)
        for z, r in ((s + 0.4, 0.258), (s + 1.0, 0.145)):
            F.cyl(lx, ly + (0.17 if z > s + 0.9 else 0.05), z, r, 0.045, "nm_web", seg=8)  # sargı bezleri
        F.box(lx + 0.1, ly - 0.2, s + 0.05, 0.25, 0.3, 0.06, "nm_bone", rz=20)  # yere sarkan kumaş ucu
        objs["Shroud_%02d" % (i + 1)] = L.join("Shroud_%02d" % (i + 1), parts)


def topple_horse(objs):
    """Çocuk odasındaki tahta atı 2.1x büyütüp yan yatırır (kapıdan uzağa, +Y)."""
    horse = objs["ToyHorse"]
    set_origin(horse, (0, 0, 0))
    bb = [Vector(c) for c in horse.bound_box]
    pivot = Vector(((min(v.x for v in bb) + max(v.x for v in bb)) / 2, min(v.y for v in bb), 0.0))
    me = horse.data
    me.transform(Matrix.Translation(-pivot))
    me.transform(Matrix.Rotation(math.radians(12), 4, "Z") @ Matrix.Rotation(math.radians(-90), 4, "X")
                 @ Matrix.Scale(2.1, 4))
    zmin = min(v.co.z for v in me.vertices)
    me.transform(Matrix.Translation((0, 0, -zmin)))
    horse.location = pivot + Vector((0, 0.15, 0))
    set_origin(horse, (pivot.x, pivot.y + 0.15, 0.0))
    # boyası solmuş, kemik rengi tahta; koyu parçalar kan kırmızısı
    swap = {"M_nm_dark": "nm_blood", "M_wood_dark": "nm_bone"}
    for i, m in enumerate(horse.data.materials):
        if m and m.name in swap:
            horse.data.materials[i] = L.mat(swap[m.name])


def build_cocoons(objs):
    for i, hid in enumerate(COCOON_HIDES):
        h = HIDE[hid]
        ox, oy = COCOON_OFFSET.get(hid, (0, 0))
        x, y = h["pos"][0] + ox, h["pos"][1] + oy
        anchor = court_web_z(x, y) if h["room"] == "Courtyard" else CEIL
        bottom, length, r = 0.5, 1.15, 0.28
        parts = []
        zc = bottom + length / 2
        parts.append(L.sphere("p", (x, y, zc), 1.0, "nm_web", scale=(r, r * 0.9, length / 2), segments=8, rings=6))
        parts.append(L.sphere("p", (x + 0.03, y, bottom + length - 0.12), 0.2, "nm_web", segments=6, rings=4))  # baş
        for k, z in enumerate((zc - 0.05,)):
            parts.append(L.cyl("p", (x, y, z), r * 0.98, 0.04, "nm_bone", segments=8,
                               rot=(RNG.uniform(-14, 14), RNG.uniform(-14, 14), 0)))
        mb = H.MB()
        tube(mb, (x, y, bottom + length - 0.02), (x + 0.02, y, anchor), 0.025, 0.012, "nm_web", sides=4, caps=False)
        parts.append(mb.obj("p"))
        name = "Cocoon_%02d" % (i + 1)
        c = L.join(name, parts)
        set_origin(c, (x, y, anchor))   # pivot tavandaki bağlantı noktası (sallanma animasyonu için)
        objs[name] = c


# ---------------------------------------------------------------- ağabey-örümcek
LEG_HIPS = [(0.3, 0.6, 1.25), (0.3, 0.35, 1.25), (0.4, 0.05, 1.2), (0.4, -0.3, 1.2)]
LEG_ANKLES = [(1.0, 1.15), (1.1, 0.5), (1.1, -0.35), (0.95, -1.05)]


def _leg(name, s, i):
    hip = Vector((s * LEG_HIPS[i][0], LEG_HIPS[i][1], LEG_HIPS[i][2]))
    ank = Vector((s * LEG_ANKLES[i][0], LEG_ANKLES[i][1], 0.1))
    kz = 1.95 if i < 2 else 1.9
    knee = hip + (ank - hip) * 0.4
    knee.z = kz
    up = Vector((0, 0, 1))
    mb = H.MB()
    mid = hip + (knee - hip) * 0.5 + up * 0.05
    tube(mb, hip, mid, 0.13, 0.135, "skin", caps=False)      # uyluk (kalça ucu gövdeye gömülü)
    tube(mb, mid, knee, 0.135, 0.1, "skin", caps=False)
    calf = knee + (ank - knee) * 0.3
    tube(mb, knee, calf, 0.1, 0.12, "skin", caps=False)      # baldır (şişkin)
    tube(mb, calf, ank, 0.12, 0.055, "skin", caps=False)
    fd = Vector((0.3 * s, 1.0 if i < 2 else -1.0, 0)).normalized()   # ayak yönü (insan ayağı, parmaklar ileri/geri)
    side = Vector((-fd.y, fd.x, 0))
    heel = Vector((ank.x, ank.y, 0.045)) - fd * 0.07
    ball = Vector((ank.x, ank.y, 0.04)) + fd * 0.22
    tube(mb, heel, ball, 0.065, 0.06, "skin", rect=True, h0=0.045, h1=0.03)          # ayak
    tube(mb, Vector((ank.x, ank.y, 0.03)), Vector((ank.x, ank.y, 0.14)), 0.06, 0.055, "skin", caps=False)  # bilek
    for off, w in ((-0.04, 0.026), (0.0, 0.02), (0.035, 0.018)):                      # ayak parmakları
        b = ball + side * (off * s) + Vector((0, 0, -0.012))
        tube(mb, b, b + fd * (0.07 if w > 0.02 else 0.055), w, w * 0.85, "skin", rect=True, h0=0.018, h1=0.015)
    leg = mb.obj(name)
    cap = L.sphere("p", tuple(knee + up * 0.02 + Vector((s * 0.02, 0, 0))), 0.11, "nm_flesh", segments=6, rings=4)
    leg = L.join(name, [leg, cap])
    return set_origin(leg, tuple(hip))


def build_spider(objs):
    root = L.empty("Spider_Root", (0, 0, 0))
    # gövde: şişkin karın + göğüs, sırtta omur çıkıntıları, göğüste kuşak
    parts = [L.sphere("p", (0, -0.3, 1.32), 1.0, "nm_flesh", scale=(0.55, 0.6, 0.48), segments=12, rings=8),
             L.sphere("p", (0, 0.42, 1.3), 1.0, "nm_flesh", scale=(0.38, 0.4, 0.33), segments=10, rings=7)]
    for y, z, a in ((0.15, 1.73, -20), (-0.15, 1.8, -5), (-0.45, 1.78, 10), (-0.72, 1.62, 35)):
        parts.append(L.box("p", (0, y, z), (0.1, 0.12, 0.1), "nm_bone", rot=(a, 0, 0)))
    parts.append(L.cyl("p", (0, 0.2, 1.3), 0.34, 0.12, "nm_blood", segments=10, rot=(90, 0, 0)))
    body = L.join("Spider_Body", parts)
    set_origin(body, (0, 0, 1.3))
    body.parent = root

    # baş: insan yüzü +Y'ye bakar; göz çukurları, burun, açık ağız/sarkık çene, bıyık, sarık kalıntısı
    mb = H.MB()
    tube(mb, (0, 0.68, 1.36), (0, 0.95, 1.47), 0.12, 0.1, "skin", caps=False)                               # boyun
    tube(mb, (0, 1.17, 1.6), (0, 1.27, 1.49), 0.025, 0.045, "skin", rect=True, h0=0.02, h1=0.035)  # burun
    tube(mb, (0, 1.12, 1.42), (0, 1.205, 1.42), 0.065, 0.065, "nm_dark", rect=True, h0=0.055, h1=0.05)  # ağız
    tube(mb, (0, 1.1, 1.36), (0, 1.17, 1.3), 0.085, 0.075, "skin", rect=True, h0=0.025, h1=0.025)  # sarkık çene
    tube(mb, (0, 1.15, 1.465), (0, 1.2, 1.465), 0.05, 0.05, "nm_bone", rect=True, h0=0.012, h1=0.012)  # dişler
    tube(mb, (0, 1.16, 1.5), (0, 1.215, 1.495), 0.08, 0.06, "nm_dark", rect=True, h0=0.014, h1=0.012)  # bıyık
    tube(mb, (0, 1.14, 1.685), (0, 1.19, 1.68), 0.12, 0.12, "skin", rect=True, h0=0.018, h1=0.015)  # kaş kemeri
    for s in (-1, 1):
        tube(mb, (s * 0.19, 0.96, 1.56), (s * 0.235, 0.98, 1.57), 0.035, 0.03, "skin", rect=True, h0=0.055, h1=0.05)
    tube(mb, (-0.19, 0.93, 1.78), (-0.24, 0.9, 1.4), 0.035, 0.03, "nm_pale", rect=True, h0=0.01, h1=0.01)  # sarık ucu
    hparts = [mb.obj("p"),
              L.sphere("p", (0, 0.98, 1.55), 1.0, "skin", scale=(0.2, 0.21, 0.25), segments=12, rings=8),
              L.cyl("p", (0.02, 0.96, 1.8), 0.205, 0.13, "nm_pale", segments=10, radius_top=0.17, rot=(-12, 10, 0)),
              L.sphere("p", (0.06, 1.1, 1.84), 0.065, "nm_pale", segments=6, rings=4)]
    for s in (-1, 1):
        hparts.append(L.sphere("p", (s * 0.078, 1.15, 1.615), 0.055, "nm_dark", scale=(1.1, 0.7, 0.85),
                               segments=6, rings=4))
    head = L.join("Spider_Head", hparts)
    set_origin(head, (0, 0.75, 1.4))
    head.parent = root

    legs = []
    for s, base in ((1, 1), (-1, 5)):
        for i in range(4):
            leg = _leg("Spider_Leg_%02d" % (base + i), s, i)
            leg.parent = root
            legs.append(leg)
    fwd = L.empty("Spider_Forward", (0, 1.6, 1.0), parent=root)

    # yerleşim: koridor köşesi, kol A boyunca güneye bakar
    root.location = SPIDER_START
    root.rotation_euler = (0, 0, math.radians(180))
    objs["Spider_Root"] = root
    objs["Spider_Body"] = body
    objs["Spider_Head"] = head
    objs["Spider_Forward"] = fwd
    for leg in legs:
        objs[leg.name] = leg
    return [body, head] + legs


def spider_tris(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in [objs["Spider_Body"], objs["Spider_Head"]] + [objs["Spider_Leg_%02d" % i] for i in range(1, 9)]:
        me = o.evaluated_get(dg).to_mesh()
        n += sum(len(p.vertices) - 2 for p in me.polygons)
    return n


# ---------------------------------------------------------------- işaretçiler
def build_markers(objs):
    L.marker("MK_SpiderStart", SPIDER_START, rot_z=180)
    for i, (x, y) in enumerate(PATROL):
        L.marker("MK_SpiderPatrol_%02d" % (i + 1), (x, y, 0.0))
    L.marker("MK_SafeZone", SAFE_ZONE)
    objs["NC_SafeCircle"] = L.cyl("NC_SafeCircle", (SAFE_ZONE[0], SAFE_ZONE[1], 0.035), 1.0, 0.02, "nm_safe",
                                  segments=16)
    for i, hid in enumerate(SIBLING_HIDES):
        L.marker("MK_Sibling_%02d" % (i + 1), HIDE[hid]["pos"])


def build():
    """Kâbus sarayını kurar (sahne önceden L.reset() ile temizlenmiş olmalı); nesne sözlüğü döndürür."""
    _mats()
    objs = H.build(mat_map=NM_MAP)
    build_distortions(objs)
    build_webs(objs)
    build_shrouds(objs)
    topple_horse(objs)
    build_cocoons(objs)
    build_spider(objs)
    build_markers(objs)
    return objs


def _preview_lights(objs):
    """Sadece önizleme için (FBX'e ışık export edilmez)."""
    pts = [(p, 70, (0.55, 1.0, 0.6)) for p in objs["lamps"]]
    pts.append(((SAFE_ZONE[0], SAFE_ZONE[1], 0.8), 60, (1.0, 0.75, 0.45)))
    pts.append(((10.6, 10.8, 2.6), 300, (0.6, 0.7, 1.0)))
    for i, (p, e, col) in enumerate(pts):
        d = bpy.data.lights.new("PL%d" % i, "POINT")
        d.energy = e
        d.color = col
        o = bpy.data.objects.new("PL%d" % i, d)
        bpy.context.scene.collection.objects.link(o)
        o.location = (p[0], p[1], p[2] - 0.3)


if __name__ == "__main__":
    L.reset()
    _objs = build()
    print("[NightmarePalace] spider tris:", spider_tris(_objs))
    for k in sorted(_objs):
        if k.startswith(("Spider_", "Cocoon_", "Shroud_")):
            o = _objs[k]
            print("  %-16s %s" % (k, tuple(round(v, 2) for v in o.matrix_world.translation)))
    _preview_lights(_objs)
    L.finish(NAME, budget=45000, night=True, extra_views=[
        ("corridorA", (0, 0.6, 1.6), (0, 20, 1.5)),
        ("corridorA_mid", (0, 13.2, 1.6), (0, 25, 1.3)),
        ("spider", (0.3, 21.6, 1.6), (0, 25.0, 1.2)),
        ("spider_side", (5.0, 25.4, 1.1), (0, 25.0, 0.8)),
        ("corridorB", (18.5, 25.5, 1.6), (0, 25.2, 1.3)),
        ("laundry", (-2.0, 3.5, 1.6), (-7.3, 2.0, 1.0)),
        ("concubine1", (-2.0, 9.5, 1.6), (-7.3, 10.0, 0.9)),
        ("concubine2", (-2.0, 15.5, 1.6), (-7.3, 16.5, 0.8)),
        ("children", (4.5, 27.5, 1.6), (4.5, 33, 0.6)),
        ("horse", (3.2, 28.2, 1.7), (5.6, 30.6, 0.3)),
        ("cocoon_prayer", (0.6, 21.0, 1.6), (-2.6, 22.6, 1.3)),
        ("concubine3", (10.5, 27.5, 1.6), (10.5, 33, 0.8)),
        ("courtyard", (2.3, 10.8, 1.6), (15, 12, 3.0)),
        ("safezone", (0, 7, 1.6), (0, 1, 0.3)),
    ])
