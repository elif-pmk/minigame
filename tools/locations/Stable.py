"""Stable — Ahır ve çiftlik avlusu (Chapter I açılışı, oyunun duygusal merkezi).

Yerleşim (Blender koordinatları, Z yukarı, 1 birim = 1 m):
  - Ahır binası: x = -5..5 (10 m), y = 0..22 (22 m). Ön kapı y=0 (avluya), arka kapı y=22.
    Orta koridor |x| < 1.6 (3.2 m). Bölmeler y = 4.5..16.5 arası, iki yanda 4'er adet (3 x 3 m).
  - Avlu: x = -12.5..12.5, y = -20..0 (25 x 20 m), çitle çevrili. Güney kapısı (y=-20) saraya giden yola açılır.

Kâbus versiyonu için: `build(mats=..., stalls=..., yard_animals=...)` yeniden çağrılabilir (önce L.reset()).
`mats` sözlüğü rol -> palet adı eşlemesidir (DEFAULT_MATS'ı ezer). Dönen sözlük isimli nesneleri verir.
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import math
import loclib as L
from mathutils import Matrix

# ---------------------------------------------------------------- sabitler
BARN_W = 10.0          # dış genişlik (X)
BARN_L = 22.0          # dış uzunluk (Y)
WALL_T = 0.4
EAVE_H = 3.6           # saçak / iç duvar üstü
RIDGE_RISE = 2.6       # mahya yüksekliği (saçaktan)
ROOF_OVERHANG = 0.5
DOOR_W = 3.4           # ahır uç kapıları (net açıklık)
DOOR_H = 3.0
CORR_HALF = 1.6        # koridor yarı genişliği (stall önü x = ±1.6)
INNER_HALF = BARN_W / 2 - WALL_T   # 4.6
STALL_W = 3.0
STALL_Y0 = 4.5
STALL_Y1 = 16.5
HALF_DOOR_H = 1.3
SIDE_WINDOWS = [2.5, 6.0, 9.0, 12.0, 15.0, 19.5]   # yan duvar pencere merkezleri (y)

YARD_X = 12.5
YARD_Y0, YARD_Y1 = -20.0, 0.0
GATE_HALF = 2.2

# Bölmeler: side -1 = sol (x<0), +1 = sağ. occupant: horse / foal / dying / None
STALLS = [
    dict(id="L0", side=-1, y=6.0,  occupant="horse", name="Horse_01", color="horse_brown"),
    dict(id="L1", side=-1, y=9.0,  occupant="foal",  name="Foal_01",  color="animal_white", open_door=True),
    dict(id="L2", side=-1, y=12.0, occupant="dying", name="Horse_Dying", color="animal_white", arch=True),
    dict(id="L3", side=-1, y=15.0, occupant="horse", name="Horse_02", color="animal_black"),
    dict(id="R0", side=1,  y=6.0,  occupant="horse", name="Horse_03", color="animal_white"),
    dict(id="R1", side=1,  y=9.0,  occupant="horse", name="Horse_04", color="horse_brown"),
    dict(id="R2", side=1,  y=12.0, occupant="foal",  name="Foal_02",  color="animal_black", open_door=True),
    dict(id="R3", side=1,  y=15.0, occupant=None,    open_door=True),
]

# Avlu hayvanları: pos=(x,y), rot = Z dönüşü (derece; 0 = +Y'ye bakıyor, + saat yönü tersi)
YARD_ANIMALS = [
    dict(name="Goat_01", kind="goat", color="animal_white", pos=(-8.2, -9.0),  rot=-60),
    dict(name="Goat_02", kind="goat", color="animal_black", pos=(-5.6, -10.6), rot=-20),
    dict(name="Goat_03", kind="goat", color="horse_brown",  pos=(-9.4, -12.4), rot=-80),
    dict(name="Dog_01",  kind="dog",  color="horse_brown",  pos=(2.8, -5.5),   rot=140),
    dict(name="Dog_02",  kind="dog",  color="animal_black", pos=(-2.6, -13.5), rot=-150),
]

# Avlu dekoru konumları
TROUGH_POS = (-6.5, -5.5)
WELL_POS = (7.5, -12.0)
WHEELBARROW_POS = (4.2, -3.2)
YARD_TREES = [(-10.0, -17.0, 1.0), (10.3, -17.2, 0.9)]
OUTER_TREES = [(-16.0, -6.0, 1.2), (16.5, 3.0, 1.1), (-15.0, 12.0, 1.3), (17.0, -15.0, 1.0),
               (9.0, 28.0, 1.2), (-8.0, 30.0, 1.0), (-6.0, -30.0, 0.9), (7.0, -34.0, 1.1)]

# Aile/NPC işaretçileri (avluda, aile gelince durulacak yerler): (x, y, rot_z)
NPC_MARKERS = {
    "MK_NPC_Farmer":        (-3.2, -2.6, 180),
    "MK_NPC_Father":        (0.0, -9.0, 0),
    "MK_NPC_BrotherElder":  (-1.6, -10.0, 0),
    "MK_NPC_BrotherMiddle": (1.6, -10.0, 0),
}
SPAWN = (0.0, 20.5, 180)
LIGHT_YS = [2.5, 7.5, 12.0, 16.5, 20.0]          # arka uç koridor, ön kapıya bakar
FEEDSACK_POS = (-3.7, 19.8)       # ahırın arka depo köşesi
EXIT_PALACE = (0.0, -22.5, 180)

DEFAULT_MATS = {
    "ground": "grass", "yard": "dirt", "road": "dirt",
    "stone": "stone_light", "stone_dark": "stone_dark", "wood": "wood_light", "wood_dark": "wood_dark",
    "roof": "roof_tile", "straw": "straw", "leaf": "leaf", "water": "water",
    "arch": "plaster", "arch_trim": "tile_turquoise", "sack": "plaster", "accent": "cloth_red",
}

_M = dict(DEFAULT_MATS)


def m(role):
    """Rol -> materyal adı (rol değilse doğrudan palet adı kabul edilir)."""
    return _M.get(role, role)


# ---------------------------------------------------------------- yardımcılar
def _finalize(name, parts, loc=(0, 0, 0), rot_z=0.0, pre=None):
    """Parçaları birleştirir, dönüşümleri mesh'e uygular (origin = dünya 0), isteğe bağlı `pre`
    matrisini uygular, sonra nesneyi loc/rot_z'ye yerleştirir. Böylece pivot kontrol altında."""
    parts = [p for p in parts if p is not None]
    if len(parts) == 1:
        obj = parts[0]
        obj.name = name
    else:
        obj = L.join(name, parts)
    obj.data.transform(obj.matrix_basis)
    obj.matrix_basis = Matrix.Identity(4)
    if pre is not None:
        obj.data.transform(pre)
    obj.location = loc
    obj.rotation_euler = (0, 0, math.radians(rot_z))
    obj.name = name
    return obj


