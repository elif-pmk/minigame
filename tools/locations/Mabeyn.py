"""Mabeyn — Mabeyn Avlusu: harem ile selamlık arasındaki taş avlu (saray kapı haritasının düğümü).

Her kapı tek bir yere açılır (bkz. docs/team/yalin.md "Saray planı / kapı haritası"):
  * harem  (kuzey duvar, x=-4.5)  : haremin cümle kapısı -> HaremCorridor Door_Entrance. Mütevazı ahşap çift kanat,
                                    turkuaz çini alınlık, yanında harem ağasının taş sekisi.
  * divan  (batı duvar, y=0)      : Divan-ı Hümayun portali -> DivanRoom. En büyük kapı: 9 m'lik taç kapı (pishtak),
                                    kobalt alınlık, altın yazı kuşağı, geniş ahşap saçak, iki muhafız yeri.
  * lala   (doğu revak, y=-1.5)   : Lala'nın ders odası -> LalaStudy. Revakın içinde sade tek kanatlı ahşap kapı.
  * dis    (güney duvar, x=0)     : dış kapı -> ahır / av dönüşü. Kalın kapı kulesi, iki sekizgen kule, demir
                                    bantlı ağır çift kanat.

Plan (Blender, Z yukarı, metre): avlu iç ölçüsü x [-12, 12], y [-9, 9] (24 x 18 m), duvar 7 m.
Revaklar: kuzey (y 6..9) ve doğu (x 9..12), sivri kemerli, sütunlu. Ortada sekizgen şadırvan (0, 0).
Duvarların ötesinde (yalnızca siluet, collider yok): Adalet Kulesi (kuzeybatı), Kubbealtı kubbesi (batı),
harem çatıları ve kubbeleri (kuzey), selamlık çatısı (doğu).

Kapı kanatları ayrı nesnedir (Door_<kapı>_L/_R, Door_lala); pivot menteşede, kapalı konumda export edilir.
Unity tarafı kanadı dünya Y ekseni etrafında döndürür (avludan uzağa, kapının ardındaki kısa geçide açılır).
Her kapının ardında kısa, kapalı bir geçit vardır (kapı açılınca boşluk görünmez; içinden geçilemez).

İşaretçiler: MK_Gate_<kapı> (kanat düzleminde, avluya bakar), MK_Spawn_<kapı> (avlu içinde ~1 m), MK_PlayerSpawn
(= dış kapı), MK_Guard_01..04, MK_NPC_*, MK_Lamp_*, MK_Fountain. Marker'ın yerel +Y ekseni (Unity +Z) bakış yönüdür.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math

import bpy
import bmesh
from mathutils import Matrix

import loclib as L

NAME = "Mabeyn"
X0, X1, Y0, Y1 = -12.0, 12.0, -9.0, 9.0
WT = 0.6
H = 7.0

# Kapı açıklıkları: u = duvar boyunca merkez, w = genişlik, apex = kemer tepesi. spring = loclib.arch formülü.
def _spring(w, apex):
    return max(apex - w / 2, apex * 0.4)


GATES = {
    "harem": dict(axis="x", c=Y1 + WT / 2, u=-4.5, w=1.5, apex=3.3, inward=(0, -1)),
    "divan": dict(axis="y", c=X0 - WT / 2, u=0.0, w=3.2, apex=5.0, inward=(1, 0)),
    "lala": dict(axis="y", c=X1 + WT / 2, u=-1.5, w=1.3, apex=2.9, inward=(-1, 0)),
    "dis": dict(axis="x", c=Y0 - WT / 2, u=0.0, w=3.6, apex=4.8, inward=(0, 1)),
}
for _g in GATES.values():
    _g["spring"] = _spring(_g["w"], _g["apex"])

COL_N = [-9.0, -6.0, -3.0, 0.0, 3.0, 6.0, 9.0]      # kuzey revak sütunları (y = 6)
COL_E = [-6.0, -3.0, 0.0, 3.0]                      # doğu revak sütunları (x = 9); köşe sütunu (9, 6) kuzeyde
REV_N_Y = 6.0
REV_E_X = 9.0
COL_SPRING = 3.15
COL_APEX = 4.35
FACADE_TOP = 4.9
CEIL_Z = 4.6

LAMPS = []   # (isim, (x, y, z)) — lantern() doldurur


def M():
    L.mat("marble", (0.80, 0.79, 0.76), roughness=0.45)
    L.mat("lead_metal", (0.50, 0.52, 0.56), roughness=0.5, metallic=0.3)
    L.mat("lamp_glow", (1.0, 0.78, 0.45), emission=4.0)
    L.mat("sky_glow", (0.95, 0.93, 0.86), emission=1.6)


# ---------------------------------------------------------------- toplu mesh kurucu (HaremCorridor.MB ile aynı)
class MB:
    """Tek bmesh içinde çok sayıda dışbükey katı (çok materyalli)."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def _mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def solid(self, cap0, cap1, m):
        mi = self._mi(m)
        bm = self.bm
        a = [bm.verts.new(p) for p in cap0]
        b = [bm.verts.new(p) for p in cap1]
        n = len(a)
        fs = [bm.faces.new(a[::-1]), bm.faces.new(b)]
        for i in range(n):
            j = (i + 1) % n
            fs.append(bm.faces.new([a[i], a[j], b[j], b[i]]))
        for f in fs:
            f.material_index = mi

    def box(self, mn, mx, m):
        x0, y0, z0 = mn
        x1, y1, z1 = mx
        if x1 - x0 < 1e-4 or y1 - y0 < 1e-4 or z1 - z0 < 1e-4:
            return
        q = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
        self.solid([(x, y, z0) for x, y in q], [(x, y, z1) for x, y in q], m)

    def wbox(self, axis, c, t, ua, ub, z0, z1, m):
        if axis == "x":
            self.box((ua, c - t / 2, z0), (ub, c + t / 2, z1), m)
        else:
            self.box((c - t / 2, ua, z0), (c + t / 2, ub, z1), m)

    def wpoly(self, axis, c, t, pts, m):
        if axis == "x":
            self.solid([(u, c - t / 2, z) for u, z in pts], [(u, c + t / 2, z) for u, z in pts], m)
        else:
            self.solid([(c - t / 2, u, z) for u, z in pts], [(c + t / 2, u, z) for u, z in pts], m)

    def obj(self, name):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        o = L._new_obj(name, self.bm)
        for m in self.mats:
            o.data.materials.append(L.mat(m))
        return o


def arch_z(half, rise, spring, x):
    return spring + rise * max(0.0, 1 - abs(x) / half) ** 0.6


