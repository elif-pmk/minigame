using System;
using System.Collections;
using System.Collections.Generic;
using Game.Core;
using Game.Locations;
using MiniGames.Karakterler;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.SwordTraining
{
    /// <summary>
    /// Kılıç İdmanı — YALNIZCA hikâye modunda (Chapter II, PlayerPrefs "story_chain" = "ch2"):
    /// "Bu sefer karşımızda korkuluk değil abimizin kendisi var." Talimhane mekânı (<see cref="SwordTalimhaneStage"/>,
    /// hub moduyla ortak) yüklenir, oyuncu kum halkasında (MK_DuelPlayer) başlar, kuklanın yerinde ağabey
    /// (<see cref="SwordBrotherOpponent"/>) durur. Elif'in zamanlama / yön / puan / kasıtlı ıskalama akışı aynen çalışır;
    /// kuklaya giden çağrılar buraya yönlendirilir: istenen bölge ağabeyin açık bıraktığı yer olarak (zamanlamayla) parlar,
    /// isabette ağabey sendeler, ıskada keser. Ek olarak her iki darbede bir ağabey telgraflı bir karşı hamle yapar:
    /// kılıcı hangi yana kalktıysa o yönün tuşuyla (A / W / D; Space / sol tık / RT / A) karşılanır. Karşı hamleler puanı
    /// değiştirmez; tur sonunda görev panelinde sayısı yazılır. Mekân yüklenemezse Elif'in arenası kurulur (ağabey yine halkada).
    /// </summary>
    public class SwordTalimhaneStory : MonoBehaviour
    {
        public const string LocationName = SwordTalimhaneStage.LocationName;
        private const string Speaker = "<color=#F2CF7A><b>Ağabeyin:</b></color> ";
        private const float DuelDistance = 2.3f;

        public bool UsesLocation => _stage != null && _stage.UsesLocation;

        private SwordMiniGameManager _manager;
        private SwordTalimhaneStage _stage;

        private Vector3 _playerPos;
        private Vector3 _brotherPos;
        private SwordBrotherOpponent _brother;
        private FeltCharacterView _brotherFelt;   // ağabeyin 2D keçe görünümü (Abi2)
        private Camera _cam;
        private SwordVisual _playerSword;

        // HUD
        private CanvasGroup _subGroup;
        private TextMeshProUGUI _subText;
        private float _subTimer;
        private readonly Queue<string> _subQueue = new Queue<string>();
        private TextMeshProUGUI _promptText;
        private GameObject _promptRoot;
        private Image _flash;
        private float _flashAlpha;

        // Düello durumu
        private int _roundsStarted;
        private int _anger;               // ıskalar + yenilen hamleler (tur boyunca)
        private int _countersThrown;
        private int _countersBlocked;
        private Coroutine _counterRoutine;
        private bool _roundOver;          // tur bitti (sinematik son sözler): yalnızca o zaman satırlar tıkla geçilir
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
                "Ağabeyin bir yanını açık bırakır, açık yer hafifçe parlar: SOL, ÜST ya da SAĞ (sol üstteki görev panelinde de yazar).",
                "Parıltı gelip gider. En parlak anında o yöne vur; alttaki ince çizgide pirinç baklava ortaya gelince.",
                "Ara sıra o saldırır: kılıcını hangi yana kaldırdıysa o yönün tuşuna bas (Space / sol tık / RT / A da karşılar).",
                strikes + " darbeden sonra tur biter. Zorlanırsan her yeni turda parıltı daha uzun sürer."
            };
        }

        // ------------------------------------------------------------------
        // Kurulum
        // ------------------------------------------------------------------
        public static SwordTalimhaneStory Create(SwordMiniGameManager manager, SwordTalimhaneStage stage)
        {
            SwordTalimhaneStory story = manager.gameObject.AddComponent<SwordTalimhaneStory>();
            story._manager = manager;
            story._stage = stage;
            return story;
        }

        /// <summary>Eski çağrı biçimi: sahneyi kendisi kurar (mekân + ışık).</summary>
        public static SwordTalimhaneStory Create(SwordMiniGameManager manager)
        {
            SwordTalimhaneStage stage = SwordTalimhaneStage.Create();
            stage.SetupLighting(manager.transform);
            return Create(manager, stage);
        }

        /// <summary>Blender koordinatını (x doğu, y kuzey, z yukarı; metre) Unity dünya konumuna çevirir.</summary>
        public Vector3 B(float x, float y, float z = 0f)
        {
            return _stage != null ? _stage.B(x, y, z) : new Vector3(x, z, y);
        }

        /// <summary>Yöneticinin BuildArenaHierarchyIfNeeded'ından (kukla yerine): ağabeyi halkaya koyar.</summary>
        public void BuildOpponent()
        {
            if (_brother != null) return;
            if (_stage != null)
            {
                _playerPos = _stage.PlayerPos;
                _brotherPos = _stage.InFrontOfPlayer(DuelDistance);
            }
            else
            {
                // Elif'in arenası: kamera (0, 1.78, -2.05)
                _playerPos = new Vector3(0f, 0f, -2.05f);
                _brotherPos = new Vector3(0f, 0f, 0.3f);
            }
            _brother = SwordBrotherOpponent.Create(transform, _brotherPos, _playerPos);
            AttachBrotherFelt();
        }

        /// <summary>
        /// Ağabeyin (Ch II'deki küçük abi) yer tutucusuna 2D keçe rig'i (Abi2, talim kaftanı) takar. Rig, sendeleme /
        /// nefes ofsetini izlesin diye "Body" düğümüne takılır. Tahta talim kılıcı (yumruk dahil) ve açık yer
        /// işareti oynanış için görünür kalır; kaftan, kollar, baş gizlenir.
        /// </summary>
        private void AttachBrotherFelt()
        {
            if (_brother == null) return;
            Transform body = _brother.transform.Find("Body");
            if (body == null) body = _brother.transform;
            Transform sword = body.Find("PracticeSword");
            Transform marker = body.Find("OpeningMarker");
            // yer tutucu ~1.85 m (ölçek 1.03, börk dahil); öğle ışığı → tam parlaklık
            _brotherFelt = FeltCharacters.Attach(body, FeltCharacterId.Abi2, 1.85f, 0f, true, sword, marker);
        }

        /// <summary>Hikâye gün saati (Chapter II): Okçuluk kuşlukta, Kılıç öğleye doğru (StoryTimeOfDay).</summary>
        public const StoryTimeOfDay.Stage TimeOfDay = SwordTalimhaneStage.TimeOfDay;

        /// <summary>Kamera yönetici tarafından halkaya kondu (ışık / post-process dahil); burada yalnızca ağabeye bakar.</summary>
        public void AfterCameraSetup(Camera cam)
        {
            _cam = cam;
            if (cam == null) return;
            if (_stage == null)
            {
                cam.transform.position = _playerPos + Vector3.up * 1.72f;
                cam.nearClipPlane = 0.03f;
            }
            if (_brother != null) cam.transform.LookAt(_brother.ChestWorld + Vector3.up * 0.08f);
            _camBasePos = cam.transform.position;
            if (_brother != null) _brother.SetLookTarget(cam.transform);
            _playerSword = cam.GetComponentInChildren<SwordVisual>();
        }

        public void AttachHud(RectTransform root)
        {
            if (root == null) return;

            // Altyazı: zamanlama çizgisinin üstünde (Yalın'ın oyunlarındaki sıcak koyu bant)
            RectTransform bar = TrainingHUDBuilder.CreatePanel("StorySubtitle", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 168f), new Vector2(1180f, 58f), new Color(0.06f, 0.04f, 0.02f, 0.62f));
            bar.GetComponent<Image>().raycastTarget = false;
            _subGroup = bar.gameObject.AddComponent<CanvasGroup>();
            _subGroup.alpha = 0f;
            _subGroup.blocksRaycasts = false;
            _subText = TrainingHUDBuilder.CreateText("StorySubtitleText", bar, string.Empty, 26f, FontStyles.Normal,
                new Color(0.98f, 0.95f, 0.9f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-30f, -8f));
            TrainingVisualUtils.EnsureTurkishFontSupport(_subText);
            _subText.enableAutoSizing = true;
            _subText.fontSizeMin = 16f;
            _subText.fontSizeMax = 26f;

            // Karşı hamle istemi: ortanın altında, koyu bant üstünde sakin ama okunaklı
            RectTransform promptBar = TrainingHUDBuilder.CreatePanel("CounterPromptBar", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(620f, 60f), new Color(0.06f, 0.04f, 0.02f, 0.55f));
            promptBar.GetComponent<Image>().raycastTarget = false;
            _promptText = TrainingHUDBuilder.CreateText("CounterPrompt", promptBar, string.Empty, 34f, FontStyles.Bold,
                new Color(1f, 0.82f, 0.62f, 1f), TextAlignmentOptions.Center, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            TrainingVisualUtils.EnsureTurkishFontSupport(_promptText);
            _promptText.outlineWidth = 0.14f;
            _promptText.outlineColor = new Color32(20, 12, 6, 190);
            _promptRoot = promptBar.gameObject;
            _promptRoot.SetActive(false);

            // Darbe yiyince kısa, koyu kızıl bir kararma
            RectTransform flash = TrainingHUDBuilder.CreatePanel("HitFlash", root, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.38f, 0.05f, 0.02f, 0f));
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
            _roundOver = false;
            // Tur boyunca sol tık vuruş / karşılama: altyazı satırlarını geçirmesin.
            DialogueInput.Suppressed = true;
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

        /// <summary>Yönetici her karede verir: açık yerin parlaklığı (zamanlama işareti, 0..1).</summary>
        public void OnTimingCue(float glow01)
        {
            if (_brother != null) _brother.SetOpeningGlow(glow01);
        }

        /// <summary>Tur sonu: ağabeyin son sözleri altyazıyla (sonuç paneli yerine).</summary>
        public void SayEnding(params string[] lines)
        {
            ClearSubtitles();
            if (lines == null) return;
            for (int i = 0; i < lines.Length; i++) Say(lines[i]);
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
                if (sabotage != SabotageType.ForcedDeliberateMiss) PlaySfx("wood_clack", 0.6f); // geri çekilen darbe tahtaya değmez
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
            _roundOver = true;
            DialogueInput.Suppressed = false; // tur bitti: ağabeyin son sözleri sol tıkla geçilebilir
            StopCounter();
            ClearSubtitles();
            if (_brother != null) _brother.Rest();
        }

        /// <summary>Tur sonunda görev paneline eklenecek satır (karşı hamle sayısı).</summary>
        public string SummaryLine()
        {
            if (_countersThrown <= 0) return string.Empty;
            return "\nAğabeyinin hamlelerinden " + _countersBlocked + " / " + _countersThrown + " karşılandı.";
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
            HidePrompt();
        }

        private void HidePrompt()
        {
            if (_promptRoot != null) _promptRoot.SetActive(false);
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
            if (_promptText != null && _promptRoot != null)
            {
                _promptText.text = "Karşıla:  " + word + "  " + key;
                _promptRoot.SetActive(true);
            }
            ObjectiveHUD.Set("Ağabeyin saldırıyor: " + (dir == SwordStrikeDirection.Overhead ? "ÜSTTEN" : word + "DAN") + " karşıla",
                "Kılıcını kaldırdığı yönün tuşuna bas: " + key + GameInput.Hint("  (Space / sol tık da olur)", "  (RT / A da olur)"));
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

            HidePrompt();
            _brother.Strike(dir);

            if (success)
            {
                if (_playerSword != null && !_playerSword.IsSwinging)
                {
                    _playerSword.PlayParry(dir); // kılıç o yana kalkar, tahta tahtaya çarpar (kamera tepmesi kılıçta)
                }
                yield return new WaitForSeconds(0.1f);
                PlaySfx("wood_clack", 0.9f);
                _brother.Parried();
                _countersBlocked++;
                Shake(0.1f);
                ClearSubtitles();
                Say(Pick("blocked", "İyi karşıladın.", "Hah, uyanıksın bari.", "Bileğin sağlam. Bunu unutma."));
            }
            else
            {
                yield return new WaitForSeconds(0.12f);
                PlaySfx("body_thud", 0.8f);
                PlaySfx("whiff_soft", 0.45f);
                _flashAlpha = 0.4f;
                Shake(0.3f);
                if (_playerSword != null)
                {
                    float side = dir == SwordStrikeDirection.Left ? -1f : (dir == SwordStrikeDirection.Right ? 1f : 0f);
                    _playerSword.Kick(new Vector3(dir == SwordStrikeDirection.Overhead ? 2.4f : 0.8f, -side * 2.2f, side * 1.6f));
                }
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

        /// <summary>Elif'in darbe tuşlarıyla aynı eşleme: A/W/D (X/Y/B), Space / sol tık / RT / A = gösterilen yöne.</summary>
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
                else if (pad.buttonSouth.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame) auto = true;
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
            SwordSfx.Play(src, key, volume);
        }

        private void Update()
        {
            // keçe ağabey: satır ekrandayken konuşma jesti; satır geçilince / bitince durur
            if (_brotherFelt != null) _brotherFelt.SetTalking(_subTimer > 0.35f);

            if (_subTimer > 0f)
            {
                // Yalnızca tur bittikten sonra (vuruş / karşılama fazı dışında) sol tık satırı geçirir.
                if (_roundOver && DialogueInput.TryConsumeAdvance())
                {
                    ShowNext(); // sıradaki satır yoksa altyazıyı gizler
                }
                else
                {
                    _subTimer -= Time.deltaTime;
                    if (_subTimer <= 0.35f && _subGroup != null && _subQueue.Count == 0)
                    {
                        _subGroup.alpha = Mathf.Clamp01(_subTimer / 0.35f);
                    }
                    if (_subTimer <= 0f) ShowNext();
                }
            }

            if (_flash != null && _flashAlpha > 0f)
            {
                _flashAlpha = Mathf.Max(0f, _flashAlpha - Time.deltaTime * 1.6f);
                _flash.color = new Color(0.38f, 0.05f, 0.02f, _flashAlpha);
            }

            if (_promptRoot != null && _promptRoot.activeSelf)
            {
                // sakin bir nabız: dikkat çeker ama arcade gibi zıplamaz
                _promptRoot.transform.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 9f) * 0.025f);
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