def _flatten_arch(root, name):
    """L.arch kök empty + çocuklarını tek mesh'e çevirir, kök empty'yi siler."""
    kids = list(root.children)
    for k in kids:
        mw = k.matrix_world.copy()
        k.parent = None
        k.matrix_world = mw
    import bpy
    bpy.data.objects.remove(root, do_unlink=True)
    return _finalize(name, kids)


def _update():
    import bpy
    bpy.context.view_layer.update()


# Hayvan figürleri yerel +X'e bakacak şekilde kurulur, sonra +Y'ye (Unity ileri) çevrilir.
_FACE_Y = Matrix.Rotation(math.radians(90), 4, "Z")


def _horse_parts(s, c, dark, lying=False):
    P = []
    lift = -0.14 if lying else 0.0   # yatan atta baş/boyun yere doğru kayar (yerel -Y = yer)

    def B(loc, size, mat_, rot=None, dy=0.0):
        P.append(L.box("p", (loc[0] * s, (loc[1] + dy) * s, loc[2] * s), tuple(v * s for v in size), mat_, rot=rot))

    def C(loc, r, h, mat_, seg=6, rt=None, rot=None):
        P.append(L.cyl("p", tuple(v * s for v in loc), r * s, h * s, mat_, segments=seg,
                       radius_top=None if rt is None else rt * s, rot=rot))

    B((0, 0, 1.25), (1.6, 0.55, 0.62), c)                       # gövde
    B((0.55, 0, 1.28), (0.5, 0.6, 0.66), c)                     # göğüs
    for lx in (-0.6, 0.6):
        for ly in (-0.17, 0.17):
            C((lx, ly, 0.5), 0.085, 1.0, c, rt=0.065)           # bacak
            C((lx, ly, 0.06), 0.09, 0.12, dark)                 # toynak
    B((0.85, 0, 1.8), (0.32, 0.28, 0.85), c, rot=(0, 30, 0), dy=lift)      # boyun
    B((0.70, 0, 1.89), (0.1, 0.09, 0.82), dark, rot=(0, 30, 0), dy=lift)   # yele
    B((1.25, 0, 2.05), (0.6, 0.26, 0.28), c, rot=(0, 25, 0), dy=lift)      # baş
    B((1.5, 0, 1.93), (0.12, 0.22, 0.18), dark, rot=(0, 25, 0), dy=lift)   # burun
    for ey in (-0.08, 0.08):
        C((1.0, ey + lift, 2.36), 0.045, 0.16, c, seg=4, rt=0.0)          # kulak
    B((-0.9, 0, 1.15), (0.13, 0.13, 0.75), dark, rot=(0, 20, 0))         # kuyruk
    if lying:
        P.append(L.sphere("p", (0, 0, 0.98 * s), 0.42 * s, c, scale=(1.5, 0.7, 0.8), segments=8, rings=5))  # şişmiş karın
    return P


def _goat_parts(c, dark):
    P = []
    P.append(L.box("p", (0, 0, 0.62), (0.75, 0.32, 0.36), c))
    for lx in (-0.27, 0.27):
        for ly in (-0.1, 0.1):
            P.append(L.cyl("p", (lx, ly, 0.24), 0.045, 0.48, c, segments=5))
    P.append(L.box("p", (0.36, 0, 0.85), (0.16, 0.14, 0.3), c, rot=(0, 25, 0)))
    P.append(L.box("p", (0.5, 0, 0.98), (0.3, 0.16, 0.18), c, rot=(0, 30, 0)))
    for hy in (-0.05, 0.05):
        P.append(L.cyl("p", (0.4, hy, 1.13), 0.03, 0.2, dark, segments=4, radius_top=0.0, rot=(0, -35, 0)))
        P.append(L.box("p", (0.44, hy * 2.4, 1.02), (0.06, 0.12, 0.04), c))
    P.append(L.box("p", (0.6, 0, 0.86), (0.05, 0.05, 0.1), dark))
    P.append(L.box("p", (-0.38, 0, 0.82), (0.05, 0.05, 0.13), c, rot=(0, -30, 0)))
    return P