def wall(mb, axis, c, u0, u1, ops=(), t=WT, top=H, m="plaster", bands=(), seg=8):
    """Düz duvar + sivri kemerli açıklıklar (dict u, w, spring, apex). axis 'x' -> X boyunca (y=c)."""
    cur = u0
    for o in sorted(ops, key=lambda o: o["u"]):
        l, r = o["u"] - o["w"] / 2, o["u"] + o["w"] / 2
        _pier(mb, axis, c, t, cur, l, top, m, bands)
        half, spring = o["w"] / 2, o["spring"]
        rise = o["apex"] - spring
        us = [l + o["w"] * i / seg for i in range(seg + 1)]
        pts = [(u, arch_z(half, rise, spring, u - o["u"])) for u in us]
        for i in range(seg):
            (x0, z0), (x1, z1) = pts[i], pts[i + 1]
            mb.wpoly(axis, c, t, [(x0, z0), (x1, z1), (x1, top), (x0, top)], m)
        cur = r
    _pier(mb, axis, c, t, cur, u1, top, m, bands)


def _pier(mb, axis, c, t, a, b, top, m, bands):
    if b - a < 0.01:
        return
    mb.wbox(axis, c, t, a, b, 0, top, m)
    for z0, z1, bm_ in bands:
        mb.wbox(axis, c, t + 0.04, a + 0.004, b - 0.004, z0, z1, bm_)


def arch_parts(name, loc, width, height, depth, thickness, material, rot=None, segments=8):
    """L.arch parçaları (kök boş nesne silinir)."""
    root = L.arch(name, loc, width, height, depth, thickness, material, segments=segments, pointed=True, rot=rot)
    bpy.context.view_layer.update()
    parts = list(root.children)
    for ch in parts:
        mw = ch.matrix_world.copy()
        ch.parent = None
        ch.matrix_world = mw
    bpy.data.objects.remove(root, do_unlink=True)
    return parts


def gp(g, along, out, z=0.0):
    """Kapı yerel noktası -> dünya. along: duvar boyunca (u ekseni), out: avluya doğru (+) / dışa (-)."""
    gd = GATES[g]
    ix, iy = gd["inward"]
    if gd["axis"] == "x":
        return (gd["u"] + along, gd["c"] + iy * out, z)
    return (gd["c"] + ix * out, gd["u"] + along, z)


def gsize(g, su, sout, sz):
    """Kapı yerel boyutu -> dünya boyutu."""
    return (su, sout, sz) if GATES[g]["axis"] == "x" else (sout, su, sz)


def face(frm, to):
    return math.degrees(math.atan2(-(to[0] - frm[0]), to[1] - frm[1]))


def lantern(parts, name, x, y, z_top, drop=0.9, bracket=None):
    """Asma fener (pirinç kafes + ışıklı cam). bracket=(dx, dy): duvardan çıkan demir kol (duvar yönü)."""
    zb = z_top - drop
    if bracket:
        dx, dy = bracket
        parts.append(L.box("p", (x + dx * 0.3, y + dy * 0.3, z_top), (0.05 + abs(dx) * 0.6, 0.05 + abs(dy) * 0.6, 0.05), "iron"))
    parts.append(L.cyl("p", (x, y, (z_top + zb) / 2 + 0.12), 0.015, max(0.05, drop - 0.25), "iron", segments=4))
    parts.append(L.cyl("p", (x, y, zb + 0.03), 0.2, 0.16, "gold", segments=6, radius_top=0.04))
    parts.append(L.cyl("p", (x, y, zb - 0.2), 0.14, 0.32, "lamp_glow", segments=6))
    for i in range(6):
        a = 2 * math.pi * (i + 0.5) / 6
        parts.append(L.box("p", (x + 0.15 * math.cos(a), y + 0.15 * math.sin(a), zb - 0.2), (0.025, 0.025, 0.34), "gold"))
    parts.append(L.cyl("p", (x, y, zb - 0.41), 0.04, 0.1, "gold", segments=6, radius_top=0.18))
    LAMPS.append((name, (x, y, zb - 0.2)))


# ---------------------------------------------------------------- zemin
def build_ground():
    p = []
    p.append(L.box("floor", (0, 0, -0.15), (2 * X1 + 2 * WT, 2 * Y1 + 2 * WT, 0.3), "stone_light"))
    fl = L.join("Floor", p)

    nc = []
    # Taş derzleri (yalnızca açık avlu; revak zemini düz)
    s = 1.5
    x = X0 + s
    while x < REV_E_X - 0.3:
        nc.append(L.box("j", (x, (Y0 + REV_N_Y) / 2, 0.003), (0.04, REV_N_Y - Y0, 0.006), "stone_dark"))
        x += s
    y = Y0 + s
    while y < REV_N_Y - 0.3:
        nc.append(L.box("j", ((X0 + REV_E_X) / 2, y, 0.003), (REV_E_X - X0, 0.04, 0.006), "stone_dark"))
        y += s
    # Yollar (mermer, koyu taş kenar): dış kapı -> şadırvan, divan -> şadırvan, harem ve Lala kollarına
    def path(cx, cy, sx, sy):
        nc.append(L.box("pa", (cx, cy, 0.006), (sx, sy, 0.012), "marble"))
        if sx > sy:
            for sgn in (-1, 1):
                nc.append(L.box("pe", (cx, cy + sgn * (sy / 2 + 0.08), 0.007), (sx, 0.16, 0.014), "stone_dark"))
        else:
            for sgn in (-1, 1):
                nc.append(L.box("pe", (cx + sgn * (sx / 2 + 0.08), cy, 0.007), (0.16, sy, 0.014), "stone_dark"))
    path(0.0, (Y0 + 0.3 - 2.0) / 2, 2.2, (-2.0) - (Y0 + 0.3))          # dış kapı -> şadırvan halkası
    path((X0 + 0.8 - 2.0) / 2, 0.0, (-2.0) - (X0 + 0.8), 2.4)          # divan -> şadırvan
    path(-4.5, (REV_N_Y + 1.32) / 2, 1.5, REV_N_Y - 1.32)              # harem kolu (divan yoluna iner)
    path((REV_E_X + 2.0) / 2, -1.5, REV_E_X - 2.0, 1.4)                # Lala kolu
    # Şadırvan çevresi mermer halka (sekizgen)
    nc.append(L.cyl("plaza", (0, 0, 0.008), 2.75, 0.016, "marble", segments=8, rot=(0, 0, 22.5)))
    # Revak önü taş şerit (stylobate)
    nc.append(L.box("sty_n", ((X0 + REV_E_X) / 2, REV_N_Y, 0.009), (REV_E_X - X0, 0.7, 0.018), "stone_dark"))
    nc.append(L.box("sty_e", (REV_E_X, (Y0 + REV_N_Y) / 2, 0.009), (0.7, REV_N_Y - Y0, 0.018), "stone_dark"))
    # Revak halı yolları (harem ve Lala kapılarının önü)
    nc.append(L.box("rug_h", (-4.5, 7.6, 0.012), (1.6, 2.6, 0.02), "cloth_red"))
    nc.append(L.box("rug_l", (10.6, -1.5, 0.012), (2.6, 1.5, 0.02), "cloth_red"))
    L.join("NC_Paving", nc)
    return fl


