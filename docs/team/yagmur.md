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
  - Hazır prefab'lar: `Karakterler/Resources/KeceKarakterler/<karakter>_Rig.prefab` → `base, abi1, abi1-zirh, abi2, abi2-zirh, anne, baba, lala,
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
- **Chapter I'de 3D yer tutucu NPC'ler → keçe rig'ler** (2026-12-05, Unity'de görsel kontrol bekliyor).
  - Ortak API: `FeltCharacters.Attach(figür.transform, FeltCharacterId.X, başÜstü, alt = 0)` (`Karakterler/Scripts/FeltCharacters.cs`).
    Rig yer tutucunun çocuğu olur, kameraya döner (billboard), yer tutucu yürürken yürüme animasyonu oynar, 3D görseller gizlenir;
    yer tutucunun mantığı (yol, etkileşim, collider) değişmez. `SetTalking`, `Wave`, `SetBrightness` (loş sahneler).
  - Eşleme: bey baba → baba, anne → anne, Lala → lala, büyük abi → abi1, küçük abi (Ch2 tek abi) → abi2, çocuklar → cocuk,
    önemsiz yetişkinler (çiftçi, ağa, cariye, kâtip, vezir, **İmparator**) → buyuk, muhafız/kapıkulu/seyis → genc.
  - Takılan yerler (sadece çağrı noktaları, `*Figure*.cs` sınıflarına dokunulmadı): Stable, MabeynWalk, TamburGazel, HideAndSeek,
    SageTea, HaremWalk, Knucklebones, DivanCall, PrinceRoom, NightmareStable yöneticileri (Yalın'ın klasörleri — onunla paylaşılmalı).
  - Bilinen sorunlar: ayakta Lala belden yukarı "havada" (oturan rig); oturan yetişkin rig'i yok; 3D eğilme/dua/çömelme jestleri 2D'ye geçmiyor.
- **Atlar ve taylar** (2026-12-05): `at1-4`, `tay1-4` rig'lendi (yandan görünüş: gövde + ön/arka bacak; `tayN.png` = `atN.png`,
  tay küçük ölçekli). Rig JSON'da `kind: "quadruped"` → prefab'a `FeltQuadrupedAnimator` (Bekleme / Yürüme / Yem Yeme / Sevinme / Yatma).
  - Ahırda `FeltCharacters.AttachSideways(...)`: kameraya DÖNMEZ, bölmede koridora yan dönük ve ~25° çapraz durur.
    Doru → at2, Al → at1, Kır → at3, Yağız → at4, Akça (can çekişen, yatıyor) → at3; Pamuk → tay3, Kömür → tay4,
    yeni taylar Fındık (tay1) ve Tarçın (tay2) boş R3 bölmesinde. Sevince Sevinme, beslenince Yem Yeme oynar.
  - Kabus 1 (NightmareStable): 4 at + 2 tay + ağlı yatan at 2D; at host'un ortasında (karabasan 3D sırt noktasına oturur),
    "Bitkin" pozu (baş yerde), yığılınca rig yerinde donar (`FreezeWorldPose`) ve samana yatar; fener sönerken kararır.
  - Babanın İzinde — Parkur (Elif): ahırdaki gölge atlar 2D, neredeyse siyah ve yarı saydam.
  - Otağ — Savaş Masası: kazığa bağlı 6 at 2D, sıkı dizildikleri için 50° çapraz.
  - Cenk Meydanı'ndaki atlı birlikler ve oyuncunun atı hâlâ 3D (biniciler 3D insan; birlikte ele alınmalı).
- **Tüm hikâyeye keçe karakterler** (2026-12-05, Unity'de görsel kontrol bekliyor):
  - Yeni rig'ler: `cariye` (bütün kadınlar), `lala-ayakta` (ayakta Lala; `Attach(..., Lala, h)` bottom = 0 ise otomatik),
    `kir-egerli`, `kopek` (kuyruk sallar), `keci`, `koyun`, `kus` (tek parça). Renk: `SetTint` (kara/kınalı keçi, sarı/kara köpek).
    Serbest dolaşan hayvan: `FeltCharacters.AttachAnimal` (kameraya döner, başı gittiği yöne).
  - Takılan sahneler: Ch I hepsi + Kabus 1-2; Ch II Okçuluk, Kılıç, Domuz; Ch III Ordugâh/Otağ, Cenk Meydanı (tek tek biniciler ve atları),
    Çarşı, Yankesici & Veba; Babanın İzinde, Kabus 3 (babanın ruhu); Final ofisi (`ofis`). Yeni dosyalar: `WarCouncilFelt.cs`,
    `BattlefieldFelt.cs`, `DivanBazaarFelt.cs`, `PickpocketPlagueFelt.cs` (manager/environment partial'ları).
  - 3D kalanlar (çizimi yok / toplu çizim): örümcek karabasan, ağabey-örümcek, sultan canavarı, kedi, yaban domuzu,
    Cenk Meydanı bölük askerleri (`Graphics.RenderMeshInstanced`), örtülü ölüler, oyuncunun kendi atı.

- **Bütün bölümler keçe diorama** (2026-12-06, Unity'de görsel kontrol bekliyor):
  - Ortak kütüphane: `Karakterler/Scripts/FeltWorld.cs` (`BeginScene`, `FeltifyHierarchy/FeltifyScene`, `CreateMaterial`, `ConvertMaterial`,
    `CreateLayeredFeltTexture`, `StitchBuilder`, `SoftenLights`). Her sahnenin kendi klasöründe `<Sahne>Felt.cs` yardımcı dosyası var
    (palet, ışık, keçe gökyüzü, post-process, dikişler). Blender lokasyonlarının detay dokuları (`*_albedo`) keçe için çıkarılıyor.
  - Cenk Meydanı atlıları: `FeltRiderSeat` atın arkasında kalan bacağı gizler, kalan bacak eyerin ortasından dizi kırık iner (at aynalanınca taraf değişir, düşünce iki bacak geri gelir).
  - Kontrol edilecekler: lif ölçeği (lokasyon UV'leri 1 m varsayıldı), gökyüzü silindir/kubbe sınırları, dikişlerin yüzeye oturması, kâbus sahnelerinin parlaklığı, Cenk Meydanı instancing performansı.