def _dog_parts(c, dark):
    P = []
    P.append(L.box("p", (0, 0, 0.46), (0.62, 0.24, 0.26), c))
    for lx in (-0.22, 0.22):
        for ly in (-0.08, 0.08):
            P.append(L.cyl("p", (lx, ly, 0.18), 0.045, 0.36, c, segments=5))
    P.append(L.box("p", (0.3, 0, 0.6), (0.14, 0.14, 0.24), c, rot=(0, 30, 0)))
    P.append(L.box("p", (0.42, 0, 0.74), (0.24, 0.2, 0.2), c))
    P.append(L.box("p", (0.58, 0, 0.70), (0.14, 0.12, 0.1), c))
    P.append(L.box("p", (0.655, 0, 0.72), (0.03, 0.05, 0.05), dark))
    for ey in (-0.08, 0.08):
        P.append(L.box("p", (0.38, ey, 0.87), (0.06, 0.05, 0.12), dark))
    P.append(L.box("p", (-0.4, 0, 0.6), (0.06, 0.06, 0.3), c, rot=(0, -40, 0)))
    return P


def _dark_for(color):
    return "wood_dark" if color == "animal_black" else "animal_black"


def make_animal(name, kind, color, loc, rot_z=0.0):
    """Tek nesne hayvan; pivot ayakların dibinde (yatan atta gövde altında), +Y'ye bakar."""
    dark = _dark_for(color)
    if kind == "horse":
        parts, pre = _horse_parts(1.0, color, dark), _FACE_Y
    elif kind == "foal":
        parts, pre = _horse_parts(0.62, color, dark), _FACE_Y
    elif kind == "dying":
        parts = _horse_parts(1.0, color, dark, lying=True)
        # yan yatır: X ekseninde 90° (bacaklar +Y'ye), gövde merkezi origin üstüne, yere otur
        pre = _FACE_Y @ Matrix.Translation((0, 1.25, 0.29)) @ Matrix.Rotation(math.radians(90), 4, "X")
    elif kind == "goat":
        parts, pre = _goat_parts(color, dark), _FACE_Y
    elif kind == "dog":
        parts, pre = _dog_parts(color, dark), _FACE_Y
    else:
        raise ValueError(kind)
    return _finalize(name, parts, (loc[0], loc[1], 0.0), rot_z, pre=pre)


def _tree(x, y, s, parts):
    parts.append(L.cyl("t", (x, y, 1.5 * s), 0.25 * s, 3.0 * s, m("wood_dark"), segments=6, radius_top=0.17 * s))
    parts.append(L.sphere("t", (x, y, 3.7 * s), 1.7 * s, m("leaf"), scale=(1, 1, 0.85), segments=8, rings=5))
    parts.append(L.sphere("t", (x + 0.7 * s, y - 0.4 * s, 4.6 * s), 1.1 * s, m("leaf"), segments=7, rings=4))


def _fence_line(parts, a, b, axis, fixed, gap=None, used=None):
    """Eksene paralel çit: axis 'x' (y=fixed) veya 'y' (x=fixed), a..b arası. gap=(g0,g1) boşluk.
    used: köşelerde üst üste binen (z-fighting yapan) dikmeleri atlamak için ortak küme."""
    used = set() if used is None else used
    spans = [(a, b)] if gap is None else [(a, gap[0]), (gap[1], b)]
    for s0, s1 in spans:
        n = max(1, int(round(abs(s1 - s0) / 2.5)))
        for i in range(n + 1):
            t = s0 + (s1 - s0) * i / n
            p = (t, fixed, 0.6) if axis == "x" else (fixed, t, 0.6)
            key = (round(p[0], 2), round(p[1], 2))
            if key in used:
                continue
            used.add(key)
            parts.append(L.box("f", p, (0.16, 0.16, 1.2), m("wood_dark")))
        mid, ln = (s0 + s1) / 2, abs(s1 - s0)
        for z in (0.5, 1.0):
            if axis == "x":
                parts.append(L.box("f", (mid, fixed, z), (ln, 0.07, 0.13), m("wood")))
            else:
                parts.append(L.box("f", (fixed, mid, z), (0.07, ln, 0.13), m("wood")))


def _hay_bale(parts, loc, rot_z=0):
    parts.append(L.box("h", loc, (1.0, 0.5, 0.45), m("straw"), rot=(0, 0, rot_z)))


def _sack(parts, loc, rot=None, scale=1.0):
    parts.append(L.sphere("s", (loc[0], loc[1], loc[2] + 0.36 * scale), 0.38 * scale, m("sack"),
                          scale=(0.85, 0.65, 1.0), segments=7, rings=5, rot=rot))


