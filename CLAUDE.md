# Proje Mimarisi ve Takım Çalışma Kuralları (CLAUDE.md)

Bu dosya, repoyu `git pull` eden tüm takım arkadaşlarının (**Elif, Yağmur, Yalın, Eylül**) ve kullandıkları AI/Claude asistanlarının proje mimarisini, teknik kuralları ve **Git çakışmasını (merge conflict) önleme** düzenini tek bakışta görmesi için hazırlanmıştır.

---

## 1. Teknik Ortam ve Zorunlu Kurallar

- **Motor:** Unity `6000.6.12f1` (Unity 6) + **URP** (`Universal Render Pipeline`)
- **C# Sürümü:** `9.0` (C# 10+ file-scoped namespace `namespace X;` **kullanma**, klasik blok `namespace X { ... }` kullan).
- **Input Sistemi:** **Sadece New Input System (`activeInputHandler: 1`)** aktiftir.
  - `UnityEngine.Input.GetKey / GetMouseButton` **ASLA kullanma** (runtime hatası verir).
  - `UnityEngine.InputSystem` (`Keyboard.current`, `Mouse.current`) ve UI için `InputSystemUIInputModule` kullan.
- **Kamera Perspektifi:** Oyun genelinde **her zaman First-Person View (Birinci Şahıs)** kullanılacaktır.
  - Ortak FPS yürüyüş/bakış kontrolcüsü: `Assets/Core/Scripts/FirstPersonController.cs` (`Game.Core.FirstPersonController`).
- **Materyaller:** URP uyumlu (`Universal Render Pipeline/Lit`) olmalı. Prosedürel materyaller için `Game.Core.TrainingVisualUtils.CreateMaterial(...)` kullanılabilir.
- **Türkçe Karakterler:** TextMeshPro'da `ş, ğ, ü, ö, ç, ı, İ` sorunsuz görünsün diye `TrainingVisualUtils.EnsureTurkishFontSupport(tmp)` çağrılmalıdır.

---

## 2. Klasör Yapısı (Çakışma Önleme Mimarisi)

```text
Assets/
├── Core/                     # Ortak çekirdek sistemler (koordinasyonsuz değiştirme!)
│   ├── Scripts/
│   │   ├── FirstPersonController.cs   # Ortak FPS kontrolcüsü
│   │   ├── MiniGameDefinition.cs      # Mini-game kayıt ScriptableObject'i
│   │   ├── MiniGameSession.cs         # Mini-game giriş & ana dünyaya dönüş oturumu
│   │   ├── WorldLocationPortal.cs     # 3D lokasyon portalı & otomatik keşif (MiniGameRegistry)
│   │   ├── DeliberateMissSystem.cs    # Kasıtlı ıskalama mekaniği (isteğe bağlı)
│   │   ├── TrainingHUDBuilder.cs      # Ortak HUD oluşturucu
│   │   └── TrainingVisualUtils.cs     # URP materyal, TMP Türkçe font, prosedürel SFX
│   └── Editor/
│       └── MiniGameBuildSettingsSync.cs # Sahneleri Build Settings'e otomatik ekler
├── MainGame/                 # Ana Oyun (şimdilik boş arazi — FPS)
│   ├── Scenes/MainWorld_Scene.unity
│   └── Scripts/MainWorldManager.cs
├── DreamWorld/               # Rüya Alemi (rüya mini-game'leri için hub sahnesi — FPS)
│   ├── Scenes/DreamWorld_Scene.unity
│   └── Scripts/DreamWorldManager.cs
└── MiniGames/                # HER MİNİ-GAME KENDİ İZOLE KLASÖRÜNDE!
    ├── Archery/              # Elif — Okçuluk İdmanı
    ├── SwordTraining/        # Elif — Kılıç İdmanı
    ├── BoarChase/            # Elif — Ormanda Yaban Domuzu Kovalamacası
    └── <YeniMiniGameAdi>/    # Takım arkadaşlarının yeni mini-game'leri
        ├── Scenes/
        │   └── <YeniMiniGameAdi>_Scene.unity
        ├── Scripts/
        ├── Resources/
        │   └── MiniGames/
        │       └── <YeniMiniGameAdi>_Def.asset  # MiniGameDefinition
        ├── Prefabs/          # (isteğe bağlı)
        ├── Materials/        # (isteğe bağlı)
        └── Audio/            # (isteğe bağlı)

docs/
└── team/                     # 4 KİŞİYE AYRILMIŞ TAKIM NOTLARI (Conflict olmaz!)
    ├── elif.md
    ├── yagmur.md
    ├── yalin.md
    └── eylul.md
```

