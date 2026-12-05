using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı — YALNIZCA hikâye modunda (Chapter II, PlayerPrefs "story_chain" = "ch2"):
    /// "Bu sefer karşımızda korkuluk değil abimizin kendisi var." Elif'in küp arenası yerine Talimhane mekânı yüklenir,
    /// oyuncu kum halkasında (MK_DuelPlayer) başlar, kuklanın yerinde ağabey (<see cref="SwordBrotherOpponent"/>) durur.
    /// Elif'in zamanlama çubuğu / yön / puan / kasıtlı ıskalama akışı aynen çalışır; kuklaya giden çağrılar buraya
    /// yönlendirilir: istenen bölge ağabeyin açık bıraktığı yer olarak parlar, isabette ağabey sendeler, ıskada keser.
    /// Ek olarak her iki darbede bir ağabey telgraflı bir karşı hamle yapar: kılıcı hangi yana kalktıysa o yönün tuşuyla
    /// (A / W / D, Space / sol tık / A) karşılanır. Karşı hamleler puanı değiştirmez; tur sonu panelinde sayısı yazılır.
    /// Mekân yüklenemezse Elif'in arenası kurulur (kukla yine yok, ağabey onun yerinde).
    /// </summary>
    public class SwordTalimhaneStory : MonoBehaviour
    {
        public const string LocationName = "Talimhane";
        private const string Speaker = "<color=#F2CF7A><b>Ağabeyin:</b></color> ";
        private const float DuelDistance = 2.3f;

        public bool UsesLocation { get; private set; }

        private SwordMiniGameManager _manager;
        private Vector3 _origin;
        private Vector3 _right = Vector3.right;
        private Vector3 _fwd = Vector3.forward;
        private float _scale = 1f;

        private Vector3 _playerPos;
        private Vector3 _brotherPos;
        private SwordBrotherOpponent _brother;
        private Camera _cam;
        private SwordVisual _playerSword;

        // HUD
        private CanvasGroup _subGroup;
        private TextMeshProUGUI _subText;
        private float _subTimer;
        private readonly Queue<string> _subQueue = new Queue<string>();
        private TextMeshProUGUI _promptText;
        private Image _flash;
        private float _flashAlpha;

        // Düello durumu
        private int _roundsStarted;
        private int _anger;               // ıskalar + yenilen hamleler (tur boyunca)
        private int _countersThrown;
        private int _countersBlocked;
        private Coroutine _counterRoutine;
        private SwordStrikeDirection _lastCounterDir = SwordStrikeDirection.Overhead;
        private readonly Dictionary<string, int> _lineCursor = new Dictionary<string, int>();

        // kamera sarsıntısı
        private Vector3 _camBasePos;
        private float _shakeTimer;

        public static readonly string BriefingIntro =
            "Talimhanenin kum halkasındasın. Bu sefer karşında korkuluk yok, ağabeyin var.";

        public static string[] BriefingSteps(int strikes)
        {
            return new[]
            {
                "Ağabeyin bir yanını açık bırakır, açık yer parlar: SOL, ÜST ya da SAĞ (sol üstteki GÖREV panelinde de yazar).",
                "Alttaki çubukta beyaz imleç gidip gelir; yeşil ya da altın bölgedeyken o yöne vur.",
                "Ara sıra o saldırır: kılıcını hangi yana kaldırdıysa o yönün tuşuna bas (Space / sol tık / A da karşılar).",
                strikes + " darbeden sonra tur biter. Zorlanırsan her yeni denemede imleç yavaşlar, bölgeler genişler."
            };
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        public static SwordTalimhaneStory Create(SwordMiniGameManager manager)
        {
            SwordTalimhaneStory story = manager.gameObject.AddComponent<SwordTalimhaneStory>();
            story._manager = manager;
            story.UsesLocation = story.TryLoadLocation();
            story.SetupLighting();
            return story;
        }

        /// <summary>Blender koordinatını (x doğu, y kuzey, z yukarı; metre) Unity dünya konumuna çevirir.</summary>
        public Vector3 B(float x, float y, float z = 0f)
        {
            return _origin + _right * (x * _scale) + _fwd * (y * _scale) + Vector3.up * (z * _scale);
        }

        private bool TryLoadLocation()
        {
            LoadedLocation loc = LocationLoader.Load(LocationName);
            if (loc == null || loc.Root == null) return false;

            Transform a = loc.Marker("DuelPlayer");
            Transform b = loc.Marker("DuelOpponent");
            if (a == null || b == null)
            {
                Destroy(loc.Root);
                return false;
            }
            Vector3 axis = b.position - a.position;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.25f)
            {
                Destroy(loc.Root);
                return false;
            }
            _scale = axis.magnitude / 3.0f;                 // Blender: DuelPlayer x=-1.5, DuelOpponent x=+1.5
            _right = axis.normalized;
            _origin = (a.position + b.position) * 0.5f;
            _origin.y = a.position.y;
            _fwd = Vector3.Cross(_right, Vector3.up);
            Transform stand = loc.Marker("ArcheryStand");   // Blender y=-7 (güney)
            if (stand != null && Vector3.Dot(stand.position - _origin, _fwd) > 0f) _fwd = -_fwd;
            _fwd.Normalize();

            _playerPos = a.position;
            _playerPos.y = _origin.y;
            _brotherPos = _playerPos + _right * (DuelDistance * _scale);
            return true;
        }

        /// <summary>Yöneticinin BuildArenaHierarchyIfNeeded'ından (kukla yerine): ağabeyi halkaya koyar.</summary>
        public void BuildOpponent()
        {
            if (_brother != null) return;
            if (!UsesLocation)
            {
                // Elif'in arenası: kamera (0, 1.78, -2.05), kukla (0, 0, 0.55)
                _playerPos = new Vector3(0f, 0f, -2.05f);
                _brotherPos = new Vector3(0f, 0f, 0.3f);
            }
            _brother = SwordBrotherOpponent.Create(transform, _brotherPos, _playerPos);
        }

        /// <summary>Hikâye gün saati (Chapter II): Okçuluk kuşlukta, Kılıç öğleye doğru (StoryTimeOfDay).</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = StoryTimeOfDay.Stage.Midday;

        private void SetupLighting()
        {
            // öğleye doğru: güneş (pusula: Talimhane'de _fwd = Blender kuzey), serin gökyüzü dolgusu, hafif pus.
            StoryTimeOfDay.Preset tod = StoryTimeOfDay.Get(TimeOfDay);
            RenderSettings.reflectionIntensity = 0.55f;

            Light sun = null;
            Light[] all = FindObjectsByType<Light>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].type != LightType.Directional) continue;
                if (sun == null) sun = all[i];
                else all[i].enabled = false;
            }
            if (sun == null)
            {
                GameObject sunGo = new GameObject("Talimhane_Sun");
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            StoryTimeOfDay.Apply(sun, tod, StoryTimeOfDay.YawOf(_fwd));
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.4f;

            GameObject fillGo = new GameObject("Talimhane_Fill");
            fillGo.transform.SetParent(transform, false);
            Vector3 fillDir = -((_fwd * 0.6f + _right * 0.8f).normalized * 0.8f + Vector3.up * 0.6f);
            fillGo.transform.rotation = Quaternion.LookRotation(fillDir, Vector3.up);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            StoryTimeOfDay.ApplyFill(fill, tod);
            fill.shadows = LightShadows.None;
        }

        public void AfterCameraSetup(Camera cam)
        {
            _cam = cam;
            if (cam == null) return;
            cam.transform.position = _playerPos + Vector3.up * (1.72f * (UsesLocation ? _scale : 1f));
            if (_brother != null) cam.transform.LookAt(_brother.ChestWorld + Vector3.up * 0.08f);
            _camBasePos = cam.transform.position;
            if (RenderSettings.skybox == null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = StoryTimeOfDay.Get(TimeOfDay).SkyColor;
            }
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 220f;
            StoryTimeOfDay.ApplyPostFx(cam, StoryTimeOfDay.Get(TimeOfDay));
            if (_brother != null) _brother.SetLookTarget(cam.transform);
            _playerSword = cam.GetComponentInChildren<SwordVisual>();
        }

        public void AttachHud(RectTransform root)
        {
            if (root == null) return;

            // Altyazı: zamanlama çubuğunun üstünde
            RectTransform bar = TrainingHUDBuilder.CreatePanel("StorySubtitle", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(1180f, 56f), new Color(0.04f, 0.04f, 0.05f, 0.62f));
            bar.GetComponent<Image>().raycastTarget = false;
            _subGroup = bar.gameObject.AddComponent<CanvasGroup>();
            _subGroup.alpha = 0f;
            _subGroup.blocksRaycasts = false;
            _subText = TrainingHUDBuilder.CreateText("StorySubtitleText", bar, string.Empty, 25f, FontStyles.Normal,
                new Color(0.97f, 0.95f, 0.90f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30f, -8f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_subText);
            _subText.enableAutoSizing = true;
            _subText.fontSizeMin = 16f;
            _subText.fontSizeMax = 25f;

            // Karşı hamle istemi: ekran ortasının biraz altında
            _promptText = TrainingHUDBuilder.CreateText("CounterPrompt", root, string.Empty, 46f, FontStyles.Bold,
                new Color(1f, 0.42f, 0.32f, 1f), TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(900f, 70f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_promptText);
            _promptText.outlineWidth = 0.18f;
            _promptText.outlineColor = new Color32(0, 0, 0, 200);
            _promptText.gameObject.SetActive(false);

            // Darbe yiyince kırmızı parlama
            RectTransform flash = TrainingHUDBuilder.CreatePanel("HitFlash", root, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.65f, 0.05f, 0.03f, 0f));
            _flash = flash.GetComponent<Image>();
            _flash.raycastTarget = false;

            // Okçuluktan kararmayla gelindi: siyahtan aç
            RectTransform fade = TrainingHUDBuilder.CreatePanel("StoryFadeIn", root, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.black);
            Image fadeImg = fade.GetComponent<Image>();
            fadeImg.raycastTarget = false;
            StartCoroutine(FadeIn(fadeImg, 0.9f));
        }

        private IEnumerator FadeIn(Image img, float duration)
        {
            float t = 0f;
            while (t < duration && img != null)
            {
                t += Time.deltaTime;
                img.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(t / duration));
                yield return null;
            }
            if (img != null) Destroy(img.gameObject);
        }

        // ------------------------------------------------------------------
        // Kancalar (yöneticiden)
        // ------------------------------------------------------------------
        public void SayIntro()
        {
            Say("Bu sefer korkuluk yok. Karşında ben varım.");
            Say("Kaldır kılıcını. Cenk meydanında karşında ağabeyin olmayacak, düşman olacak!");
        }

        public void OnRoundStarted()
        {
            StopCounter();
            _roundsStarted++;
            _anger = 0;
            _countersThrown = 0;
            _countersBlocked = 0;
            if (_brother != null)
            {
                _brother.Guard();
                if (_cam != null) _brother.FacePoint(_cam.transform.position);
            }
            if (_roundsStarted <= 1) return;
            ClearSubtitles();
            Say(Pick("retry", "Kalk. Baştan.", "Bir daha. Bu sefer gözünü benden ayırma.", "Yine mi? Peki. Baştan."));
        }

        public void OnStrikeReady(SwordStrikeDirection dir)
        {
            if (_brother != null) _brother.OpenGuard(dir);
        }

        public void OnStrikeReleased()
        {
            if (_brother != null) _brother.HideOpening();
        }

        public void OnStrikeImpact(SwordStrikeDirection chosenDir, bool wrongDirection, int score, SabotageType sabotage)
        {
            if (_brother == null) return;
            string line;
            if (score > 0)
            {
                _brother.Stagger(chosenDir, Mathf.Lerp(0.6f, 1.15f, score / 10f));
                line = score >= 7
                    ? Pick("hit", "Hah! İşte böyle.", "Bir tane. Rastlantı mı, göreceğiz.", "İyi. Ama düşman o açığı ikinci kez vermez.")
                    : Pick("graze", "Sıyırdı sadece. Daha sert!", "Bununla tavuk bile kesilmez.");
            }
            else
            {
                _brother.Block(chosenDir);
                PlaySfx("sword_graze", 0.55f);
                _anger++;
                if (sabotage == SabotageType.ForcedDeliberateMiss)
                    line = Pick("forced", "Neden geri çektin? Bana mı acıyorsun?", "Son anda durdun. Düşman durmaz!");
                else if (wrongDirection)
                    line = Pick("wrong", "Açığı gösterdim, sen başka yere vurdun.", "Gözünle değil, kılıcınla bak!");
                else if (_anger >= 3)
                    line = Pick("angry", "Böyle mi savaşacaksın? Düşman güler sana!", "Sabrımı sınama.", "Babamın oğlu bu mu?");
                else
                    line = Pick("miss", "Geç kaldın. Ben buradayım!", "Kolunu değil, aklını kullan.");
            }
            ClearSubtitles();
            Say(line);
        }

        /// <summary>
        /// Darbe bitince yönetici sorar: karşı hamle sırası mı? true dönerse yönetici bekler, hamle bitince
        /// <paramref name="resume"/> (PrepareNextStrike) buradan çağrılır.
        /// </summary>
        public bool TryStartCounter(int strikeIndex, int strikesRemaining, Action resume)
        {
            if (_brother == null || resume == null || strikesRemaining <= 0) return false;
            if (strikeIndex <= 0 || strikeIndex % 2 != 0) return false;
            StopCounter();
            _counterRoutine = StartCoroutine(CounterRoutine(resume));
            return true;
        }

        public void OnRoundFinished()
        {
            StopCounter();
            ClearSubtitles();
            if (_brother != null) _brother.Rest();
        }

        /// <summary>Tur sonu paneline eklenecek satır (karşı hamle sayısı).</summary>
        public string SummaryLine()
        {
            if (_countersThrown <= 0) return string.Empty;
            return "\nAğabeyinin hamleleri: " + _countersBlocked + " / " + _countersThrown + " karşılandı.";
        }

        // ------------------------------------------------------------------
        // Karşı hamle
        // ------------------------------------------------------------------
        private void StopCounter()
        {
            if (_counterRoutine != null)
            {
                StopCoroutine(_counterRoutine);
                _counterRoutine = null;
            }
            if (_promptText != null) _promptText.gameObject.SetActive(false);
        }

        private IEnumerator CounterRoutine(Action resume)
        {
            yield return new WaitForSeconds(0.35f);

            SwordStrikeDirection dir = (SwordStrikeDirection)UnityEngine.Random.Range(0, 3);
            if (dir == _lastCounterDir) dir = (SwordStrikeDirection)(((int)dir + 1) % 3);
            _lastCounterDir = dir;
            _countersThrown++;

            _brother.WindUp(dir);
            string word = DirectionWord(dir);
            string key = DirectionKey(dir);
            if (_promptText != null)
            {
                _promptText.text = "SAVUN!  " + word + " " + key;
                _promptText.gameObject.SetActive(true);
            }
            ObjectiveHUD.Set("Ağabeyin saldırıyor: " + (dir == SwordStrikeDirection.Overhead ? "ÜSTTEN" : word + "DAN") + " karşıla",
                "Kılıcını kaldırdığı yönün tuşuna bas: " + key + GameInput.Hint("  (Space / sol tık da olur)", "  (A da olur)"));
            ClearSubtitles();
            Say(Pick("warn", "Kendini koru!", "Şimdi sıra bende!", "Karşıla bakalım!"));

            // Telgraf süresi: öfkelendikçe biraz kısalır ama hep okunabilir kalır.
            float windup = Mathf.Max(0.8f, 1.1f - 0.05f * _anger);
            float t = 0f;
            bool pressed = false;
            bool success = false;
            while (t < windup)
            {
                if (!MissionBriefing.BlocksInput)
                {
                    t += Time.deltaTime;
                    if (t > 0.12f && ReadDefense(dir, out bool correct))
                    {
                        pressed = true;
                        success = correct;
                        break;
                    }
                }
                yield return null;
            }

            if (_promptText != null) _promptText.gameObject.SetActive(false);
            _brother.Strike(dir);

            if (success)
            {
                if (_playerSword != null && !_playerSword.IsSwinging)
                {
                    _playerSword.PlaySwing(dir, SwordSwingOutcome.CleanHit, null, null);
                }
                yield return new WaitForSeconds(0.1f);
                PlaySfx("sword_hit", 0.9f);
                _brother.Parried();
                _countersBlocked++;
                Shake(0.12f);
                ClearSubtitles();
                Say(Pick("blocked", "İyi karşıladın.", "Hah, uyanıksın bari.", "Bileğin sağlam. Bunu unutma."));
            }
            else
            {
                yield return new WaitForSeconds(0.12f);
                PlaySfx("sword_hit", 0.7f);
                PlaySfx("sword_whiff", 0.5f);
                _flashAlpha = 0.55f;
                Shake(0.35f);
                _anger++;
                ClearSubtitles();
                string line;
                if (pressed && !success)
                    line = Pick("wrongblock", "Öbür yandan geliyordu! Bakmadan kaldırma kılıcı.", "Yanlış yan. Ölü bir şehzade oldun.");
                else if (_anger >= 4)
                    line = Pick("lostAngry", "Kaçıncı ölüşün bu? Ağlamak yok, kalk!", "Düşman sana ikinci şans vermez!");
                else
                    line = Pick("lost", "Öldün. Bir daha.", "Düşman olsaydım başın gitmişti.");
                Say(line);
            }

            yield return new WaitForSeconds(0.75f);
            _counterRoutine = null;
            resume();
        }

        /// <summary>Elif'in darbe tuşlarıyla aynı eşleme: A/W/D (X/Y/B), Space / sol tık / A = gösterilen yöne.</summary>
        private static bool ReadDefense(SwordStrikeDirection wanted, out bool correct)
        {
            correct = false;
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            int dir = -1;
            bool auto = false;
            if (kb != null)
            {
                if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) dir = (int)SwordStrikeDirection.Left;
                else if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame) dir = (int)SwordStrikeDirection.Overhead;
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) dir = (int)SwordStrikeDirection.Right;
                else if (kb.spaceKey.wasPressedThisFrame) auto = true;
            }
            if (dir < 0 && !auto && pad != null)
            {
                if (pad.dpad.left.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame) dir = (int)SwordStrikeDirection.Left;
                else if (pad.dpad.up.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame) dir = (int)SwordStrikeDirection.Overhead;
                else if (pad.dpad.right.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame) dir = (int)SwordStrikeDirection.Right;
                else if (pad.buttonSouth.wasPressedThisFrame) auto = true;
            }
            if (dir < 0 && !auto && !pointerOverUI && mouse != null && mouse.leftButton.wasPressedThisFrame) auto = true;

            if (auto)
            {
                correct = true;
                return true;
            }
            if (dir >= 0)
            {
                correct = dir == (int)wanted;
                return true;
            }
            return false;
        }

        private static string DirectionWord(SwordStrikeDirection dir)
        {
            switch (dir)
            {
                case SwordStrikeDirection.Left: return "SOL";
                case SwordStrikeDirection.Right: return "SAĞ";
                default: return "ÜST";
            }
        }

        private static string DirectionKey(SwordStrikeDirection dir)
        {
            switch (dir)
            {
                case SwordStrikeDirection.Left: return GameInput.Hint("[A]", "[X]");
                case SwordStrikeDirection.Right: return GameInput.Hint("[D]", "[B]");
                default: return GameInput.Hint("[W]", "[Y]");
            }
        }

        private void Shake(float seconds)
        {
            if (_cam == null) return;
            if (_shakeTimer <= 0f) _camBasePos = _cam.transform.position;
            _shakeTimer = Mathf.Max(_shakeTimer, seconds);
        }

        // ------------------------------------------------------------------
        // Altyazı / ses
        // ------------------------------------------------------------------
        private void Say(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _subQueue.Enqueue(line);
            if (_subTimer <= 0f) ShowNext();
        }

        private void ClearSubtitles()
        {
            _subQueue.Clear();
            _subTimer = 0f;
            if (_subGroup != null) _subGroup.alpha = 0f;
        }

        private void ShowNext()
        {
            if (_subQueue.Count == 0 || _subText == null)
            {
                if (_subGroup != null) _subGroup.alpha = 0f;
                _subTimer = 0f;
                return;
            }
            string line = _subQueue.Dequeue();
            _subText.text = Speaker + "“" + line + "”";
            _subGroup.alpha = 1f;
            _subTimer = Mathf.Clamp(1.6f + line.Length * 0.055f, 2.2f, 5f);
            if (_brother != null) _brother.Talk(_subTimer * 0.8f);
        }

        private string Pick(string key, params string[] lines)
        {
            _lineCursor.TryGetValue(key, out int i);
            _lineCursor[key] = i + 1;
            return lines[i % lines.Length];
        }

        private void PlaySfx(string key, float volume)
        {
            AudioSource src = _manager != null ? _manager.GetComponent<AudioSource>() : null;
            if (src == null) return;
            AudioClip clip = TrainingVisualUtils.GetProceduralSfx(key);
            if (clip != null) src.PlayOneShot(clip, volume);
        }

        private void Update()
        {
            if (_subTimer > 0f)
            {
                _subTimer -= Time.deltaTime;
                if (_subTimer <= 0.35f && _subGroup != null && _subQueue.Count == 0)
                {
                    _subGroup.alpha = Mathf.Clamp01(_subTimer / 0.35f);
                }
                if (_subTimer <= 0f) ShowNext();
            }

            if (_flash != null && _flashAlpha > 0f)
            {
                _flashAlpha = Mathf.Max(0f, _flashAlpha - Time.deltaTime * 1.6f);
                _flash.color = new Color(0.65f, 0.05f, 0.03f, _flashAlpha);
            }

            if (_promptText != null && _promptText.gameObject.activeSelf)
            {
                _promptText.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 14f) * 0.05f);
            }
        }

        private void LateUpdate()
        {
            if (_cam == null || _shakeTimer <= 0f) return;
            _shakeTimer -= Time.deltaTime;
            if (_shakeTimer <= 0f)
            {
                _cam.transform.position = _camBasePos;
                return;
            }
            float a = Mathf.Clamp01(_shakeTimer * 3f) * 0.05f;
            _cam.transform.position = _camBasePos + new Vector3(
                (Mathf.PerlinNoise(Time.time * 40f, 0f) - 0.5f) * 2f * a,
                (Mathf.PerlinNoise(0f, Time.time * 40f) - 0.5f) * 2f * a,
                0f);
        }
    }
}