# ---------------------------------------------------------------- bölümler
def _build_ground():
    parts = [
        L.box("g", (0, -5, -0.1), (64, 80, 0.2), m("ground")),
        L.box("g", (0, (YARD_Y0 + YARD_Y1) / 2, -0.015), (YARD_X * 2, YARD_Y1 - YARD_Y0, 0.05), m("yard")),
        L.box("g", (0, -32.5, -0.02), (3.6, 25, 0.06), m("road")),
        L.box("g", (0, 23.5, -0.02), (3.6, 3.0, 0.06), m("road")),   # arka kapı önü
    ]
    return _finalize("Ground", parts)


def _build_barn():
    P = []
    hw = BARN_W / 2
    xw = hw - WALL_T / 2   # yan duvar merkez x
    # zemin
    P.append(L.box("b", (0, BARN_L / 2, 0.0), (BARN_W - 0.1, BARN_L - 0.1, 0.08), m("stone_dark")))
    # yan duvarlar: taş taban + pencereli ahşap üst
    for sx in (-1, 1):
        x = sx * xw
        P.append(L.box("b", (x, BARN_L / 2, 0.6), (WALL_T + 0.1, BARN_L, 1.2), m("stone")))
        edges = [0.0]
        for wy in SIDE_WINDOWS:
            edges += [wy - 0.5, wy + 0.5]
        edges.append(BARN_L)
        for i in range(0, len(edges), 2):
            a, b = edges[i], edges[i + 1]
            P.append(L.box("b", (x, (a + b) / 2, 2.4), (WALL_T, b - a, 2.4), m("wood")))
        for wy in SIDE_WINDOWS:
            P.append(L.box("b", (x, wy, 1.6), (WALL_T, 1.0, 0.8), m("wood")))     # denizlik altı
            P.append(L.box("b", (x, wy, 3.2), (WALL_T, 1.0, 0.8), m("wood")))     # lento üstü
            P.append(L.box("b", (x, wy, 2.4), (WALL_T + 0.06, 0.07, 0.8), m("wood_dark")))  # kayıt
            P.append(L.box("b", (x, wy, 2.03), (WALL_T + 0.12, 1.15, 0.07), m("wood_dark")))  # denizlik
        # dış yüzde karkas dikmeler
        for py in [0.1, 4.5, 7.5, 10.5, 13.5, 16.5, BARN_L - 0.1]:
            P.append(L.box("b", (sx * (hw + 0.04), py, 2.4), (0.14, 0.22, 2.4), m("wood_dark")))
        P.append(L.box("b", (sx * (hw + 0.04), BARN_L / 2, 1.23), (0.14, BARN_L, 0.1), m("wood_dark")))
    # uç duvarlar (kapı açıklıklı) + üçgen alınlık
    dh = DOOR_W / 2
    for ey in (WALL_T / 2, BARN_L - WALL_T / 2):
        for sx in (-1, 1):
            cx = sx * (dh + (hw - dh) / 2)
            wlen = hw - dh
            P.append(L.box("b", (cx, ey, 0.6), (wlen, WALL_T + 0.1, 1.2), m("stone")))
            P.append(L.box("b", (cx, ey, 2.4), (wlen, WALL_T, 2.4), m("wood")))
            P.append(L.box("b", (sx * (dh + 0.08), ey, DOOR_H / 2), (0.18, WALL_T + 0.14, DOOR_H), m("wood_dark")))
        P.append(L.box("b", (0, ey, (DOOR_H + EAVE_H) / 2), (DOOR_W, WALL_T, EAVE_H - DOOR_H), m("wood")))
        P.append(L.box("b", (0, ey, DOOR_H + 0.08), (DOOR_W + 0.36, WALL_T + 0.14, 0.18), m("wood_dark")))
        g = L.prism("b", [(-hw, 0), (hw, 0), (0, RIDGE_RISE)], 0.0, WALL_T, m("wood"))
        g.rotation_euler = (math.radians(90), 0, 0)
        g.location = (0, ey + WALL_T / 2, EAVE_H)
        P.append(g)
        # alınlıkta havalandırma deliği hissi: koyu kare
        sgn = -1 if ey < BARN_L / 2 else 1
        P.append(L.box("b", (0, ey + sgn * (WALL_T / 2 + 0.01), EAVE_H + 0.9), (0.9, 0.04, 0.7), m("wood_dark")))
    # çatı: iki eğimli levha + mahya
    ang = math.atan2(RIDGE_RISE, hw)
    run = hw + ROOF_OVERHANG
    slen = run / math.cos(ang) + 0.25
    th = 0.22
    for sx in (-1, 1):
        cx = sx * run / 2
        cz = EAVE_H + (hw - run / 2) * math.tan(ang)
        cx += sx * math.sin(ang) * th / 2
        cz += math.cos(ang) * th / 2
        P.append(L.box("r", (cx, BARN_L / 2, cz), (slen, BARN_L + 2 * ROOF_OVERHANG, th), m("roof"),
                       rot=(0, sx * math.degrees(ang), 0)))
    P.append(L.box("r", (0, BARN_L / 2, EAVE_H + RIDGE_RISE + 0.2), (0.4, BARN_L + 2 * ROOF_OVERHANG + 0.1, 0.25), m("wood_dark")))
    # iç kirişler (bağ kirişleri) ve mahya altı kiriş
    for ty in [1.5, 4.5, 7.5, 10.5, 13.5, 16.5, 19.8]:
        P.append(L.box("k", (0, ty, 3.45), (BARN_W - 0.5, 0.2, 0.24), m("wood_dark")))
        P.append(L.box("k", (0, ty, 3.6 + RIDGE_RISE / 2), (0.16, 0.16, RIDGE_RISE - 0.1), m("wood_dark")))
    P.append(L.box("k", (0, BARN_L / 2, EAVE_H + RIDGE_RISE - 0.15), (0.2, BARN_L - 0.6, 0.2), m("wood_dark")))
    return _finalize("Barn_Structure", P)