# ---------------------------------------------------------------- dış duvarlar
BANDS = ((0.05, 1.15, "tile_turquoise"), (5.55, 5.85, "tile_cobalt"))


def build_walls():
    mb = MB()
    g = GATES
    wall(mb, "x", g["harem"]["c"], X0 - WT, X1 + WT, [g["harem"]], bands=BANDS)
    wall(mb, "x", g["dis"]["c"], X0 - WT, X1 + WT, [g["dis"]], bands=BANDS)
    wall(mb, "y", g["divan"]["c"], Y0, Y1, [g["divan"]], bands=BANDS)
    wall(mb, "y", g["lala"]["c"], Y0, Y1, [g["lala"]], bands=BANDS)
    # Üst korniş
    for (cx, cy, sx, sy) in [(0, Y1 + 0.25, 2 * X1 + 2 * WT + 0.3, 0.9), (0, Y0 - 0.25, 2 * X1 + 2 * WT + 0.3, 0.9),
                             (X0 - 0.25, 0, 0.9, 2 * Y1), (X1 + 0.25, 0, 0.9, 2 * Y1)]:
        mb.box((cx - sx / 2, cy - sy / 2, H - 0.05), (cx + sx / 2, cy + sy / 2, H + 0.3), "stone_dark")
    # Üst pencereler (kafesli, duvar yüzünden 3 cm taşar)
    for x in (-9.0, 0.0, 9.0):
        if abs(x - g["harem"]["u"]) > 1.5:
            mb.box((x - 0.45, Y1 - 0.03, 6.05), (x + 0.45, Y1 + 0.05, 6.75), "wood_dark")
    for x in (-8.0, 8.0):
        mb.box((x - 0.45, Y0 - 0.05, 6.05), (x + 0.45, Y0 + 0.03, 6.75), "wood_dark")
    for y in (-6.0, 6.0):
        mb.box((X1 - 0.03, y - 0.45, 6.05), (X1 + 0.05, y + 0.45, 6.75), "wood_dark")
    # Batı duvarında kör kemerler (portalın iki yanında), koyu taş levha
    for yy in (-6.6, 6.6):
        bh = 4.2
        half = 1.2
        sp = _spring(2.4, bh)
        pts = [(yy - half + 2.4 * i / 8, 0) for i in range(9)]
        pts = [(u, arch_z(half, bh - sp, sp, u - yy)) for u, _ in pts]
        for i in range(8):
            (u0, z0), (u1, z1) = pts[i], pts[i + 1]
            mb.wpoly("y", X0 + 0.015, 0.03, [(u0, 1.2), (u1, 1.2), (u1, z1), (u0, z0)], "stone_dark")
    return mb.obj("Walls")


# ---------------------------------------------------------------- revaklar
def arcade(mb, axis, c, cols, u_start, u_end, depth=0.5):
    """Sütun hattı üstünde sivri kemerli cephe (kemer + ablak taş kuşak + üst duvar). cols: sütun merkezleri.
    u_start/u_end: duvara bitişen uçlar (yarım ayak)."""
    stops = [u_start] + cols + ([u_end] if u_end is not None else [])
    ab = 0.275  # abaküs yarı genişliği
    for i in range(len(stops) - 1):
        a, b = stops[i], stops[i + 1]
        la = a + (0.2 if i == 0 else ab)
        rb = b - (0.2 if (u_end is not None and i == len(stops) - 2) else ab)
        w = rb - la
        if w < 0.5:
            continue
        mid = (la + rb) / 2
        half = w / 2
        rise = COL_APEX - COL_SPRING
        seg = 8
        us = [la + w * k / seg for k in range(seg + 1)]
        pts = [(u, arch_z(half, rise, COL_SPRING, u - mid)) for u in us]
        for k in range(seg):
            (x0, z0), (x1, z1) = pts[k], pts[k + 1]
            vz = 0.32
            mm = "stone_dark" if k % 2 == 0 else "stone_light"
            mb.wpoly(axis, c, depth, [(x0, z0), (x1, z1), (x1, z1 + vz), (x0, z0 + vz)], mm)
            mb.wpoly(axis, c, depth - 0.04, [(x0, z0 + vz), (x1, z1 + vz), (x1, FACADE_TOP), (x0, FACADE_TOP)], "plaster")
    # Ayak üstü dolgular (abaküsten kornişe)
    for i, u in enumerate(stops):
        if i == 0 or (u_end is not None and i == len(stops) - 1):
            ua, ub = (u, u + 0.2) if i == 0 else (u - 0.2, u)
            mb.wbox(axis, c, depth, ua, ub, 0.0, FACADE_TOP, "stone_light")   # duvara yaslı yarım ayak
        else:
            mb.wbox(axis, c, depth - 0.04, u - ab, u + ab, COL_SPRING, FACADE_TOP, "plaster")
    # Korniş + üstte kobalt çini kuşak
    u0, u1 = stops[0], stops[-1] + (0.3 if u_end is None else 0.0)
    mb.wbox(axis, c, depth + 0.24, u0, u1, FACADE_TOP, FACADE_TOP + 0.25, "stone_dark")
    mb.wbox(axis, c, depth + 0.04, u0 + 0.01, u1 - 0.01, FACADE_TOP - 0.28, FACADE_TOP - 0.08, "tile_cobalt")


def column(parts, x, y):
    parts.append(L.box("cb", (x, y, 0.125), (0.5, 0.5, 0.25), "stone_dark"))
    parts.append(L.cyl("cs", (x, y, 0.25 + 1.275), 0.19, 2.55, "marble", segments=10))
    parts.append(L.cyl("cc", (x, y, 2.8 + 0.125), 0.2, 0.25, "stone_light", segments=10, radius_top=0.3))
    parts.append(L.box("ca", (x, y, 3.05 + 0.05), (0.56, 0.56, 0.1), "stone_light"))
    # gergi demiri (kemerler arası, Osmanlı revaklarındaki gibi)


