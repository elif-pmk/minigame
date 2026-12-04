# Mekân Üretim Rehberi (Blender → Unity)

Her mekân bir Python scriptiyle (`tools/locations/<Mekan>.py`) üretilir ve
`Assets/Locations/<Mekan>/Resources/Locations/<Mekan>.fbx` olarak export edilir. Scriptler repoda durur; mekânı
değiştirmek için scripti düzenleyip yeniden çalıştırmak yeterli.

## Çalıştırma

Blender kurulu değil; `bpy` Python modülü kullanılıyor (headless):

    <venv>/Scripts/python.exe tools/locations/<Mekan>.py

Kendi makinende: `python -m venv .venv && .venv/Scripts/pip install bpy` (Python 3.11).

## Kurallar

- **Stil:** low-poly, düz renk, dokusuz. Sadece `loclib.PALETTE` renkleri (gerekirse `L.mat("ad", (r,g,b))`).
- **Bütçe:** mekân başına ≤ 15.000 üçgen, ≤ ~60 mesh nesnesi (statik dekoru `L.join` ile birleştir), ≤ ~16 materyal.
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
(`NC_` hariç). Çalışma zamanında: `Instantiate(Resources.Load<GameObject>("Locations/<Mekan>"))`.