def _build_stalls(stalls):
    P = []
    straw = []
    # koridor boyu kiriş + bölme sınır dikmeleri
    bounds = sorted({round(st["y"] - STALL_W / 2, 3) for st in stalls} | {round(st["y"] + STALL_W / 2, 3) for st in stalls})
    for sx in (-1, 1):
        x = sx * CORR_HALF
        P.append(L.box("s", (x, (STALL_Y0 + STALL_Y1) / 2, 3.3), (0.2, STALL_Y1 - STALL_Y0 + 0.2, 0.24), m("wood_dark")))
        for by in bounds:
            P.append(L.box("s", (x, by, 1.65), (0.18, 0.18, 3.3), m("wood_dark")))
            # bölmeler arası ara duvar
            P.append(L.box("s", (sx * (CORR_HALF + INNER_HALF) / 2, by, 0.9), (INNER_HALF - CORR_HALF, 0.1, 1.8), m("wood")))
            P.append(L.box("s", (sx * (CORR_HALF + INNER_HALF) / 2, by, 1.83), (INNER_HALF - CORR_HALF, 0.14, 0.08), m("wood_dark")))
    for st in stalls:
        sx, y = st["side"], st["y"]
        x = sx * CORR_HALF
        cx = sx * (CORR_HALF + INNER_HALF) / 2
        # saman zemin
        straw.append(L.box("st", (cx, y, 0.06), (INNER_HALF - CORR_HALF - 0.05, STALL_W - 0.12, 0.04), m("straw")))
        # yemlik (arka duvarda)
        P.append(L.box("s", (sx * (INNER_HALF - 0.25), y + 0.7, 0.85), (0.45, 0.9, 0.3), m("wood_dark")))
        P.append(L.box("s", (sx * (INNER_HALF - 0.25), y + 0.7, 1.0), (0.35, 0.8, 0.04), m("straw")))
        if st.get("arch"):
            continue
        # sabit yarım panel (bölme önü, y-) + yarım kapı (y+)
        y0 = y - STALL_W / 2 + 0.09
        P.append(L.box("s", (x, y0 + 0.7, HALF_DOOR_H / 2), (0.1, 1.4, HALF_DOOR_H), m("wood")))
        P.append(L.box("s", (x, y0 + 0.7, HALF_DOOR_H), (0.16, 1.4, 0.08), m("wood_dark")))
        if st.get("open_door"):
            # yarım kapı bölme içine açık (ara duvara yaslı)
            P.append(L.box("s", (x + sx * 0.75, y0 + 2.76, HALF_DOOR_H / 2 + 0.05), (1.4, 0.08, HALF_DOOR_H - 0.1), m("wood")))
        else:
            P.append(L.box("s", (x, y0 + 2.1, HALF_DOOR_H / 2 + 0.05), (0.08, 1.4, HALF_DOOR_H - 0.1), m("wood")))
            P.append(L.box("s", (x - sx * 0.05, y0 + 2.1, HALF_DOOR_H / 2 + 0.05), (0.03, 1.3, 0.12), m("wood_dark"),
                           rot=(math.degrees(math.atan2(HALF_DOOR_H - 0.2, 1.3)), 0, 0)))
    P += straw
    return _finalize("Barn_Stalls", P)


def _build_dying_stall(st):
    """Sivri Osmanlı kemerli özel bölme + devrilmiş kova/çuval. Döner: (kemer, dökülen yem)."""
    sx, y = st["side"], st["y"]
    x = sx * CORR_HALF
    root = L.arch("ArchRoot", (x, y, 0), 2.2, 3.0, 0.36, 0.3, m("arch"), segments=10, pointed=True, rot=(0, 0, 90))
    trim = L.arch("ArchTrimRoot", (x, y, 0), 2.04, 2.92, 0.44, 0.08, m("arch_trim"), segments=10, pointed=True, rot=(0, 0, 90))
    _update()
    a = _flatten_arch(root, "ArchMain_tmp")
    t = _flatten_arch(trim, "ArchTrim_tmp")
    extra = [
        # üstte çini bant + yanlarda dolgu dikmeleri (alfiz hissi)
        L.box("a", (x, y, 3.42), (0.42, STALL_W, 0.3), m("arch_trim")),
        L.box("a", (x, y, 3.24), (0.46, STALL_W, 0.06), m("arch")),
    ]
    arch_obj = _finalize("Arch_DyingStall", [a, t] + extra)
    # devrilmiş kova + yırtık çuval + dökülmüş yem
    cx = sx * (CORR_HALF + 1.05)
    F = [
        L.cyl("d", (cx, y + 1.05, 0.2), 0.17, 0.32, m("wood_dark"), segments=8, radius_top=0.14, rot=(90, 0, 20)),
        L.cyl("d", (cx + sx * 0.15, y + 0.55, 0.09), 0.55, 0.04, m("straw"), segments=8),
        L.sphere("d", (cx - sx * 0.35, y + 1.05, 0.2), 0.38, m("sack"), scale=(0.7, 1.0, 0.5), segments=7, rings=5, rot=(0, 0, 30)),
        L.cyl("d", (cx - sx * 0.1, y + 0.75, 0.1), 0.35, 0.05, m("straw"), segments=7),
    ]
    spill = _finalize("DyingStall_SpilledFeed", F)
    return arch_obj, spill


