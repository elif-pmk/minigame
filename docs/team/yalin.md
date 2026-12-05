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
| Otağ — Savaş Masası (Chapter III; harita masasında çıkarım; Alp Ağa, Turgut, Lala, keşif eri) | `Assets/MiniGames/WarCouncil/` | `WarCouncil_Scene` | `MainWorld` | `(-46, 0, 40)` | Derleniyor (0 hata); Unity'de açılıp oynanmadı. Mühürde `ch3_war_*` anahtarlarını yazar → Battlefield |
| Meydan — Karaca Bey'e Karşı (Chapter III; komuta + beyin kendi hücumu) | `Assets/MiniGames/Battlefield/` | `Battlefield_Scene` | `MainWorld` | `(46, 0, 46)` | Derleniyor (0 hata); Unity'de açılıp oynanmadı. `ch3_war_*` okur; sonda `ch3_battle_done`, `ch3_battle_outcome` (iyi/pahali/agir) yazar → şimdilik hub |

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
  "Uyku vakti — yatağına yat" (isteğe bağlı: tahta at, tahta kılıç, pencere) → [E] Yat → kandiller kısılır → doğrudan Kabus 1 (`NightmareStable`; sahne yoksa Rüya Alemi).
- Sonraki sahne Build Settings'te yoksa zincir hub'a döner (takılı kalınmaz).
- PlayerPrefs (Ahır): `stable_animals_loved` (sevilen/beslenen hayvan sayısı), `stable_comforted_dying_horse` (0/1) — finalde
  "hayvan sevgisi" bağı için.

## Hikâye Zinciri (Chapter II — 6 yıl sonra)

Kabus 1'in sonundan devam eder; yine çizgisel, ışınlanma en az (yalnızca uzak yerler arasında kısa kararma).

Sıra: **Kabus 1 → "Altı yıl sonra" → Şehzadenin Odası (sabah) → Harem yürüyüşü (sabah) → Saray bahçesinden geçiş → Okçuluk (Talimhane) → Kılıç → Domuz Kovalamacası (av) → (dönüş, kararma)
dış kapı → Mabeyn → Divan (İmparator sefere çağırır) → Mabeyn → harem ana kapısı → Harem yürüyüşü (akşam, kol A) → Şehzadenin Odası (gece) → Kabus 2: Kardeşleri Topla → Şafak (II. Bölüm Sonu)**.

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
  aynen) → sonuç paneline ağabeyin sözü ("Bir dahaki sefere yanında olmayabilirim.") ve atlı ulağın çağrısı → [E] saraya dön (kararma)
  → `DivanCall` (Def: `MiniGames/DivanCall_Def`, yoksa `DivanCall_Scene` / `divan_call`).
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
  [E] iç ses ("Gidiyorlar." … "Bu ev artık bana emanet. Ben istemedim ki.") → "II. Bölüm Sonu" → hub (Chapter III / yetişkinlik henüz yok).
- Mod anahtarı `prince_room_mode` PrinceRoom açılınca okunur ve silinir; yoksa Chapter I gecesi değişmeden oynanır.
- **Elif'in üç oyunu (Okçuluk, Kılıç, Domuz Kovalamacası) yalnızca hikâye modunda farklı davranır:** açılışta PlayerPrefs `story_chain`
  okunup silinir; "ch2" ise bitişte hub yerine zincirde sıradakine geçilir ve ağabey satırları çıkar. Hub portalından açılınca anahtar
  yoktur, oyunlar eskisi gibi `ReturnToHub` ile biter (görünüm/oynanış değişmedi). Elif'in bilgisine.

## Chapter III (taslak)

Hikâye: `docs/senaryo-yetiskinlik.md` §2 (2026-12-05'te yeniden yazıldı). Baba sağ ama yatalak (nüzul), beyliği sağlığında
devreder; Chapter II'deki ağabey veliahtlık ziyafetinde şerbetten **zehirlenir** (kahramanın kadehini almıştı); kahraman bey olur;
ilk sınavı sınır ırmağını geçen **Karaca Bey**: Otağ (`WarCouncil`) → Meydan (`Battlefield`), ikisi de yapılıyor.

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
