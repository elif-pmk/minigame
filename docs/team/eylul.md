 # Eylül — Çalışma Notları ve Sahiplenilen Modüller

> Bu dosya sadece **Eylül** (ve Eylül'ün Claude asistanı) tarafından güncellenir.
> Yeni bir mini-game veya rüya sahnesi eklemeden önce kök dizindeki `CLAUDE.md` dosyasını oku.

## Sorumlu Olduğu Mini-Game'ler / Rüya Sahneleri
| Mini-Game | Klasör | Sahne | Alem (`MainWorld` / `DreamWorld`) | Koordinat `(x, y, z)` | Durum |
|---|---|---|---|---|---|
| Final — 600 Yıl Sonra (Ofis) | `Assets/MiniGames/FinalScenes/` | `FinalOffice_Scene` | `MainWorld` | `(0, 0, -48)` | Derleniyor (0 hata, 0 uyarı); ses klipleri sonradan eklenecek |

## Kısa Hatırlatma (Conflict Önleme)
- Kendi mini-game'lerini mutlaka `Assets/MiniGames/<MiniGameAdi>/` klasörü altında geliştir.
- `MainWorld_Scene.unity`, `DreamWorld_Scene.unity` veya diğer arkadaşların klasörlerine/md dosyalarına dokunma.
- `Assets/MiniGames/<MiniGameAdi>/Resources/MiniGames/<MiniGameAdi>_Def.asset` oluşturduğunda portalın ilgili alemde otomatik belirir.
- Koordinat seçerken `CLAUDE.md` ve diğer `docs/team/*.md` dosyalarındaki mevcut koordinatlarla çakışmamasına dikkat et.

## Çalışma Günlüğü / Notlar
- **Final — 600 Yıl Sonra (Ofis)** (`Assets/MiniGames/FinalScenes/`, namespace `MiniGames.FinalScenes`) tamamlandı:
  - **Akış:** `"600 yıl sonra…"` geçiş kartı → modern plaza ofisinde kısa keşif & `[E]` ile masaya oturma → **Müdür** (`OfficeManagerFigure`) gelip plaza jargonuyla angarya işi kitler ve gider → monitörde tırmanan 5 kurumsal/angarya sorusu + etrafa yığılan spam bildirim yağmuru → ani karanlık kesilme → gayipten gelen `"Şu an ne yapıyorsun?"` sorusu ve 4 şık (`Oyun oynuyorum`, `Emin değilim`, `Çalışıyorum`, `Çalışmaya çalışıyorum`) → hangi şık seçilirse seçilsin `"Peki bunu neden yapıyorsun?"` cümlesiyle sakin kapanış (`— SON —`).
  - **Fok Biblosu (Artı Puan):** Çalışma masasında monitörün sol önünde, sıcak masa lambasının altında duran sevimli beyaz fok biblosu (`OfficeSealFigurine`, ceviz kaide + minyatür toprak/çimen taban). `[E]` ile etkileşime girildiğinde zıplar ve `Stable` sahnesindeki hayvan sevgisi kayıtlarına (`stable_animals_loved`, `stable_comforted_dying_horse`) gönderme yapar. Soğumuş karton kahve ise `SageTea` (`sage_tea_done`) sahnesine gönderme yapar.
  - **Ses Kancaları:** `FinalOfficeAudio` bileşeni `FinalOffice_Scene` içindeki `FinalOfficeManager` objesine bağlıdır; şimdilik sessiz çalışır, sonradan Inspector üzerinden `AudioClip` atandığında otomatik devreye girer.
  - **PlayerPrefs Kayıtları:** `final_office_completed` (1) ve `final_office_answer` (seçilen şık).
  - **Build & Doğrulama:** `FinalOffice_Def.asset` (`MainWorld`, `(0, 0, -48)`) eklendi, `EditorBuildSettings.asset` güncellendi, C# 9.0 / Unity `6000.6.12f1` referanslarıyla derleme kontrolü yapıldı (0 hata, 0 uyarı).

## Takım İş Dağılımı Özeti (Kimin Ne Yaptığı)
- **Elif (`docs/team/elif.md`):**
  - Çekirdek altyapı (`Assets/Core/`): `FirstPersonController`, çakışmasız mini-game kayıt/keşif sistemi (`MiniGameDefinition`, `MiniGameRegistry`, `WorldLocationPortal`, `MiniGameSession`), `MiniGameBuildSettingsSync`, `DeliberateMissSystem`, `TrainingVisualUtils`, `TrainingHUDBuilder`.
  - Ana Dünya (`MainWorld_Scene`) ve Rüya Alemi (`DreamWorld_Scene`) hub sahneleri.
  - Mini-game'ler: **Okçuluk İdmanı** (`ArcheryTraining_Scene`), **Kılıç İdmanı** (`SwordTraining_Scene`), **Ormanda Yaban Domuzu Kovalamacası** (`BoarChase_Scene`).
- **Yalın (`docs/team/yalin.md`):**
  - Senaryo metni (`docs/senaryo.md`) ve Chapter I hikâye zinciri.
  - 10 adet Blender 3D mekân (`Assets/Locations/` + `tools/locations/`), prosedürel dokular ve atmosfer/post-process (`LocationAtmosphere`).
  - Ortak girdi (`GameInput`), görev paneli (`ObjectiveHUD`), nasıl oynanır kartı (`MissionBriefing`) ve kafa sallanması efekti.
  - Mini-game'ler: **Ahır — Hayvanları Sev** (`Stable_Scene`), **Annenin Odası — Adaçayı** (`SageTea_Scene`), **Şehzadenin Odası — Uyku Vakti** (`PrinceRoom_Scene`), **Harem Koridoru — Yürüyüş** (`HaremWalk_Scene`), **Aşık Kemiği** (`Knucklebones_Scene`), **Saklambaç** (`HideAndSeek_Scene`), **Tambur ve Gazel** (`TamburGazel_Scene`), **Kabus — Ahırdaki Karabasan** (`NightmareStable_Scene`), **Kabus — Kardeşleri Topla** (`NightmarePalace_Scene`).
- **Eylül (`docs/team/eylul.md`):**
  - Final sahnesi: **Final — 600 Yıl Sonra (Ofis)** (`Assets/MiniGames/FinalScenes/`, `FinalOffice_Scene`), masa üstü beyaz fok biblosu (`OfficeSealFigurine`), plaza müdürü (`OfficeManagerFigure`), kurumsal angarya soruları & gayipten gelen final sekansı.
- **Yağmur (`docs/team/yagmur.md`):**
  - Henüz repo'ya eklenmiş bir mini-game/sahne yok (planlama aşamasında).