def _build_barn_props():
    P = []
    # ön kısım (y 0.4..4.5): saman balyaları, fıçı, eyer askısı
    _hay_bale(P, (-3.7, 1.6, 0.27))
    _hay_bale(P, (-3.7, 2.15, 0.27))
    _hay_bale(P, (-3.7, 1.85, 0.72))
    P.append(L.cyl("p", (3.9, 1.3, 0.45), 0.4, 0.9, m("wood_dark"), segments=10))
    P.append(L.cyl("p", (3.9, 1.3, 0.92), 0.36, 0.04, m("water"), segments=10))
    for py in (2.5, 3.5):
        P.append(L.box("p", (INNER_HALF - 0.25, py, 1.5), (0.5, 0.1, 0.1), m("wood_dark")))
        P.append(L.box("p", (INNER_HALF - 0.3, py, 1.62), (0.42, 0.5, 0.16), m("accent")))   # eyer örtüsü
    # arka kısım (y 16.5..21.6): saman yığını, kova
    _hay_bale(P, (3.6, 19.0, 0.27), 90)
    _hay_bale(P, (3.6, 20.05, 0.27), 90)
    _hay_bale(P, (3.6, 19.5, 0.72), 90)
    _hay_bale(P, (3.0, 20.8, 0.27))
    P.append(L.cyl("p", (2.5, 17.6, 0.18), 0.17, 0.32, m("wood_dark"), segments=8, radius_top=0.2))
    # dirgen
    P.append(L.box("p", (4.45, 17.3, 1.1), (0.05, 0.05, 2.0), m("wood"), rot=(0, -10, 0)))
    return _finalize("Barn_Props", P)


def _build_feed_sacks():
    P = []
    fx, fy = FEEDSACK_POS
    for dx, dy, z, sc in [(0, -0.45, 0, 1.0), (0, 0.4, 0, 1.0), (0.15, 0.0, 0.55, 0.9), (0.7, -0.6, 0, 0.85)]:
        _sack(P, (fx + dx, fy + dy, z + 0.04), scale=sc)
    P.append(L.box("p", (fx, fy, 0.06), (1.1, 1.8, 0.06), m("wood_dark")))   # palet
    P.append(L.cyl("p", (fx + 0.9, fy + 0.5, 0.2), 0.18, 0.34, m("wood_dark"), segments=8, radius_top=0.21))  # yem kovası
    P.append(L.cyl("p", (fx + 0.9, fy + 0.5, 0.36), 0.18, 0.03, m("straw"), segments=8))
    return _finalize("FeedSacks", P)


def _build_doors():
    """Ahır kapı kanatları (açık), pivot menteşede. Döner: liste."""
    out = []
    dh = DOOR_W / 2
    for ey, tag, sgn in ((0.0, "Front", -1), (BARN_L, "Back", 1)):
        for sx, side in ((-1, "L"), (1, "R")):
            hinge = (sx * dh, ey + sgn * 0.14, 0.0)
            w = dh - 0.05
            parts = [
                L.box("d", (sx * w / 2, 0, DOOR_H / 2 - 0.02), (w, 0.1, DOOR_H - 0.08), m("wood")),
                L.box("d", (sx * w / 2, sgn * 0.06, 0.5), (w, 0.04, 0.16), m("wood_dark")),
                L.box("d", (sx * w / 2, sgn * 0.06, DOOR_H - 0.5), (w, 0.04, 0.16), m("wood_dark")),
                L.box("d", (sx * w / 2, sgn * 0.06, DOOR_H / 2), (0.14, 0.04, math.hypot(w, DOOR_H - 1.0)), m("wood_dark"),
                      rot=(0, sx * math.degrees(math.atan2(w, DOOR_H - 1.0)), 0)),
            ]
            # açık: kanat duvar boyunca dışa yatık (menteşede ~170°)
            out.append(_finalize(f"BarnDoor_{tag}_{side}", parts, hinge, rot_z=0))
    return out