def build_arcades():
    mb = MB()
    arcade(mb, "x", REV_N_Y, COL_N, X0, None)
    arcade(mb, "y", REV_E_X, COL_E + [REV_N_Y], Y0, None)  # köşe sütunu (9, 6) kuzey hattıyla ortak
    obj = mb.obj("Arcades")

    p = []
    for x in COL_N:
        column(p, x, REV_N_Y)
    for y in COL_E:
        column(p, REV_E_X, y)
    # Gergi demirleri (sütun başlarını bağlar)
    for i in range(len(COL_N) - 1):
        a, b = COL_N[i], COL_N[i + 1]
        p.append(L.box("tie", ((a + b) / 2, REV_N_Y, COL_SPRING + 0.08), (b - a, 0.05, 0.05), "iron"))
    p.append(L.box("tie", ((X0 + COL_N[0]) / 2, REV_N_Y, COL_SPRING + 0.08), (COL_N[0] - X0, 0.05, 0.05), "iron"))
    stops_e = [Y0] + COL_E + [REV_N_Y]
    for i in range(len(stops_e) - 1):
        a, b = stops_e[i], stops_e[i + 1]
        p.append(L.box("tie", (REV_E_X, (a + b) / 2, COL_SPRING + 0.08), (0.05, b - a, 0.05), "iron"))
    # Tavanlar (ahşap kirişli) ve çatılar
    p.append(L.box("ceil_n", ((X0 + X1) / 2, (REV_N_Y + Y1) / 2, CEIL_Z + 0.08), (X1 - X0, Y1 - REV_N_Y, 0.16), "plaster"))
    p.append(L.box("ceil_e", ((REV_E_X + X1) / 2, (Y0 + REV_N_Y) / 2, CEIL_Z + 0.08), (X1 - REV_E_X, REV_N_Y - Y0, 0.16), "plaster"))
    for x in [X0 + 0.75 + 1.5 * i for i in range(16)]:
        p.append(L.box("beam", (x, (REV_N_Y + Y1) / 2, CEIL_Z - 0.07), (0.16, Y1 - REV_N_Y - 0.3, 0.14), "wood_dark"))
    for y in [Y0 + 0.75 + 1.5 * i for i in range(10)]:
        p.append(L.box("beam", ((REV_E_X + X1) / 2, y, CEIL_Z - 0.07), (X1 - REV_E_X - 0.3, 0.16, 0.14), "wood_dark"))
    # eğik kiremit çatı (korniş -> duvar)
    ang = math.degrees(math.atan2(0.75, 3.4))
    p.append(L.box("roof_n", ((X0 + X1) / 2, (REV_N_Y + Y1) / 2 - 0.15, 5.45), (X1 - X0 + 0.4, 3.75, 0.22), "roof_tile",
                   rot=(ang, 0, 0)))
    p.append(L.box("roof_e", ((REV_E_X + X1) / 2 - 0.15, (Y0 + REV_N_Y) / 2 - 0.1, 5.45), (3.75, REV_N_Y - Y0 + 0.2, 0.22),
                   "roof_tile", rot=(0, -ang, 0)))
    cols = L.join("Columns", p)
    return obj, cols


# ---------------------------------------------------------------- kapılar
def door_leaf(name, g, hinge_along, side, width, height, thick, mat, deco):
    """Kanat: pivot = menteşe (zemin). side=+1 -> kanat duvar boyunca +u yönüne uzanır. Kapalı konumda export edilir.
    deco: 'harem' | 'divan' | 'lala' | 'dis'."""
    hx, hy, _ = gp(g, hinge_along, 0.0)
    axis = GATES[g]["axis"]
    sz = gsize(g, width, thick, height)
    leaf = L.box(name, (hx, hy, 0.0), sz, mat)
    off = (side * width / 2, 0, height / 2) if axis == "x" else (0, side * width / 2, height / 2)
    leaf.data.transform(Matrix.Translation(off))
    parts = [leaf]
    cu = hinge_along + side * width / 2   # kanat ortası (u)

    def onleaf(du, dz, su, sout, szz, m, both=True, out_off=None):
        for sgn in ((-1, 1) if both else (1,)):
            o = out_off if out_off is not None else (thick / 2 + sout / 2 - 0.004)
            parts.append(L.box("d", gp(g, cu + du, sgn * o, dz), gsize(g, su, sout, szz), m))

    if deco == "dis":
        for zz in (0.35, 1.0, 1.65, 2.3, 2.8):
            onleaf(0, zz, width - 0.04, 0.03, 0.1, "iron")
        for iu in range(4):
            for iz in range(5):
                du = -width / 2 + 0.25 + iu * (width - 0.5) / 3
                onleaf(du, 0.68 + iz * 0.65, 0.06, 0.04, 0.06, "iron")
        onleaf(side * (width / 2 - 0.3), 1.25, 0.05, 0.05, 0.22, "iron")
    elif deco == "divan":
        for zz in (0.5, height - 0.4):
            onleaf(0, zz, width - 0.06, 0.03, 0.08, "gold")
        for zz in (1.2, 2.2):
            onleaf(0, zz, width - 0.06, 0.03, 0.05, "iron")
        onleaf(0, height * 0.55, 0.32, 0.04, 0.32, "gold")
        onleaf(side * (width / 2 - 0.25), 1.3, 0.12, 0.05, 0.12, "gold")
    elif deco == "harem":
        onleaf(0, height * 0.32, width - 0.22, 0.025, height * 0.4, "marble")
        onleaf(0, height * 0.76, width - 0.22, 0.025, height * 0.3, "marble")
        onleaf(side * (width / 2 - 0.13), 1.15, 0.06, 0.05, 0.06, "gold")
    else:  # lala
        for zz in (0.4, height - 0.4):
            onleaf(-side * (width / 2 - 0.3), zz, 0.6, 0.02, 0.07, "iron")
        onleaf(side * (width / 2 - 0.15), 1.1, 0.05, 0.05, 0.05, "iron")
    obj = L.join(name, parts)
    return obj


def tympanum(g, mat, out=0.0, t=0.08):
    """Kanatların üstündeki sabit sivri alınlık (spring -> kemer)."""
    gd = GATES[g]
    mb = MB()
    half = gd["w"] / 2
    rise = gd["apex"] - gd["spring"]
    seg = 10
    pts = [(-half + gd["w"] * i / seg, 0) for i in range(seg + 1)]
    pts = [(u, arch_z(half, rise, gd["spring"], u)) for u, _ in pts]
    axis = gd["axis"]
    ix, iy = gd["inward"]
    c = gd["c"] + (iy if axis == "x" else ix) * out
    for i in range(seg):
        (u0, z0), (u1, z1) = pts[i], pts[i + 1]
        mb.wpoly(axis, c, t, [(gd["u"] + u0, gd["spring"]), (gd["u"] + u1, gd["spring"]),
                              (gd["u"] + u1, z1 - 0.005), (gd["u"] + u0, z0 - 0.005)], mat)
    mb.wbox(axis, c, t + 0.04, gd["u"] - half, gd["u"] + half, gd["spring"] - 0.06, gd["spring"] + 0.04, "stone_dark")
    return mb.obj("tymp_" + g)


def vestibule(g, depth, half_w, height, floor_m="stone_dark", end_m="plaster"):
    """Kapının ardındaki kısa kapalı geçit (avluya göre dışarıda)."""
    gd = GATES[g]
    p = []
    o0 = -(WT / 2)               # duvarın dış yüzü (avluya göre)
    o1 = o0 - depth
    oc = (o0 + o1) / 2
    p.append(L.box("v", gp(g, 0, oc, -0.15), gsize(g, 2 * half_w + 0.6, depth, 0.3), floor_m))
    for s in (-1, 1):
        p.append(L.box("v", gp(g, s * (half_w + 0.15), oc, height / 2), gsize(g, 0.3, depth, height), "plaster"))
    p.append(L.box("v", gp(g, 0, oc, height + 0.15), gsize(g, 2 * half_w + 0.6, depth, 0.3), "plaster"))
    p.append(L.box("v", gp(g, 0, o1 - 0.15, height / 2), gsize(g, 2 * half_w + 0.6, 0.3, height + 0.3), end_m))
    return p


