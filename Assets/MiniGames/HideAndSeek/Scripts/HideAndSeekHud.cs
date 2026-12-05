using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.HideAndSeek
{
    /// <summary>
    /// Saklambaç arayüzü: tur sayacı, süre, sıcak/soğuk göstergesi, etkileşim ipucu, altyazı, banner,
    /// geri sayım ve ekran kararması. MonoBehaviour değildir; manager oluşturur ve Tick ile günceller.
    /// </summary>
    public class HideAndSeekHud
    {
        private Canvas _canvas;
        private TextMeshProUGUI _roundText;
        private TextMeshProUGUI _timerText;
        private TextMeshProUGUI _heatLabel;
        private RectTransform _heatFill;
        private Image _heatFillImage;
        private GameObject _heatRoot;
        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _vaultText;
        private Image _fadeImage;
        private TextMeshProUGUI _countBig;
        private TextMeshProUGUI _countSmall;
        private TextMeshProUGUI _bannerText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;

        private float _subtitleTimer;
        private float _bannerTimer;
        private float _bannerDuration = 1f;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private int _lastTimerSecond = -2;

        public void Build()
        {
            GameObject canvasGo = new GameObject("HideAndSeek_HUD_Canvas");
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            // Nişan noktası
            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.7f));
            dot.GetComponent<Image>().raycastTarget = false;

            // Tur sayacı (sol üst)
            _roundText = TrainingHUDBuilder.CreateText(
                "RoundText", root, "", 32f, FontStyles.Bold, new Color(1f, 0.93f, 0.78f, 1f),
                TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -24f), new Vector2(700f, 100f));
            // Tur / bulunan bilgisi artık ortak sol üst görev panelinde (Game.Core.ObjectiveHUD) gösteriliyor.
            _roundText.gameObject.SetActive(false);

            // Süre (üst orta)
            _timerText = TrainingHUDBuilder.CreateText(
                "TimerText", root, "", 40f, FontStyles.Bold, new Color(0.98f, 0.82f, 0.45f, 1f),
                TextAlignmentOptions.Top,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -22f), new Vector2(500f, 60f));

            BuildHeatMeter(root);

            // Etkileşim ipucu
            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "[E / X] Bak", 38f, FontStyles.Bold, new Color(1f, 0.95f, 0.7f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(500f, 60f));
            _promptText.gameObject.SetActive(false);

            // Pencereden atlama ipucu (etkileşim ipucunun altında)
            _vaultText = TrainingHUDBuilder.CreateText(
                "VaultPrompt", root, "[Space] Pencereden atla", 32f, FontStyles.Bold, new Color(1f, 0.95f, 0.7f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -170f), new Vector2(600f, 50f));
            _vaultText.gameObject.SetActive(false);

            // Kontrol ipucu
            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Koş  •  E / X: Bak, Bul  •  H / Menu: Kurallar  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.82f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 40f));

            // Ekran kararması (bundan sonra eklenenler karartmanın üstünde kalır)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            // Geri sayım
            _countBig = TrainingHUDBuilder.CreateText(
                "CountBig", root, "", 150f, FontStyles.Bold, new Color(1f, 0.9f, 0.62f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 20f), new Vector2(900f, 220f));
            _countSmall = TrainingHUDBuilder.CreateText(
                "CountSmall", root, "", 34f, FontStyles.Italic, new Color(0.92f, 0.88f, 0.80f, 0.9f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -120f), new Vector2(1200f, 60f));

            // Banner
            _bannerText = TrainingHUDBuilder.CreateText(
                "BannerText", root, "", 56f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 230f), new Vector2(1500f, 120f));
            _bannerText.alpha = 0f;

            // Altyazı
            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 150f), new Color(0f, 0f, 0f, 0.66f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 34f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);

            SetTimer(-1f);
        }

        private void BuildHeatMeter(RectTransform root)
        {
            _heatRoot = new GameObject("HeatRoot", typeof(RectTransform));
            RectTransform heatRt = _heatRoot.GetComponent<RectTransform>();
            heatRt.SetParent(root, false);
            heatRt.anchorMin = new Vector2(1f, 1f);
            heatRt.anchorMax = new Vector2(1f, 1f);
            heatRt.pivot = new Vector2(1f, 1f);
            heatRt.anchoredPosition = new Vector2(-30f, -24f);
            heatRt.sizeDelta = new Vector2(340f, 90f);

            _heatLabel = TrainingHUDBuilder.CreateText(
                "HeatLabel", heatRt, "", 34f, FontStyles.Bold, Color.white,
                TextAlignmentOptions.TopRight,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, 46f));

            RectTransform bg = TrainingHUDBuilder.CreatePanel(
                "HeatBarBg", heatRt,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(0f, 22f), new Color(0.06f, 0.07f, 0.10f, 0.85f));
            bg.GetComponent<Image>().raycastTarget = false;

            _heatFill = TrainingHUDBuilder.CreatePanel(
                "HeatFill", bg,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.35f, 0.6f, 0.95f, 0.9f));
            _heatFill.offsetMin = new Vector2(3f, 3f);
            _heatFill.offsetMax = new Vector2(3f, -3f);
            _heatFillImage = _heatFill.GetComponent<Image>();
            _heatFillImage.raycastTarget = false;

            _heatRoot.SetActive(false);
        }

        // ---------------- Genel arayüz ----------------

        public void SetRound(int current, int total, int found)
        {
            if (_roundText == null) return;
            _roundText.text = "Tur " + current + " / " + total + "\nBulunan: " + found;
        }

        /// <summary>Saniye cinsinden kalan süre; negatifse "--" gösterir.</summary>
        public void SetTimer(float seconds)
        {
            if (_timerText == null) return;
            if (seconds < 0f)
            {
                if (_lastTimerSecond != -1)
                {
                    _lastTimerSecond = -1;
                    _timerText.text = "";
                }
                return;
            }
            int s = Mathf.CeilToInt(seconds);
            if (s == _lastTimerSecond) return;
            _lastTimerSecond = s;
            _timerText.text = "Süre  " + (s / 60) + ":" + (s % 60).ToString("00");
            _timerText.color = s <= 15 ? new Color(1f, 0.45f, 0.35f, 1f) : new Color(0.98f, 0.82f, 0.45f, 1f);
        }

        public void SetHeatVisible(bool visible)
        {
            if (_heatRoot != null) _heatRoot.SetActive(visible);
        }

        public void SetHeat(float heat01, string label, Color color)
        {
            if (_heatFill == null) return;
            float v = Mathf.Clamp01(heat01);
            _heatFill.anchorMax = new Vector2(v, 1f);
            _heatFill.offsetMin = new Vector2(3f, 3f);
            _heatFill.offsetMax = new Vector2(-3f, -3f);
            _heatFillImage.color = color;
            if (_heatLabel.text != label) _heatLabel.text = label;
            _heatLabel.color = color;
        }

        public void SetVaultPrompt(string text, bool visible)
        {
            if (_vaultText == null) return;
            if (visible && _vaultText.text != text) _vaultText.text = text;
            if (_vaultText.gameObject.activeSelf != visible) _vaultText.gameObject.SetActive(visible);
        }

        public void SetPromptText(string text)
        {
            if (_promptText != null && _promptText.text != text) _promptText.text = text;
        }

        public void SetPromptVisible(bool visible)
        {
            if (_promptText != null && _promptText.gameObject.activeSelf != visible)
            {
                _promptText.gameObject.SetActive(visible);
            }
        }

        public void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        /// <summary>Altyazı şu an ekranda mı (süresi dolmadı mı)?</summary>
        public bool SubtitleVisible => _subtitleTimer > 0f;

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        public void ShowBanner(string text, Color color, float seconds)
        {
            if (_bannerText == null) return;
            _bannerText.text = text;
            _bannerText.color = color;
            _bannerText.alpha = 1f;
            _bannerTimer = seconds;
            _bannerDuration = Mathf.Max(0.1f, seconds);
        }

        public void SetCountdown(string big, string small)
        {
            if (_countBig != null) _countBig.text = big;
            if (_countSmall != null) _countSmall.text = small;
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null)
                {
                    _subtitlePanel.SetActive(false);
                }
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                float a = Mathf.Clamp01(_bannerTimer / Mathf.Min(0.6f, _bannerDuration));
                _bannerText.alpha = a;
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }
        }
    }
}
