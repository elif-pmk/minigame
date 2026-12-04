"""Mekân malzemeleri için döşenebilir (tileable) prosedürel dokular üretir (numpy + Pillow, Blender gerekmez).

    python tools/locations/textures.py

Çıktı: Assets/Locations/_Textures/<aile>_albedo.png (gri ayrıntı, ana renkle çarpılır) ve <aile>_normal.png.
Unity tarafında LocationModelPostprocessor malzeme adına göre aileyi seçer (ör. M_wood_dark -> wood),
palet rengini korur, bu dokuları ve UV ölçeğini ekler. Dokular dünya ölçeğinde UV'lerle (1 UV = 1 m) döşenir;
her ailenin kapladığı metre loclib.TEXTURE_METERS / LocationModelPostprocessor ile aynı olmalı.
"""
import os

import numpy as np
from PIL import Image

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(REPO, "Assets", "Locations", "_Textures")
N = 512


def rng(seed):
    return np.random.default_rng(seed)


def fbm(seed, scale, octaves=4, persistence=0.5, aniso=(1.0, 1.0)):
    """Periyodik (döşenebilir) fraktal gürültü, 0..1. scale = en kaba dalga sayısı (doku boyunca)."""
    r = rng(seed)
    fy = np.fft.fftfreq(N)[:, None] * N / aniso[1]
    fx = np.fft.fftfreq(N)[None, :] * N / aniso[0]
    f = np.sqrt(fx * fx + fy * fy)
    out = np.zeros((N, N))
    amp = 1.0
    for o in range(octaves):
        s = scale * (2 ** o)
        band = np.exp(-((f - s) ** 2) / (2 * (s * 0.5) ** 2))
        spec = np.fft.fft2(r.standard_normal((N, N))) * band
        layer = np.real(np.fft.ifft2(spec))
        layer /= (np.abs(layer).max() + 1e-9)
        out += layer * amp
        amp *= persistence
    out -= out.min()
    return out / (out.max() + 1e-9)


def blur(a, radius):
    """Periyodik gauss bulanıklığı (FFT)."""
    fy = np.fft.fftfreq(N)[:, None]
    fx = np.fft.fftfreq(N)[None, :]
    g = np.exp(-2 * (np.pi ** 2) * (radius ** 2) * (fx * fx + fy * fy))
    return np.real(np.fft.ifft2(np.fft.fft2(a) * g))


def normal_from_height(h, strength):
    """Yükseklikten normal haritası (OpenGL / Unity: Y yukarı), sarmalı türev -> dikişsiz."""
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    # görüntü satırları aşağı doğru artar; UV v yukarı -> dy işaretini çevir
    nx, ny, nz = -dx, dy, np.ones_like(h)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    rgb = np.stack([nx / ln, ny / ln, nz / ln], axis=-1) * 0.5 + 0.5
    return (np.clip(rgb, 0, 1) * 255).astype(np.uint8)


def save(name, albedo, height, strength, mean=0.9):
    """albedo: 0..1 gri ayrıntı. Ortalaması 'mean'e çekilir ki palet rengi fazla kararmasın."""
    a = np.clip(albedo, 0, None)
    a = a * (mean / (a.mean() + 1e-9))
    a = np.clip(a, 0, 1)
    img = (a * 255).astype(np.uint8)
    Image.fromarray(np.stack([img] * 3, axis=-1), "RGB").save(os.path.join(OUT, f"{name}_albedo.png"), optimize=True)
    Image.fromarray(normal_from_height(height, strength), "RGB").save(os.path.join(OUT, f"{name}_normal.png"), optimize=True)
    print(f"[textures] {name}: mean={a.mean():.2f}")


yy, xx = np.mgrid[0:N, 0:N] / N  # 0..1, xx = u (yatay), yy = v