def build_gates():
    objs = []
    # ---------------- harem (kuzey): mütevazı, turkuaz alınlık, ağa sekisi
    g = "harem"
    gd = GATES[g]
    hw = gd["w"] / 2
    lw = hw - 0.03
    door_leaf("Door_harem_L", g, -hw + 0.03, +1, lw, gd["spring"] - 0.01, 0.08, "wood_dark", "harem")
    door_leaf("Door_harem_R", g, hw - 0.03, -1, lw, gd["spring"] - 0.01, 0.08, "wood_dark", "harem")
    objs.append(tympanum(g, "tile_turquoise"))
    fr = arch_parts("hf", gp(g, 0, WT / 2 + 0.06), gd["w"], gd["apex"], 0.14, 0.22, "stone_light", segments=8)
    fr.append(L.box("th", gp(g, 0, 0, 0.01), gsize(g, gd["w"], WT, 0.02), "stone_dark"))
    # harem ağasının sekisi + kör kemer nişi (kapının doğusunda)
    nx = 2.1
    fr.append(L.box("seki", gp(g, nx, WT / 2 + 0.3, 0.22), gsize(g, 1.3, 0.6, 0.44), "stone_light"))
    fr.append(L.box("seki_c", gp(g, nx, WT / 2 + 0.3, 0.47), gsize(g, 1.2, 0.5, 0.06), "cloth_red"))
    fr += arch_parts("niche", gp(g, nx, WT / 2 + 0.04), 1.2, 2.6, 0.08, 0.12, "stone_dark", segments=6)
    objs.append(L.join("Frame_harem", fr))
    objs.append(L.join("Vestibule_harem", vestibule(g, 2.8, hw + 0.25, 3.4)))

    # ---------------- divan (batı): taç kapı (pishtak), kobalt alınlık, altın yazı kuşağı, saçak
    g = "divan"
    gd = GATES[g]
    hw = gd["w"] / 2
    lw = hw - 0.03
    door_leaf("Door_divan_L", g, -hw + 0.03, +1, lw, gd["spring"] - 0.01, 0.12, "wood_dark", "divan")
    door_leaf("Door_divan_R", g, hw - 0.03, -1, lw, gd["spring"] - 0.01, 0.12, "wood_dark", "divan")
    objs.append(tympanum(g, "tile_cobalt"))
    mb = MB()
    PD = 0.8                         # pishtak derinliği (avluya taşar)
    pc = X0 + PD / 2                 # pishtak orta düzlemi (x)
    wall(mb, "y", pc, -3.5, 3.5, [gd], t=PD, top=9.0, m="stone_light", seg=10)
    # çerçeve silmeleri (ön yüz, 3 cm taşar)
    fx = X0 + PD + 0.015
    for (u0, u1, z0, z1) in [(-3.5, -3.2, 0.0, 9.0), (3.2, 3.5, 0.0, 9.0), (-3.5, 3.5, 8.7, 9.0), (-3.2, 3.2, 5.9, 6.1)]:
        mb.box((fx - 0.015, u0, z0), (fx + 0.015, u1, z1), "stone_dark")
    # yazı kuşağı (kobalt) + altın harfler
    mb.box((fx - 0.015, -2.9, 6.35), (fx + 0.02, 2.9, 7.35), "tile_cobalt")
    k = 0
    u = -2.7
    while u < 2.65:
        hh = (0.22, 0.6, 0.38, 0.7, 0.3, 0.5)[k % 6]
        mb.box((fx + 0.02, u, 6.55), (fx + 0.045, u + 0.07, 6.55 + hh), "gold")
        if k % 3 == 1:
            mb.box((fx + 0.02, u - 0.08, 6.5), (fx + 0.045, u + 0.2, 6.56), "gold")
        u += 0.17
        k += 1
    # kemer kenarı altın şerit + köşe madalyonları
    half = hw
    rise = gd["apex"] - gd["spring"]
    pts = [(-half - 0.18 + (2 * half + 0.36) * i / 10, 0) for i in range(11)]
    pts = [(uu, arch_z(half + 0.18, rise + 0.12, gd["spring"], uu)) for uu, _ in pts]
    for i in range(10):
        (u0, z0), (u1, z1) = pts[i], pts[i + 1]
        mb.solid([(fx - 0.015, u0, z0), (fx - 0.015, u1, z1), (fx - 0.015, u1, z1 + 0.12), (fx - 0.015, u0, z0 + 0.12)],
                 [(fx + 0.02, u0, z0), (fx + 0.02, u1, z1), (fx + 0.02, u1, z1 + 0.12), (fx + 0.02, u0, z0 + 0.12)], "gold")
    for sgn in (-1, 1):
        mb.box((fx - 0.015, sgn * 2.45 - 0.3, 4.6), (fx + 0.03, sgn * 2.45 + 0.3, 5.2), "tile_turquoise")
    for sgn in (-1, 1):  # sövelerin iç yüzünde çini
        mb.box((X0 - 0.01, sgn * (hw + 0.005) - 0.01, 0.05), (X0 + PD - 0.05, sgn * (hw + 0.005) + 0.01, 1.4), "tile_turquoise")
    objs.append(mb.obj("Pishtaq_divan"))
    pp = []
    # geniş ahşap saçak + konsollar
    pp.append(L.box("eave", (X0 + PD + 0.8, 0, 8.05), (1.8, 8.6, 0.14), "wood_dark", rot=(0, 10, 0)))
    pp.append(L.box("eave_t", (X0 + PD + 0.8, 0, 8.18), (1.86, 8.66, 0.1), "lead_metal", rot=(0, 10, 0)))
    for yy in (-3.8, -2.0, 0.0, 2.0, 3.8):
        pp.append(L.box("cons", (X0 + PD + 0.55, yy, 7.75), (1.1, 0.12, 0.12), "wood_dark", rot=(0, -30, 0)))
    # eşik + iki yana alçak taş seki (muhafızlar için)
    pp.append(L.box("th", (X0 + 0.1, 0, 0.01), (WT + PD + 0.2, gd["w"], 0.02), "stone_dark"))
    for sgn in (-1, 1):
        pp.append(L.box("guard_step", (X0 + PD + 0.35, sgn * 2.4, 0.06), (0.7, 1.0, 0.12), "stone_dark"))
    objs.append(L.join("PortalDeco_divan", pp))
    objs.append(L.join("Vestibule_divan", vestibule(g, 3.8, hw + 0.4, 5.4, floor_m="marble", end_m="tile_cobalt")))

    # ---------------- lala (doğu revak): sade tek kanat
    g = "lala"
    gd = GATES[g]
    hw = gd["w"] / 2
    door_leaf("Door_lala", g, -hw + 0.03, +1, gd["w"] - 0.06, gd["spring"] - 0.01, 0.07, "wood_dark", "lala")
    objs.append(tympanum(g, "plaster"))
    fr = arch_parts("lf", gp(g, 0, WT / 2 + 0.05), gd["w"], gd["apex"], 0.12, 0.16, "wood_dark", segments=8, rot=(0, 0, 90))
    fr.append(L.box("th", gp(g, 0, 0, 0.01), gsize(g, gd["w"], WT, 0.02), "stone_dark"))
    # kapı yanında ders levhası (küçük yazı tahtası) ve askıda kandil
    fr.append(L.box("plaque", gp(g, 1.25, WT / 2 + 0.03, 1.9), gsize(g, 0.6, 0.04, 0.4), "wood_dark"))
    fr.append(L.box("plaque_t", gp(g, 1.25, WT / 2 + 0.055, 1.9), gsize(g, 0.48, 0.012, 0.28), "tile_turquoise"))
    objs.append(L.join("Frame_lala", fr))
    objs.append(L.join("Vestibule_lala", vestibule(g, 2.3, hw + 0.25, 3.0, floor_m="wood_dark")))

    # ---------------- dış kapı (güney): kalın kapı kulesi, iki sekizgen kule, ağır çift kanat
    g = "dis"
    gd = GATES[g]
    hw = gd["w"] / 2
    lw = hw - 0.03
    door_leaf("Door_dis_L", g, -hw + 0.03, +1, lw, gd["spring"] - 0.01, 0.18, "wood_dark", "dis")
    door_leaf("Door_dis_R", g, hw - 0.03, -1, lw, gd["spring"] - 0.01, 0.18, "wood_dark", "dis")
    objs.append(tympanum(g, "stone_dark", t=0.12))
    gt = []
    # iç yüz: kalın taş çerçeve + yazı kuşağı
    fz = Y0 + 0.15
    for sgn in (-1, 1):
        gt.append(L.box("jamb", (sgn * (hw + 0.35), fz, 2.9), (0.7, 0.3, 5.8), "stone_light"))
    gt.append(L.box("lintel", (0, fz, 5.55), (2 * hw + 1.4, 0.3, 0.7), "stone_light"))
    gt.append(L.box("insc", (0, fz + 0.16, 5.55), (2 * hw + 0.8, 0.04, 0.42), "tile_cobalt"))
    for i in range(12):
        uu = -hw - 0.1 + i * (2 * hw + 0.2) / 11
        gt.append(L.box("lt", (uu, fz + 0.185, 5.5), (0.06, 0.02, (0.18, 0.3, 0.24)[i % 3]), "gold"))
    gt += arch_parts("df", (0, Y0 + 0.08, 0), gd["w"], gd["apex"], 0.16, 0.25, "stone_dark", segments=8)
    gt.append(L.box("th", (0, Y0 - WT / 2, 0.01), (gd["w"], WT, 0.02), "stone_dark"))
    # kuleler
    for sgn in (-1, 1):
        tx, ty = sgn * 3.9, Y0 - 0.6
        gt.append(L.cyl("tower", (tx, ty, 5.0), 1.7, 10.0, "stone_light", segments=8, rot=(0, 0, 22.5)))
        gt.append(L.cyl("tband", (tx, ty, 1.0), 1.74, 0.3, "stone_dark", segments=8, rot=(0, 0, 22.5)))
        gt.append(L.cyl("tband2", (tx, ty, 7.6), 1.74, 0.4, "tile_cobalt", segments=8, rot=(0, 0, 22.5)))
        gt.append(L.cyl("tcorn", (tx, ty, 10.1), 1.95, 0.35, "stone_dark", segments=8, rot=(0, 0, 22.5)))
        gt.append(L.cyl("tcap", (tx, ty, 11.85), 1.95, 3.2, "lead_metal", segments=8, radius_top=0.05, rot=(0, 0, 22.5)))
        gt.append(L.cyl("tfin", (tx, ty, 13.75), 0.06, 0.7, "gold", segments=6))
        gt.append(L.sphere("tball", (tx, ty, 13.55), 0.13, "gold", segments=8, rings=4))
        # mazgal pencereleri (avluya bakan yüzde)
        for zz in (4.2, 8.6):
            gt.append(L.box("slit", (tx, ty + 1.62, zz), (0.18, 0.12, 0.8), "wood_dark"))
    # kapı kulesinin üst kütlesi (duvardan yüksek, mazgallı)
    gt.append(L.box("gh", (0, Y0 - 1.35, 6.9), (6.2, 1.5, 3.2), "stone_light"))  # tünel tavanının üstünde
    for i in range(9):
        gt.append(L.box("cren", (-2.8 + i * 0.7, Y0 - 0.75, 8.75), (0.36, 0.3, 0.5), "stone_light"))
    objs.append(L.join("Gatehouse_dis", gt))
    # tünel (kapının ardı) + dış dünyanın aydınlık ağzı
    tv = vestibule(g, 3.2, hw + 0.1, gd["apex"], floor_m="stone_dark", end_m="sky_glow")
    objs.append(L.join("Vestibule_dis", tv))
    return objs


