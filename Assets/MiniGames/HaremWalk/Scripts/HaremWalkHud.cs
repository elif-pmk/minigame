using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MiniGames.HaremWalk
{
    /// <summary>
    /// Harem yürüyüşünün sade arayüzü: nişan noktası, kapı istemi, altyazı, kısa ara yazı ve ekran kararması.
    /// (Görev paneli ortak Game.Core.ObjectiveHUD'dadır.) MonoBehaviour değildir; manager kurar ve Tick ile günceller.
    /// </summary>
    public class HaremWalkHud
    {
        private TextMeshProUGUI _promptText;
        private Image _fadeImage;
        private TextMeshProUGUI _captionText;
        private GameObject _subtitlePanel;
        private TextMeshProUGUI _subtitleText;
        private Image _dot;
        private TextMeshProUGUI _ambientText;
        private float _ambientTimer;

        private float _subtitleTimer;
        private float _fadeAlpha;
        private float _fadeTarget;
        private float _fadeSpeed = 1f;
        private float _captionAlpha;
        private float _captionTarget;

        public float FadeAlpha => _fadeAlpha;
        public bool SubtitleVisible => _subtitleTimer > 0f;

        public void Build()
        {
            GameObject canvasGo = new GameObject("HaremWalk_HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasGo.GetComponent<RectTransform>();

            RectTransform dot = TrainingHUDBuilder.CreatePanel(
                "CrosshairDot", root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(5f, 5f), new Color(1f, 1f, 1f, 0.55f));
            _dot = dot.GetComponent<Image>();
            _dot.raycastTarget = false;

            _promptText = TrainingHUDBuilder.CreateText(
                "InteractPrompt", root, "", 38f, FontStyles.Bold, new Color(1f, 0.95f, 0.7f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(700f, 60f));
            _promptText.gameObject.SetActive(false);

            TrainingHUDBuilder.CreateText(
                "ControlsHint", root,
                "WASD / Sol Çubuk: Yürü  •  Fare / Sağ Çubuk: Bak  •  Shift / L3: Koş  •  E / X: Kapıyı aç  •  Tab / View: Çıkış",
                22f, FontStyles.Normal, new Color(1f, 1f, 1f, 0.78f),
                TextAlignmentOptions.Bottom,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(1500f, 40f));

            RectTransform subPanel = TrainingHUDBuilder.CreatePanel(
                "SubtitlePanel", root,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 100f), new Vector2(1300f, 130f), new Color(0f, 0f, 0f, 0.62f));
            subPanel.GetComponent<Image>().raycastTarget = false;
            _subtitlePanel = subPanel.gameObject;
            _subtitleText = TrainingHUDBuilder.CreateText(
                "SubtitleText", subPanel, "", 33f, FontStyles.Normal, Color.white,
                TextAlignmentOptions.Center,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            _subtitleText.margin = new Vector4(24f, 8f, 24f, 8f);
            _subtitlePanel.SetActive(false);

            // Ortam satırı (konuşma değil: kuşlar, uzaktaki ezan, yön ipucu) — altyazının üstünde, panelsiz
            _ambientText = TrainingHUDBuilder.CreateText(
                "AmbientText", root, "", 28f, FontStyles.Italic, new Color(0.88f, 0.84f, 0.76f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 245f), new Vector2(1300f, 50f));
            _ambientText.alpha = 0f;

            // Kararma (bundan sonra eklenenler karartmanın üstünde kalır)
            RectTransform fade = TrainingHUDBuilder.CreatePanel(
                "Fade", root,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
            _fadeImage = fade.GetComponent<Image>();
            _fadeImage.raycastTarget = false;

            _captionText = TrainingHUDBuilder.CreateText(
                "Caption", root, "", 38f, FontStyles.Italic, new Color(0.95f, 0.90f, 0.80f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1400f, 200f));
            _captionText.alpha = 0f;
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (show && _promptText.text != text) _promptText.text = text;
            if (_promptText.gameObject.activeSelf != show) _promptText.gameObject.SetActive(show);
        }

        public void ShowSubtitle(string text, float seconds)
        {
            if (_subtitleText == null) return;
            _subtitleText.text = text;
            _subtitlePanel.SetActive(true);
            _subtitleTimer = seconds;
        }

        /// <summary>Konuşma kuyruğunu beklemeyen, kısa ortam satırı (italik, panelsiz).</summary>
        public void ShowAmbient(string text, float seconds)
        {
            if (_ambientText == null) return;
            _ambientText.text = text;
            _ambientTimer = seconds;
        }

        /// <summary>Ortam satırı şu an ekranda mı?</summary>
        public bool AmbientVisible => _ambientTimer > 0f;

        /// <summary>Ortam satırını söndürür (sol tıkla geçme).</summary>
        public void HideAmbient()
        {
            _ambientTimer = 0f;
        }

        public void HideSubtitle()
        {
            _subtitleTimer = 0f;
            if (_subtitlePanel != null) _subtitlePanel.SetActive(false);
        }

        public void SetFadeImmediate(float alpha)
        {
            _fadeAlpha = _fadeTarget = Mathf.Clamp01(alpha);
            if (_fadeImage != null) _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
        }

        public void FadeTo(float targetAlpha, float seconds)
        {
            _fadeTarget = Mathf.Clamp01(targetAlpha);
            _fadeSpeed = Mathf.Abs(_fadeTarget - _fadeAlpha) / Mathf.Max(0.05f, seconds);
        }

        /// <summary>Kararmanın üstünde ortada kısa ara yazı. null/boş verilirse söner.</summary>
        public void SetCaption(string text)
        {
            if (_captionText == null) return;
            if (!string.IsNullOrEmpty(text))
            {
                _captionText.text = text;
                _captionTarget = 1f;
            }
            else
            {
                _captionTarget = 0f;
            }
        }

        public void SetCrosshairVisible(bool visible)
        {
            if (_dot != null) _dot.enabled = visible;
        }

        public void Tick(float dt)
        {
            if (_subtitleTimer > 0f)
            {
                _subtitleTimer -= dt;
                if (_subtitleTimer <= 0f && _subtitlePanel != null) _subtitlePanel.SetActive(false);
            }

            if (_ambientText != null)
            {
                if (_ambientTimer > 0f) _ambientTimer -= dt;
                float target = _ambientTimer > 0f ? 1f : 0f;
                if (!Mathf.Approximately(_ambientText.alpha, target))
                {
                    _ambientText.alpha = Mathf.MoveTowards(_ambientText.alpha, target, dt * 2.5f);
                }
            }

            if (_fadeImage != null && !Mathf.Approximately(_fadeAlpha, _fadeTarget))
            {
                _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, _fadeTarget, _fadeSpeed * dt);
                _fadeImage.color = new Color(0f, 0f, 0f, _fadeAlpha);
            }

            if (_captionText != null && !Mathf.Approximately(_captionAlpha, _captionTarget))
            {
                _captionAlpha = Mathf.MoveTowards(_captionAlpha, _captionTarget, dt * 2.2f);
                _captionText.alpha = _captionAlpha;
            }
        }
    }
}
