"""HaremCorridor — sarayın harem kanadı: L-şeklinde kemerli koridor, iç avlu ve koridora açılan 6 oda.

Kullanım sahneleri:
  * Chapter I  — küçük kardeşle saklambaç (HIDE_SPOTS / MK_Hide_XX), cariyeler odalarında (MK_NPC_Concubine_XX).
  * Chapter II — koridorda yan bakan üvey kardeşler (MK_NPC_HalfSibling_XX).
  * Kâbus 2    — aynı plan bozulur: başka bir script `build()`'i import edip çağırır.

Yerleşim (Blender koordinatları, Z yukarı, metre):
  * Koridor kolu A: x [-1.5, 1.5], y [0, 27]  (güney uçta giriş kapısı / MK_PlayerSpawn)
  * Koridor kolu B: x [1.5, 19.5], y [24, 27] (doğu uçta çıkış kapısı / MK_Exit)
  * İç avlu: x [1.8, 19.5], y [0, 23.7] (L'nin iç köşesi; açık gökyüzü, şadırvan, servi ağaçları)
  * Odalar: kol A'nın batısında 3 oda (x [-7.3, -1.8]), kol B'nin kuzeyinde 3 oda (y [27.3, 33]).
  * Dua köşesi (mihraplı girinti): kol A batı duvarında, y ~21.5.

Kâbus türevi için: `build(mat_map={"plaster": "nm_pale", ...})` ile materyaller değiştirilebilir;
build() sahneyi sıfırlamaz (önce L.reset() çağır), oluşturduğu nesneleri sözlük olarak döndürür.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math

import bpy
import bmesh

import loclib as L

NAME = "HaremCorridor"
WALL_H = 3.6          # iç mekân duvar yüksekliği (tavan altı)
CEIL_T = 0.25         # tavan kalınlığı
WALL_T = 0.3
BANDS = (             # çini kuşaklar (duvar iki yüzünden 2 cm taşar)
    (1.00, 1.28, "tile_turquoise"),
    (2.55, 2.68, "tile_cobalt"),
)

CORRIDOR = {
    "legA": {"min": (-1.5, 0.0), "max": (1.5, 27.0)},
    "legB": {"min": (1.5, 24.0), "max": (19.5, 27.0)},
}
COURTYARD = {"min": (1.8, 0.0), "max": (19.5, 23.7), "fountain": (10.6, 10.8)}
PRAYER_NICHE = {"min": (-3.4, 19.75), "max": (-1.8, 23.25), "center": (-2.6, 21.5), "door_y": 21.5}


def _room(name, kind, center, fwd, W, D, style=None):
    """fwd = kapıdan odanın içine doğru birim vektör. W = kapı duvarı boyunca iç genişlik, D = derinlik."""
    cx, cy = center
    door = (cx - fwd[0] * (D / 2 + WALL_T / 2), cy - fwd[1] * (D / 2 + WALL_T / 2))
    size_xy = (D, W) if fwd[0] != 0 else (W, D)
    return {"name": name, "kind": kind, "center": center, "fwd": fwd, "W": W, "D": D,
            "size": size_xy, "door": {"pos": door, "width": 1.5, "height": 2.95}, "style": style or {}}


# Odalar (iç ölçüler; duvar kalınlığı hariç)
ROOMS = [
    _room("Laundry", "laundry", (-4.55, 3.5), (-1, 0), 5.7, 5.5),
    _room("Concubine_1", "concubine", (-4.55, 9.5), (-1, 0), 5.7, 5.5,
          dict(sedir="cloth_red", cushion="cloth_cream", rug="cloth_blue", rug_border="gold",
               curtain="cloth_red", hollow=False, storage="chest")),
    _room("Concubine_2", "concubine", (-4.55, 15.5), (-1, 0), 5.7, 5.5,
          dict(sedir="cloth_green", cushion="gold", rug="cloth_red", rug_border="cloth_cream",
               curtain="cloth_green", hollow=True, storage="chest")),
    _room("Children", "children", (4.5, 30.15), (0, 1), 5.7, 5.7),
    _room("Concubine_3", "concubine", (10.5, 30.15), (0, 1), 5.7, 5.7,
          dict(sedir="cloth_blue", cushion="cloth_red", rug="cloth_green", rug_border="gold",
               curtain="cloth_blue", hollow=False, storage="yukluk")),
    _room("HamamAntre", "hamam", (16.5, 30.15), (0, 1), 5.7, 5.7),
]
ROOM_BY_NAME = {r["name"]: r for r in ROOMS}


def local_to_world(room, lx, ly):
    """Oda yerel koordinatı -> dünya XY. ly: kapıdan içeri (+), lx: içeri bakarken sağ (+)."""
    fx, fy = room["fwd"]
    rx, ry = fy, -fx
    cx, cy = room["center"]
    return (cx + lx * rx + ly * fx, cy + lx * ry + ly * fy)


def _hide_local(room):
    """Oda tipine göre saklanma noktaları (yerel). Mobilya kodu aynı formülleri kullanır."""
    hw, hd = room["W"] / 2, room["D"] / 2
    k, st = room["kind"], room["style"]
    out = []
    if k == "laundry":
        out += [(-2.45, hd - 0.35, "büyük küplerin arkası (köşe)"),
                (1.25, 0.45, "asılı çamaşırların ve sepetlerin arkası"),
                (hw - 0.35, -1.6, "çamaşır dolabının alt gözü (içi)")]
    elif k == "concubine":
        if st.get("storage") == "chest":
            out.append((hw - 0.28, hd - 1.85, "sandık ile duvar arası (sandık arkası)"))
        else:
            out.append((hw - 0.35, 0.6, "yüklüğün (gömme dolap) alt gözü (içi)"))
        if st.get("hollow"):
            out.append((1.6, hd - 0.45, "sedir altı (saçaklı örtünün arkası)"))
        if room["name"] != "Concubine_3":
            out.append((hw - 0.75, -hd + 0.75, "perdeli köşe (perde arkası)"))
    elif k == "children":
        out += [(1.8, hd - 0.95, "örtülü sofra masasının altı"),
                (-2.5, 1.5, "yatak ile duvar arası (yatak arkası)")]
    elif k == "hamam":
        out.append((-2.3, hd - 0.6, "paravanın arkası (köşe)"))
    return out


def _compute_hides():
    spots = []
    for r in ROOMS:
        for lx, ly, desc in _hide_local(r):
            x, y = local_to_world(r, lx, ly)
            spots.append({"room": r["name"], "pos": (round(x, 3), round(y, 3), 0.0), "desc": desc})
    fx, fy = COURTYARD["fountain"]
    spots += [
        {"room": "PrayerNiche", "pos": (-2.6, 22.85, 0.0), "desc": "dua köşesi girintisi, duvar ayağının arkası"},
        {"room": "Courtyard", "pos": (fx + 2.0, fy, 0.0), "desc": "avludaki şadırvanın arkası"},
        {"room": "Courtyard", "pos": (17.5, 21.3, 0.0), "desc": "servi ağacının arkası (avlu köşesi)"},
    ]
    for i, s in enumerate(spots):
        s["id"] = "MK_Hide_%02d" % (i + 1)
    return spots


HIDE_SPOTS = _compute_hides()


def _hide_id(room_name, word):
    """Odadaki, açıklamasında `word` geçen saklanma noktasının MK_Hide_XX numarası ("03" gibi)."""
    for h in HIDE_SPOTS:
        if h["room"] == room_name and word in h["desc"]:
            return h["id"][-2:]
    raise KeyError((room_name, word))


# Kapalı saklanma yerlerinin ağızları (Saklambaç'taki HideAndSeekCover bunlara göre kurulur). build() doldurur.
# Her ağız için üç işaretçi (XX = MK_Hide_XX ile aynı numara):
#   MK_HideCover_XX    ağzın alt-orta noktası; kapağın ARKA yüzünün oturacağı düzlemde; rot_z dışarıya (odaya) bakar
#   MK_HideCover_XX_L  aynı düzlemde sol-alt köşe (ağza dışarıdan bakana göre)
#   MK_HideCover_XX_R  aynı düzlemde sağ-üst köşe  -> genişlik = yatay |R - L|, yükseklik = R.z - L.z
# Dolap / yüklük: düzlem yan panellerin ön yüzünün 5 mm önü; genişlik yan panellerin dış kenarları arası (bindirme
# kapak), yükseklik mekândaki açık kapak kanatlarıyla aynı. Örtü (sedir altı, sofra altı): düzlem mekândaki saçaklı
# örtünün arka yüzü; Unity tarafı NC_ örtüyü gizleyip kapak dışında kalan kısmını aynı yerde yeniden kurar.
HIDE_COVERS = []


def _cover(F, hid, lx, ly, z0, z1, width, out_local):
    """Oda yerel çerçevesinde ağız kaydı. (lx, ly) = alt-orta nokta, out_local = yerel dışarı yönü (dx, dy)."""
    rx, ry = F.fy, -F.fx                      # yerel +lx'in dünya karşılığı
    ox = out_local[0] * rx + out_local[1] * F.fx
    oy = out_local[0] * ry + out_local[1] * F.fy
    x, y, _ = F.p(lx, ly)
    HIDE_COVERS.append({"id": hid, "pos": (x, y, z0), "out": (ox, oy), "width": width, "height": z1 - z0})

# Oyuncu / NPC işaretçileri (dünya x, y, z, yön derece; 0 = +Y'ye bakar)
CONCUBINE_SEATS = {"Concubine_1": "MK_NPC_Concubine_01", "Concubine_2": "MK_NPC_Concubine_02",
                   "Concubine_3": "MK_NPC_Concubine_03"}
MARKERS = {
    "MK_PlayerSpawn": ((0.0, 1.0, 0.0), 0),
    "MK_Exit": ((18.9, 25.5, 0.0), -90),
    "MK_NPC_Sibling_Start": ((0.7, 5.6, 0.0), 180),
    "MK_NPC_HalfSibling_01": ((4.65, 24.45, 0.0), 0),
    "MK_NPC_HalfSibling_02": ((9.0, 26.55, 0.0), 180),
    "MK_NPC_HalfSibling_03": ((10.5, 24.45, 0.0), 0),
    "MK_Room_PrayerNiche": ((-2.6, 21.5, 0.0), -90),
    "MK_Courtyard": ((COURTYARD["fountain"][0] - 3.0, COURTYARD["fountain"][1], 0.0), 0),
}
LAMPS_CORRIDOR = [(0, 3.2), (0, 9.5), (0, 15.5), (0, 21.3), (0, 25.5), (4.6, 25.5), (10.5, 25.5), (16.5, 25.5)]

MAT_MAP = {}


def M(name):
    return MAT_MAP.get(name, name)


# ---------------------------------------------------------------- toplu mesh kurucu (duvarlar)
class MB:
    """Tek bmesh içinde çok sayıda dışbükey katı (çok materyalli)."""

    def __init__(self):
        self.bm = bmesh.new()
        self.mats = []

    def _mi(self, m):
        m = M(m)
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


def _arch_z(half, rise, spring, x):
    return spring + rise * max(0.0, 1 - abs(x) / half) ** 0.6


def wall(mb, axis, c, u0, u1, ops=(), t=WALL_T, H=WALL_H, m="plaster", bands=BANDS, ablaq=False, seg=6):
    """Düz duvar; ops = sivri kemerli açıklıklar: dict(u, w, spring, apex, sill=0, grille=False).
    axis 'x' -> duvar X boyunca uzanır (y=c), 'y' -> Y boyunca (x=c)."""
    cur = u0
    for o in sorted(ops, key=lambda o: o["u"]):
        l, r = o["u"] - o["w"] / 2, o["u"] + o["w"] / 2
        _pier(mb, axis, c, t, cur, l, H, m, bands)
        sill = o.get("sill", 0.0)
        if sill > 0:
            mb.wbox(axis, c, t, l, r, 0, sill, m)
            mb.wbox(axis, c, t + 0.06, l - 0.05, r + 0.05, sill - 0.06, sill + 0.015, "stone_light")  # denizlik (üstü sıvadan 1.5 cm yüksek: z-fighting yok)
        half, spring = o["w"] / 2, o["spring"]
        rise = o["apex"] - spring
        pts = [(o["u"] - half + o["w"] * i / seg, 0) for i in range(seg + 1)]
        pts = [(u, _arch_z(half, rise, spring, u - o["u"])) for u, _ in pts]
        for i in range(seg):
            (x0, z0), (x1, z1) = pts[i], pts[i + 1]
            mm = ("roof_tile" if i % 2 == 0 else "plaster") if ablaq else m
            mb.wpoly(axis, c, t, [(x0, z0), (x1, z1), (x1, H), (x0, H)], mm)
        if o.get("grille"):
            sp = 0.26
            n = int(o["w"] / sp)
            off = (o["w"] - (n - 1) * sp) / 2
            for i in range(n):
                u = l + off + i * sp
                mb.wbox(axis, c, 0.05, u - 0.025, u + 0.025, sill, _arch_z(half, rise, spring, u - o["u"]) + 0.02,
                        "wood_dark")
            z = sill + 0.32
            while z < spring - 0.1:
                mb.wbox(axis, c, 0.04, l, r, z - 0.02, z + 0.02, "wood_dark")
                z += 0.32
        cur = r
    _pier(mb, axis, c, t, cur, u1, H, m, bands)


def _pier(mb, axis, c, t, a, b, H, m, bands):
    if b - a < 0.01:
        return
    mb.wbox(axis, c, t, a, b, 0, H, m)
    for z0, z1, bm_ in bands:
        if z1 >= H - 1e-6:
            z1 = H - 0.012   # kuşak duvar üstüyle aynı düzlemde bitmesin (z-fighting)
        mb.wbox(axis, c, t + 0.04, a + 0.004, b - 0.004, z0, z1, bm_)  # uçlar içeride: söve yüzüyle çakışmasın


DOOR = dict(w=1.5, spring=2.2, apex=2.95)
OPEN_ARCADE = dict(w=1.8, spring=2.05, apex=2.9, sill=0.9)
GRILLE_WIN = dict(w=1.8, spring=2.05, apex=2.9, sill=0.6, grille=True)
RIB = dict(w=2.6, spring=2.5, apex=3.35)


def _op(u, kind):
    d = dict(kind)
    d["u"] = u
    return d


# ---------------------------------------------------------------- oda yerel çerçevesi
class Frame:
    def __init__(self, room, parts):
        self.room = room
        self.fx, self.fy = room["fwd"]
        self.yaw = math.degrees(math.atan2(-self.fx, self.fy))
        self.hw, self.hd = room["W"] / 2, room["D"] / 2
        self.parts = parts

    def p(self, lx, ly, z=0.0):
        x, y = local_to_world(self.room, lx, ly)
        return (x, y, z)

    def box(self, lx, ly, z, sx, sy, sz, m, rz=0.0, out=None):
        o = L.box("p", self.p(lx, ly, z), (sx, sy, sz), M(m), rot=(0, 0, self.yaw + rz))
        (self.parts if out is None else out).append(o)
        return o

    def cyl(self, lx, ly, z, r, h, m, seg=8, rt=None, rot=None, out=None):
        rr = (rot[0], rot[1], self.yaw + rot[2]) if rot else (0, 0, self.yaw)
        o = L.cyl("p", self.p(lx, ly, z), r, h, M(m), segments=seg, radius_top=rt, rot=rr)
        (self.parts if out is None else out).append(o)
        return o

    def sph(self, lx, ly, z, r, m, scale=(1, 1, 1), out=None):
        o = L.sphere("p", self.p(lx, ly, z), r, M(m), scale=scale, segments=8, rings=5, rot=(0, 0, self.yaw))
        (self.parts if out is None else out).append(o)
        return o

    def marker(self, name, lx, ly, z=0.0, rz=0.0):
        return L.marker(name, self.p(lx, ly, z), rot_z=self.yaw + rz)


# ---------------------------------------------------------------- küçük parçalar
def lantern(parts, x, y, z_top=WALL_H, drop=0.65):
    zb = z_top - drop
    parts.append(L.cyl("p", (x, y, (z_top + zb) / 2 + 0.1), 0.015, drop - 0.2, M("iron"), segments=4))
    parts.append(L.cyl("p", (x, y, zb + 0.02), 0.17, 0.16, M("gold"), segments=6, radius_top=0.03))
    parts.append(L.cyl("p", (x, y, zb - 0.2), 0.12, 0.3, M("glow"), segments=6))
    parts.append(L.cyl("p", (x, y, zb - 0.38), 0.03, 0.1, M("gold"), segments=6, radius_top=0.16))
    return (x, y, zb - 0.2)


def kup(F, lx, ly, r, h, out=None):
    """Büyük toprak küp (iki kesik koni + ağız)."""
    F.cyl(lx, ly, h * 0.27, r * 0.6, h * 0.54, "roof_tile", seg=10, rt=r, out=out)
    F.cyl(lx, ly, h * 0.54 + h * 0.2, r, h * 0.4, "roof_tile", seg=10, rt=r * 0.55, out=out)
    F.cyl(lx, ly, h * 0.97, r * 0.6, h * 0.08, "roof_tile", seg=10, out=out)


def sedir(F, lx, ly, sx, sy, col, back_cushions, cushion_col, hollow=False, skirt_out=None, along="x"):
    """Alçak sedir. along='x' -> sırt yastıkları +ly tarafında (arka duvar), 'y' -> -lx tarafında (sol duvar)."""
    if hollow:
        top = 0.67
        for ix in (-1, 0, 1):
            for iy in (-1, 1):
                F.box(lx + ix * (sx / 2 - 0.06), ly + iy * (sy / 2 - 0.06), 0.225, 0.08, 0.08, 0.45, "wood_dark")
        F.box(lx, ly, 0.5, sx, sy, 0.1, "wood_dark")
        # saçaklı örtü (collider yok): ön yüz
        if along == "x":
            F.box(lx, ly - sy / 2 - 0.02, 0.27, sx, 0.03, 0.46, col, out=skirt_out)
        else:
            F.box(lx + sx / 2 + 0.02, ly, 0.27, 0.03, sy, 0.46, col, out=skirt_out)
    else:
        top = 0.42
        F.box(lx, ly, 0.15, sx, sy, 0.3, "wood_dark")
    F.box(lx, ly, top - 0.06, sx - 0.04, sy - 0.04, 0.12, col)
    if along == "x":
        n = back_cushions
        step = (sx - 0.3) / n
        for i in range(n):
            F.box(lx - sx / 2 + 0.15 + step * (i + 0.5), ly + sy / 2 - 0.13, top + 0.25, step - 0.08, 0.22, 0.5,
                  cushion_col)
    else:
        n = back_cushions
        step = (sy - 0.3) / n
        for i in range(n):
            F.box(lx - sx / 2 + 0.13, ly - sy / 2 + 0.15 + step * (i + 0.5), top + 0.25, 0.22, step - 0.08, 0.5,
                  cushion_col)
    return top


def rug(F, lx, ly, sx, sy, col, border):
    F.box(lx, ly, 0.01, sx, sy, 0.02, border)
    F.box(lx, ly, 0.025, sx - 0.25, sy - 0.25, 0.02, col)   # kenar üstünden 1.5 cm yüksek


def cupboard(F, ly0, ly1, H, shelf_z, door_out, depth=0.7, bedding=("cloth_cream", "cloth_red", "cloth_blue"),
             cover_id=None):
    """Sağ duvara (+lx) gömülü dolap / yüklük; alt göz boş (saklanma yeri), kapakları açık.
    cover_id verilirse alt gözün ağzı MK_HideCover_<id> olarak kaydedilir (Saklambaç kapağı)."""
    hw = F.hw
    if cover_id:
        # alt göz: yan panellerin ön yüzü lx = hw - depth; kapak kanatları z 0.05 .. shelf_z - 0.01 (aşağıdaki açık
        # kanatlarla aynı), genişlik ly0..ly1 (yan panellerin dış kenarları)
        _cover(F, cover_id, hw - depth - 0.005, (ly0 + ly1) / 2, 0.05, shelf_z - 0.01, ly1 - ly0, (-1, 0))
    cx = hw - depth / 2
    Ln = ly1 - ly0
    cy = (ly0 + ly1) / 2
    # tahtalar yan panellerden 2 cm geride, 1 cm kısa: eş düzlemli yüzler (z-fighting) kalmasın
    bd, bl = depth - 0.02, Ln - 0.02
    F.box(cx + 0.01, cy, H - 0.03, bd, bl, 0.06, "wood_light")
    F.box(cx + 0.01, cy, 0.025, bd, bl, 0.05, "wood_light")
    F.box(cx + 0.01, cy, shelf_z, bd, bl, 0.05, "wood_light")
    for yy in (ly0 + 0.025, ly1 - 0.025):
        F.box(cx, yy, (H - 0.015) / 2, depth, 0.05, H - 0.015, "wood_dark")   # üstü tahtadan 1.5 cm alçak
    F.box(hw - depth + 0.03, cy, H - 0.12, 0.06, Ln - 0.1, 0.12, "wood_dark")  # üst kayıt (yan panellerin arasında)
    # açık kapaklar (90 derece)
    dw = Ln / 2
    for yy, s in ((ly0 - 0.03, -1), (ly1 + 0.03, 1)):
        F.box(hw - depth - dw / 2, yy, shelf_z / 2 + 0.02, dw, 0.04, shelf_z - 0.06, "wood_dark", out=door_out)
        F.box(hw - depth - dw + 0.08, yy + s * 0.03, shelf_z / 2 + 0.05, 0.05, 0.03, 0.05, "gold", out=door_out)
    # üst gözde yatak takımları
    nst = 2
    for i in range(nst):
        yy = ly0 + Ln * (i + 0.5) / nst
        for j, col in enumerate(bedding[:2] if i == 0 else bedding[1:]):
            F.box(cx + 0.02, yy, shelf_z + 0.11 + j * 0.18, depth - 0.15, Ln / nst - 0.15, 0.17, col)


# ---------------------------------------------------------------- oda tipleri
def build_concubine(room, objs):
    parts, skirt, curtain, store, doors = [], [], [], [], []
    F = Frame(room, parts)
    hw, hd, st = F.hw, F.hd, room["style"]
    rug(F, 0.2, -0.1, 3.4, 2.6, st["rug"], st["rug_border"])
    seat = sedir(F, 0, hd - 0.45, room["W"] - 0.1, 0.9, st["sedir"], 5, st["cushion"],
                 hollow=st.get("hollow", False), skirt_out=skirt, along="x")
    if st.get("hollow"):
        # sedir altı örtüsü: saçaklı örtünün arka yüzü ly = hd - 0.905, z 0.04..0.50. Kapak (1.15 m) lx 0.6 ortalı:
        # sandığın (lx >= 1.6) ve yer minderinin (lx 0.85..1.55) önüne düşmez; çıkan kardeş onlara girmez.
        _cover(F, _hide_id(room["name"], "sedir altı"), 0.6, hd - 0.905, 0.04, 0.50, 1.15, (0, -1))
    sedir(F, -hw + 0.45, hd / 2 - 0.9, 0.9, hd, st["sedir"], 2, st["cushion"], along="y")
    for lx, ly in ((-1.4, 0.9), (1.2, 1.1), (-0.4, -1.0)):
        F.box(lx, ly, 0.1, 0.7, 0.7, 0.14, st["cushion"] if lx < 0 else st["sedir"])
    # mangal
    F.cyl(0.3, 0.1, 0.06, 0.28, 0.12, "iron")
    F.cyl(0.3, 0.1, 0.22, 0.26, 0.2, "gold", rt=0.4)
    F.cyl(0.3, 0.1, 0.31, 0.36, 0.03, "iron")
    F.cyl(0.3, 0.1, 0.36, 0.2, 0.1, "glow", seg=6, rt=0.05)
    # ayna + tuvalet masası (kapı duvarı, sol)
    F.box(-1.9, -hd + 0.3, 0.2, 1.0, 0.45, 0.4, "wood_dark")
    F.box(-2.15, -hd + 0.3, 0.46, 0.25, 0.18, 0.12, "gold")
    F.cyl(-1.65, -hd + 0.3, 0.49, 0.06, 0.18, "tile_turquoise", seg=6)
    F.box(-1.9, -hd + 0.05, 1.45, 0.7, 0.05, 0.95, "gold")
    F.box(-1.9, -hd + 0.08, 1.45, 0.56, 0.04, 0.8, "mirror")
    # perdeli köşe (sağ-ön)
    if room["name"] != "Concubine_3":
        a = hw - 1.25
        b = -hd + 1.25
        F.box((a + hw) / 2, b, 2.3, 1.25, 0.04, 0.04, "gold")
        F.box(a, (b - hd) / 2, 2.3, 0.04, 1.25, 0.04, "gold")
        for i in range(3):
            F.box(a + 0.2 + i * 0.4, b + (0.03 if i % 2 else 0), 1.16, 0.42, 0.04, 2.2, st["curtain"], out=curtain)
            F.box(a + (0.03 if i % 2 else 0), -hd + 0.2 + i * 0.4, 1.16, 0.04, 0.42, 2.2, st["curtain"],
                  out=curtain)
        F.box(hw - 0.3, -hd + 0.3, 0.18, 0.36, 0.36, 0.36, "wood_light")  # perdenin arkasında tabure
    # sandık ya da yüklük (sağ duvar)
    if st.get("storage") == "chest":
        cl, cy = hw - 0.95, hd - 1.85
        F.box(cl, cy, 0.25, 0.55, 1.0, 0.5, "wood_dark", out=store)
        F.box(cl, cy, 0.55, 0.6, 1.05, 0.1, "wood_light", out=store)
        for d in (-0.3, 0.3):
            F.box(cl, cy + d, 0.31, 0.62, 0.06, 0.62, "gold", out=store)
        objs["Chest_" + room["name"]] = L.join("Chest_" + room["name"], store)
    else:
        cupboard(F, -0.4, 1.6, 2.4, 1.05, doors, cover_id=_hide_id(room["name"], "yüklü"))
        objs["Cupboard_Doors_" + room["name"]] = L.join("Cupboard_Doors_" + room["name"], doors)
    lamp = lantern(parts, *F.p(0, 0)[:2])
    objs["Room_" + room["name"]] = L.join("Room_" + room["name"], parts)
    if skirt:
        objs["NC_SedirSkirt_" + room["name"]] = L.join("NC_SedirSkirt_" + room["name"], skirt)
    if curtain:
        objs["NC_Curtain_" + room["name"]] = L.join("NC_Curtain_" + room["name"], curtain)
    F.marker(CONCUBINE_SEATS[room["name"]], -0.7, hd - 0.55, seat, 180)
    return [lamp]


def build_laundry(room, objs):
    parts, sheets, doors = [], [], []
    F = Frame(room, parts)
    hw, hd = F.hw, F.hd
    # raflar (arka duvar)
    x0, x1 = -0.6, 2.6
    for ux in (x0, (x0 + x1) / 2, x1):
        F.box(ux, hd - 0.25, 1.05, 0.06, 0.45, 2.1, "wood_light")
    for z in (0.3, 0.9, 1.5, 2.05):
        F.box((x0 + x1) / 2, hd - 0.25, z, x1 - x0, 0.43, 0.04, "wood_light")   # direklerden 1 cm geride
    for i, (ux, z) in enumerate(((-0.3, 0.3), (0.1, 0.3), (1.4, 0.9), (1.8, 0.9), (2.2, 0.9), (-0.2, 1.5),
                                 (0.5, 1.5))):
        F.cyl(ux, hd - 0.25, z + 0.17, 0.12, 0.3, "roof_tile", seg=6, rt=0.08)
    for ux, z, col in ((1.6, 0.3, "cloth_cream"), (2.2, 0.3, "cloth_blue"), (0.4, 0.9, "cloth_cream"),
                       (1.8, 1.5, "cloth_red")):
        F.box(ux, hd - 0.25, z + 0.1, 0.45, 0.35, 0.16, col)
        F.box(ux, hd - 0.25, z + 0.24, 0.42, 0.33, 0.12, "cloth_cream")
    # büyük küpler (sol-arka köşe)
    kup(F, -1.7, hd - 0.65, 0.5, 1.15)
    kup(F, -2.35, hd - 1.4, 0.42, 1.0)
    kup(F, -1.45, hd - 1.7, 0.35, 0.8)
    # çamaşır ipi ve asılı çarşaflar (collider yok)
    F.box(0, -0.2, 2.05, room["W"], 0.02, 0.02, "iron")
    for ux, w, zb, col in ((-1.6, 1.1, 0.75, "cloth_cream"), (-0.25, 0.9, 0.95, "cloth_blue"),
                           (1.15, 1.2, 0.5, "cloth_cream"), (2.35, 0.7, 1.1, "cloth_red")):
        F.box(ux, -0.2, (zb + 2.05) / 2, w, 0.03, 2.05 - zb, col, out=sheets)
        F.box(ux + w * 0.15, -0.16, (zb + 0.15 + 2.05) / 2, w * 0.5, 0.03, 2.05 - zb - 0.15, col, out=sheets)
    # sepetler (çarşafların arkasında)
    for ux, uy in ((0.55, 0.6), (1.95, 0.55)):
        F.cyl(ux, uy, 0.23, 0.32, 0.46, "wood_light", seg=8, rt=0.38)
        F.box(ux, uy, 0.45, 0.5, 0.4, 0.08, "cloth_cream")
    # dolap (sağ duvar, ön)
    cupboard(F, -2.4, -0.8, 1.9, 0.95, doors, depth=0.65, bedding=("cloth_cream", "cloth_blue", "cloth_cream"),
             cover_id=_hide_id("Laundry", "dolab"))
    # yıkama teknesi, kova
    F.cyl(-1.9, -1.6, 0.2, 0.5, 0.4, "wood_light", seg=10, rt=0.56)
    F.cyl(-1.9, -1.6, 0.39, 0.48, 0.03, "tile_turquoise", seg=10)
    F.box(-1.45, -1.25, 0.4, 0.35, 0.05, 0.7, "wood_dark", rz=20)
    F.cyl(-2.4, -2.3, 0.15, 0.17, 0.3, "wood_dark", seg=8, rt=0.2)
    lamp = lantern(parts, *F.p(0, 1.0)[:2])
    objs["Room_Laundry"] = L.join("Room_Laundry", parts)
    objs["NC_Laundry_Sheets"] = L.join("NC_Laundry_Sheets", sheets)
    objs["Cupboard_Doors_Laundry"] = L.join("Cupboard_Doors_Laundry", doors)
    return [lamp]


def build_children(room, objs):
    parts, cloth, horse = [], [], []
    F = Frame(room, parts)
    hw, hd = F.hw, F.hd
    rug(F, 0, -0.3, 3.2, 2.4, "cloth_blue", "cloth_red")
    # iki küçük yatak (arka duvar boyunca, uzun kenar ly)
    for bx, q in ((-1.75, "cloth_red"), (-0.45, "cloth_green")):
        by = hd - 1.0
        F.box(bx, by, 0.11, 0.85, 1.7, 0.22, "wood_light")
        F.box(bx, by, 0.27, 0.78, 1.62, 0.1, "cloth_cream")
        F.box(bx, by - 0.25, 0.35, 0.8, 1.1, 0.06, q)
        F.box(bx, by + 0.6, 0.38, 0.55, 0.28, 0.12, "cloth_cream")
        F.box(bx, hd - 0.08, 0.45, 0.85, 0.06, 0.7, "wood_dark")  # başlık
    F.box(-2.5, hd - 0.4, 0.25, 0.55, 0.5, 0.5, "cloth_cream")   # katlanmış yorgan yığını
    F.box(-2.5, hd - 0.4, 0.55, 0.5, 0.45, 0.1, "cloth_blue")
    # örtülü sofra masası (sağ-arka) — örtünün eteği collider'sız
    tx, ty = 1.8, hd - 0.95
    for dx in (-0.5, 0.5):
        for dy in (-0.3, 0.3):
            F.box(tx + dx, ty + dy, 0.25, 0.06, 0.06, 0.5, "wood_dark")
    F.box(tx, ty, 0.52, 1.2, 0.8, 0.05, "wood_dark")
    F.box(tx, ty, 0.555, 1.3, 0.9, 0.02, "cloth_cream")
    F.box(tx, ty - 0.46, 0.3, 1.3, 0.02, 0.48, "cloth_cream", out=cloth)
    F.box(tx - 0.66, ty, 0.3, 0.02, 0.9, 0.48, "cloth_cream", out=cloth)
    F.box(tx + 0.66, ty, 0.3, 0.02, 0.9, 0.48, "cloth_cream", out=cloth)
    # sofra altı örtüsü: ön etek (arka yüzü ly = ty - 0.45, yan eteklerin iç yüzleri arası 1.3 m, z 0.06..0.54)
    _cover(F, _hide_id(room["name"], "sofra"), tx, ty - 0.45, 0.06, 0.54, 1.3, (0, -1))
    for dx in (-0.3, 0.0, 0.3):
        F.cyl(tx + dx, ty, 0.62, 0.05, 0.1, "tile_cobalt", seg=6)
    # beşik (sağ-ön)
    F.box(2.0, -1.7, 0.42, 0.55, 0.95, 0.3, "wood_light")
    F.box(2.0, -1.7, 0.58, 0.5, 0.85, 0.04, "cloth_green")
    for dx in (-0.22, 0.22):
        F.box(2.0 + dx, -1.7, 0.12, 0.06, 1.1, 0.1, "wood_dark")
        for dy in (-0.42, 0.42):
            F.box(2.0 + dx, -1.7 + dy, 0.24, 0.05, 0.05, 0.3, "wood_dark")
    F.box(2.0, -1.7, 0.95, 0.04, 1.0, 0.04, "wood_dark")
    for dy in (-0.5, 0.5):
        F.box(2.0, -1.7 + dy, 0.75, 0.04, 0.04, 0.45, "wood_dark")
    # minderler, toplar, tahta bloklar
    for lx, ly in ((-1.0, -0.5), (-0.2, -1.4)):
        F.box(lx, ly, 0.1, 0.6, 0.6, 0.14, "cloth_red")
    F.sph(-1.5, -1.5, 0.11, 0.1, "cloth_red")
    F.sph(0.5, 0.7, 0.11, 0.1, "cloth_blue")
    for i, (lx, ly) in enumerate(((0.2, -1.9), (0.35, -1.75), (0.27, -1.85))):
        F.box(lx, ly, 0.06 + (0.12 if i == 2 else 0), 0.12, 0.12, 0.12, "wood_light" if i % 2 else "gold")
    # tahta oyuncak at (ayrı nesne)
    hx, hy = 0.9, -0.4
    hp = []
    F.box(hx, hy, 0.12, 0.75, 0.28, 0.05, "wood_dark", out=hp)
    F.box(hx, hy, 0.5, 0.5, 0.18, 0.2, "wood_light", out=hp)
    F.box(hx + 0.28, hy, 0.62, 0.1, 0.1, 0.28, "wood_light", rz=0, out=hp)
    F.box(hx + 0.36, hy, 0.78, 0.24, 0.12, 0.12, "wood_light", out=hp)
    F.box(hx + 0.31, hy, 0.82, 0.12, 0.13, 0.16, "wood_dark", out=hp)  # yele
    F.box(hx - 0.3, hy, 0.5, 0.12, 0.05, 0.05, "wood_dark", out=hp)  # kuyruk
    for dx in (-0.18, 0.18):
        for dy in (-0.06, 0.06):
            F.box(hx + dx, hy + dy, 0.27, 0.05, 0.05, 0.26, "wood_light", out=hp)
    for dx in (-0.28, 0.28):
        for dy in (-0.16, 0.16):
            F.cyl(hx + dx, hy + dy, 0.08, 0.08, 0.04, "wood_dark", seg=8, rot=(90, 0, 0), out=hp)
    objs["ToyHorse"] = L.join("ToyHorse", hp)
    lamp = lantern(parts, *F.p(0, 0)[:2])
    objs["Room_Children"] = L.join("Room_Children", parts)
    objs["NC_TableCloth_Children"] = L.join("NC_TableCloth_Children", cloth)
    return [lamp]


def build_hamam(room, objs):
    parts, towels, screen = [], [], []
    F = Frame(room, parts)
    hw, hd = F.hw, F.hd
    # mermer zemin + orta kurna
    F.box(0, 0, 0.01, room["W"] - 0.4, room["D"] - 0.4, 0.02, "stone_light")
    F.cyl(0, -0.1, 0.36, 0.55, 0.72, "stone_light", seg=8)
    F.cyl(0, -0.1, 0.735, 0.45, 0.03, "tile_turquoise", seg=8)
    F.cyl(0, -0.1, 0.95, 0.06, 0.4, "gold", seg=6)
    F.box(0, 0.05, 1.1, 0.06, 0.3, 0.06, "gold")
    # seki (arka duvar, sol köşe boş bırakıldı)
    sx0 = -1.2
    F.box((sx0 + hw) / 2, hd - 0.5, 0.225, hw - sx0, 1.0, 0.45, "stone_light")
    F.box((sx0 + hw) / 2, hd - 0.5, 0.48, hw - sx0 - 0.1, 0.9, 0.06, "wood_light")
    for i in range(4):
        F.box(sx0 + 0.6 + i * 1.0, hd - 0.12, 0.75, 0.8, 0.2, 0.45, "cloth_red" if i % 2 else "cloth_cream")
    # kapalı ahşap hamam kapısı (sağ duvar)
    F.box(hw - 0.05, 0.3, 1.05, 0.08, 1.1, 2.1, "wood_dark")
    F.box(hw - 0.1, 0.65, 1.05, 0.04, 0.08, 0.08, "gold")
    # havlu askısı (sol duvar) + peştamallar (collider yok)
    F.box(-hw + 0.12, 0.6, 1.9, 0.04, 3.0, 0.04, "gold")
    for i in range(5):
        col = ("cloth_red", "cloth_blue", "cloth_cream")[i % 3]
        F.box(-hw + 0.14, -0.6 + i * 0.6, 1.33, 0.04, 0.5, 1.1, col, out=towels)
    # nalınlar
    for i in range(3):
        for s in (-0.07, 0.07):
            F.box(-1.4 + i * 0.4 + s, -hd + 0.5, 0.05, 0.1, 0.25, 0.1, "wood_dark")
    # paravan (sol-arka köşe) — ayrı nesne
    a, b = -hw + 0.05, 1.2
    F.box(-2.45, b, 0.95, 0.7, 0.05, 1.8, "wood_light", out=screen)
    F.box(-1.86, b + 0.27, 0.95, 0.7, 0.05, 1.8, "wood_light", rz=45, out=screen)
    F.box(-1.6, b + 0.95, 0.95, 0.05, 0.75, 1.8, "wood_light", out=screen)
    for (lx, ly, sx, sy, rz) in ((-2.45, b, 0.72, 0.07, 0), (-1.86, b + 0.27, 0.72, 0.07, 45),
                                 (-1.6, b + 0.95, 0.07, 0.77, 0)):
        F.box(lx, ly, 1.88, sx, sy, 0.06, "gold", rz=rz, out=screen)
        F.box(lx, ly, 1.0, sx * 0.9 if sx > 0.1 else 0.06, sy * 0.9 if sy > 0.1 else 0.06, 1.2,
              "cloth_red", rz=rz, out=screen)
    lamp = lantern(parts, *F.p(0, 0.6)[:2])
    objs["Room_HamamAntre"] = L.join("Room_HamamAntre", parts)
    objs["NC_Towels_HamamAntre"] = L.join("NC_Towels_HamamAntre", towels)
    objs["Paravan_HamamAntre"] = L.join("Paravan_HamamAntre", screen)
    return [lamp]


ROOM_BUILDERS = {"concubine": build_concubine, "laundry": build_laundry, "children": build_children,
                 "hamam": build_hamam}


# ---------------------------------------------------------------- yapı
def build_structure():
    mb = MB()
    H = WALL_H
    # zemin
    mb.box((-7.6, -0.3, -0.2), (19.8, 33.3, 0.0), "stone_light")
    # tavanlar
    mb.box((-1.8, -0.3, H), (1.8, 27.3, H + CEIL_T), "wood_light")          # kol A + köşe
    mb.box((1.8, 23.7, H), (19.8, 27.3, H + CEIL_T), "wood_light")          # kol B
    mb.box((-7.6, 0.35, H), (-1.8, 18.65, H + CEIL_T), "wood_light")         # A odaları
    mb.box((1.35, 27.3, H), (19.8, 33.3, H + CEIL_T), "wood_light")          # B odaları
    mb.box((-3.7, 19.45, H), (-1.8, 23.55, H + CEIL_T), "wood_light")        # dua köşesi
    # saçaklar (avlu tarafı)
    mb.box((1.8, -0.27, H), (2.6, 23.0, H + 0.15), "wood_dark")
    mb.box((1.8, 23.0, H), (19.77, 23.7, H + 0.15), "wood_dark")
    # --- koridor kol A
    yA_doors = [r["door"]["pos"][1] for r in ROOMS if r["fwd"] == (-1, 0)]
    ops = [_op(y, DOOR) for y in yA_doors] + [_op(PRAYER_NICHE["door_y"], dict(w=2.0, spring=2.3, apex=3.1))]
    wall(mb, "y", -1.65, -0.3, 27.3, ops)                                    # batı (odalar)
    court_A = [(1.8, GRILLE_WIN), (4.8, OPEN_ARCADE), (7.8, GRILLE_WIN), (10.8, dict(w=1.6, spring=2.2, apex=3.0)),
               (13.8, GRILLE_WIN), (16.8, OPEN_ARCADE), (19.8, GRILLE_WIN), (22.6, OPEN_ARCADE)]
    wall(mb, "y", 1.65, -0.3, 23.7, [_op(u, k) for u, k in court_A])         # doğu (avlu)
    wall(mb, "x", -0.15, -1.8, 1.8, [_op(0, dict(w=1.6, spring=2.2, apex=3.0))])   # güney uç (giriş)
    # --- koridor kol B
    xB_doors = [r["door"]["pos"][0] for r in ROOMS if r["fwd"] == (0, 1)]
    wall(mb, "x", 27.15, -1.8, 19.8, [_op(x, DOOR) for x in xB_doors])       # kuzey (odalar)
    court_B = [(3.3, OPEN_ARCADE), (6.0, GRILLE_WIN), (9.0, OPEN_ARCADE), (12.0, GRILLE_WIN),
               (15.0, OPEN_ARCADE), (18.0, GRILLE_WIN)]
    wall(mb, "x", 23.85, 1.5, 19.5, [_op(u, k) for u, k in court_B])         # güney (avlu)
    wall(mb, "y", 19.65, 23.7, 27.3, [_op(25.5, dict(w=1.6, spring=2.2, apex=3.0))])  # doğu uç (çıkış)
    # --- kemer kuşakları (ablak: kırmızı/beyaz taş)
    for y in (6.5, 12.5, 18.5, 23.85):
        wall(mb, "x", y, -1.5, 1.5, [_op(0, RIB)], t=0.35, bands=(), ablaq=True)
    for x in (1.65, 7.5, 13.5):
        wall(mb, "y", x, 24.0, 27.0, [_op(25.5, RIB)], t=0.35, bands=(), ablaq=True)
    # --- odalar
    for y in (0.5, 6.5, 12.5, 18.5):
        wall(mb, "x", y, -7.6, -1.8)
    wall(mb, "y", -7.45, 0.35, 18.65)
    for x in (1.5, 7.5, 13.5, 19.5):
        wall(mb, "y", x, 27.3, 33.3)
    wall(mb, "x", 33.15, 1.35, 19.8)
    # --- dua köşesi girintisi
    wall(mb, "y", -3.55, 19.45, 23.55)
    for y in (19.6, 23.4):
        wall(mb, "x", y, -3.7, -1.8)
    wall(mb, "y", -3.37, 20.85, 22.15, [_op(21.5, dict(w=0.9, spring=1.3, apex=2.0))], t=0.06, H=2.3,
         m="tile_turquoise", bands=())                                       # mihrap
    mb.box((-3.395, 21.05, 0.0), (-3.375, 21.95, 2.0), "tile_cobalt")
    # --- avlu duvarları
    wall(mb, "y", 19.65, -0.3, 23.7, H=4.0, bands=((3.85, 4.0, "tile_turquoise"),))
    wall(mb, "x", -0.15, 1.8, 19.8, H=4.0, bands=((3.85, 4.0, "tile_turquoise"),))
    return mb.obj("Harem_Structure")


def build_corridor_decor(objs):
    parts = []
    # koridor halıları
    parts.append(L.box("p", (0, 12.1, 0.01), (1.6, 23.6, 0.02), M("cloth_red")))
    parts.append(L.box("p", (0, 12.1, 0.025), (1.3, 23.3, 0.02), M("cloth_blue")))
    parts.append(L.box("p", (9.2, 25.5, 0.01), (20.0, 1.6, 0.02), M("cloth_red")))
    parts.append(L.box("p", (9.2, 25.5, 0.025), (19.7, 1.3, 0.02), M("cloth_blue")))
    # köşede iki büyük vazo
    for x, y in ((-1.05, 26.55), (19.0, 26.55)):
        parts.append(L.cyl("p", (x, y, 0.3), 0.22, 0.6, M("tile_cobalt"), segments=8, radius_top=0.32))
        parts.append(L.cyl("p", (x, y, 0.75), 0.32, 0.3, M("tile_cobalt"), segments=8, radius_top=0.12))
        parts.append(L.cyl("p", (x, y, 0.95), 0.12, 0.12, M("gold"), segments=8, radius_top=0.16))
    # duvar dibi alçak sedir (bekleme) — kol B kuzey duvarı, kapılar arası
    for x in (7.5, 13.5):
        parts.append(L.box("p", (x, 26.6, 0.15), (1.8, 0.5, 0.3), M("wood_dark")))
        parts.append(L.box("p", (x, 26.6, 0.36), (1.76, 0.46, 0.12), M("cloth_green")))
    # dua köşesi: seccade, rahle, kandil
    cx, cy = PRAYER_NICHE["center"]
    parts.append(L.box("p", (cx - 0.1, cy, 0.01), (1.4, 0.85, 0.02), M("gold")))
    parts.append(L.box("p", (cx - 0.1, cy, 0.025), (1.25, 0.7, 0.02), M("cloth_red")))
    parts.append(L.box("p", (-3.05, cy + 0.9, 0.15), (0.4, 0.3, 0.3), M("wood_dark")))           # rahle
    parts.append(L.box("p", (-3.05, cy + 0.9, 0.34), (0.38, 0.34, 0.04), M("wood_dark"), rot=(0, 20, 0)))
    parts.append(L.box("p", (-3.05, cy + 0.9, 0.38), (0.26, 0.22, 0.04), M("cloth_green"), rot=(0, 20, 0)))
    parts.append(L.cyl("p", (-2.2, 20.15, 0.4), 0.25, 0.8, M("roof_tile"), segments=8, radius_top=0.32))
    lamps = [lantern(parts, x, y) for x, y in LAMPS_CORRIDOR]
    lamps.append(lantern(parts, cx, cy, drop=0.9))
    objs["Corridor_Decor"] = L.join("Corridor_Decor", parts)
    # kapılar (ayrı nesneler; açılabilir)
    objs["Door_Entrance"] = L.box("Door_Entrance", (0, -0.34, 1.5), (1.75, 0.08, 3.0), M("wood_dark"))
    objs["Door_Exit"] = L.box("Door_Exit", (19.84, 25.5, 1.5), (0.08, 1.75, 3.0), M("wood_dark"))
    return lamps


def build_courtyard(objs):
    parts = []
    c0, c1 = COURTYARD["min"], COURTYARD["max"]
    fx, fy = COURTYARD["fountain"]
    parts.append(L.box("p", ((c0[0] + c1[0]) / 2, (c0[1] + c1[1]) / 2, 0.0), (c1[0] - c0[0], c1[1] - c0[1], 0.03),
                       M("grass")))
    # taş yollar (kesişim şadırvanın altında kalır)
    parts.append(L.box("p", ((c0[0] + fx - 1.5) / 2, fy, 0.025), (fx - 1.5 - c0[0], 1.4, 0.02), M("stone_light")))
    parts.append(L.box("p", ((fx + 1.5 + c1[0]) / 2, fy, 0.025), (c1[0] - fx - 1.5, 1.4, 0.02), M("stone_light")))
    parts.append(L.box("p", (fx, (c0[1] + fy - 1.5) / 2, 0.025), (1.4, fy - 1.5 - c0[1], 0.02), M("stone_light")))
    parts.append(L.box("p", (fx, (fy + 1.5 + c1[1]) / 2, 0.025), (1.4, c1[1] - fy - 1.5, 0.02), M("stone_light")))
    # şadırvan
    parts.append(L.cyl("p", (fx, fy, 0.375), 1.7, 0.75, M("stone_light"), segments=8))
    parts.append(L.cyl("p", (fx, fy, 0.76), 1.45, 0.04, M("tile_turquoise"), segments=8))
    parts.append(L.cyl("p", (fx, fy, 0.08), 1.8, 0.16, M("tile_cobalt"), segments=8))
    parts.append(L.cyl("p", (fx, fy, 1.25), 0.2, 1.0, M("stone_light"), segments=8))
    parts.append(L.cyl("p", (fx, fy, 1.8), 0.15, 0.2, M("stone_light"), segments=8, radius_top=0.6))
    parts.append(L.cyl("p", (fx, fy, 1.92), 0.55, 0.04, M("tile_turquoise"), segments=8))
    parts.append(L.cyl("p", (fx, fy, 2.1), 0.1, 0.3, M("gold"), segments=6, radius_top=0.0))
    # serviler
    for x, y in ((4.2, 2.8), (17.0, 2.8), (17.0, 20.6), (4.2, 20.6)):
        parts.append(L.cyl("p", (x, y, 0.3), 0.14, 0.6, M("wood_dark"), segments=6))
        parts.append(L.cyl("p", (x, y, 2.9), 0.75, 5.0, M("cloth_green"), segments=8, radius_top=0.05))
    # gül çalıları
    for x, y in ((7.0, 6.5), (14.2, 6.5), (7.0, 15.1), (14.2, 15.1)):
        parts.append(L.sphere("p", (x, y, 0.35), 0.5, M("cloth_green"), scale=(1.4, 1.0, 0.8), segments=8, rings=5))
        for dx, dy in ((-0.3, 0.2), (0.35, -0.1), (0.0, -0.3)):
            parts.append(L.sphere("p", (x + dx, y + dy, 0.68), 0.1, M("cloth_red"), segments=6, rings=4))
    objs["Courtyard_Decor"] = L.join("Courtyard_Decor", parts)


def build(mat_map=None):
    """Mekânı kurar. Sahne önceden L.reset() ile temizlenmiş olmalı. Oluşan nesneleri sözlükle döndürür.
    mat_map: {"plaster": "nm_pale", ...} — kâbus türevleri için materyal ikamesi."""
    global MAT_MAP
    MAT_MAP = dict(mat_map or {})
    HIDE_COVERS.clear()
    L.mat("glow", (1.0, 0.72, 0.35), emission=4.0)
    L.mat("mirror", (0.82, 0.86, 0.9), roughness=0.15, metallic=0.9)
    objs = {"Harem_Structure": build_structure()}
    lamps = build_corridor_decor(objs)
    build_courtyard(objs)
    for r in ROOMS:
        lamps += ROOM_BUILDERS[r["kind"]](r, objs)
    # Fener gövdeleri ilgili dekor nesnesinde (statik); Unity ışıkları için konumlar işaretçi olarak:
    for i, p in enumerate(lamps):
        L.marker("MK_Lamp_%02d" % (i + 1), p)
    # işaretçiler
    for name, (pos, rz) in MARKERS.items():
        L.marker(name, pos, rot_z=rz)
    for r in ROOMS:
        L.marker("MK_Room_" + r["name"], (r["center"][0], r["center"][1], 0.0),
                 rot_z=math.degrees(math.atan2(-r["fwd"][0], r["fwd"][1])))
    for h in HIDE_SPOTS:
        L.marker(h["id"], h["pos"])
    for c in HIDE_COVERS:
        (x, y, z), (ox, oy) = c["pos"], c["out"]
        rx, ry = -oy, ox                       # ağza dışarıdan bakanın sağı
        hw = c["width"] / 2
        L.marker("MK_HideCover_" + c["id"], (x, y, z), rot_z=math.degrees(math.atan2(-ox, oy)))
        L.marker("MK_HideCover_%s_L" % c["id"], (x - rx * hw, y - ry * hw, z))
        L.marker("MK_HideCover_%s_R" % c["id"], (x + rx * hw, y + ry * hw, z + c["height"]))
    objs["lamps"] = lamps
    return objs


def _preview_lights(lamps):
    """Sadece önizleme için (FBX'e ışık export edilmez)."""
    for i, p in enumerate(lamps):
        d = bpy.data.lights.new("PL%d" % i, "POINT")
        d.energy = 120
        d.color = (1.0, 0.8, 0.55)
        o = bpy.data.objects.new("PL%d" % i, d)
        bpy.context.scene.collection.objects.link(o)
        o.location = (p[0], p[1], p[2] - 0.3)


if __name__ == "__main__":
    L.reset()
    _objs = build()
    _preview_lights(_objs["lamps"])
    L.finish(NAME, extra_views=[
        ("corridorA", (0, 0.6, 1.6), (0, 20, 1.5)),
        ("corridorB", (-0.5, 25.5, 1.6), (19, 25.5, 1.4)),
        ("laundry", (-2.0, 3.5, 1.6), (-7.3, 3.8, 0.7)),
        ("concubine1", (-2.0, 9.5, 1.6), (-7.3, 10.0, 0.7)),
        ("concubine2", (-2.0, 15.5, 1.6), (-7.3, 15.5, 0.6)),
        ("children", (4.5, 27.5, 1.6), (4.5, 33, 0.5)),
        ("concubine3", (10.5, 27.5, 1.6), (10.5, 33, 0.6)),
        ("hamam", (16.5, 27.5, 1.6), (16.5, 33, 0.6)),
        ("courtyard", (2.3, 10.8, 1.6), (19, 12, 1.2)),
        ("prayer", (0.8, 21.5, 1.6), (-3.4, 21.5, 1.1)),
    ])