# ---------------------------------------------------------------- şadırvan
def build_fountain():
    p = []
    n = 8
    R = 1.55
    p.append(L.cyl("basin_floor", (0, 0, 0.1), R, 0.2, "stone_dark", segments=n, rot=(0, 0, 22.5)))
    side = 2 * R * math.tan(math.pi / n)
    for i in range(n):
        a = 2 * math.pi * i / n
        p.append(L.box("rim", ((R - 0.12) * math.cos(a), (R - 0.12) * math.sin(a), 0.33), (0.26, side + 0.02, 0.66), "marble",
                       rot=(0, 0, math.degrees(a))))
        p.append(L.box("rim_t", ((R - 0.12) * math.cos(a), (R - 0.12) * math.sin(a), 0.68), (0.34, side + 0.1, 0.06), "stone_light",
                       rot=(0, 0, math.degrees(a))))
        # musluk (lüle) her yüzde
        p.append(L.box("tap", (0.62 * math.cos(a), 0.62 * math.sin(a), 0.95), (0.18, 0.04, 0.04), "gold",
                       rot=(0, 0, math.degrees(a))))
    p.append(L.cyl("core", (0, 0, 0.75), 0.55, 1.1, "marble", segments=n, rot=(0, 0, 22.5)))
    p.append(L.cyl("core_band", (0, 0, 1.0), 0.57, 0.16, "tile_turquoise", segments=n, rot=(0, 0, 22.5)))
    p.append(L.cyl("core_cap", (0, 0, 1.36), 0.7, 0.12, "stone_light", segments=n, rot=(0, 0, 22.5)))
    p.append(L.dome("core_dome", (0, 0, 1.42), 0.42, "lead_metal", segments=10, rings=5))
    p.append(L.cyl("fin", (0, 0, 1.95), 0.03, 0.3, "gold", segments=6))
    # dış basamak (abdest sekisi) — çok alçak
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        p.append(L.box("stool", (2.05 * math.cos(a), 2.05 * math.sin(a), 0.11), (0.32, 0.32, 0.22), "stone_light",
                       rot=(0, 0, math.degrees(a))))
    L.join("Fountain", p)
    L.cyl("NC_Water", (0, 0, 0.5), R - 0.24, 0.04, "water", segments=n, rot=(0, 0, 22.5))


