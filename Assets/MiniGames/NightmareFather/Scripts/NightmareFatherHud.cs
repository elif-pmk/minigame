using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.NightmareFather
{
    /// <summary>
    /// Kâbus 3 arayüzü (Chapter I üslubu, en sade hali): etkileşim ipucu, altyazı, vinyet, ekran kararması,
    /// karanlıkta orta metin ve bölüm başlığı. Sayaç, puan ya da sonuç paneli yoktur.
    /// Babanın her cümlesinde ekranın kenarına ince kırmızı bir "mühür ipi" eklenir (Senaryo §5.3 görseli);
    /// itiraftan sonra ipler çözülüp kaybolur. MonoBehaviour değildir; manager Tick ile günceller.
    /// </summary>
    public class NightmareFatherHud
    {
        private const float VignetteMaxAlpha = 0.82f;

        private Image _vignetteImage;
        private TextMeshProUGUI _promptText;
        private Image _fadeImage;
        private TextMeshProUGUI _centerText;
        private TextMeshProUGUI _titleText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private RectTransform _threadRoot;
        private readonly List<Image> _threads = new List<Image>();
        private readonly List<float> _threadTargets = new List<float>();

        private float _subtitleTimer;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _centerAlpha;
        private float _centerTarget;
        private float _centerSpeed = 1f;
        private float _titleAlpha;
        private float _titleTarget;
        private float _titleSpeed = 1f;
        private float _threadFade = 1f;
        private float _threadFadeTarget = 1f;
        private string _lastPrompt = "";

        public void Build()
        {
            GameObject canvasGo = new GameObject("NightmareFather_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            BuildVignette(root);

            _threadRoot = new GameObject("SealThreads", typeof(RectTransform)).GetComponent<RectTransform>();
            _threadRoot.SetParent(root, false);
            _threadRoot.anchorMin = Vector2.zero;
            _threadRoot.anchorMax = Vector2.one;
            _threadRoot.offsetMin = Vector2.zero;
            _threadRoot.offsetMax = Vector2.zero;

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.4f));
            dot.GetComponent<Image>().raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 34f, FontStyles.Bold, new Color(1f, 0.90f, 0.70f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -100f), new Vector2(1100f, 60f));
            _promptText.gameObject.SetActive(false);

            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Koş  •  E / X: Etkileşim  •  Tab / View: Çıkış",
                20f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.45f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(1500f, 36f));

            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            _centerText = TrainingHUDBuilder.CreateText(
                "CenterText", root, "", 40f, FontStyles.Italic, new Color(0.92f, 0.88f, 0.84f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 200f));
            _centerText.alpha = 0f;

            _titleText = TrainingHUDBuilder.CreateText(
                "ChapterTitle", root, "", 60f, FontStyles.Normal, new Color(0.90f, 0.86f, 0.80f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 160f));
            _titleText.characterSpacing = 8f;
            _titleText.alpha = 0f;

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 90f), new Vector2(1300f, 140f), new Color(0f, 0f, 0f, 0.55f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 32f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);
        }

        private void BuildVignette(RectTransform root)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1.3f, d));
                    pixels[y * size + x] = new Color32(6, 0, 10, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            RectTransform rt = TrainingHUDBuilder.CreatePanel(
                "Vignette", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white);
            _vignetteImage = rt.GetComponent<Image>();
            _vignetteImage.sprite = sprite;
            _vignetteImage.type = Image.Type.Simple;
            _vignetteImage.raycastTarget = false;
            _vignetteImage.color = new Color(1f, 1f, 1f, 0.25f);
        }

        // ---------------- Mühür ipleri ----------------

        /// <summary>Ekranın bir kenarına, köşeden içeri uzanan ince kırmızı bir ip ekler (ağ gibi birikir).</summary>
        public void AddThread(int seed)
        {
            if (_threadRoot == null) return;
            System.Random rng = new System.Random(seed * 7919 + 13);
            int corner = seed % 4;
            Vector2 anchor;
            switch (corner)
            {
                case 0: anchor = new Vector2(0f, 1f); break;
                case 1: anchor = new Vector2(1f, 0f); break;
                case 2: anchor = new Vector2(1f, 1f); break;
                default: anchor = new Vector2(0f, 0f); break;
            }

            for (int k = 0; k < 2; k++)
            {
                RectTransform rt = TrainingHUDBuilder.CreatePanel(
                    "Thread_" + seed + "_" + k, _threadRoot,
                    anchor, anchor, new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(420f + (float)rng.NextDouble() * 360f, k == 0 ? 3f : 2f),
                    new Color(0.62f, 0.06f, 0.08f, 0f));
                // Köşeden ekranın içine doğru açı.
                float baseAngle = corner == 0 ? -20f : corner == 1 ? 160f : corner == 2 ? 200f : 20f;
                float spread = (float)rng.NextDouble() * 38f - 6f;
                rt.localRotation = Quaternion.Euler(0f, 0f, baseAngle + (corner == 0 || corner == 2 ? -spread : spread));
                Vector2 offset = new Vector2(
                    (anchor.x < 0.5f ? 1f : -1f) * (float)rng.NextDouble() * 160f,
                    (anchor.y < 0.5f ? 1f : -1f) * (float)rng.NextDouble() * 120f);
                rt.anchoredPosition = offset;
                Image img = rt.GetComponent<Image>();
                img.raycastTarget = false;
                _threads.Add(img);
                _threadTargets.Add(k == 0 ? 0.75f : 0.5f);
            }
        }

        /// <summary>İpler çözülür: hepsi birkaç saniyede kaybolur.</summary>
        public void ReleaseThreads()
        {
            _threadFadeTarget = 0f;
        }

        // ---------------- Genel arayüz ----------------

        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool visible = !string.IsNullOrEmpty(text);
            if (visible && text != _lastPrompt)
            {
                _promptText.text = text;
                _lastPrompt = text;
            }
            if (_promptText.gameObject.activeSelf != visible) _promptText.gameObject.SetActive(visible);
        }

        public void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        public void SetVignette01(float value01)
        {
            if (_vignetteImage == null) return;
            Color c = _vignetteImage.color;
            c.a = Mathf.Clamp01(value01) * VignetteMaxAlpha;
            _vignetteImage.color = c;
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        public void SetFadeImmediate(float alpha)
        {
            _fadeAlpha = Mathf.Clamp01(alpha);
            _fadeTarget = _fadeAlpha;
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void ShowCenterText(string text, float fadeSeconds)
        {
            if (_centerText == null) return;
            _centerText.text = text;
            _centerTarget = 1f;
            _centerSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void HideCenterText(float fadeSeconds)
        {
            _centerTarget = 0f;
            _centerSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void ShowTitle(string text, float fadeSeconds)
        {
            if (_titleText == null) return;
            _titleText.text = text;
            _titleTarget = 1f;
            _titleSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_centerText != null && !Mathf.Approximately(_centerAlpha, _centerTarget))
            {
                _centerAlpha = Mathf.MoveTowards(_centerAlpha, _centerTarget, _centerSpeed * dt);
                _centerText.alpha = _centerAlpha;
            }

            if (_titleText != null && !Mathf.Approximately(_titleAlpha, _titleTarget))
            {
                _titleAlpha = Mathf.MoveTowards(_titleAlpha, _titleTarget, _titleSpeed * dt);
                _titleText.alpha = _titleAlpha;
            }

            _threadFade = Mathf.MoveTowards(_threadFade, _threadFadeTarget, dt * 0.3f);
            for (int i = 0; i < _threads.Count; i++)
            {
                Image img = _threads[i];
                if (img == null) continue;
                Color c = img.color;
                // Yeni ip yavaşça belirir; çözülürken hepsi birlikte söner.
                float target = _threadTargets[i] * _threadFade;
                c.a = Mathf.MoveTowards(c.a, target, dt * 0.6f);
                img.color = c;
            }
        }
    }
}
