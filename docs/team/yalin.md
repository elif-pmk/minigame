# Yalın — Çalışma Notları ve Sahiplenilen Modüller

> Bu dosya sadece **Yalın** (ve Yalın'ın Claude asistanı) tarafından güncellenir.
> Yeni bir mini-game veya rüya sahnesi eklemeden önce kök dizindeki `CLAUDE.md` dosyasını oku.

## Sorumlu Olduğu Mini-Game'ler / Rüya Sahneleri
| Mini-Game | Klasör | Sahne | Alem (`MainWorld` / `DreamWorld`) | Koordinat `(x, y, z)` | Durum |
|---|---|---|---|---|---|
| Ahır — Hayvanları Sev (Chapter I açılışı) | `Assets/MiniGames/Stable/` | `Stable_Scene` | `MainWorld` | `(0, 0, -28)` | Derleniyor (proje kopyasıyla `dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Annenin Odası — Adaçayı | `Assets/MiniGames/SageTea/` | `SageTea_Scene` | `MainWorld` | `(-40, 0, -34)` | Derleniyor (proje kopyasıyla `dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Şehzadenin Odası — Uyku Vakti (Chapter I sonu; Chapter II sabahı ve gecesi) | `Assets/MiniGames/PrinceRoom/` | `PrinceRoom_Scene` | `MainWorld` | `(40, 0, -34)` | Derleniyor (Unity DLL'lerine karşı `dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Harem Koridoru — Yürüyüş (zincir geçişi: gündüz annenin odası → bahçe, akşam bahçe → şehzadenin odası, Chapter II sabahı oda → talimhane) | `Assets/MiniGames/HaremWalk/` | `HaremWalk_Scene` | `MainWorld` | `(-40, 0, -14)` | Derleniyor (`dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Divan — Sefere Çağrı (Chapter II sonu: İmparator babayı ve ağabeyi sefere çağırır) | `Assets/MiniGames/DivanCall/` | `DivanCall_Scene` | `MainWorld` | `(40, 0, -14)` | Derleniyor (`dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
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
Harem yürüyüşü (akşam) → Şehzadenin Odası (uyku, E ile yatağa yat) → Kabus 1: Ahırdaki Karabasan**. Hiçbir geçişte ışınlanma yok.

- **Ahır** (`Stable`): kart → "Hayvanları sev ve besle" (3 hayvan sev + yem kovasını alıp 2 at/tay besle) → çiftçi Hasan
  can çekişen Akça kısrağı gösterir (fazla yemden) → konuşmadan 20 sn sonra (hayvan görevi bitmediyse en fazla +45 sn)
  lord baba ve iki abi avluya yürür → "Lord babanın yanına git" → baba: "Ders saati." → kararma → Tambur ve Gazel.
- **Tambur ve Gazel**: sonuç kartında Enter / A (ya da "Odadan Çık" düğmesi) → oyuncu ayağa kalkar, odada FPS yürür →
  "Odadan çık" (LalaStudy `MK_Exit` kapısı) → kararma → Saklambaç. Hub portalından açılsa da aynı akış.
- **Saklambaç sonu**: kardeş "Annem bizi çağırıyor, hadi ağabey!" der ve koridorun orta çizgisinden (kol A → kol B) annenin kapısına
  yürür; geride kalırsan durup bekler ("Gelsene ağabey!"). Görev "Annenin odasına git", kapıda nabız ışığı → [E] Kapıyı aç → kısa
  kararma → Adaçayı. Mekân yüklenemezse eski kararmalı geçiş.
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
  "Uyku vakti — yatağına yat" (isteğe bağlı: tahta at, tahta kılıç, pencere) → [E] Yat → kandiller kısılır → doğrudan Kabus 1 (`NightmareStable`; sahne yoksa Rüya Alemi).
- Sonraki sahne Build Settings'te yoksa zincir hub'a döner (takılı kalınmaz).
- PlayerPrefs (Ahır): `stable_animals_loved` (sevilen/beslenen hayvan sayısı), `stable_comforted_dying_horse` (0/1) — finalde
  "hayvan sevgisi" bağı için.

## Hikâye Zinciri (Chapter II — 6 yıl sonra)

Kabus 1'in sonundan devam eder; yine çizgisel, ışınlanma en az (yalnızca uzak yerler arasında kısa kararma).

Sıra: **Kabus 1 → "Altı yıl sonra" → Şehzadenin Odası (sabah) → Harem yürüyüşü (sabah) → Okçuluk → Kılıç → Domuz Kovalamacası (av) →
Divan (İmparator sefere çağırır) → Harem yürüyüşü (akşam) → Şehzadenin Odası (gece) → Kabus 2: Kardeşleri Topla**.

- **Kabus 1 sonu** (`NightmareStable`, tamamlanınca): `prince_room_mode`="ch2_morning" → PrinceRoom. Tab yine hub'a döner.
- **Şehzadenin Odası, sabah** (`ch2_morning`): karanlıkta tek sade başlık "Altı yıl sonra" (gerçek zaman atlaması) → yatakta uyanış,
  büyük ağabey kapıdan "Kalk. Güneş çoktan doğdu." → doğrulup kalkılır → "Talimhanede bekliyorum…", "Şu tahta atı artık kaldır." →
  ağabey koridora çıkar → [E] Odadan çık → Harem yürüyüşü (sabah). Oda gündüz ışığında (kandiller sönük, pencereden güneş).
- **Harem yürüyüşü, sabah** (`HaremWalkRoute.Route.ToTraining`): oda kapısı → kol A'da fısıldaşan iki üvey kardeş
  ("…babam ölünce yerine o geçecek…" / arkandan: "Abin seni öldürecek, biliyor musun?") → kemer → avlu, şadırvanda öz kardeşin
  ("Saklambaçtaki yerim hâlâ duruyor, ikimiz de sığarız.") → bahçe kapısı → Okçuluk. Kapıdan çıkarken `story_chain`="ch2" bırakılır.
- **Okçuluk → Kılıç → Av** (Elif'in oyunları, yalnızca hikâye modunda ek satır): Okçuluk başında/sonunda ağabeyin sözleri, [E] ile kum
  avluya (kısa kararma) → Kılıç: "Kuklayı ben tutuyorum…", sonda "Rahmetli de böyleydi; o da senin gibi bir haltı beceremezdi." /
  "Senin iyiliğin için sertim. Atlar hazır, babam ava çağırıyor." → [E] ava çık (kararma) → Domuz Kovalamacası (ağabeyin oku bitişi
  aynen) → sonuç paneline ağabeyin sözü ("Bir dahaki sefere yanında olmayabilirim.") ve atlı ulağın çağrısı → [E] saraya dön (kararma)
  → `DivanCall` (Def: `MiniGames/DivanCall_Def`, yoksa `DivanCall_Scene` / `divan_call`).
- **Divan — Sefere Çağrı** (`DivanCall`, mekân `DivanRoom`): av dönüşü, akşamüstü; Lala önden yürür → halıda basamakların önüne git →
  İmparator ve divan kalkar → [E] eteğini öp → İmparator babayı ve ağabeyi sefere çağırır, "Küçük şehzade sarayda kalsın" → vezirin yarım
  kalan "Nizam-ı âlem için…" → baba: "Bu ev sana emanet" → ağabey omza el koyar: "Ben dönünce de göreceğiz" (yerde bir an örümcek bacaklı
  gölge) → akşam olur, "Odana dön" → kapıda kararma. Başarısızlık yok; 25 sn takılınca Lala ipucu + büyüyen halka.
  PlayerPrefs: `divan_call_done` (0/1). Tab → hub (anahtar yazılmaz).
- **Divan çıkışı**: `prince_room_mode`="ch2_night" bırakır ve akşam harem yürüyüşünü açar (`Route.ToPrinceRoom`). Yürüyüş
  bu anahtarı yalnızca okur: Lala "Baban da ağabeyin de şafakta yola çıkacak…", kardeş "Büyük ağabey sefere mi gidiyor? Döner, değil mi?".
- **Şehzadenin Odası, gece** (`ch2_night`): Lala "Saray bu gece erken sustu." / "Kim ne derse desin… senden iyi lord olur." → kapı kapanır →
  yorganın üstünde ağabeyin eski yayı ([E] Yayı al: "Ne bir not var, ne bir söz.") → [E] Yat → iç ses: "Neden sevinemedim ki?"
  (Chapter I'deki cümlenin tekrarı), kardeş katli korkusu ("Geçince… bize ne yapacak?", "Abin seni öldürecek. Saçma. …Değil mi?") →
  Kabus 2 (`NightmarePalace`).
- **Kabus 2 sonu**: `prince_room_mode`="ch2_dawn" → Şehzadenin Odası, şafak: ordunun mehteri uzaktan duyulur → "Pencereye git" →
  [E] iç ses ("Gidiyorlar." … "Bu ev artık bana emanet. Ben istemedim ki.") → "II. Bölüm Sonu" → hub (Chapter III / yetişkinlik henüz yok).
- Mod anahtarı `prince_room_mode` PrinceRoom açılınca okunur ve silinir; yoksa Chapter I gecesi değişmeden oynanır.
- **Elif'in üç oyunu (Okçuluk, Kılıç, Domuz Kovalamacası) yalnızca hikâye modunda farklı davranır:** açılışta PlayerPrefs `story_chain`
  okunup silinir; "ch2" ise bitişte hub yerine zincirde sıradakine geçilir ve ağabey satırları çıkar. Hub portalından açılınca anahtar
  yoktur, oyunlar eskisi gibi `ReturnToHub` ile biter (görünüm/oynanış değişmedi). Elif'in bilgisine.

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
| `DivanRoom` | Babanın divan odası (sefere çağrı) | Divan — Sefere Çağrı |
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
- **Nasıl oynanır kartı:** `yield return Game.Core.MissionBriefing.ShowAndWait(başlık, giriş, adımlar[], kontroller)`. kartın içeriğini kaydeder; **kart başta kendiliğinden açılmaz** ve oyun beklemez. Ekranın sol altında "Nasıl oynanır [H]" butonu belirir; H (oyun kolunda Menu) ya da butona tıklamak kartı açıp kapatır. Kart açıkken oyun durur; Enter / A da kapatır. Kodla açmak için `MissionBriefing.OpenNow()`. G tuşu Tambur ve Gazel'de "Gazeli Geç" olduğu için H seçildi. Oyunun kendi girdisi `MissionBriefing.BlocksInput` ile korunur. (Core değişikliği, bütün oyunları etkiler; Elif'in bilgisine.)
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