# ---------------------------------------------------------------- bitkiler, sekiler, fenerler
def build_planting():
    trunks, foliage = [], []
    for (x, y) in [(-8.6, 4.6), (-8.6, -4.6), (-9.8, -7.4)]:
        trunks.append(L.box("planter", (x, y, 0.2), (1.3, 1.3, 0.4), "stone_dark"))
        trunks.append(L.box("planter_t", (x, y, 0.41), (1.36, 1.36, 0.06), "stone_light"))
        trunks.append(L.box("soil", (x, y, 0.42), (1.1, 1.1, 0.04), "stone_dark"))
        trunks.append(L.cyl("trunk", (x, y, 0.8), 0.12, 0.8, "wood_dark", segments=6))
        foliage.append(L.sphere("cypress", (x, y, 3.9), 1.0, "leaf", scale=(0.72, 0.72, 3.2), segments=8, rings=8))
        foliage.append(L.cyl("cypress_tip", (x, y, 7.6), 0.32, 1.1, "leaf", segments=8, radius_top=0.02))
    # Çınar (güneydoğu), etrafında yuvarlak taş seki
    cx, cy = 5.6, -5.0
    trunks.append(L.cyl("cinar", (cx, cy, 2.6), 0.45, 5.2, "wood_dark", segments=10, radius_top=0.32))
    for (dx, dy, dz, rz) in [(0.9, 0.3, 4.9, 35), (-0.7, 0.6, 5.2, -40), (0.1, -0.9, 5.4, 10)]:
        trunks.append(L.cyl("branch", (cx + dx * 0.5, cy + dy * 0.5, dz), 0.16, 2.0, "wood_dark", segments=6,
                            rot=(rz, rz * 0.6, 0)))
    for (dx, dy, dz, r) in [(0, 0, 7.0, 3.3), (1.8, 0.8, 6.4, 2.3), (-1.9, 0.4, 6.6, 2.4), (0.2, -1.9, 6.2, 2.2), (0.3, 1.8, 7.6, 2.0)]:
        foliage.append(L.sphere("canopy", (cx + dx, cy + dy, dz), r, "leaf", scale=(1, 1, 0.7), segments=10, rings=6))
    n = 12
    for i in range(n):
        a = 2 * math.pi * i / n
        trunks.append(L.box("ring_seat", (cx + 1.15 * math.cos(a), cy + 1.15 * math.sin(a), 0.22), (0.5, 0.64, 0.44), "stone_light",
                            rot=(0, 0, math.degrees(a))))
    L.join("Trees", trunks)
    L.join("NC_Foliage", foliage)


def bench(parts, x, y, along_x, length=1.8):
    sx, sy = (length, 0.55) if along_x else (0.55, length)
    parts.append(L.box("b", (x, y, 0.22), (sx, sy, 0.44), "stone_light"))
    parts.append(L.box("bc", (x, y, 0.47), (sx - 0.1, sy - 0.1, 0.06), "cloth_red"))


def build_furniture():
    p = []
    for x in (1.5, 4.5, 7.5, -7.5, -10.5):
        bench(p, x, Y1 - 0.4, True)
    for y in (-7.5, -4.5, 3.0):
        bench(p, X1 - 0.4, y, False)
    # Revakta katip sehpası (rahle) ve kitap sandığı (Lala'nın kapısı yanında)
    p.append(L.box("chest", (X1 - 0.45, 0.9, 0.3), (0.6, 0.9, 0.6), "wood_dark"))
    p.append(L.box("chest_b", (X1 - 0.45, 0.9, 0.45), (0.62, 0.92, 0.06), "gold"))
    # Dış kapı yanında su küpü, binek taşı
    p.append(L.box("binek", (-6.4, Y0 + 0.9, 0.3), (0.9, 0.9, 0.6), "stone_dark"))
    p.append(L.box("binek_s", (-6.4, Y0 + 1.55, 0.15), (0.9, 0.4, 0.3), "stone_dark"))
    L.join("Furniture", p)

    lp = []
    # revak fenerleri (dönüşümlü bölmeler)
    for x in (-10.5, -4.5, 1.5, 7.5):
        lantern(lp, f"MK_Lamp_N_{len(LAMPS) + 1:02d}", x, (REV_N_Y + Y1) / 2, CEIL_Z)
    for y in (-7.5, -1.5, 4.5):
        lantern(lp, f"MK_Lamp_E_{len(LAMPS) + 1:02d}", (REV_E_X + X1) / 2, y, CEIL_Z)
    # divan portalının iki yanında duvar kollu fenerler
    for sgn in (-1, 1):
        lantern(lp, f"MK_Lamp_D_{len(LAMPS) + 1:02d}", X0 + 0.8 + 0.45, sgn * 2.9, 4.1, drop=0.55, bracket=(-1, 0))
    # dış kapı kulelerinin iç yüzünde
    for sgn in (-1, 1):
        lantern(lp, f"MK_Lamp_G_{len(LAMPS) + 1:02d}", sgn * 2.55, Y0 + 0.75, 4.0, drop=0.55, bracket=(0, -1))
    L.join("NC_Lanterns", lp)