def wood():
    # 2 m x 2 m: U boyunca uzanan 10 tahta (20 cm), rastgele ek yerleri, uzun lif
    rows = 10
    r = rng(1)
    row = np.floor(yy * rows).astype(int)
    fy = yy * rows - row
    tone = r.uniform(0.78, 1.08, rows)[row]
    # ek yerleri: her sırada 1-2 ek
    joints = np.zeros((N, N))
    shift = r.uniform(0, 1, rows)[row]
    lu = (xx + shift) % 1.0
    plank_len = r.choice([0.5, 1.0], rows)[row]
    seg = np.floor(lu / plank_len)
    tone = tone * (0.92 + 0.12 * (np.sin(seg * 12.9898 + row * 78.233) * 43758.5453 % 1.0))
    ju = (lu / plank_len) % 1.0
    joints = np.minimum(ju, 1 - ju) * plank_len * N  # piksel cinsinden ek yerine uzaklık
    grain = fbm(2, 2, 5, 0.55, aniso=(1.0, 12.0))
    rings = np.sin((yy * 90 + grain * 9 + row * 3.1) * np.pi) * 0.5 + 0.5
    fine = fbm(3, 24, 3, 0.5, aniso=(1.0, 8.0))
    seam = np.clip(np.minimum(fy, 1 - fy) * N / rows / 2.5, 0, 1)  # sıra kenarı
    jseam = np.clip(joints / 2.0, 0, 1)
    # kiriş/direklerde de kullanıldığı için derzler hafif; asıl karakter lif ve tahta tonu
    edge = seam * (0.5 + 0.5 * jseam)
    albedo = tone * (0.72 + 0.2 * rings + 0.2 * fine) * (0.62 + 0.38 * edge)
    height = 0.4 * fine + 0.25 * rings + 1.2 * edge
    save("wood", albedo, height, 2.2)


def stone():
    # 2 m: sıra yüksekliği 25 cm (8 sıra), blok uzunluğu 40-70 cm, harç derzi
    rows = 8
    r = rng(4)
    row = np.floor(yy * rows).astype(int)
    fy = yy * rows - row
    out_tone = np.ones((N, N))
    edge_u = np.ones((N, N))
    for k in range(rows):
        m = row == k
        cuts = [0.0]
        while cuts[-1] < 1.0:
            cuts.append(cuts[-1] + r.uniform(0.2, 0.35))
        cuts = np.array(cuts) / cuts[-1]
        off = r.uniform(0, 1)
        u = (xx[m] + off) % 1.0
        idx = np.searchsorted(cuts, u, side="right") - 1
        d = np.minimum(u - cuts[idx], cuts[idx + 1] - u)
        tones = r.uniform(0.75, 1.1, len(cuts))
        out_tone[m] = tones[idx]
        edge_u[m] = d * N
    edge_v = np.minimum(fy, 1 - fy) * N / rows
    d = np.minimum(edge_u, edge_v)
    mortar = np.clip(d / 3.0, 0, 1)
    bevel = np.clip(d / 9.0, 0, 1)
    rough = fbm(5, 6, 5, 0.55)
    pits = fbm(6, 40, 2, 0.5)
    albedo = out_tone * (0.72 + 0.28 * rough) * (0.55 + 0.45 * mortar) * (0.92 + 0.08 * pits)
    height = 1.4 * bevel + 0.35 * rough + 0.15 * pits
    save("stone", albedo, height, 3.0)


def plaster():
    # 2 m: yumuşak lekeler + ince kum dokusu
    blot = fbm(7, 2, 4, 0.6)
    sand = fbm(8, 60, 2, 0.6)
    trowel = fbm(9, 5, 3, 0.5, aniso=(1.0, 2.5))
    albedo = 0.86 + 0.14 * blot + 0.06 * sand - 0.04 * trowel
    height = 0.5 * trowel + 0.25 * sand + 0.3 * blot
    save("plaster", albedo, height, 1.2, mean=0.95)


def rooftile():
    # 2 m: 8 sıra kiremit, yarım kaydırmalı, her kiremit 25 cm genişlik
    rows, cols = 8, 8
    row = np.floor(yy * rows).astype(int)
    fy = yy * rows - row
    u = (xx * cols + (row % 2) * 0.5) % 1.0
    col = np.floor(xx * cols + (row % 2) * 0.5).astype(int)
    r = rng(10)
    tone = r.uniform(0.8, 1.1, (rows, cols + 1))[row, col % (cols + 1)]
    curve = np.sin(u * np.pi)  # kanal kiremit kesiti
    lap = np.clip(fy * 5, 0, 1)  # üstteki kiremidin bindiği gölge
    rough = fbm(11, 8, 4, 0.5)
    albedo = tone * (0.6 + 0.4 * curve) * (0.6 + 0.4 * lap) * (0.85 + 0.15 * rough)
    height = 1.2 * curve + 0.8 * fy + 0.2 * rough
    save("rooftile", albedo, height, 3.0)


def straw():
    # 1 m: V yönünde uzanan lifler
    fib = fbm(12, 30, 3, 0.6, aniso=(1.0, 14.0))
    coarse = fbm(13, 3, 3, 0.5)
    albedo = 0.65 + 0.45 * fib * (0.7 + 0.3 * coarse)
    height = fib
    save("straw", albedo, height, 3.0)


