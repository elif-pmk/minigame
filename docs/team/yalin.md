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
| Mabeyn Avlusu — Geçiş (harem / divan / Lala'nın odası / dış kapı arasındaki taş avlu; her kapı tek yere açılır) | `Assets/MiniGames/MabeynWalk/` | `MabeynWalk_Scene` | `MainWorld` | `(-14, 0, -44)` | Derleniyor (`dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Divan — Sefere Çağrı (Chapter I: baba + büyük ağabey; Chapter II sonu: baba + (artık tek kalan) ağabey sefere çağrılır) | `Assets/MiniGames/DivanCall/` | `DivanCall_Scene` | `MainWorld` | `(40, 0, -14)` | Derleniyor (`dotnet build`, 0 hata); Unity'de açılıp oynanmadı |
| Aşık Kemiği | `Assets/MiniGames/Knucklebones/` | `Knucklebones_Scene` | `MainWorld` | `(-26, 0, -16)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Saklambaç | `Assets/MiniGames/HideAndSeek/` | `HideAndSeek_Scene` | `MainWorld` | `(-36, 0, 10)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Tambur ve Gazel | `Assets/MiniGames/TamburGazel/` | `TamburGazel_Scene` | `MainWorld` | `(36, 0, 10)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Kabus — Ahırdaki Karabasan | `Assets/MiniGames/NightmareStable/` | `NightmareStable_Scene` | `DreamWorld` | `(-14, 0, 14)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Kabus — Kardeşleri Topla (sıcak-soğuk çubuklu) | `Assets/MiniGames/NightmarePalace/` | `NightmarePalace_Scene` | `DreamWorld` | `(14, 0, 14)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Otağ — Savaş Masası (Chapter III; önce ordugâh girişi, sonra harita masasında çıkarım; masanın başında baba, Alp Ağa, Turgut, Lala, keşif eri) | `Assets/MiniGames/WarCouncil/` | `WarCouncil_Scene` | `MainWorld` | `(-46, 0, 40)` | Derleniyor (0 hata); Unity'de açılıp oynanmadı. Zincirde Chapter II şafağından ("Dört yıl sonra") açılır, anahtar beklemez. Akşamüstü ordugâhta yürüyerek başlar (askerlerden ağabeyin ölümü), otağa yürüyerek girilir; mühürde `ch3_war_*` yazar; şafakta yürüyerek çıkılır, [E] Atına bin → Battlefield |
| Meydan — Karaca Bey'e Karşı (Chapter III; komuta + babanın ardından hücum; baba düşer, naaş başında ilk "Beyim.") | `Assets/MiniGames/Battlefield/` | `Battlefield_Scene` | `MainWorld` | `(46, 0, 46)` | Derleniyor (0 hata); Unity'de açılıp oynanmadı. `ch3_war_*` okur; sonda `ch3_battle_done`, `ch3_battle_outcome` (iyi/pahali/agir) yazar → hub'a dönmez: kararma → `NightmareFather` |

| Kabus — Layık (Chapter III sonu; baba o gün meydanda düştü, o gece ruhu divanda bizi kovalar; saklanma yok) | `Assets/MiniGames/NightmareFather/` | `NightmareFather_Scene` | `DreamWorld` | `(16, 0, 28)` | Derleniyor (proje kopyasıyla `dotnet build`, 0 hata); Unity'de açılıp oynanmadı. **2026-12-05 yeniden tasarlandı (kullanıcı kararı):** tek mekân `DivanRoom` (gece, mor-lacivert ışık, ay huzmeleri; ruhun elinde soğuk kandil). **Saklanma kaldırıldı** ([E] Saklan / Çık, istemler, saklı durum yok; kapı kanatları / sütunlar / perdeler yalnızca ruhun baktığı yerler): ruh arar, görürse kovalar, yalnızca koşarak kaçılır. Tur başından `minCatchSeconds` (12 sn) geçmeden yakalamaz; `findAfterSeconds` (26 / 20 sn) dolunca yerini hep bilir ve hızlanarak yetişir. **Tam 2 yakalanma:** "Bana layık olamadın." → "Elimden geleni yapıyorum, baba." / "Uğruna öldüğüm beyliğe layık olmadın." → bey **bağırır**: "Hiçbir zaman bey ya da kral olmak istemedim ki!" (büyük kalın altyazı, kısa kamera sarsıntısı, ekran parlaması, ses vurgusu). Sonra baba gider (duvardaki gölgesine çöker), sessizlik; babanın gittiği karanlıktan **atımız Kır** gelir (2D keçe at `FeltCharacterId.At3`, `AttachAnimal`; soluk, yarı saydam belirir, toynak sesi), önümüzde durur: "Beni neden ihmal ettin?" → kararma → doğrudan `FinalOffice`. Kır seçimi: `docs/senaryo-yetiskinlik.md` "kahramanın kendi atı Kır" (Ch1 ahırındaki kır tay; Akça ölen kısrak). ~2 dk. Bütün sözler sol tıkla geçer (`DialogueInput`). Giriş: `EnterMiniGame("NightmareFather_Scene", "nightmare_father", …)`, anahtar beklemez. Sonda `ch3_nightmare_done`=1, `nightmare3_caught_count`=**2** yazar → `FinalOffice` (Eylül; `MiniGames/FinalOffice_Def`), hub'a dönmez. **Geçiş düzeltmesi (2026-12-05):** eski son ~30-40 sn kilitli, sessiz, geçilemez bekleme idi (ruh 0.75 m/s tahta yürür, 16 sn'ye kadar) — "geçiş olmuyor" gibi görünüyordu; kaldırıldı. `GoToFinal` artık sahne Build Settings'te yoksa editörde sahneyi yolundan açar (`EditorSceneManager.LoadSceneInPlayMode`), build'de hata yazıp kararmayı geri açar (eskiden `EnterMiniGame` yalnızca uyarı yazıp kararmış ekranda bırakırdı). Elif'in `FatherShadowParkour`'undan ayrı bir oyun |

## Kısa Hatırlatma (Conflict Önleme)
- Kendi mini-game'lerini mutlaka `Assets/MiniGames/<MiniGameAdi>/` klasörü altında geliştir.
- `MainWorld_Scene.unity`, `DreamWorld_Scene.unity` veya diğer arkadaşların klasörlerine/md dosyalarına dokunma.
- `Assets/MiniGames/<MiniGameAdi>/Resources/MiniGames/<MiniGameAdi>_Def.asset` oluşturduğunda portalın ilgili alemde otomatik belirir.
- Koordinat seçerken `CLAUDE.md` ve diğer `docs/team/*.md` dosyalarındaki mevcut koordinatlarla çakışmamasına dikkat et.

## Hikâye Zinciri (Chapter I)

Oyun hikâye sırasıyla ilerler; hub portalları yalnızca geliştirme kısayoludur. Her oyun bitince sıradakine
`MiniGameSession.EnterMiniGame(sahne, id, MiniGameSession.ReturnSceneName, SavedReturnPosition, SavedReturnYaw)` ile geçilir
(Core değişmedi). Sıradaki oyunun sahne/id değeri `Resources/MiniGames/<Oyun>_Def.asset`'ten okunur.
**Hikâye hiçbir noktada hub'a (Ana Dünya ya da Rüya Alemi) dönmez** (2026-12-05): ne bir bölüm sonunda ne de yedek yol olarak.
Sıradaki sahne Build Settings'te yoksa artık hub'a düşülmez; hata yazılır ve sahne yine de açılmaya çalışılır
(`MiniGames > Build Settings'i Otomatik Senkronize Et` düzeltir; editör açılışta zaten eksikleri ekler). Hub'a yalnızca
**Tab / View** (geliştirici kısayolu) döndürür.

Sıra: **Ahır → (dış kapı) Mabeyn → Lala'nın odası: Tambur ve Gazel → (Lala'nın kapısı) Mabeyn → harem kapısı → Saklambaç →
annenin kapısına yürü → Adaçayı → Harem yürüyüşü (gündüz, bahçe kapısına) → Aşık Kemiği → bahçe kapısı → Harem yürüyüşü (akşam,
harem ana kapısına) → Mabeyn → Divan (Chapter I: İmparator babayı sefere çağırır) → Mabeyn → harem ana kapısı → kol A →
Şehzadenin Odası (uyku, E ile yatağa yat) → Kabus 1: Ahırdaki Karabasan**. Hiçbir geçişte ışınlanma yok.

### Gün saati (tek ve sürekli)

Hikâye zinciri `Game.Locations.StoryTimeOfDay` (`Assets/Locations/Scripts/StoryTimeOfDay.cs`) kullanır: her sahne zincirdeki yerine
göre bir `Stage` uygular (güneş yüksekliği/pusulası, renk, ortam, sis, PostFx, kandil çarpanı).
- **Ch1:** Ahır erken sabah → Mabeyn sabah → Lala'nın odası kuşluk ("Ders faslı") → Mabeyn öğleye doğru → Saklambaç öğle → Adaçayı
  öğleden sonra → Harem ikindi → Aşık Kemiği ikindi sonu → altın saat → Harem (ana kapıya) altın saat → Mabeyn gün batımı öncesi →
  **Divan: İmparator kalkınca gün batımı**, çıkışta alacakaranlık → Mabeyn alacakaranlık → Harem gece başı → Oda gece.
- **Ch2:** Oda erken sabah → Harem ve bahçe sabah → Okçuluk kuşluk → Kılıç öğleye doğru → (av) → Mabeyn ikindi sonu → Divan: altın
  saat, konuşmalarda gün batımı, çıkışta alacakaranlık → Harem ve oda gece → Şafak.
- Mabeyn `ch1_evening`/`ch2_evening` gidiş-dönüşü `from` ile ayırır (divandan geliyorsa alacakaranlık). Divan zaman çizgisi:
  `DivanCallEnvironment.SetTimeOfDay` / `AdvanceTimeOfDay` (0 giriş, 1 gün batımı, 2 alacakaranlık).
- Elif'in bilgisine: Okçuluk ve Kılıç'ın yalnızca hikâye modundaki ışığı `StoryTimeOfDay` kullanır; hub ışığı değişmedi.

### Saray planı / kapı haritası (her kapı yalnızca tek yere açılır)

| Mekân | Kapı | Yalnızca şuraya açılır |
| --- | --- | --- |
| HaremCorridor | `Door_Entrance` (kol A güney, cümle kapısı) | Mabeyn — harem kapısı |
| HaremCorridor | `Door_Exit` (kol B doğu) | Annenin odası (MotherRoom) |
| HaremCorridor | Oda kapısı (kol A kuzey, çalışma zamanında kurulur) | Şehzadenin odası (PrinceRoom) |
| HaremCorridor | Bahçe kapısı (avlu doğu duvarı, çalışma zamanında kurulur) | Saray bahçesi — güney kapısı |
| PalaceGarden | Güney kapısı | Harem (bahçe kapısı) |
| PalaceGarden | Kuzey kapısı (abinin kapısı) | Talimhane — güney kapısı |
| Mabeyn | harem (kuzey) | HaremCorridor `Door_Entrance` |
| Mabeyn | divan (batı, taç kapı) | DivanRoom |
| Mabeyn | lala (doğu revakı) | LalaStudy |
| Mabeyn | dis (güney, kuleli) | Saray dışı (ahır / av dönüşü; kararmalı uzun yol) |

- **Mabeyn Avlusu** (`MabeynWalk`, mekân `Mabeyn`): `MabeynRoute.Go(from, to, sonrakiSahne, id, ctx)`; PlayerPrefs
  `mabeyn_from/to/next_scene/next_id/ctx` (ctx: `ch1_day|ch1_evening|ch2_day|ch2_evening`) açılışta okunur ve silinir. Oyuncu
  `MK_Spawn_<from>`'da başlar, arkasında kapı kapanır; hedef kapıda nabız ışığı → [E] "<Kapı>" → kanatlar açılır, kısa kararma.
  Yanlış kapıda kısa hatırlatma. Sahne Build Settings'te yoksa doğrudan sonraki sahneye geçilir. Harem kapısından sonra
  `HaremWalkRoute.Route.FromEntranceToPrinceRoom`. HaremWalk tarafındaki karşılığı `HaremWalkRoute.EnterMabeyn` (aynı anahtarlar).
- **Harem yürüyüşü rotaları**: `ToGarden` (annenin kapısı → bahçe kapısı), `ToTraining` (oda → bahçe kapısı, Ch2 sabahı),
  `ToHaremEntrance` (bahçe kapısı → ana kapı → Mabeyn → divan; Ch1 akşamı), `FromEntranceToPrinceRoom` (ana kapı → kol A → oda;
  divan dönüşü). Eski `ToPrinceRoom` (bahçe kapısı → oda) yalnızca yedek.

- **Ahır** (`Stable`): kart → "Hayvanları sev ve besle" (3 hayvan sev + yem kovasını alıp 2 at/tay besle) → oyuncu can çekişen
  Akça kısrağını görünce (~9.5 m bakış ya da 3 m yakınlık) çiftçi Hasan kendiliğinden yanına gelir: "Görüyorsun ya şehzadem… fazla
  yem yemiş zavallı." (bakmazsan ipucu, 60 sn sonra çiftçi yine gelir). Diyaloglarda yürüme yavaşlatılmaz → konuşmadan 20 sn sonra (hayvan görevi bitmediyse en fazla +45 sn)
  bey baba ve iki abi avluya yürür → "Babanın yanına git" → baba: "Ders saati." → kararma → Tambur ve Gazel.
- **Tambur ve Gazel**: sonuç paneli / "Odadan Çık" / tekrar dene menüsü YOK. Gazel bitince Lala gazelin havasına göre konuşur,
  "Kardeşin kapının önünde seni bekliyor; saklambaç diye tutturmuş." → oyuncu kalkar, kapıya yürür → Mabeyn (lala → harem): kardeş
  Lala'nın kapısının önünde bekler, "Haremde saklambaç oynayalım!" deyip önden harem kapısına koşar → [E] Harem kapısı → Saklambaç.
- **Saklambaç sonu**: kardeş "Annem bizi çağırıyor, hadi ağabey!" der ve koridorun orta çizgisinden (kol A → kol B) annenin kapısına
  yürür; geride kalırsan durup bekler ("Gelsene ağabey!"). Görev "Annenin odasına git", kapıda nabız ışığı → [E] Kapıyı aç → kısa
  kararma → Adaçayı. Mekân yüklenemezse eski kararmalı geçiş.
- **Adaçayı** (`SageTea`, mekân `MotherRoom`): konuş → kavanozdan adaçayı → közü yelle (E basılı) → adaçayını ibriğe at →
  demlenme (bu arada tepsiden fincan) → dök (E basılı) → anneye götür → anne içer → kapıdan çık → Harem yürüyüşü (gündüz).
  Başarısızlık yok: uzun taşınan çay soğur, anne tazeletir (ikincide soğumaz); 25 sn takılınca ipucu + büyüyen hedef işareti.
  Kardeşin selamı `hideseek_found`'a göre değişir. PlayerPrefs: `sage_tea_done`.
- **Aşık Kemiği**: tam 3 tur; skora göre galibiyet / beraberlik / mağlubiyet (zorla galibiyet yok). Galibiyet: Lala "Aferin şehzadem,
  böyle alt et hepsini." (kenar kararır); beraberlik: "Berabere mi? Hm."; mağlubiyet: "Bir şehzade kardeşine yenilmez…" (daha koyu
  kenar). Aşık kardeşe / çocuğa / Lala'ya değerse faul (puan yok, kişiye özel ve tekrarlandıkça değişen tepki); kardeşe vurduysan
  epilogda küser, Lala'ya ya da 3+ faulde Lala "babana anlatmayacağım" der.
- **Aşık Kemiği sonu**: Büyük abin kuzey kapısından: "Yeter oyun. İmparator geldi; babam divanda bizi bekliyor." → akşamüstü → Lala "Şehzadem! Baban seni divana çağırıyor. İmparator gelmiş, çabuk!" →
  "Divana git" → oyuncu bahçe kapısına (`MK_Exit`) yürür → kısa kararma → `divan_mode`="ch1" → Harem yürüyüşü (`ToHaremEntrance`) → Mabeyn → Divan.
- **Divan — Chapter I** (`DivanCall`, `divan_mode`="ch1"): Lala "Üstün başın toz içinde…" → halı → [E] etek öp → İmparator babayı
  sefere çağırır; baba "Büyük oğlum da benimle gelsin" der, küçük ağabeye "Sen kal. Ev de bir kılıç ister." → İmparator: "Sıra herkese
  gelir." → baba: "Annene ve kardeşine göz kulak ol." → büyük ağabey saçını karıştırır: "Dönünce sana gerçek bir yay getiririm."
  (dönmeyecek) → gün batımı, kapıda kararma → Harem yürüyüşü (akşam; `prince_room_mode` yazılmaz). Şehzade çocuk (göz 1.38),
  ağabeyler sakalsız; vezir ipucu ve örümcek gölgesi yok. PlayerPrefs: `divan_call_ch1_done`. Tab → hub.
- **Divan davranışları (Ch1 ve Ch2, `DivanCallConduct.cs`)**: halıda koşma, Lala'yı geçme, eğilmeme (Lala sonunda eğdirir; akış
  hep ilerler), basamaklara / tahta yürüme. Ch1'de İmparator hoşgörülü ("Çocuktur, Bey. Utanıyor."), Ch2'de soğuk ("Babanın terbiyesi
  bu mu?", "Tahta bu kadar mı meraklısın?"). Sürprizler: İmparatora uzun bakma, Ch1'de hünkârın tekiri ([E] sev), kâtibin kâğıdı
  ([E]; Ch2'de "nizam-ı âlem"), zıplama, dönüşte boş taht. Davranışlar babanın veda sitemini ve Lala'nın çıkış sözünü değiştirir.
- **Ağabeylerin görünümü**: büyük abi yeşil kaftan (1.74); küçük abi lacivert kaftan, kırmızı börk, hançer (1.58). Ch2'deki ağabey
  = büyümüş küçük abi (kısa sakal, ~1.78); Divan, Şehzadenin Odası, Okçuluk ve Kılıç hikâye modunda aynı görünüm.
- **Hikâye kararı:** Şehzadenin iki ağabeyi var: **Büyük Abi** (sert) ve **Küçük Abi** (alaycı, zorba). "Ortanca" yok.
  Chapter I'de babayla sefere giden ve ölen **büyük** ağabeydir. Küçük ağabey evde kalır; Chapter II'deki tek ağabey (bizi uyandıran,
  talimde sert davranan, "Rahmetli de böyleydi…" diyen) odur ve Chapter II sonunda sefere çağrılan da odur. Ch2 divanında büyük
  ağabeyin yeri boştur.
- **Harem yürüyüşü** (`HaremWalk`, mekân `HaremCorridor`): rota `MiniGames.HaremWalk.HaremWalkRoute.Go(route, hedefSahne, id)` ile verilir.
  Gündüz: annenin kapısı (`Door_Exit`) → koridor → avlu → avlunun doğu duvarındaki bahçe kapısı → Aşık Kemiği (harem ağası,
  çamaşır seren cariyeler, kumrular). Akşam: bahçe kapısı → avlu → kol A'nın kuzey ucundaki oda kapısı → Şehzadenin Odası
  (Lala arkadan gelir, kandilci, yatsı ezanı, uykulu kardeşler). Kapıda "[E] Kapıyı aç". Bahçe ve oda kapıları mekânda yok,
  düz duvara çalışma zamanında kurulur. Portaldan açılırsa gündüz rotası gelir.
- **Şehzadenin Odası** (`PrinceRoom`): kapıdan girilmiş gibi başlar (kart yok) → Lala "Hayırlı geceler" → kapı kapanır →
  "Uyku vakti — yatağına yat" (isteğe bağlı: tahta at, tahta kılıç, pencere) → [E] Yat → kandiller kısılır → doğrudan Kabus 1 (`NightmareStable`; Rüya Alemi'ne yedek geçiş kaldırıldı).
- Sonraki sahne Build Settings'te yoksa zincir hub'a dönmez (eski yedek yollar kaldırıldı; bkz. yukarıdaki not).
- PlayerPrefs (Ahır): `stable_animals_loved` (sevilen/beslenen hayvan sayısı), `stable_comforted_dying_horse` (0/1) — finalde
  "hayvan sevgisi" bağı için.

## Hikâye Zinciri (Chapter II — 6 yıl sonra)

Kabus 1'in sonundan devam eder; yine çizgisel, ışınlanma en az (yalnızca uzak yerler arasında kısa kararma).

Sıra: **Kabus 1 → "Altı yıl sonra" → Şehzadenin Odası (sabah) → Harem yürüyüşü (sabah) → Saray bahçesinden geçiş → Okçuluk (Talimhane) → Kılıç → Domuz Kovalamacası (av) → (dönüş, kararma)
dış kapı → Mabeyn → Divan (İmparator sefere çağırır) → Mabeyn → harem ana kapısı → Harem yürüyüşü (akşam, kol A) → Şehzadenin Odası (gece) → Kabus 2: Kardeşleri Topla → Şafak →
"Dört yıl sonra" → Chapter III: Otağ (WarCouncil) → Meydan (Battlefield; baba düşer) → Kâbus 3: Baba (NightmareFather) → Final**.
 Hiçbir adım hub'a dönmez.

Oynanış Chapter I üslubundadır: kısa altyazı, iç ses, tek görev satırı, [E] istemleri, kararmalar. Sonuç paneli, puan kutusu,
kutulu ara yazı, "tekrar dene" seçeneği ya da bölüm sonu kartı yoktur (Elif'in üç oyununda yalnızca hikâye modunda; aşağıya bak).

Coğrafya: Harem koridoru → (bahçe kapısı) → Saray bahçesi (`PalaceGarden`; güneyde harem kapısı, kuzeyde abinin kapısı) →
abinin kapısının ardında Talimhane (giriş güney duvarında). Chapter I'de büyük abi bahçeye bu kuzey kapıdan girer.

- **Kabus 1 sonu** (`NightmareStable`, tamamlanınca): `prince_room_mode`="ch2_morning" → PrinceRoom. Tab yine hub'a döner.
- **Şehzadenin Odası, sabah** (`ch2_morning`): karanlıkta tek sade başlık "Altı yıl sonra" (gerçek zaman atlaması) → yatakta uyanış,
  büyük ağabey kapıdan "Kalk. Güneş çoktan doğdu." → doğrulup kalkılır → "Talimhanede bekliyorum…", "Şu tahta atı artık kaldır." →
  ağabey koridora çıkar → [E] Odadan çık → Harem yürüyüşü (sabah). Oda gündüz ışığında (kandiller sönük, pencereden güneş).
- **Harem yürüyüşü, sabah** (`HaremWalkRoute.Route.ToTraining`): oda kapısı → kol A'da fısıldaşan iki üvey kardeş
  ("…babam ölünce yerine o geçecek…" / arkandan: "Abin seni öldürecek, biliyor musun?") → kemer → avlu, şadırvanda öz kardeşin
  ("Saklambaçtaki yerim hâlâ duruyor, ikimiz de sığarız.") → bahçe kapısı → saray bahçesi (`HaremWalkRoute.EnterTrainingThroughGarden`, `knucklebones_mode`="ch2_pass").
- **Saray bahçesi, sabah** (`Knucklebones`, `ch2_pass`): oyun yok, sabah ışığı; güney (harem) kapısından girilir. Yerde eski aşık
  halkası ve dağınık aşıklar: "Burada en son… altı yıl önce oynamıştık." Bahçıvan, 40 sn takılınca yolu gösterir. "Talimhaneye git —
  abinin kapısından geç" → kuzeydeki kapıda [E] Kapıdan geç → kısa kararma → `story_chain`="ch2" → Okçuluk. Anahtar yoksa Chapter I.
- **Talimhane girişi**: oyuncu güney kapının içinden (`MK_PlayerSpawn`) yürür; ağabey "Geç kaldın. Ok atmaya mı geldin, gezmeye mi?" →
  "Atış yerine geç" → `MK_ArcheryStand`'e varınca kamera atış duruşuna süzülür, tur ancak o zaman başlar.
- **Okçuluk → Kılıç → Av** (Elif'in oyunları; yalnızca hikâye modunda `Talimhane` mekânında): Okçuluk Elif'in arenası yerine
  `Talimhane`'yi yükler (`ArcheryTalimhaneStory.cs`): hedef ilk sehpanın yerinde, oyuncu `MK_ArcheryStand`'de, sabah ışığı; ağabey
  yanda izler, atışlara kısa altyazıyla yorum yapar ("Son anda bileğin kaydı…"). [E] → ağabey kum halkasına yürür, kısa kararma →
  Kılıç (`SwordTalimhaneStory.cs`, `SwordBrotherOpponent.cs`): "Bu sefer korkuluk yok. Karşında ben varım." — kukla yerine ağabey
  halkada (`MK_DuelPlayer` karşısı). Elif'in zamanlama/puan akışı aynen; açık bıraktığı yer parlar, isabette sendeler, ıskada keser;
  2. ve 4. darbeden sonra telgraflı karşı hamle (A/W/D ya da Space ile karşılanır, puanı etkilemez). Iskaladıkça sertleşir
  ("Cenk meydanında karşında ağabeyin olmayacak, düşman olacak!"); sonda "Rahmetli de böyleydi; o da senin gibi bir haltı beceremezdi." /
  "Senin iyiliğin için sertim. Atlar hazır, babam ava çağırıyor." → [E] ava çık (kararma) → Domuz Kovalamacası (ağabeyin oku bitişi
  aynen) → ağabeyin sözü altyazıyla ("Bir dahaki sefere yanında olmayabilirim.") ve atlı ulağın çağrısı → [E] saraya dön (kararma)
  → Mabeyn (dış kapı → divan) → `DivanCall` (Def: `MiniGames/DivanCall_Def`, yoksa `DivanCall_Scene` / `divan_call`).
- **Hikâye modunda kutu yok (2026-12-05):** Okçuluk'ta kutulu ara yazı (atış sonrası "toast" ve "Beş oktan üçü hedefte" satırı)
  çıkmaz, atışları yalnızca ağabey altyazıyla yorumlar; tur bitince tek görev satırı "Ağabeyinin peşinden kum avluya geç" + [E].
  Kılıç'ta darbe ara yazısı ("Kusursuz darbe." vb.) ve görev panelindeki sayım/karşı hamle özeti yok; "Ava çık" + [E]. Üç oyunda da
  hikâye modunda R / Y ile "bir tur daha / bir daha koş" (tekrar dene) kapalı, tuş ipuçlarından ve kartın tuş satırından çıkarıldı.
  Hub portalından açılınca (anahtar yok) üç oyun aynen eskisi gibi (toast, sayım, R ile yeni tur, [E] ile hub).
- **Divan — Sefere Çağrı** (`DivanCall`, mekân `DivanRoom`): av dönüşü, akşamüstü; Lala önden yürür → halıda basamakların önüne git →
  İmparator ve divan kalkar → [E] eteğini öp → İmparator babayı ve ağabeyi sefere çağırır, "Küçük şehzade sarayda kalsın" → vezirin yarım
  kalan "Nizam-ı âlem için…" → baba: "Bu ev sana emanet" → ağabey omza el koyar: "Ben dönünce de göreceğiz" (yerde bir an örümcek bacaklı
  gölge) → akşam olur, "Odana dön" → kapıda kararma. Başarısızlık yok; 25 sn takılınca Lala ipucu + büyüyen halka.
  PlayerPrefs: `divan_call_done` (0/1). Tab → hub (anahtar yazılmaz).
- **Divan çıkışı**: `prince_room_mode`="ch2_night" bırakır ve akşam harem yürüyüşünü açar (`Route.ToPrinceRoom`). Yürüyüş
  bu anahtarı yalnızca okur: Lala "Baban da ağabeyin de şafakta yola çıkacak…", kardeş "Büyük ağabey sefere mi gidiyor? Döner, değil mi?".
- **Şehzadenin Odası, gece** (`ch2_night`): Lala "Saray bu gece erken sustu." / "Kim ne derse desin… senden iyi bey olur." → kapı kapanır →
  yorganın üstünde ağabeyin eski yayı ([E] Yayı al: "Ne bir not var, ne bir söz.") → [E] Yat → iç ses: "Neden sevinemedim ki?"
  (Chapter I'deki cümlenin tekrarı), kardeş katli korkusu ("Geçince… bize ne yapacak?", "Abin seni öldürecek. Saçma. …Değil mi?") →
  Kabus 2 (`NightmarePalace`).
- **Kabus 2 sonu**: `prince_room_mode`="ch2_dawn" → Şehzadenin Odası, şafak: ordunun mehteri uzaktan duyulur → "Pencereye git" →
  [E] iç ses ("Gidiyorlar." … "Bu ev artık bana emanet. Ben istemedim ki.") → yavaş kararma, mehter söner → bölüm sonu kartı yok;
  Chapter I → II geçişi gibi karanlıkta tek sade başlık **"Dört yıl sonra"** (`docs/senaryo-yetiskinlik.md` §2.1) → Chapter III'ün
  şu an var olan ilk sahnesi **Otağ** (`WarCouncil`, Def `MiniGames/WarCouncil_Def`; anahtar beklemez, kendi kararmasıyla açılır).
  **Karar (2026-12-05, kullanıcı):** ziyafet / haber / kılıç kuşanma / baba yatağı sahneleri oynanmaz; Chapter III seferde,
  Otağ sahnesinin ordugâh girişiyle başlar (aşağıda Chapter III).
- Mod anahtarı `prince_room_mode` PrinceRoom açılınca okunur ve silinir; yoksa Chapter I gecesi değişmeden oynanır.
- **Elif'in üç oyunu (Okçuluk, Kılıç, Domuz Kovalamacası) yalnızca hikâye modunda farklı davranır:** açılışta PlayerPrefs `story_chain`
  okunup silinir; "ch2" ise bitişte hub yerine zincirde sıradakine geçilir ve ağabey satırları çıkar. Hub portalından açılınca anahtar
  yoktur, oyunlar eskisi gibi `ReturnToHub` ile biter (görünüm/oynanış değişmedi). Hikâye modunda sıradaki sahne Build Settings'te
  yoksa artık hub'a düşülmez (hata yazılır, sahne yine açılmaya çalışılır). Elif'in bilgisine.

### Hub'a dönüş: yalnızca Tab / View

Zincirdeki her sahnede hub'a dönen tek yol geliştirici kısayolu Tab / View'dır (CLAUDE.md gereği bırakıldı): Ahır
(`StableManager.LeaveToHub`), Tambur ve Gazel (`ReturnToMainWorld`; sonuç kartındaki düğme kart hiç açılmadığı için görünmez),
Mabeyn, Saklambaç, Adaçayı, Harem yürüyüşü, Aşık Kemiği / bahçe geçişi (`LeaveGame`), Divan, Şehzadenin Odası, Kabus 1, Kabus 2,
Okçuluk (atış yerine yürürken de), Kılıç, Domuz Kovalamacası, Otağ, Meydan.

## Chapter III (taslak)

Hikâye: `docs/senaryo-yetiskinlik.md` §2 (2026-12-05'te yeniden yazıldı). Chapter II'deki ağabey veliahtlık ziyafetinde şerbetten
**zehirlenir** (kahramanın kadehini almıştı); kahraman **veliaht** olur; ilk sınavı sınır ırmağını geçen **Karaca Bey**: Otağ
(`WarCouncil`) → Meydan (`Battlefield`). **Kullanıcı kararı (2026-12-05): "Baba savaşta ölsün."** Baba yatalak değil (nüzul /
"beyliği sağlığında devir" kaldırıldı): yaşına rağmen seferi kendisi yönetir, meydanda düşer; kahraman babasının naaşı başında
Alp Ağa'nın ilk "Beyim."iyle bey olur → o gece Kâbus 3 (NightmareFather).

- **Baba savaşta ölür (2026-12-05) — Otağ / Meydan uygulaması:**
  - **Ordugâh** (`WarCouncilCamp.cs`, `PoisonRumors.cs`): ateş başı fısıltısı artık "Yaşlı bey bu yaşta sefere çıkılmaz derdi.
    Oğlunu gömdü, kalktı geldi. Attan inerken öksürüyordu." · "Küçüğü veliaht yaptı…" (zehir satırları aynı), "Sus. Şehzade
    geçiyor."; yaşlı sipahi "Bütün gece öksürdü diyorlar" / "Yarın ön safa çıkmasın, şehzadem."; hekimin selamında babanın göğsü;
    kapıda Lala "Öksürüğü artmış. Hekim 'yatsın' dedi; dinlemedi." Ch3 boyunca kahramana "şehzadem" denir (bey = baba); altyazı
    etiketi "Şehzade". Şafakta fısıltı "Yaşlı bey ön safta duracakmış…" → "Sus! Şehzade çıktı." → baba yağız atının üstünde
    ("Uyuyabildin mi?" / "Biraz, baba." / "Ben ilk seferimden önce hiç uyumadım." / "Bin atına. Irmakta görüşürüz.") ve önden
    ırmağa sürer.
  - **Otağ** (`WarCouncilFather.cs`, `WarFigure.OldBey`): baba harita masasının başında (güney) makamda bağdaş kurup oturur, arada
    öksürür. Açılış: "Geldin." · "Ağabeyin olsa taşları şimdiden dizmişti." · "Ben dinleyeceğim. Sen söyle." Mühürde: "Ben olsam…"
    (öksürür) "Yok. Sen koydun. Öyle olsun." ve "Gün ağarmadan atlanın"dan sonra "Ben de atlanacağım." — Alp: "Beyim, hekim—" —
    "Hekim yatsın." Çıkarım oyunu (raporlar, keşif, taşlar, mühür) değişmedi.
  - **Meydan** (`BattlefieldFather.cs`, `RiderStyle.OldBey`, `BattlefieldRider.Fall/Cough`): baba komuta tepesinde sancağın dibinde.
    Hat yarılınca "Turgut'u orada bırakmam." deyip önden iner (Alp: "Beyim! Durun—!" → "Şehzadem, kalın burada!"); [W] Babanın
    ardından sür / [E] Tepede kal; 20 sn'de Lala "Baban gitti, şehzadem." Düşman bozulduğu an (`Rescue`) baba attan düşer — her
    sonuçta. Hücumda "Bey! …Bey düştü!" → iç ses "Baba."; tepede kalınca "…Beyin atı. Boş geliyor." → "Ben tepedeydim."
    Sonrası: ırmak kıyısında kaftanıyla örtülü naaş (yüz görünmez, kavuk yanında, yağız at boş), iç ses "Yüzünü örtmüşler.",
    Turgut "Beni çıkarmaya indi.", Alp Ağa **"Beyim."** (herkes eğilir), iç ses "Ben istemedim ki." → kayıp raporu → elçi /
    çekilme → "Ağır mı?… Ağırmış." → NightmareFather. İç ses etiketi naaştan önce "Şehzade (içinden)", sonra "Bey (içinden)".
  - **Sol tık:** WarCouncil ve Battlefield'da bütün satır beklemeleri `Game.Core.DialogueInput.Wait` (sıradaki sözler de sol
    tıkla geçer); hücumda (kılıç) `DialogueInput.Suppressed = true`, düşman bozulunca false.
  - Yeni dosyalar: `WarCouncilFather.cs`, `BattlefieldFather.cs` (+ `.meta`). Proje kopyasıyla `dotnet build` 0 hata.

- **Zincire bağlandı (2026-12-05):** Chapter II şafağı → karanlıkta "Dört yıl sonra" (PrinceRoom `ch2_dawn` sonu) → Otağ → Meydan.
  Meydan bitince (`ch3_battle_done`, `ch3_battle_outcome` yazılır) hub'a dönülmez: ekran kararır, ses söner ve doğrudan
  Kâbus 3'e (`NightmareFather`) geçilir (`BattlefieldManager.EndOfStoryRoutine`; kutu / düğme yok). Otağ'ın sonuç / skor paneli yok
  (keşif raporu kâğıdı oyunun parçası). Otağ'ın yedek "Battlefield yoksa hub" yolu kaldırıldı.
- **Ordugâh girişi (2026-12-05, `WarCouncilCamp.cs`, `WarCouncilCampEnvironment.cs`):** "Dört yıl sonra"dan sonra akşamüstü
  ordugâhın kuzey ucunda (ırmağa, Karaca'nın ateşlerine bakarak) açılır; iç ses → "Otağa git". Yolda iki kaçınılmaz konuşma:
  ateş başında iki nefer (yaşlı bey oğlunu gömüp bu yaşta sefere çıktı, küçüğü veliaht yaptı, veliaht ziyafette şerbetten sonra
  sabahı görmedi, hekimin "yemekten dokundu"su → "Sus. Şehzade geçiyor." → iç ses: "Seninki daha soğuk. Ver bakalım."),
 otağ kapısında suyu önce
  kendisi içen saka çocuğu ve yarım kalan "kimi Gülbahar, kimi Nigâr…" → Lala karşılar. İsteğe bağlı [E] Konuş (en fazla iki
  soru, [1] / [2]): yaşlı sipahi, hekim, aşçı, saka çocuğu, üvey kardeşler, Lala; akıncı ateşinde fısıltı. [E] Otağa gir →
  perde açılır, Lala önden girer, oyuncu yürüyerek girer → çok kısa kararma (ışık gece iç mekânına döner) → meclis (değişmedi).
  Şafak: [E] Otağdan çık → kararma (bir saat dinlenme) → perde açık, oyuncu yürüyerek çıkar → iki neferin fısıltısı →
  "Atına bin" → seyisin tuttuğu Kır → [E] Atına bin → kararma → Battlefield. 32 sn takılınca Lala / seyis ipucu (kapı ya da eğer
  nabız atar). Yeni söylenti satırları `PoisonRumors` dizilerinin sonuna eklendi; yeni kimlikler `asci`, `saka`, `seyis`
  (`docs/senaryo-zehir.md` §7). Otağ duvarının kapı kesiti artık açılıp kapanan `DoorBlocker`.
- **Diyalog kısaltma (2026-12-05, kullanıcı: "3. kısımdaki diyalogları azalt"):** Otağ ve Meydan'da tekrar, dolgu ve görüleni
  anlatan satırlar çıkarıldı, ardışık satırlar birleştirildi (zorunlu yolda ~%40-45 daha az satır). Ordugâh: ateş başı fısıltısı
  4 → 2 satır (dosyada düz metin; `PoisonRumors` asker W 2-5 artık burada kullanılmıyor), kapıda Lala tek satır, kaçamak
  (Deflect) cevaplar ve iç ses ekleri çıkarıldı, şafak fısıltısı 2 satır, baba "Uyuyabildin mi? Ben ilk seferimden önce hiç
  uyumadım." / "Bin atına." Meclis: Turgut–Alp dedikodu yan sahnesi (`GossipRoutine`) kaldırıldı (ordugâhtaki "kimi Gülbahar,
  kimi Nigâr" ile aynıydı), sohbet 9 → 3 söz, sipahi/okçu/azap taşlarına yorum yok, taş yorum aralığı 7 → 12 sn. Çıkarım ipuçları
  (raporlar, erlerin güvenilirliği, "ateş saymak kolaydır", "Karaca yaşlı kurttur") korundu. Meydan: Alp'in selamı + diziliş tek
  satır, gözcü ve Lala satırları çıktı; rapor her sonuçta (iyi/pahalı/ağır) tek satır; elçi tek satır; hatıra "Ağır mı?" →
  "Ağırmış."; naaş başında "Beyim." ve "Ben istemedim ki." aynen. Seçim anahtarları ve oyun mantığı değişmedi. `dotnet build` 0 hata.

- **Zehir muamması:** `docs/senaryo-zehir.md`. Hiç çözülmez; görev değil, sürekli konu (fısıltı, ani sessizlik, kadehe bakış;
  konuşma başına en fazla 1-2 soru, kaçamak cevap). Şüpheliler: Gülbahar Hatun, Nigâr Hatun, kahramanın kendisi, (yem) şerbetçi
  Hüsnü ve Karaca'nın adamı.
- **Kod:** `Assets/Story/Scripts/PoisonRumors.cs` (`Game.Story.PoisonRumors`, yalnızca statik veri, hiçbir sahneye bağlı değil):
  `Lines(id, stage)`, `Random(id, stage)`, `Suspicion(id)` / `Suspicion(id, stage)`, `Deflect(id)`. Aşamalar `ch3_early`,
  `ch3_war`, `ch3_after_war`. Kimlikler: `lala, anne, kardes, uvey_kardes, gulbahar, nigar, kahya, serbetci, harem_agasi, hasan,
  alp_aga, turgut, asker, cariye, hekim, baba, ic_ses, kamp` (`kamp`: otağ için 3, savaş sonrası için 5 isimsiz satır).
  Proje kopyasıyla `dotnet build` 0 hata.
- `Assets/Story/` ortak bir klasör (MiniGames dışında); yalnızca hikâye verisi için.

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
| `Talimhane` | Talim avlusu (Chapter I ve II) | Okçuluk + Kılıç (yalnızca hikâye modunda; hub'dan açılınca Elif'in arenası) |
| `DivanRoom` | Babanın divan odası (sefere çağrı) | Divan — Sefere Çağrı |
| `Mabeyn` | Mabeyn avlusu (harem ile selamlık arası; 4 kapı, revaklar, şadırvan, Adalet Kulesi silueti) | Mabeyn Avlusu — Geçiş |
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
- Senaryo metni: `docs/senaryo.md` (yetişkinlik/beylik kısmı henüz yazılmadı).
- `FirstPersonController` duvarlarla çarpışmıyor; iç mekânlı oyunlarım çarpışmayı kendi manager'larında çözüyor (`ResolvePlayerCollision`). İstenirse Core'a taşınabilir.
- **Mekân görünümü ("karton" görünüm düzeltmesi, 2026-12-05):** kutulara otomatik kenar pahı, dünya ölçekli UV,
  `Assets/Locations/_Textures/` altında 11 döşenebilir doku ailesi (ahşap, taş, sıva, kumaş, çini, kiremit, saman, çim,
  yaprak, toprak, metal; albedo + normal). Malzeme adından aile seçimi `LocationModelPostprocessor`'da. Sahnelerimde
  üç tonlu ortam ışığı ve post-process (`LocationAtmosphere`). Ayrıntı: `tools/locations/README.md`.
- **Performans (ortak ayar değişti — Elif'in bilgisine):** `Assets/SourceFiles/Settings/PC_RPAsset.asset` gölgeleri
  4 kademe / 50 m / yüksek yumuşak gölge → **2 kademe / 30 m / orta kalite**. Gölge çizim maliyeti yaklaşık yarıya iner;
  açık alanlarda 30 m'den uzaktaki gölgeler artık çizilmez (Okçuluk/Domuz sahnelerinde fark edilirse mesafe 40 m'ye çekilebilir).
- 

## Sunum modu / StorySteps (`Assets/Story/Scripts/`)
- **`Game.Story.StorySteps`** (`StorySteps.cs`): hikâyenin tam sırası, 32 adım (I: 0-14, II: 15-27, III: 28-30 Otağ → Meydan → Kâbus: Baba, Final: 31 `FinalOffice_Scene`; yürüyüşler ve
  Mabeyn geçişleri ayrı adım). `Count`, `Title(i)`, `Chapter(i)`, `SceneName(i)`, `CurrentIndex`, `StepStarted`, `Launch(i)` /
  `TryLaunch(i)`. `Launch` zincirin bıraktığı mod anahtarlarını (`story_chain`, `prince_room_mode`, `divan_mode`,
  `knucklebones_mode`, `mabeyn_*`, HaremWalk rotası) aynen kurar, eskileri siler (`ch3_war_*` Meydan dışında silinir) ve sahneyi
  açar; sahne Build Settings'te yoksa sonraki var olan adıma atlar. Adım takibi: `MiniGameSession.EnterMiniGame` anında sahne adı +
  bekleyen anahtarlar adımla eşleştirilir (sıradaki eşleşen tercih edilir), sahne yüklenince `StepStarted`. Hub sahnelerinde -1.
- **`Game.Story.PresentationMode`** (`PresentationMode.cs`): `Enabled` yalnızca oturumluk (kaydedilmez; oyun her açılışta kapalı
  başlar, eski `presentation_mode` PlayerPrefs anahtarı açılışta silinir). Açmak: **F8** ya da ana menüdeki buton. Açıkken sol üst
  köşede kutusuz küçük `dd:ss` sayacı (her sahnede 0'dan), Tab / View → sonraki adım. Sahnelerin Tab → `ReturnToHub` çağrıları da
  sunum modunda sonraki adıma yönlenir (hikâye sahnelerinde; hub'a dönülmez). Son adımda (Final) Tab hiçbir şey yapmaz.
- **Toplam süre sayacı (2026-12-05):** sunum modunda sol üstteki sahne sayacının sağında yeşil ikinci sayaç; mod açılınca 0'dan başlar, sahne geçişlerinde sıfırlanmaz, yalnızca hikâye sahnelerinde ilerler (`PresentationMode.TotalElapsed`).
- **Sunum modunda geçiş sahneleri yok (2026-12-05):** Mabeyn avlusu, Harem yürüyüşleri ve Ch2 bahçe geçişi (`ch2_pass`) oynanmaz.
  `StorySteps.IsTransition(i)` bu adımları işaretler (1, 3, 6, 8, 9, 11, 12, 17, 21, 23, 24; listede kalırlar, kayıt numaraları
  değişmedi); `TryLaunch` sunum modunda onları atlayıp sıradaki gerçek adımı açar (gerçek adımın `Set`'i atlanan geçişin
  bırakacağı anahtarları zaten içerir). Zincirin kendi ilerleyişi için kontrol merkezi: `PresentationMode.SkipTransitions` →
  `MabeynRoute.Go` doğrudan `EnterNext` (fallback yok sayılır), `HaremWalkRoute.Go` / `EnterMabeyn` "sahne yok" yolundan doğrudan
  hedefe, `EnterTrainingThroughGarden` bahçeyi atlayıp `story_chain`="ch2" yazar ve Okçuluk'u açar. Zincirli geçişler (Harem →
  Mabeyn → Divan, Divan → Mabeyn → Harem → Oda) tek atlamada gerçek hedefe iner. Hiçbir sahne dosyası değişmedi (Elif'inkiler dahil).
- **İstisna — Ch2 sabahı (adım 16, `ToTraining`) geçiş sayılmaz:** sunum modunda kısaltılmış oynanır (`HaremWalkManager`,
  `_presWhisper`): oyuncu kol A'da üvey kardeşlerin hemen kuzeyinde başlar (kapı, görev satırı, hedef işareti, kapı istemi yok),
  fısıltı ve arkadan "Abin seni öldürecek, biliyor musun?" normal akışıyla → söz bitince ~2.6 sn → kısa kararma → doğrudan Okçuluk
  (`story_chain`="ch2"). Şadırvandaki öz kardeş ve bahçe atlanır. Tab: Oda (sabah) → bu sahne → Okçuluk.
- **Saklambaçta geri sayım yok (2026-12-05, `HideAndSeekManager`):** sunum modunda tur başındaki 10'dan geri sayım ve "Geliyorum!"
  gösterilmez (kararma → 0.3 sn → kardeş saklanır → arama başlar; kilit/akış aynı). Sağ üstteki "Süre m:ss" sayacı da gizli; süre
  sınırı görünmeden işler (dolarsa kardeş yine çıkar). Kurallar ve görev satırında "10'a kadar say" yazmaz. Kapalıyken değişiklik yok.
- Sunum sırası: Ahır → Tambur → Saklambaç → Adaçayı → Aşık Kemiği → Divan (`divan_mode`=ch1) → Oda → Kâbus 1 → Oda sabah
  (`ch2_morning`) → fısıltı → Okçuluk (`story_chain`=ch2) → Kılıç → Av → Divan (Ch2) → Oda gece (`ch2_night`) → Kâbus 2 → Oda
  şafak (`ch2_dawn`) → Otağ → Meydan → Kâbus: Baba → Final.
- **Core'a küçük ek (Elif'in bilgisine):** `MiniGameSession.MiniGameEntering` olayı (yalnızca bildirim) ve
  `MiniGameSession.ReturnToHubOverride` (atanmamışsa / false dönerse eski davranış). Sunum modu kapalıyken hiçbir şey değişmez.
- **Oyun sonu → ana menü (2026-12-05, `StoryEnding.cs`):** son adımın sahnesinde (`FinalOffice_Scene`) `ReturnToHub` çağrılınca
  (Eylül'ün sonuç ekranında tık / Enter ya da Tab) hub yerine ~1.1 sn siyaha kararma + ses kısma → `MainMenu_Scene`. Sunum modu
  açık/kapalı aynı (`PresentationMode.OnReturnToHub` önce `StoryEnding.TryReturnToMenu()`'yu sorar). Diğer sahnelerde Tab → hub
  aynen. Otomatik kayıt değişmez (Final adımı): "Devam Et" finali yeniden oynatır. FinalScenes'e dokunulmadı.

## Ana Menü ve Kayıt

- **Ana menü** (`Assets/MainMenu/`, namespace `Game.MainMenu`): `Scenes/MainMenu_Scene.unity` build'in açılış sahnesi (Build Settings
  index 0). Sahnede yalnızca kamera + `MainMenu` nesnesi (`MainMenuManager`) var; arayüz kodla kurulur (diğer sahnelerimdeki gibi elle
  yazılmış YAML + çalışma zamanı kurulum). Butonlar: **Devam Et** (otomatik kayıt yoksa gizli), **Yeni Oyun** (otomatik kayıt varsa
  onay; adım 0), **Kayıtlı Oyunlar** (otomatik + 3 elle kayıt: bölüm, adım, tarih; Yükle / Sil), **Sunum Modu: Açık/Kapalı**
  (`PresentationMode.Enabled`), **Çıkış**. Hub butonu yok. Başlık şimdilik yer tutucu: "Şehzade" (alt satır "istenmeyen bir miras";
  `MainMenuManager.gameTitle/gameSubtitle`). Klavye/fare ve oyun kolu (yön/sol çubuk, A onay, B/Esc geri).
- **Ana menü arka planı: Ahır + sevilebilen at ve tay** (2026-12-05; derleniyor, Unity'de açılıp bakılmadı):
  `MenuBarnBackdrop.cs` menü açılınca `Locations/Stable` mekânını yükler (yoksa `StableFallback`). Kamera koridorun
  içinden ön kapıya (avluya) bakar, fareyle hafifçe kayar. Altın saat ışığı (`StoryTimeOfDay.GoldenHour`), koridor
  fenerleri ve ahır ambiyansı var. Menü yazıları solda; arkalarında soldan sağa saydamlaşan koyu bir geçiş var. Sağda,
  koridorda keçe **Doru** (`At2`) ve tayı **Pamuk** (`Tay3`) durur (`MenuPetAnimal.cs`). Fare üstündeyken parlarlar,
  başlarını kaldırırlar ve adları görünür. Tıklayınca kalpler uçar ve şu tepkilerden biri gelir: zıplama (tay iki kez),
  dil çıkarıp sallama ("pırrr"), şahlanma (at), baş sallayıp kişneme. Coşkulu tay havada dönerek hoplar. Biri sevilince
  öbürü de tepki verir. Oyun kolunda X atı, Y tayı sever. Bölmelerdeki öbür atlar ve avludaki keçi/köpekler keçe dekor;
  can çekişen at menüde gizli. Kalp, dil ve sesler kodla üretilir (`MenuPetFx.cs`). Kamera ve hayvan yerleşimi
  `MenuBarnBackdrop`'un public alanlarında (`cameraAlong/Lateral/YawRight`, `horseAhead/Lateral`, `foalAhead/Lateral`).
  Arka plan kurulamazsa menü eski düz lacivert zemine ve ortalı düzene döner.
- **Kayıt** (`StorySave.cs`): her hikâye adımı başlayınca (`StorySteps.StepStarted`) otomatik kayıt yazılır. Dosyalar
  `Application.persistentDataPath/Saves/autosave.json`, `slot1..3.json` (JSON `version: 2`: `stepIndex`, `chapter`, `stepTitle`,
  `sceneName`, `savedAtTicks`, `choices: [{key, type, value}]`). **Seçimler kayıtta:** `StorySave.ChoiceKeys` listesindeki hikâye
  sonucu PlayerPrefs anahtarları (Ahır, Tambur, Saklambaç, Adaçayı, Divan, Oda, kâbuslar, Av, Otağ `ch3_war_*`, Meydan, Final)
  adım başında (StepStarted — sahnenin Awake'inden sonra, Start'ından önce) anlık alınır; elle kayıt aynı adımın bu adım-başı
  görüntüsünü yazar. Yükleme: önce seçimler geri yazılır (listede olup kayıtta olmayan silinir), sonra
  `StorySteps.TryLaunch(stepIndex)`. **Yeni Oyun** listedeki tüm anahtarları siler. Eski (v1) kayıtlar yüklenir, mevcut değerler
  korunur. Zincir mod anahtarları (story_chain, prince_room_mode, divan_mode, knucklebones_mode, mabeyn_*) ve ayarlar
  (presentation_mode) listede yok. **Yeni bir sahne kalıcı sonuç yazıyorsa `ChoiceKeys`'e eklenmeli.**
- **Sunum modunda kayıt yok:** `PresentationMode.Enabled` iken otomatik kayıt atlanır, `Write`/`Delete` hiçbir şey yapmaz;
  duraklatmada "Kaydet" pasif + "Sunum modunda kayıt yapılmaz" notu, Kayıtlı Oyunlar'da Sil pasif (Yükle çalışır). Kapanınca normal.
- **Duraklatma** (`PauseMenu.cs`): Esc → Devam / Kaydet (yuva 1-3, doluysa üzerine yazma onayı) / Ana Menü (onaylı). Tek küresel
  DontDestroyOnLoad nesnesi (`[RuntimeInitializeOnLoadMethod]`), sahnelere eklenmez; ana menüde açılmaz, "Nasıl oynanır" kartı
  açıkken açılmaz. Açıkken `Time.timeScale = 0`, ses durur, imleç serbest; kapanınca imleç Esc'den önceki haline döner.
  Bilinen sınır: oyunların kendi girdisi (E, tık) duraklatmada susturulmaz; isteyen oyun `Game.MainMenu.PauseMenu.IsPaused`'a bakabilir.
- **Core'a küçük ek (Elif'in bilgisine):** `MiniGameBuildSettingsSync` ana menü sahnesini varsa Build Settings'te hep 0. sıraya
  koyar; menüye "MiniGames > Ana Menü Sahnesini Aç (MainMenu)" eklendi.

## Diyaloğu sol tıkla geçme + kontrol kurtarma (2026-12-05)
- **`Game.Core.DialogueInput`** (`Assets/Core/Scripts/DialogueInput.cs`, yeni): `yield return DialogueInput.Wait(secs)` satır
  süresini bekler, sol tıkla erken biter; `TryConsumeAdvance()` kendi döngüler için (bir tık = bir satır). `Suppressed = true`
  sol tığın oyun girdisi olduğu fazlarda (sahne yüklenince false). Kart açıkken, duraklatmada, imleç serbestken UI üstüne tıkta
  geçmez. `IsLineActive`: satır ekranda mı. Uygulanan sahneler: Ahır, Tambur, Saklambaç, Adaçayı, Harem/Mabeyn yürüyüşleri,
  Aşık Kemiği, Divan (Ch1+Ch2), Oda (tüm modlar), Kâbus Ahır/Saray, Elif'in oyunlarının yalnızca hikâye yolları (Okçuluk tur
  sonu + yürüyüş, Kılıç tur sonu, Av sonu). Atışta / kılıç turunda / kovalamacada / aşık atışında / yaba elindeyken Suppressed.
- **Core'a küçük ek (Elif'in bilgisine) — `FirstPersonController`:** eski `SetInputLocked(bool)` aynen = SERT kilit (tık açmaz).
  Yeni `SetInputLocked(bool, bool softLock)`: YUMUŞAK kilit; ekranda satır yokken, Suppressed değilken, kart/duraklatma yokken
  sol tık kilidi açar + imleci kilitler (`ControlRecovered` olayı). Sert kilit üstüne yumuşak istenirse sert kalır. Yalnızca açılış
  kararması/yerleşme kilitleri yumuşak (Ahır, Adaçayı, Saklambaç, Harem, Mabeyn, Kâbus Ahır); sinematikler sert. `IsInputLocked`,
  `IsSoftLocked` eklendi. `MissionBriefing`: duraklatma açıkken H ile kart açılmaz (kapanınca oyunu menünün altında yürütüyordu).
- **Okçuluk yürüyüşü (hikâye):** doğma artık `MK_PlayerSpawn` işaretçisinden; örtüşüyorsa atış yerine doğru boş yer aranır.
  Yürüyüş çarpışması yalnızca Talimhane collider'larını sayar, ilk-örtüşme (mesafe 0) temasını engel saymaz; gövde bir
  collider'a gömülü takılırsa (0.8 sn ilerleyemezse) içinden çıkana dek çarpışma kapanır (uyarı log'u). Walker açıkça kilitsiz başlar.
- Not: Editörde Input System varsayılanı klavyeyi yalnızca Game view odaktayken iletir; "açılışta yürüyemiyorum, tıklayınca düzeliyor"
  durumlarının bir kısmı budur (Game view'a tık odaklar).
- **2026-12-05 — ara yazılar da sol tıkla geçer (her zaman, sunum modunda da):** yeni `Game.Story.TitleCardSkip`
  (`Assets/Story/Scripts/TitleCardSkip.cs`): kart başına `new TitleCardSkip()`; `Wait(s)` tıkla erken biter ve kartı "geçildi"
  sayar (tık tüketilir, sonraki satıra sızmaz), `Fade(s)` geçildiyse 0.15 sn döndürür, `Poll()` elle yapılan belirme döngüleri için.
  Uygulandı: Oda "Altı yıl sonra" / "Dört yıl sonra" (artık belirme + bekleme + sönme tek tıkla biter), Kâbus Saray kapanış yazısı,
  Aşık Kemiği ortadaki iç ses yazısı. Ayrıca serbest yazılar: Harem/Mabeyn ortam satırları, Meydan yer/vakit yazısı
  ("Sınır ırmağı — şafak", "Kuşluk vakti"), Otağ'da beklenmeyen satırlar (yan olaylar) + istihbarat notu sol tıkla kapanır.
  Başkalarının sahnelerindeki kartlar (Final "600 yıl sonra…", Yankesici "Bir süre sonra…") değiştirilmedi.

## Geri bildirim düzeltmeleri (2026-12-06, dal `feat/yalin-geri-bildirim-duzeltmeleri`)

- **Ortak (Core):** `Game.Core.ObjectiveMarker` (`Show/Follow/Hide/Urgency`), Adaçayı'ndaki altın işaretçinin ortak hâli;
  `Assets/Core/Resources/ObjectiveMarkerOverlay.shader` (ZTest Always) sayesinde duvar arkasında kaybolmaz, uzakta büyür.
  Hikâye sahnelerinin hepsi fiziksel hedefli görev adımlarında bunu kullanır (arama/bulmaca adımlarında gizli).
  `FirstPersonController.StoryJumpVelocity` (5.0, ~0.55 m): bütün hikâye sahnelerinde Space ile zıplama açık; çarpışma
  yoklamaları zemin hizasından atılır (zıplayarak alçak eşya/duvar aşılmaz). FPC'ye `IsGrounded`, `ResetVerticalVelocity()` eklendi.
- **Konuşma ağzı:** `FeltCharacterView.SetTalking(true)` olan keçe karakterin yüzünde ağız açılıp kapanır (karakter başına
  ölçülmüş ağız konumu, `GetMouthSpot`; Anne/Cariye'de Body'ye takılı; hayvanlarda yok). Yeni: `TalkFor(sn)`, `IsTalking`.
- **Pencereden atlama:** `Game.Locations.WindowVault` — HaremCorridor'un avluya bakan 6 parmaklıksız revak penceresi
  (Saklambaç ve Harem yürüyüşünde), Space ile her iki yönde. NightmareStable'da insan geçebilecek pencere yok (2 m yüksek,
  1x0.8 m, dikmeli) → orada etkisiz.
- **Sızıntılar:** Adaçayı kapısı (açıkken çıkılabiliyordu) kalıcı engel + oda sınırı; Şehzadenin Odası kapı boşluğu engeli;
  Mabeyn kapı arkası engelleri + avlu sınırı; bahçe (güney kemer) sınırı; Divan, Kâbus 3, Ahır ve Lala'nın odasında emniyet sınırları.
- **Kapı arkası:** `HaremWalkDoor` arkasındaki düz renkli yüzey yerine karanlığa sönen sıcak tonlu geçit dokusu; Mabeyn kapılarına koyu derinlik perdesi.
- **Sahneye özel:** Kâbus 1'de karabasan kirişteyken de yabayla dürtülüp kovulabilir. Kâbus 2'de takılma düzeltildi
  (çember kenarında bekleyince geri çekilir, uzak devriyeye geçer), yakalanınca kolaylaşma tümüyle kaldırıldı,
  ışık ~%60 arttı. Ch2 şafağında pencereden baba (kır at) ve ağabey (zırhlı, yağız at) + sancaktar ve askerler görünür.
  Otağda masa notları tepe/çadır/ev altından açık yerlere taşındı, büyütüldü. Meydan'da uzaktan izleme ~100-175 sn → ~33-45 sn.
  Final "— SON —" altına kapanış cümlesi eklendi (Eylül'ün `FinalOfficeHud.cs`'inde tek ekleme, kullanıcı isteği).
- Unity'de oynanıp test edilmedi; `dotnet build` 0 hata.
