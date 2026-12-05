# Elif — Çalışma Notları ve Sahiplenilen Modüller

> Bu dosya sadece **Elif** tarafından güncellenir. Diğer takım arkadaşları burayı okuyarak Elif'in eklediği sahneleri, koordinatları ve güncel durumu takip edebilir.

## Sorumlu Olduğu Alanlar
- Proje çekirdek altyapısı (`Assets/Core/`):
  - Ortak FPS kontrolcüsü (`FirstPersonController`)
  - Çakışmasız mini-game kayıt/keşif sistemi (`MiniGameDefinition`, `MiniGameRegistry`, `WorldLocationPortal`, `MiniGameSession`)
  - Otomatik Build Settings senkronizasyonu (`MiniGameBuildSettingsSync`)
  - Kasıtlı ıskalama çekirdeği (`DeliberateMissSystem`), URP görsel/ses yardımcıları (`TrainingVisualUtils`), ortak HUD (`TrainingHUDBuilder`)
- Ana Dünya boş arazi hub sahnesi (`Assets/MainGame/Scenes/MainWorld_Scene.unity`)
- Rüya Alemi hub sahnesi (`Assets/DreamWorld/Scenes/DreamWorld_Scene.unity`)

## Tamamlanan Mini-Game'ler
| Mini-Game | Klasör | Sahne | Alem | Koordinat | Durum |
|---|---|---|---|---|---|
| Okçuluk İdmanı (Kasıtlı ıskalama — max puan alınamaz) | `Assets/MiniGames/Archery/` | `ArcheryTraining_Scene` | `MainWorld` | `(-22, 0, 26)` | Hazır |
| Kılıç İdmanı (Kasıtlı ıskalama — max puan alınamaz) | `Assets/MiniGames/SwordTraining/` | `SwordTraining_Scene` | `MainWorld` | `(22, 0, 26)` | Hazır |
| Ormanda Yaban Domuzu Kovalamacası (FPS, yolsuz sisli sabah ormanı, yakalayamaz) | `Assets/MiniGames/BoarChase/` | `BoarChase_Scene` | `MainWorld` | `(0, 0, 42)` | Hazır |
| Divan Kararları & Tebdil-i Kıyafet Çarşı (5 belge kararı, çarşıda esnaf dinleme, yankesici müdahalesi) | `Assets/MiniGames/DivanCouncil/` | `DivanCouncil_Scene` | `MainWorld` | `(42, 0, 30)` | Hazır |
| Yankesici Takibi & Veba Salgını (Kalabalıkta takip, kimlik açıklama, halk önünde hüküm, hekim istişaresi ve erzak/ilaç dağıtımı) | `Assets/MiniGames/PickpocketAndPlague/` | `PickpocketPlague_Scene` | `MainWorld` | `(42, 0, -4)` | Hazır |
| Kabustan Kaçış (Canavar Sultan takibi, 3 kanatlı 90° koridor, engeller/kapılar, taht salonunda ilk abinin kılıcıyla yüzleşme, sabah uyanışı) | `Assets/MiniGames/NightmareEscape/` | `NightmareEscape_Scene` | `DreamWorld` | `(0, 0, 22)` | Hazır |
| Babanın İzinde — Parkur (Çocukluk ahırı, talimhane ve taht geçidi parkuru; çöken zeminler, tırmanma duvarları, dar geçitler, düşen engeller, kaybolan taht salonu duvarları ve ağır sabah uyanışı) | `Assets/MiniGames/FatherShadowParkour/` | `FatherShadowParkour_Scene` | `DreamWorld` | `(-16, 0, 26)` | Hazır |

## Notlar & Sonraki Adımlar
- Ana oyun şimdilik boş arazi (`MainWorld_Scene`) olarak kuruldu; ileride çevre ve hikâye öğeleriyle birleştirilecek.
- Rüya Alemi (`DreamWorld_Scene`) eklendi; rüya sahneleri de `MiniGameRealm.DreamWorld` seçilerek mini-game formatında eklenebilir.
- Tüm mevcut mini-game'lerden `Tab` veya üst butonla doğrudan `MainWorld_Scene`'e dönülebilir.