def grass():
    # 2 m
    blades = fbm(14, 70, 2, 0.6, aniso=(1.0, 3.0))
    patch = fbm(15, 3, 4, 0.55)
    albedo = 0.65 + 0.3 * patch + 0.25 * blades
    height = blades * 0.8 + patch * 0.3
    save("grass", albedo, height, 2.5)


def leaf():
    # 1 m: yaprak kümesi lekeleri
    clumps = fbm(16, 10, 4, 0.6)
    fine = fbm(17, 50, 2, 0.5)
    albedo = 0.6 + 0.4 * clumps + 0.15 * fine
    height = clumps + 0.3 * fine
    save("leaf", albedo, height, 3.0)


def dirt():
    # 2 m: toprak + çakıl
    base = fbm(18, 3, 5, 0.6)
    fine = fbm(19, 40, 3, 0.55)
    r = rng(20)
    peb = np.zeros((N, N))
    for _ in range(260):
        cx, cy, rad = r.uniform(0, N), r.uniform(0, N), r.uniform(1.5, 5.5)
        dx = (np.arange(N)[None, :] - cx + N / 2) % N - N / 2
        dy = (np.arange(N)[:, None] - cy + N / 2) % N - N / 2
        peb = np.maximum(peb, np.clip(1 - np.sqrt(dx * dx + dy * dy) / rad, 0, 1))
    albedo = (0.72 + 0.28 * base) * (0.85 + 0.2 * fine) + 0.12 * peb
    height = 0.4 * base + 0.3 * fine + 1.0 * np.sqrt(peb)
    save("dirt", albedo, height, 2.5)


def cloth():
    # 0.5 m: dokuma deseni (çözgü/atkı) + hafif buruşukluk
    k = 96  # iplik sayısı / doku
    wu = np.sin(xx * k * np.pi * 2) * 0.5 + 0.5
    wv = np.sin(yy * k * np.pi * 2) * 0.5 + 0.5
    checker = (np.floor(xx * k) + np.floor(yy * k)) % 2
    weave = np.where(checker > 0, wu, wv)
    wrinkle = fbm(21, 2, 3, 0.5)
    fuzz = fbm(22, 80, 2, 0.5)
    albedo = (0.82 + 0.18 * weave) * (0.85 + 0.15 * wrinkle) * (0.94 + 0.06 * fuzz)
    height = 0.6 * weave + 0.8 * wrinkle
    save("cloth", albedo, height, 1.6, mean=0.92)


def tile():
    # 1 m: 5x5 sırlı çini (20 cm), derz, karo başına ton ve hafif desen
    k = 5
    r = rng(23)
    cu, cv = np.floor(xx * k).astype(int), np.floor(yy * k).astype(int)
    fu, fv = xx * k - cu, yy * k - cv
    tone = r.uniform(0.88, 1.05, (k, k))[cv, cu]
    d = np.minimum(np.minimum(fu, 1 - fu), np.minimum(fv, 1 - fv)) * N / k
    grout = np.clip(d / 2.5, 0, 1)
    bevel = np.clip(d / 6.0, 0, 1)
    # çini motifi: köşeden köşeye ince çerçeve + merkezde rozet
    ring = np.abs(np.sqrt((fu - 0.5) ** 2 + (fv - 0.5) ** 2) - 0.28)
    motif = 1 - 0.12 * np.clip(1 - ring * 40, 0, 1) - 0.08 * np.clip(1 - np.abs(np.minimum(fu, fv) - 0.08) * 60, 0, 1)
    glaze = fbm(24, 6, 3, 0.5)
    albedo = tone * motif * (0.6 + 0.4 * grout) * (0.95 + 0.05 * glaze)
    height = bevel + 0.05 * glaze
    save("tile", albedo, height, 2.0, mean=0.92)


def metal():
    # 0.5 m: fırça izi + lekeler
    brush = fbm(25, 50, 2, 0.5, aniso=(1.0, 20.0))
    stain = fbm(26, 3, 4, 0.6)
    albedo = (0.8 + 0.2 * brush) * (0.75 + 0.25 * stain)
    height = 0.3 * brush + 0.4 * stain
    save("metal", albedo, height, 1.0)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for fn in (wood, stone, plaster, rooftile, straw, grass, leaf, dirt, cloth, tile, metal):
        fn()
