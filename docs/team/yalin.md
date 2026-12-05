# Yalın — Çalışma Notları ve Sahiplenilen Modüller

> Bu dosya sadece **Yalın** (ve Yalın'ın Claude asistanı) tarafından güncellenir.
> Yeni bir mini-game veya rüya sahnesi eklemeden önce kök dizindeki `CLAUDE.md` dosyasını oku.

## Sorumlu Olduğu Mini-Game'ler / Rüya Sahneleri
| Mini-Game | Klasör | Sahne | Alem (`MainWorld` / `DreamWorld`) | Koordinat `(x, y, z)` | Durum |
|---|---|---|---|---|---|
| Ahır — Hayvanları Sev (Chapter I açılışı) | `Assets/MiniGames/Stable/` | `Stable_Scene` | `MainWorld` | `(0, 0, -28)` | Derleniyor (proje kopyasıyla `dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Annenin Odası — Adaçayı | `Assets/MiniGames/SageTea/` | `SageTea_Scene` | `MainWorld` | `(-40, 0, -34)` | Derleniyor (proje kopyasıyla `dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Şehzadenin Odası — Uyku Vakti (Chapter I sonu, Rüya Alemi'ne geçiş) | `Assets/MiniGames/PrinceRoom/` | `PrinceRoom_Scene` | `MainWorld` | `(40, 0, -34)` | Derleniyor (Unity DLL'lerine karşı `dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Harem Koridoru — Yürüyüş (zincir geçişi: gündüz annenin odası → bahçe, akşam bahçe → şehzadenin odası) | `Assets/MiniGames/HaremWalk/` | `HaremWalk_Scene` | `MainWorld` | `(-40, 0, -14)` | Derleniyor (`dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Aşık Kemiği | `Assets/MiniGames/Knucklebones/` | `Knucklebones_Scene` | `MainWorld` | `(-26, 0, -16)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Saklambaç | `Assets/MiniGames/HideAndSeek/` | `HideAndSeek_Scene` | `MainWorld` | `(-36, 0, 10)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Tambur ve Gazel | `Assets/MiniGames/TamburGazel/` | `TamburGazel_Scene` | `MainWorld` | `(36, 0, 10)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Kabus — Ahırdaki Karabasan | `Assets/MiniGames/NightmareStable/` | `NightmareStable_Scene` | `DreamWorld` | `(-14, 0, 14)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Kabus — Kardeşleri Topla (sıcak-soğuk çubuklu) | `Assets/MiniGames/NightmarePalace/` | `NightmarePalace_Scene` | `DreamWorld` | `(14, 0, 14)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |

## Kısa Hatırlatma (Conflict Önleme)
- Kendi mini-game'lerini mutlaka `Assets/MiniGames/<MiniGameAdi>/` klasörü altında geliştir.
- `MainWorld_Scene.unity`, `DreamWorld_Scene.unity` veya diğer arkadaşların klasörlerine/md dosyalarına dokunma.
- `Assets/MiniGames/<MiniGameAdi>/Resources/MiniGames/<MiniGameAdi>_Def.asset` oluşturduğunda portalın ilgili alemde otomatik belirir.
- Koordinat seçerken `CLAUDE.md` ve diğer `docs/team/*.md` dosyalarındaki mevcut koordinatlarla çakışmamasına dikkat et.

## Hikâye Zinciri (Chapter I)

Oyun hikâye sırasıyla ilerler; hub portalları yalnızca geliştirme kısayoludur. Her oyun bitince sıradakine
`MiniGameSession.EnterMiniGame(sahne, id, MiniGameSession.ReturnSceneName, SavedReturnPosition, SavedReturnYaw)` ile geçilir
(Core değişmedi); böylece zincirin sonunda oyuncu hub'da oyuna girdiği yere döner. Sıradaki oyunun sahne/id değeri
`Resources/MiniGames/<Oyun>_Def.asset`'ten okunur. Tab / View her oyunda doğrudan hub'a döndürür.

Sıra: **Ahır → Tambur ve Gazel → Saklambaç → Adaçayı → Harem yürüyüşü (gündüz) → Aşık Kemiği → harem kapısına yürü →
Harem yürüyüşü (akşam) → Şehzadenin Odası (uyku, E ile yatağa yat) → Rüya Alemi**. Hiçbir geçişte ışınlanma yok.

- **Ahır** (`Stable`): kart → "Hayvanları sev ve besle" (3 hayvan sev + yem kovasını alıp 2 at/tay besle) → çiftçi Hasan
  can çekişen Akça kısrağı gösterir (fazla yemden) → konuşmadan 20 sn sonra (hayvan görevi bitmediyse en fazla +45 sn)
  lord baba ve iki abi avluya yürür → "Lord babanın yanına git" → baba: "Ders saati." → kararma → Tambur ve Gazel.
- **Tambur ve Gazel**: sonuç kartında Enter / A (ya da "Odadan Çık" düğmesi) → oyuncu ayağa kalkar, odada FPS yürür →
  "Odadan çık" (LalaStudy `MK_Exit` kapısı) → kararma → Saklambaç. Hub portalından açılsa da aynı akış.
- **Saklambaç sonu**: kardeş "annemin başı yine ağrıyormuş" der → "Annene uğra" → kararma → Adaçayı.
- **Adaçayı** (`SageTea`, mekân `MotherRoom`): konuş → kavanozdan adaçayı → közü yelle (E basılı) → adaçayını ibriğe at →
  demlenme (bu arada tepsiden fincan) → dök (E basılı) → anneye götür → anne içer → kapıdan çık → Harem yürüyüşü (gündüz).
  Başarısızlık yok: uzun taşınan çay soğur, anne tazeletir (ikincide soğumaz); 25 sn takılınca ipucu + büyüyen hedef işareti.
  Kardeşin selamı `hideseek_found`'a göre değişir. PlayerPrefs: `sage_tea_done`.
- **Aşık Kemiği sonu**: büyük abi "Yeter oyun. Yarın şafakta talime." → gün batımı → Lala "Uyku vakti, şehzadem" →
  "Uyku vakti — odana git" → oyuncu bahçede harem kapısına (`MK_Exit`) yürür → kısa kararma → Harem yürüyüşü (akşam).
- **Harem yürüyüşü** (`HaremWalk`, mekân `HaremCorridor`): rota `MiniGames.HaremWalk.HaremWalkRoute.Go(route, hedefSahne, id)` ile verilir.
  Gündüz: annenin kapısı (`Door_Exit`) → koridor → avlu → avlunun doğu duvarındaki bahçe kapısı → Aşık Kemiği (harem ağası,
  çamaşır seren cariyeler, kumrular). Akşam: bahçe kapısı → avlu → kol A'nın kuzey ucundaki oda kapısı → Şehzadenin Odası
  (Lala arkadan gelir, kandilci, yatsı ezanı, uykulu kardeşler). Kapıda "[E] Kapıyı aç". Bahçe ve oda kapıları mekânda yok,
  düz duvara çalışma zamanında kurulur. Portaldan açılırsa gündüz rotası gelir.
- **Şehzadenin Odası** (`PrinceRoom`): kapıdan girilmiş gibi başlar (kart yok) → Lala "Hayırlı geceler" → kapı kapanır →
  "Uyku vakti — yatağına yat" (isteğe bağlı: tahta at, tahta kılıç, pencere) → [E] Yat → kandiller kısılır → Rüya Alemi.
- Sonraki sahne Build Settings'te yoksa zincir hub'a döner (takılı kalınmaz).
- PlayerPrefs (Ahır): `stable_animals_loved` (sevilen/beslenen hayvan sayısı), `stable_comforted_dying_horse` (0/1) — finalde
  "hayvan sevgisi" bağı için.

## Mekân Modelleri (`Assets/Locations/`)
Senaryodaki mekânlar Blender (`bpy`) scriptleriyle üretilir; kurallar ve çalıştırma: `tools/locations/README.md`.
Her mekân `Assets/Locations/<Mekan>/Resources/Locations/<Mekan>.fbx` olarak durur ve
`Game.Locations.LocationLoader.Load("<Mekan>")` ile herhangi bir sahneden yüklenebilir (içindeki `MK_` işaretçileriyle).

| Mekân | Senaryodaki yeri | Kullanan mini oyun |
|---|---|---|
| `Stable` | Ahır + çiftlik avlusu (Chapter I açılış) | Ahır — Hayvanları Sev |
| `HaremCorridor` | Harem koridoru + odalar | Saklambaç, Harem Koridoru — Yürüyüş |
| `MotherRoom` | Annenin odası (adaçayı) | Annenin Odası — Adaçayı |
| `PalaceGarden` | Saray bahçesi | Aşık Kemiği |
| `Talimhane` | Talim avlusu (Chapter I ve II) | — (Elif'in Okçuluk/Kılıç oyunları kullanabilir) |
| `DivanRoom` | Babanın divan odası (sefere çağrı) | — |
| `LalaStudy` | Lala'nın dershanesi | Tambur ve Gazel |
| `NightmareStable` | Kabus 1 (ahırın bozulmuş hali + örümcek) | Kabus — Ahırdaki Karabasan |
| `NightmarePalace` | Kabus 2 (haremin bozulmuş hali + örümcek) | Kabus — Kardeşleri Topla |
| `PrinceRoom` | Şehzadenin odası, gece (Chapter I sonu: uyku vakti → ilk rüya) | Şehzadenin Odası — Uyku Vakti |

## Ortak Tuş Düzeni (klavye / oyun kolu)
Tüm proje (hub sahneleri ve mini oyunlar) girdiyi `Game.Core.GameInput` üzerinden okur (`Assets/Core/Scripts/GameInput.cs`).
`FirstPersonController` oyun kolu desteği aldı; Q/E ile dönüş kaldırıldı. Etkileşim tuşu her yerde **`E`** (oyun kolunda X);
`F` artık yalnızca Tambur'un ritim şeritlerinden biri (D F J K), çakışma yok. İstem metinlerinde `GameInput.Hint("[E] …", "[X] …")`.
**Elif'le koordine edilecek (onun alanlarında değişiklik):** `Assets/Core/Scripts/FirstPersonController.cs`, `MainWorldManager.cs`,
`DreamWorldManager.cs`, `Assets/MiniGames/Archery`, `SwordTraining`, `BoarChase` (BoarChase'e ayrıca "ağabey domuzu oklar ve kurtarır" bitişi eklendi:
`BoarChaseBrotherArcher.cs`).

| Eylem | Klavye / Fare | Oyun kolu (Xbox adlarıyla) |
|---|---|---|
| Yürü / Bak | WASD / Fare | Sol çubuk / Sağ çubuk |
| Koş | Shift | L3 ya da B |
| Etkileşim | E | X |
| Saldır / Fırlat | Sol tık (Aşık ve Okçuluk'ta Space de) | RT ya da A |
| İkincil (arkaya bak) | Sağ tık | LT |
| Ritim şeritleri | D F J K | LT LB RB RT |
| Kelime seçenekleri 1-4 | 1 2 3 4 / Fare | Yön tuşları: Yukarı, Sağ, Aşağı, Sol |
| Onayla / Yeniden | Enter / R | A / Y |
| Çıkış | Tab | View (Back) |

## Ortak Oyun Arayüzü (bütün oyunlar)
- **Görev paneli (sol üst):** `Game.Core.ObjectiveHUD.Set("görev", "ayrıntı")`. Üstte tam genişlikte bir çubuk varsa `ObjectiveHUD.TopOffset = 100f` (sahne değişince kendiliğinden 0'a döner).
- **Nasıl oynanır kartı:** `yield return Game.Core.MissionBriefing.ShowAndWait(başlık, giriş, adımlar[], kontroller)`. Oyun kart açıkken durur, "Devam Et" (Enter / A) ile kapanır, oyunda H / Menu ile tekrar açılır. Oyunun kendi girdisi `MissionBriefing.BlocksInput` ile korunur.
- **Zorluk düşer, kimse takılı kalmaz:** her oyunda başarısız / zayıf denemeden sonra bir sonraki deneme kolaylaşır; birkaç başarısızlıktan sonra oyun ilerlemeyi garanti eder (Aşık Kemiği: 3 kayıpta kardeş pes eder; Tambur: 3. kopuşta Lala devam ettirir; Gazel puansız ve tamamen isteğe bağlı).
- **Yürüme efekti:** `FirstPersonController` artık adım ritminde yana sallanma + hafif yatma yapıyor (`headSwayAmount`, `headBobAmount`, `headRollDegrees`).
- **Elif'le koordine edilecek:** Okçuluk, Kılıç ve Domuz Kovalamacası'na da görev paneli, kart ve kolaylaşan zorluk eklendi.

## Çalışma Günlüğü / Notlar
- Senaryo metni: `docs/senaryo.md` (yetişkinlik/lordluk kısmı henüz yazılmadı).
- `FirstPersonController` duvarlarla çarpışmıyor; iç mekânlı oyunlarım çarpışmayı kendi manager'larında çözüyor (`ResolvePlayerCollision`). İstenirse Core'a taşınabilir.
- **Mekân görünümü ("karton" görünüm düzeltmesi, 2026-12-05):** kutulara otomatik kenar pahı, dünya ölçekli UV,
  `Assets/Locations/_Textures/` altında 11 döşenebilir doku ailesi (ahşap, taş, sıva, kumaş, çini, kiremit, saman, çim,
  yaprak, toprak, metal; albedo + normal). Malzeme adından aile seçimi `LocationModelPostprocessor`'da. Sahnelerimde
  üç tonlu ortam ışığı ve post-process (`LocationAtmosphere`). Ayrıntı: `tools/locations/README.md`.
- **Performans (ortak ayar değişti — Elif'in bilgisine):** `Assets/SourceFiles/Settings/PC_RPAsset.asset` gölgeleri
  4 kademe / 50 m / yüksek yumuşak gölge → **2 kademe / 30 m / orta kalite**. Gölge çizim maliyeti yaklaşık yarıya iner;
  açık alanlarda 30 m'den uzaktaki gölgeler artık çizilmez (Okçuluk/Domuz sahnelerinde fark edilirse mesafe 40 m'ye çekilebilir).
- 