def _build_yard_static():
    P = []
    # çit
    used = {(round(sx * (GATE_HALF), 2), YARD_Y0) for sx in (-1, 1)}   # kapı dikmeleri zaten var
    used = {(k[0], round(k[1], 2)) for k in used}
    _fence_line(P, -YARD_X, -BARN_W / 2 - 0.1, "x", YARD_Y1, used=used)
    _fence_line(P, BARN_W / 2 + 0.1, YARD_X, "x", YARD_Y1, used=used)
    _fence_line(P, YARD_Y0, YARD_Y1, "y", -YARD_X, used=used)
    _fence_line(P, YARD_Y0, YARD_Y1, "y", YARD_X, used=used)
    _fence_line(P, -YARD_X, YARD_X, "x", YARD_Y0, gap=(-GATE_HALF, GATE_HALF), used=used)
    # kapı çerçevesi (saraya çıkış)
    for sx in (-1, 1):
        P.append(L.box("y", (sx * (GATE_HALF + 0.05), YARD_Y0, 1.45), (0.3, 0.3, 2.9), m("wood_dark")))
        P.append(L.box("y", (sx * (GATE_HALF + 0.05), YARD_Y0, 0.15), (0.45, 0.45, 0.3), m("stone")))
    P.append(L.box("y", (0, YARD_Y0, 2.95), (2 * GATE_HALF + 0.9, 0.35, 0.25), m("wood_dark")))
    P.append(L.box("y", (0, YARD_Y0, 2.7), (1.6, 0.08, 0.35), m("wood")))
    # saman balyaları
    for loc, r in [((9.0, -2.6, 0.225), 0), ((10.1, -2.6, 0.225), 0), ((9.55, -2.6, 0.675), 0),
                   ((9.6, -3.5, 0.225), 0), ((-11.0, -15.5, 0.225), 90), ((-3.5, -6.0, 0.225), 25)]:
        _hay_bale(P, loc, r)
    # yem çuvalları (avlu, ahır duvarı dibinde)
    for dx, dy, z in [(0, 0, 0), (0.6, 0.1, 0), (0.3, 0.05, 0.55), (1.2, -0.1, 0)]:
        _sack(P, (-10.6 + dx, -1.2 + dy, z), scale=0.85)
    # ağaçlar
    for x, y, s in YARD_TREES + OUTER_TREES:
        _tree(x, y, s, P)
    # gölgelikteki bank
    P.append(L.box("y", (10.3, -15.4, 0.45), (1.6, 0.4, 0.08), m("wood")))
    for dx in (-0.65, 0.65):
        P.append(L.box("y", (10.3 + dx, -15.4, 0.21), (0.1, 0.35, 0.42), m("wood_dark")))
    return _finalize("Yard_Static", P)


def _build_trough():
    x, y = TROUGH_POS
    P = [
        L.box("t", (x, y, 0.27), (2.2, 0.7, 0.5), m("wood_dark")),
        L.box("t", (x, y, 0.5), (2.0, 0.5, 0.06), m("water")),
    ]
    for dx in (-0.9, 0.9):
        P.append(L.box("t", (x + dx, y, 0.06), (0.15, 0.85, 0.12), m("stone_dark")))
    return _finalize("Trough", P, pre=Matrix.Translation((-x, -y, 0)), loc=(x, y, 0))


def _build_well():
    x, y = WELL_POS
    P = [
        L.cyl("w", (0, 0, 0.4), 0.85, 0.8, m("stone"), segments=12),
        L.cyl("w", (0, 0, 0.81), 0.66, 0.04, m("stone_dark"), segments=12),
        L.cyl("w", (0, 0, 0.84), 0.6, 0.02, m("water"), segments=12),
        L.cyl("w", (0, 0, 2.0), 0.07, 2.1, m("wood"), segments=6, rot=(90, 0, 0)),
        L.gable_roof("w", (0, 0, 2.35), (1.3, 1.9, 0.6), m("roof"), overhang=0.2),
        L.cyl("w", (0.0, 0.3, 1.55), 0.15, 0.26, m("wood_dark"), segments=8),
        L.box("w", (0.0, 0.3, 1.83), (0.02, 0.02, 0.32), m("wood_dark")),
    ]
    for sy in (-1, 1):
        P.append(L.box("w", (0, sy * 0.98, 1.2), (0.14, 0.14, 2.4), m("wood_dark")))
    return _finalize("Well", P, loc=(x, y, 0))


def _build_wheelbarrow():
    x, y = WHEELBARROW_POS
    P = [
        L.box("b", (0, 0, 0.55), (0.9, 0.62, 0.32), m("wood"), rot=(0, -8, 0)),
        L.box("b", (-0.05, 0, 0.75), (0.75, 0.5, 0.12), m("straw"), rot=(0, -8, 0)),
        L.cyl("b", (0.55, 0, 0.23), 0.23, 0.09, m("wood_dark"), segments=10, rot=(90, 0, 0)),
    ]
    for sy in (-1, 1):
        P.append(L.box("b", (-0.35, sy * 0.25, 0.45), (1.5, 0.06, 0.06), m("wood_dark"), rot=(0, -10, 0)))
        P.append(L.box("b", (-0.3, sy * 0.25, 0.2), (0.06, 0.06, 0.4), m("wood_dark")))
    return _finalize("Wheelbarrow", P, loc=(x, y, 0), rot_z=35)


def _feed_marker_for(name, pos, rot, dist):
    a = math.radians(rot)
    fx, fy = -math.sin(a), math.cos(a)
    mx, my = pos[0] + fx * dist, pos[1] + fy * dist
    return L.marker(f"MK_Feed_{name}", (mx, my, 0.0), rot_z=rot + 180)


