# Mekân Üretim Rehberi (Blender → Unity)

Her mekân bir Python scriptiyle (`tools/locations/<Mekan>.py`) üretilir ve
`Assets/Locations/<Mekan>/Resources/Locations/<Mekan>.fbx` olarak export edilir. Scriptler repoda durur; mekânı
değiştirmek için scripti düzenleyip yeniden çalıştırmak yeterli.

## Çalıştırma

Blender kurulu değil; `bpy` Python modülü kullanılıyor (headless):

    <venv>/Scripts/python.exe tools/locations/<Mekan>.py

Kendi makinende: `python -m venv .venv && .venv/Scripts/pip install bpy` (Python 3.11).

## Kurallar

- **Stil:** low-poly, palet rengi + döşenebilir ayrıntı dokusu. Sadece `loclib.PALETTE` renkleri (gerekirse `L.mat("ad", (r,g,b))`).
  - **Pah:** `box/cyl/prism` keskin kenarlara otomatik küçük pah atar (`loclib.BEVEL_*`); kenarlar ışığı yakalar, "karton" görünmez.
  - **UV:** `L.finish` her yüze dünya ölçekli UV yazar (1 UV = 1 m); ahşap/samanda lif yüzün uzun kenarı boyunca.
  - **Doku ailesi malzeme adından seçilir** (`LocationModelPostprocessor.ResolveFamily`): adında `wood`, `stone`/`marble`,
    `plaster`/`wall`/`ceiling`, `cloth`/`rug`, `tile`, `roof`, `straw`, `grass`, `leaf`, `dirt`/`ground`, `gold`/`brass`/`iron`
    geçen malzemeler dokulanır; `flame`, `glow`, `window`, `water`, `skin`, `horse`… dokusuz kalır. Yeni malzemeye
    bu kelimelerden birini içeren isim ver.
  - Dokular: `python tools/locations/textures.py` → `Assets/Locations/_Textures/` (numpy + Pillow).
- **Bütçe:** mekân başına ≤ 45.000 üçgen (pahlar dahil), ≤ ~60 mesh nesnesi (statik dekoru `L.join` ile birleştir), ≤ ~16 materyal.
- **Önizleme:** `LOC_NO_PREVIEW=1` önizlemeyi atlar, `LOC_MAT_REPORT=1` malzeme başına alanı yazar,
  `LOC_PREVIEW_SAMPLES` render örnek sayısı (varsayılan 32, gürültü giderme açık).
- **Ölçek:** 1 birim = 1 metre. Zemin üstü z=0. Oyuncu göz hizası 1.6 m, kapı ≥ 1.2 m genişlik × 2.2 m yükseklik,
  koridor ≥ 2 m. Oyuncu (kapsül yarıçapı ~0.4 m) her yere sığmalı.
- **Eksenler:** Blender Z yukarı. Blender (x, y, z) → Unity (x, z, y)... yani Blender Y = Unity Z (ileri).
- **Tavan:** İç mekânlarda tavan/çatı olmalı (FPS kamera içeriden bakar). Yüzey normalleri görünen tarafa baksın;
  ince tek yüzlü düzlem yerine kalınlığı olan kutular kullan (Unity backface culling yapar).
- **İsimlendirme:**
  - `MK_<Ad>`: boş nesne işaretçileri (script bunları isimle bulur). Her mekânda en az `MK_PlayerSpawn`.
  - `NC_<Ad>`: collider üretilmeyecek mesh'ler (çim, perde, örümcek ağı…).
  - Oynanışta ayrı hareket edecek/etkileşilecek nesneler (kapı, hayvan, eşya) **ayrı nesne** kalsın ve anlamlı isim alsın;
    geri kalan statik dekor birleştirilsin.
- **Ortak motif:** Sivri Osmanlı kemeri (`L.arch(..., pointed=True)`). Can çekişen atın bölmesi, annenin odası ve
  babanın tahtı aynı kemeri taşır — finalde bu görsel bağ kullanılacak.
- **Canlılar:** Hayvanlar/insanlar birkaç kutu-silindir-küreden oluşan basit low-poly figürlerdir; her biri tek
  birleştirilmiş nesne (`L.join`) ve ayrı isimli (ör. `Horse_01`).

## Unity tarafı

`Assets/Locations/Editor/LocationModelPostprocessor.cs` bu klasördeki FBX'lere otomatik mesh collider ekler
(`NC_` hariç) ve malzemelere doku + normal haritası bağlar. Çalışma zamanında: `LocationLoader.Load("<Mekan>")`.
Sahne atmosferi için `Game.Locations.LocationAtmosphere`: `SetAmbient(renk)` (düz yerine üç tonlu ortam ışığı) ve
`ApplyPostFx(kamera, PostFx.Warm / Day / Nightmare)` (tonemapping, bloom, vinyet; sadece o sahnede yaşar).