---

## 3. Çakışmasız Yeni Mini-Game (veya Rüya Sahnesi) Ekleme Rehberi

Bir takım arkadaşı yeni bir mini-game veya rüya mini-game'i eklerken **`MainWorld_Scene.unity` veya `DreamWorld_Scene.unity` sahnelerine DOKUNMAMALIDIR.**

1. `Assets/MiniGames/<MiniGameAdi>/` altında kendi klasörünü oluştur (`Scenes/`, `Scripts/`, `Resources/MiniGames/`).
2. Namespace olarak `MiniGames.<MiniGameAdi>` kullan.
3. Sahneni `Assets/MiniGames/<MiniGameAdi>/Scenes/<MiniGameAdi>_Scene.unity` olarak kaydet.
   - `MiniGameBuildSettingsSync` Unity'de bu sahneyi otomatik algılayıp `EditorBuildSettings`'e ekler (`MiniGames > Build Settings'i Otomatik Senkronize Et` menüsünden de tetiklenebilir).
4. `Assets/MiniGames/<MiniGameAdi>/Resources/MiniGames/` içine bir **`MiniGameDefinition`** asset'i oluştur (`Sağ Tık > Create > MiniGames > MiniGame Definition`):
   - `miniGameId`: benzersiz kısa kimlik (ör. `dream_labyrinth`)
   - `displayName`: ekranda görünecek isim
   - `ownerName`: kendi adın (`Elif`, `Yağmur`, `Yalın`, `Eylül`)
   - `sceneName`: `.unity` uzantısız sahne adı
   - `realm`:
     - Ana dünyada (boş arazide) çıksın istiyorsan → **`MainWorld`**
     - Rüya Aleminde çıksın istiyorsan → **`DreamWorld`**
   - `worldPosition`: Diğer mini-game'lerle çakışmayan bir koordinat seç (aşağıdaki lokasyon tablosuna bak ve kendi `docs/team/<isim>.md` dosyana yaz).
5. Mini-game bitince veya oyuncu çıkmak istediğinde (`Tab` / buton) **`Game.Core.MiniGameSession.ReturnToHub();`** çağır — oyuncu geldiği aleme (`MainWorld` veya `DreamWorld`) tam bıraktığı konuma geri döner!

---

## 4. Mevcut Lokasyon Haritası (Koordinat Çakışmasını Önle)

### Ana Dünya (`MainWorld_Scene` — Boş Arazi)
| Lokasyon | Koordinat `(x, y, z)` | Sahne | Sorumlu |
|---|---|---|---|
| Oyuncu Başlangıç | `(0, 0, 0)` | `MainWorld_Scene` | Ortak |
| Okçuluk İdmanı | `(-22, 0, 26)` | `ArcheryTraining_Scene` | Elif |
| Kılıç İdmanı | `(22, 0, 26)` | `SwordTraining_Scene` | Elif |
| Ormanda Yaban Domuzu Kovalamacası | `(0, 0, 42)` | `BoarChase_Scene` | Elif |
| Rüya Alemi Geçidi | `(26, 0, -16)` | `DreamWorld_Scene` | Ortak |