# ---------------------------------------------------------------- duvar ötesi siluet (collider yok)
def build_skyline():
    s = []
    # Adalet Kulesi (kuzeybatı)
    tx, ty = -16.2, 6.8
    s.append(L.box("adalet", (tx, ty, 11.0), (3.4, 3.4, 12.0), "stone_light"))
    s.append(L.box("adalet_c", (tx, ty, 17.1), (3.8, 3.8, 0.3), "stone_dark"))
    s.append(L.cyl("adalet_u", (tx, ty, 19.0), 1.85, 3.6, "stone_light", segments=8, rot=(0, 0, 22.5)))
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        s.append(L.box("adalet_w", (tx + 1.72 * math.cos(a), ty + 1.72 * math.sin(a), 19.1), (0.12, 0.5, 1.6), "wood_dark",
                       rot=(0, 0, math.degrees(a))))
    s.append(L.cyl("adalet_k", (tx, ty, 21.0), 2.15, 0.3, "stone_dark", segments=8, rot=(0, 0, 22.5)))
    s.append(L.cyl("adalet_cap", (tx, ty, 23.6), 2.15, 5.0, "lead_metal", segments=8, radius_top=0.05, rot=(0, 0, 22.5)))
    s.append(L.cyl("adalet_fin", (tx, ty, 26.6), 0.06, 1.0, "gold", segments=6))
    # Kubbealtı (batı): kasnak + kurşun kubbe
    dx, dy = -17.8, -0.6
    s.append(L.cyl("drum", (dx, dy, 8.0), 4.3, 4.0, "stone_light", segments=12))
    s.append(L.cyl("drum_c", (dx, dy, 10.1), 4.45, 0.25, "stone_dark", segments=12))
    s.append(L.dome("kubbe", (dx, dy, 10.2), 4.3, "lead_metal", segments=14, rings=6))
    s.append(L.cyl("kubbe_fin", (dx, dy, 15.0), 0.07, 1.4, "gold", segments=6))
    s.append(L.box("divan_block", (-17.8, -0.6, 7.0), (10.0, 11.0, 4.0), "plaster"))
    s.append(L.gable_roof("divan_roof", (-17.8, -0.6, 9.0), (10.0, 11.0, 1.2), "lead_metal", overhang=0.3))
    # Harem (kuzey): kütle + küçük kubbeler
    s.append(L.box("harem_block", (0.0, 13.6, 7.0), (25.0, 7.4, 4.0), "plaster"))
    s.append(L.box("harem_roof", (0.0, 13.6, 9.12), (25.6, 8.0, 0.25), "roof_tile"))
    for (x, y, r) in [(-7.0, 13.4, 1.5), (-1.0, 13.8, 2.0), (5.5, 13.4, 1.4)]:
        s.append(L.cyl("hd", (x, y, 9.7), r, 1.0, "plaster", segments=10))
        s.append(L.dome("hdome", (x, y, 10.2), r, "lead_metal", segments=10, rings=5))
    # bacalar (Osmanlı külahlı bacaları)
    for (x, y) in [(-4.0, 12.4), (9.0, 14.0), (16.0, 3.0)]:
        s.append(L.box("baca", (x, y, 10.0), (0.5, 0.5, 2.4), "plaster"))
        s.append(L.cyl("baca_k", (x, y, 11.5), 0.45, 0.6, "lead_metal", segments=4, radius_top=0.02, rot=(0, 0, 45)))
    # Selamlık (doğu)
    s.append(L.box("selamlik", (16.5, -1.0, 7.0), (7.4, 17.0, 4.0), "plaster"))
    s.append(L.gable_roof("selamlik_roof", (16.5, -1.0, 9.0), (7.4, 17.0, 1.8), "roof_tile", overhang=0.4))
    L.join("NC_Skyline", s)


# ---------------------------------------------------------------- işaretçiler
def markers():
    for g, gd in GATES.items():
        ix, iy = gd["inward"]
        gx, gy, _ = gp(g, 0, 0)
        # eşik işaretçisi: kanat düzlemi (duvar orta düzlemi), avluya bakar
        L.marker(f"MK_Gate_{g}", (gx, gy, 0.0), face((0, 0), (ix, iy)))
    # spawn noktaları (avlunun içinde, kapının ~1 m önü; divanda taç kapı derinliği eklenir)
    spawns = {
        "harem": (-4.5, Y1 - 1.0),
        "divan": (X0 + 0.8 + 1.0, 0.0),
        "lala": (X1 - 1.0, -1.5),
        "dis": (0.0, Y0 + 1.0),
    }
    for g, (x, y) in spawns.items():
        ix, iy = GATES[g]["inward"]
        L.marker(f"MK_Spawn_{g}", (x, y, 0.0), face((0, 0), (ix, iy)))
    L.marker("MK_PlayerSpawn", (spawns["dis"][0], spawns["dis"][1], 0.0), 0.0)
    # muhafızlar: taç kapının iki yanı (sekide), dış kapının iç yanı
    L.marker("MK_Guard_01", (X0 + 0.8 + 0.35, 2.4, 0.12), -90)
    L.marker("MK_Guard_02", (X0 + 0.8 + 0.35, -2.4, 0.12), -90)
    L.marker("MK_Guard_03", (-2.3, Y0 + 0.8, 0.0), 0)
    L.marker("MK_Guard_04", (2.3, Y0 + 0.8, 0.0), 0)
    # ambiyans figürleri
    L.marker("MK_NPC_Agha", (-2.4, Y1 - 0.75, 0.0), 180)                 # harem ağası, sekinin önünde
    L.marker("MK_NPC_Katip_Start", (10.6, 4.6, 0.0), face((10.6, 4.6), (-9.5, -3.6)))
    L.marker("MK_NPC_Katip_Mid", (-3.0, 2.6, 0.0), face((-3.0, 2.6), (-9.5, -3.6)))
    L.marker("MK_NPC_Katip_End", (-9.6, -3.4, 0.0), face((-9.6, -3.4), (-11.2, 0)))
    L.marker("MK_NPC_Fountain", (2.35, 0.0, 0.0), 90)   # abdest alan / testi dolduran
    L.marker("MK_NPC_Bench_01", (4.5, Y1 - 0.75, 0.0), 180)               # kuzey revak sekisinde oturan
    L.marker("MK_NPC_Bench_02", (X1 - 0.75, -4.5, 0.0), 90)               # doğu revak sekisinde oturan
    L.marker("MK_NPC_Gardener", (7.2, -6.6, 0.0), face((7.2, -6.6), (5.6, -5.0)))
    L.marker("MK_NPC_Groom", (-5.5, Y0 + 2.0, 0.0), face((-5.5, Y0 + 2.0), (0, Y0)))                   # binek taşı yanı (av/ahır dönüşü)
    L.marker("MK_Fountain", (0.0, 0.0, 0.0), 0)
    for name, pos in LAMPS:
        L.marker(name, pos, 0)


def preview_lights():
    for (x, y, z, e) in [(0, -4, 6, 300)]:
        ld = bpy.data.lights.new("PrevLight", "POINT")
        ld.energy = e
        lo = bpy.data.objects.new("PrevLight", ld)
        bpy.context.scene.collection.objects.link(lo)
        lo.location = (x, y, z)


def build():
    M()
    build_ground()
    build_walls()
    build_arcades()
    build_gates()
    build_fountain()
    build_planting()
    build_furniture()
    build_skyline()
    markers()


EYE = 1.45

if __name__ == "__main__":
    L.reset()
    build()
    L.finish(NAME, extra_views=[
        ("from_dis", (0.0, Y0 + 1.0, EYE), (-3.0, 6.0, 2.6)),
        ("to_divan", (-2.0, -1.5, EYE), (-12.0, 0.0, 3.2)),
        ("from_harem", (-4.5, Y1 - 1.0, EYE), (-1.0, -6.0, 2.0)),
        ("to_lala", (5.0, -2.5, EYE), (12.0, -1.5, 1.6)),
        ("revak_n", (-10.5, 7.5, EYE), (9.0, 7.5, 2.0)),
        ("to_dis", (1.0, 3.0, EYE), (0.0, -9.0, 3.0)),
        ("to_harem", (-3.0, -2.0, EYE), (-4.5, 9.0, 2.2)),
    ])