# ---------------------------------------------------------------- ana giriş
def build(mats=None, stalls=None, yard_animals=None, animals=True):
    """Mekânı kurar (L.reset() sonrası çağır). Döner: {isim: nesne}."""
    global _M
    _M = dict(DEFAULT_MATS)
    if mats:
        _M.update(mats)
    stalls = STALLS if stalls is None else stalls
    yard_animals = YARD_ANIMALS if yard_animals is None else yard_animals
    out = {}

    def keep(o):
        if o is not None:
            out[o.name] = o
        return o

    keep(_build_ground())
    keep(_build_barn())
    keep(_build_stalls(stalls))
    keep(_build_barn_props())
    keep(_build_feed_sacks())
    for d in _build_doors():
        keep(d)
    keep(_build_yard_static())
    keep(_build_trough())
    keep(_build_well())
    keep(_build_wheelbarrow())
    # çıkış kapısı kanatları (avlu içine açık), pivot menteşede
    for sx, side in ((-1, "L"), (1, "R")):
        hinge = (sx * GATE_HALF, YARD_Y0, 0.0)
        # kanat yerel +Y boyunca (avlu içine açık); kapatmak için Z'de -sx*90°
        parts = [L.box("g", (-sx * 0.08, 0.95, z), (0.08, 1.9, 0.12), m("wood")) for z in (0.35, 0.75, 1.15)]
        parts += [L.box("g", (-sx * 0.08, dy, 0.75), (0.1, 0.1, 1.0), m("wood_dark")) for dy in (0.3, 1.85)]
        g = _finalize(f"Gate_{side}", parts, hinge, rot_z=0)
        keep(g)

    for st in stalls:
        sx, y = st["side"], st["y"]
        if st.get("arch"):
            a, sp = _build_dying_stall(st)
            keep(a); keep(sp)
        occ = st.get("occupant")
        if not animals or not occ:
            continue
        face = 90 * sx   # koridora bak
        if occ == "horse":
            ax = sx * (CORR_HALF - 0.1 + 1.55)
        elif occ == "foal":
            ax = sx * (CORR_HALF + 0.35 + 0.96)
        else:  # dying: gövde boyu Y, bacaklar koridora
            ax = sx * (INNER_HALF - 1.3)   # baş/boyun sırt tarafında ~1.2 m uzanır
            face = 180 if sx < 0 else 0
        ay = y + (0.6 if occ == "foal" else 0.0)   # tay açık kapı aralığında görünsün
        keep(make_animal(st["name"], occ, st["color"], (ax, ay), face))
        if occ in ("horse", "foal"):
            L.marker(f"MK_Feed_{st['name']}", (sx * 0.75, ay, 0.0), rot_z=-90 * sx)
        else:
            L.marker(f"MK_View_{st['name']}", (sx * 0.75, y, 0.0), rot_z=-90 * sx)

    if animals:
        for a in yard_animals:
            keep(make_animal(a["name"], a["kind"], a["color"], a["pos"], a["rot"]))
            _feed_marker_for(a["name"], a["pos"], a["rot"], 1.25 if a["kind"] == "goat" else 1.1)

    # işaretçiler
    L.marker("MK_PlayerSpawn", (SPAWN[0], SPAWN[1], 0.0), rot_z=SPAWN[2])
    for n, (x, y, r) in NPC_MARKERS.items():
        L.marker(n, (x, y, 0.0), rot_z=r)
    L.marker("MK_Exit_Palace", (EXIT_PALACE[0], EXIT_PALACE[1], 0.0), rot_z=EXIT_PALACE[2])
    L.marker("MK_FeedSack", (FEEDSACK_POS[0] + 1.3, FEEDSACK_POS[1] - 0.3, 0.0), rot_z=90)
    # iç mekân ışık noktaları (Unity'de Point Light / fener koyulacak yerler)
    for i, ly in enumerate(LIGHT_YS):
        L.marker(f"MK_Light_{i + 1:02d}", (0.0, ly, 3.0))
    return out


def _preview_lights():
    """Sadece önizleme için (FBX'e LIGHT tipi export edilmez): koridor boyunca sıcak nokta ışıklar."""
    import bpy
    for i, ly in enumerate(LIGHT_YS):
        d = bpy.data.lights.new(f"PrevLamp{i}", "POINT")
        d.energy = 350
        d.color = (1.0, 0.82, 0.6)
        d.shadow_soft_size = 0.5
        o = bpy.data.objects.new(f"PrevLamp{i}", d)
        bpy.context.scene.collection.objects.link(o)
        o.location = (0.0, ly, 3.0)


EXTRA_VIEWS = [
    ("overview", (24, -34, 22), (0, -2, 1)),
    ("spawn", (0, 20.5, 1.6), (0, 4, 1.4)),
    ("arch", (1.0, 9.6, 1.6), (-2.6, 12.0, 1.0)),
    ("dying", (-1.0, 10.9, 1.6), (-3.6, 12.6, 0.2)),
    ("yard_gate", (0, -18.5, 1.6), (0, 2, 2.6)),
    ("yard_door", (0.5, -0.8, 1.6), (-7, -10, 0.6)),
    ("frontdoor", (0, 2.0, 1.6), (0, -12, 1.2)),
    ("foal", (0.6, 6.5, 1.6), (-3.0, 9.6, 0.6)),
    ("horses", (0.3, 4.2, 1.6), (3.0, 8.0, 1.4)),
    ("goats", (-5.0, -6.5, 1.6), (-8.0, -10.5, 0.4)),
]

if __name__ == "__main__":
    L.reset()
    build()
    if "--nolights" not in sys.argv:
        _preview_lights()
    L.finish("Stable", extra_views=EXTRA_VIEWS)
