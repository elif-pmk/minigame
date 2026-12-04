# Yalın — Çalışma Notları ve Sahiplenilen Modüller

> Bu dosya sadece **Yalın** (ve Yalın'ın Claude asistanı) tarafından güncellenir.
> Yeni bir mini-game veya rüya sahnesi eklemeden önce kök dizindeki `CLAUDE.md` dosyasını oku.

## Sorumlu Olduğu Mini-Game'ler / Rüya Sahneleri
| Mini-Game | Klasör | Sahne | Alem (`MainWorld` / `DreamWorld`) | Koordinat `(x, y, z)` | Durum |
|---|---|---|---|---|---|
| Aşık Kemiği | `Assets/MiniGames/Knucklebones/` | `Knucklebones_Scene` | `MainWorld` | `(-26, 0, -16)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Saklambaç | `Assets/MiniGames/HideAndSeek/` | `HideAndSeek_Scene` | `MainWorld` | `(-36, 0, 10)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Tambur ve Gazel | `Assets/MiniGames/TamburGazel/` | `TamburGazel_Scene` | `MainWorld` | `(36, 0, 10)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Kabus — Ahırdaki Karabasan | `Assets/MiniGames/NightmareStable/` | `NightmareStable_Scene` | `DreamWorld` | `(-14, 0, 14)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |
| Kabus — Kardeşleri Topla | `Assets/MiniGames/NightmarePalace/` | `NightmarePalace_Scene` | `DreamWorld` | `(14, 0, 14)` | Derleniyor, sahne hatasız açılıyor; oynanış elle test edilmedi |

## Kısa Hatırlatma (Conflict Önleme)
- Kendi mini-game'lerini mutlaka `Assets/MiniGames/<MiniGameAdi>/` klasörü altında geliştir.
- `MainWorld_Scene.unity`, `DreamWorld_Scene.unity` veya diğer arkadaşların klasörlerine/md dosyalarına dokunma.
- `Assets/MiniGames/<MiniGameAdi>/Resources/MiniGames/<MiniGameAdi>_Def.asset` oluşturduğunda portalın ilgili alemde otomatik belirir.
- Koordinat seçerken `CLAUDE.md` ve diğer `docs/team/*.md` dosyalarındaki mevcut koordinatlarla çakışmamasına dikkat et.

## Mekân Modelleri (`Assets/Locations/`)
Senaryodaki mekânlar Blender (`bpy`) scriptleriyle üretilir; kurallar ve çalıştırma: `tools/locations/README.md`.
Her mekân `Assets/Locations/<Mekan>/Resources/Locations/<Mekan>.fbx` olarak durur ve
`Game.Locations.LocationLoader.Load("<Mekan>")` ile herhangi bir sahneden yüklenebilir (içindeki `MK_` işaretçileriyle).

| Mekân | Senaryodaki yeri | Kullanan mini oyun |
|---|---|---|
| `Stable` | Ahır + çiftlik avlusu (Chapter I açılış) | — |
| `HaremCorridor` | Harem koridoru + odalar | Saklambaç |
| `MotherRoom` | Annenin odası (adaçayı) | — |
| `PalaceGarden` | Saray bahçesi | Aşık Kemiği |
| `Talimhane` | Talim avlusu (Chapter I ve II) | — (Elif'in Okçuluk/Kılıç oyunları kullanabilir) |
| `DivanRoom` | Babanın divan odası (sefere çağrı) | — |
| `LalaStudy` | Lala'nın dershanesi | Tambur ve Gazel |
| `NightmareStable` | Kabus 1 (ahırın bozulmuş hali + örümcek) | Kabus — Ahırdaki Karabasan |
| `NightmarePalace` | Kabus 2 (haremin bozulmuş hali + örümcek) | Kabus — Kardeşleri Topla |

## Ortak Tuş Düzeni (klavye / oyun kolu)
Beş oyun da girdiyi `Game.Locations.GameInput` üzerinden okur; yürüyüşlü olanlar `Game.Locations.IndoorFirstPersonController` kullanır
(Core'daki `FirstPersonController`'ın kol destekli, Q/E dönüşsüz kopyası — Core'a dokunmamak için kendi klasörümde).

| Eylem | Klavye / Fare | Oyun kolu (Xbox adlarıyla) |
|---|---|---|
| Yürü / Bak | WASD / Fare | Sol çubuk / Sağ çubuk |
| Koş | Shift | L3 ya da B |
| Etkileşim | F | X |
| Saldır / Fırlat | Sol tık (Aşık'ta Space de) | RT ya da A |
| Ritim şeritleri | D F J K | LT LB RB RT |
| Kelime seçenekleri 1-4 | 1 2 3 4 / Fare | Yön tuşları: Yukarı, Sağ, Aşağı, Sol |
| Onayla / Yeniden | Enter / R | A / Y |
| Çıkış | Tab | View (Back) |

## Çalışma Günlüğü / Notlar
- Senaryo metni: `docs/senaryo.md` (yetişkinlik/lordluk kısmı henüz yazılmadı).
- Elif'e not (Core): `FirstPersonController` duvarlarla çarpışmıyor ve `Q`/`E` tuşlarını dönüş için kullanıyor; bu yüzden kendi oyunlarımda `IndoorFirstPersonController` + oyun içi çarpışma düzeltmesi kullanılıyor. İstersen kol desteği ve çarpışma Core'a taşınabilir.
- 