### Rüya Alemi (`DreamWorld_Scene`)
| Lokasyon | Koordinat `(x, y, z)` | Sahne | Sorumlu |
|---|---|---|---|
| Oyuncu Başlangıç | `(0, 0, 0)` | `DreamWorld_Scene` | Ortak |
| Uyan — Ana Dünyaya Dön | `(0, 0, -14)` | `MainWorld_Scene` | Ortak |
| *(Rüya mini-game'leri eklendikçe herkes kendi `.md` dosyasına koordinatını yazar)* | — | — | — |

---

## 5. Takım MD Dosyaları Kuralı (AI / Claude İçin)

Git çakışmasını önlemek için takım günlüğü **4 ayrı dosyaya** bölünmüştür:
- **Elif:** `docs/team/elif.md`
- **Yağmur:** `docs/team/yagmur.md`
- **Yalın:** `docs/team/yalin.md`
- **Eylül:** `docs/team/eylul.md`

**Kural:**
- Tüm AI/Claude asistanları bağlam almak için `CLAUDE.md` ve `docs/team/*.md` dosyalarının tamamını **okuyabilir**.
- Ancak **SADECE çalıştığı kişinin kendi `docs/team/<isim>.md` dosyasını düzenleyebilir.** Başkasının `.md` dosyasına veya `Assets/MiniGames/<BaskasininOyunu>/` klasörüne dokunma!
- `ProjectSettings/EditorBuildSettings.asset` üzerinde conflict çıkarsa `MiniGames > Build Settings'i Otomatik Senkronize Et` komutuyla tek tıkla yeniden üretilebilir.

---

## 6. Git Branch & Push Akışı

- Her takım arkadaşı yeni bir mini-game veya özellik geliştirirken `main` üzerinden kendi branch'ini açmalıdır:
  - Örnek: `feat/yagmur-ruya-labirenti`, `feat/yalin-balik-tutma`, `feat/eylul-kapi-bulmaca`, `feat/elif-yeni-oyun`
- İşe başlamadan önce `git checkout main && git pull` yapın.
- Kendi `Assets/MiniGames/<MiniGameAdi>/` klasörünüz ve kendi `docs/team/<isim>.md` dosyanız dışında ortak dosyalara dokunmadığınız sürece `main` ile merge ederken conflict oluşmaz.

---

## 7. `.meta` Dosyaları (Zorunlu — GUID Conflict'ini Önler)

Unity `Assets/` altındaki her dosya ve klasör için bir `.meta` dosyası tutar; içindeki **GUID** o dosyanın kimliğidir (sahneler ve prefab'lar script'lere bu GUID ile bağlanır). Bir dosya `.meta`'sı olmadan push'lanırsa, pull eden **herkesin Unity'si farklı, rastgele bir GUID üretir** → `.meta` conflict'leri ve "Missing Script" hataları.

- **Yeni bir dosya / klasör eklerken (`.cs`, `.unity`, `.asset`, `.fbx`, `.mat`, klasör…) `.meta` dosyasını AYNI commit'e koy.** Kod Unity dışında yazıldıysa (ör. Claude), commit'ten önce Unity'yi açıp `.meta`'ların üretilmesini bekle ya da `.meta`'yı sabit, benzersiz bir GUID ile dosyayla birlikte oluştur.
- `.meta` dosyalarını **asla silip yeniden üretme**; GUID değişir, bağlantılar kopar. Dosyayı taşırken / yeniden adlandırırken `.meta`'sını da birlikte taşı (Unity içinden yapmak en güvenlisi).
- `.meta` conflict'i çıkarsa: **`main`'de zaten olan `.meta`'yı tut**, yerelde üretileni at (`git checkout --theirs <dosya>.meta` — rebase sırasında `--ours`).
- Kontrol: GitHub Action (`.github/workflows/check-unity-meta.yml`) her push ve PR'da eksik `.meta` arar; eksik varsa iş kırmızı olur. Push'tan önce yerelde: `python .github/scripts/check_unity_meta.py`.
- Unity'nin yok saydığı `~` ile biten klasörler (ör. `Kaynak~/`) ve `.` ile başlayanlar kontrol dışıdır; kaynak dosyaları (`.blend`, script'ler) oraya koyabilirsiniz.

