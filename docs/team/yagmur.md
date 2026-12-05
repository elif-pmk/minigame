# Yağmur — Çalışma Notları ve Sahiplenilen Modüller

> Bu dosya sadece **Yağmur** (ve Yağmur'un Claude asistanı) tarafından güncellenir.
> Yeni bir mini-game veya rüya sahnesi eklemeden önce kök dizindeki `CLAUDE.md` dosyasını oku.

## Sorumlu Olduğu Mini-Game'ler / Rüya Sahneleri
| Mini-Game | Klasör | Sahne | Alem (`MainWorld` / `DreamWorld`) | Koordinat `(x, y, z)` | Durum |
|---|---|---|---|---|---|
| *(Henüz eklenmedi)* | `Assets/MiniGames/...` | `..._Scene` | `MainWorld` / `DreamWorld` | — | Planlanıyor |

## Kısa Hatırlatma (Conflict Önleme)
- Kendi mini-game'lerini mutlaka `Assets/MiniGames/<MiniGameAdi>/` klasörü altında geliştir.
- `MainWorld_Scene.unity`, `DreamWorld_Scene.unity` veya diğer arkadaşların klasörlerine/md dosyalarına dokunma.
- `Assets/MiniGames/<MiniGameAdi>/Resources/MiniGames/<MiniGameAdi>_Def.asset` oluşturduğunda portalın ilgili alemde otomatik belirir.
- Koordinat seçerken `CLAUDE.md` ve diğer `docs/team/*.md` dosyalarındaki mevcut koordinatlarla çakışmamasına dikkat et.

## Çalışma Günlüğü / Notlar
- **Keçe karakter rig'leri** (`Assets/MiniGames/Karakterler/`) — ortak karakter kütüphanesi, sahnesi yok.
  - Hazır prefab'lar: `Karakterler/Prefabs/<karakter>_Rig.prefab` → `base, abi1, abi1-zirh, abi2, abi2-zirh, anne, baba, lala,
    buyuk, cocuk, genc, ofis`.
  - 2026-12-05: `buyuk, cocuk, genc, ofis` eklendi. `buyuk` = baba kalıbı (pantolon kalçadan kesildi, sadece eller),
    `cocuk` = abi1 kalıbı (ppu 660 → ~1.22 m, abiden kısa), `genc` = zırhlı abi kalıbı (uyluk + baldır + ayak),
    `ofis` = pantolon ayrı tek parça → `cutPants` ile iki bacağa bölündü ve gövdenin altına 85 px kaydırıldı (ayak yok).
    Sahneye sürükle-bırak yeterli; kök nokta ayak hizasında (lala için oturduğu yer), karakter `-Z`'ye (kameraya) bakar.
  - Kemik hiyerarşisi: `Hips > Body > Head / UpperArm_R > Forearm_R ...`, `Hips > Thigh_R > Shin_R > Foot_R`.
    Uzuvlar zincir halinde bağlı: üst kol dönünce ön kol, uyluk dönünce baldır/ayak birlikte döner (bağımsız kopmaz).
    `R/L` karakterin **kendi** sağı/solu → R uzuvları ekranın solunda.
  - Parçalar arasındaki boşluklar rig kurulurken kapatıldı: her eklemde pivot, iki parçanın yuvarlak uçlarının
    örtüştüğü "çıtçıt/perçin" noktasında; bu yüzden dönerken eklem açılmıyor.
  - Özel durumlar: **anne**'nin kabarık kolluğu elbiseyle tek parçaydı → renkten kesildi, altı kalan elbise/saç dokusuyla
    dolduruldu, gölgesi kolluğa taşındı. **baba**'nın pantolonu gövdeyle tek parçaydı → kalçadan iki bacağa kesildi;
    kolu olmadığı için sadece eller omuzdan sallanır. **lala** oturan karakter, sadece kolları (+baş/gövde salınımı) hareket eder.
  - `FeltCharacterAnimator`: Inspector'dan veya kodla `Play(FeltAnimMode.Walk)` → `Dur / Bekleme / Yürüme / El Sallama / Konuşma`.
    Kendi Animation klibini yapacaksan bu bileşeni kapat; kemikler normal Transform olduğu için Animation penceresiyle anahtarlanabilir.
  - PNG değişirse: `node "Assets/MiniGames/Karakterler/Kaynak~/felt_rig_tool.js"` (parçaları + `*_rig.json`'ı yeniden üretir),
    sonra Unity'de **Karakterler > Rig Prefab'larını Yeniden Oluştur**. Eklem ayarları aracın başındaki `CHARACTERS` tablosunda.
    (`Kaynak~` klasörünü Unity görmezden gelir.)
  - Not: Sprite'lar varsayılan (ışıksız) sprite materyaliyle gelir; karanlık sahnelerde gerekirse lit sprite materyali atanabilir.
