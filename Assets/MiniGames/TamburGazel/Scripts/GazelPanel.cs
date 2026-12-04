using System;
using System.Collections.Generic;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MiniGames.TamburGazel
{
    /// <summary>
    /// PERDE 2 — Gazel kâğıdı (tamamen isteğe bağlı). Her beyitteki boşluk için kelime seçtirir (1-4 tuşları, fare ya da yön tuşları).
    /// Puan yoktur, yanlış kelime yoktur: seçilen her kelime kâğıda yazılır, yalnızca Lala'nın yorumu değişir.
    /// Oyuncu istediği an "Gazeli Geç" (G / kolda B) diyerek perdeyi bitirebilir.
    /// </summary>
    public class GazelPanel : MonoBehaviour
    {
        private const float AdvanceDelay = 0.9f;

        private static readonly Color InkColor = new Color(0.13f, 0.09f, 0.07f, 1f);

        /// <summary>Bir kelime yazıldı (beyit sırası, seçenek).</summary>
        public event Action<int, GazelOption> Chosen;

        /// <summary>Gazel bitti: seçilen ruh halleri + oyuncu geçti mi?</summary>
        public event Action<List<GazelMood>, bool> Completed;

        private RectTransform _root;
        private TextMeshProUGUI _poemText;
        private TextMeshProUGUI _promptText;
        private TextMeshProUGUI _skipLabel;
        private Button _skipButton;
        private readonly Button[] _buttons = new Button[4];
        private readonly TextMeshProUGUI[] _buttonLabels = new TextMeshProUGUI[4];

        private readonly List<GazelMood> _choices = new List<GazelMood>();
        private readonly List<GazelOption> _chosenOptions = new List<GazelOption>();
        private int _current;
        private bool _active;
        private float _lockTimer;
        private bool _pendingAdvance;
        private bool _lastHintGamepad;

        public bool IsActive => _active;
        public IReadOnlyList<GazelOption> ChosenOptions => _chosenOptions;

        public void Initialize(RectTransform hudRoot)
        {
            // Ahşap çerçeve (sol üstteki GÖREV paneliyle çakışmasın diye biraz sağa kaydırıldı)
            _root = TrainingHUDBuilder.CreatePanel(
                "GazelPaperFrame",
                hudRoot,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(50f, -14f),
                new Vector2(1020f, 800f),
                new Color(0.33f, 0.21f, 0.12f, 0.96f));
            _root.GetComponent<Image>().raycastTarget = false;

            // Kâğıt
            RectTransform paper = TrainingHUDBuilder.CreatePanel(
                "GazelPaper",
                _root,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                new Vector2(-22f, -22f),
                new Color(0.94f, 0.89f, 0.75f, 0.97f));
            paper.GetComponent<Image>().raycastTarget = false;

            TrainingHUDBuilder.CreateText(
                "GazelTitle",
                paper,
                GazelData.Title,
                40f,
                FontStyles.Bold | FontStyles.Italic,
                new Color(0.46f, 0.13f, 0.10f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -22f),
                new Vector2(500f, 54f));

            _poemText = TrainingHUDBuilder.CreateText(
                "GazelPoem",
                paper,
                "",
                30f,
                FontStyles.Normal,
                InkColor,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -88f),
                new Vector2(940f, 480f));

            _promptText = TrainingHUDBuilder.CreateText(
                "GazelPrompt",
                paper,
                "",
                21f,
                FontStyles.Italic,
                new Color(0.36f, 0.24f, 0.14f, 1f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 100f),
                new Vector2(960f, 64f));

            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                Button btn = TrainingHUDBuilder.CreateButton(
                    "GazelOption_" + (i + 1),
                    paper,
                    "",
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(0.5f, 0f),
                    new Vector2(-375f + i * 250f, 28f),
                    new Vector2(232f, 62f),
                    new Color(0.30f, 0.19f, 0.11f, 1f),
                    () => OnOptionPressed(captured));
                _buttons[i] = btn;
                _buttonLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (_buttonLabels[i] != null)
                {
                    _buttonLabels[i].fontSize = 25f;
                    _buttonLabels[i].fontStyle = FontStyles.Normal;
                }
            }

            // "Gazeli Geç" — kâğıdın sağ üst köşesinde, her zaman görünür
            _skipButton = TrainingHUDBuilder.CreateButton(
                "GazelSkipBtn",
                paper,
                "",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-16f, -16f),
                new Vector2(210f, 50f),
                new Color(0.42f, 0.30f, 0.20f, 1f),
                Skip);
            _skipLabel = _skipButton.GetComponentInChildren<TextMeshProUGUI>();
            if (_skipLabel != null)
            {
                _skipLabel.fontSize = 21f;
            }

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        public void Begin()
        {
            _choices.Clear();
            _chosenOptions.Clear();
            _current = 0;
            _lockTimer = 0f;
            _pendingAdvance = false;
            _active = true;
            SetVisible(true);
            if (_skipButton != null) _skipButton.gameObject.SetActive(true);
            RefreshButtons();
            RefreshPoem();
        }

        public void Stop()
        {
            _active = false;
        }

        /// <summary>Gazeli olduğu yerde bitirir (yazılan kelimeler korunur). Hiçbir ceza yoktur.</summary>
        public void Skip()
        {
            if (!_active) return;
            _pendingAdvance = false;
            _lockTimer = 0f;
            Finish(true);
        }

        private void Update()
        {
            if (_root == null || !_active) return;

            // Aygıt değişince (klavye <-> kol) ipuçlarını tazele
            bool pad = Game.Core.GameInput.UsingGamepad;
            if (pad != _lastHintGamepad)
            {
                _lastHintGamepad = pad;
                RefreshHints();
            }

            if (_lockTimer > 0f)
            {
                _lockTimer -= Time.deltaTime;
                if (_lockTimer <= 0f && _pendingAdvance)
                {
                    _pendingAdvance = false;
                    AdvanceBeyit();
                }
                return;
            }

            if (MissionBriefing.BlocksInput) return;

            if (SkipPressed())
            {
                Skip();
                return;
            }

            if (Game.Core.GameInput.OptionPressed(0)) OnOptionPressed(0);
            else if (Game.Core.GameInput.OptionPressed(1)) OnOptionPressed(1);
            else if (Game.Core.GameInput.OptionPressed(2)) OnOptionPressed(2);
            else if (Game.Core.GameInput.OptionPressed(3)) OnOptionPressed(3);
        }

        /// <summary>Gazeli geç: klavyede G, kolda B.</summary>
        private static bool SkipPressed()
        {
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            return (kb != null && kb.gKey.wasPressedThisFrame)
                || (pad != null && pad.buttonEast.wasPressedThisFrame);
        }

        private void OnOptionPressed(int index)
        {
            if (!_active || _lockTimer > 0f) return;
            if (MissionBriefing.BlocksInput) return;
            if (_current < 0 || _current >= GazelData.Beyits.Length) return;

            GazelOption[] options = GazelData.Beyits[_current].Options;
            if (index < 0 || index >= options.Length) return;

            // Kafiyeye oturmayan kelime de kabul edilir; yalnızca Lala farklı yorum yapar.
            GazelOption option = options[index];
            _choices.Add(option.Mood);
            _chosenOptions.Add(option);
            RefreshPoem();
            Chosen?.Invoke(_current, option);

            _lockTimer = AdvanceDelay;
            _pendingAdvance = true;
            SetButtonsInteractable(false);
        }

        private void AdvanceBeyit()
        {
            _current++;
            if (_current >= GazelData.Beyits.Length)
            {
                Finish(false);
                return;
            }

            RefreshButtons();
            RefreshPoem();
        }

        private void Finish(bool skipped)
        {
            _active = false;
            _promptText.text = skipped && _chosenOptions.Count == 0 ? "Kâğıt boş kaldı... Bazen sükût da bir şiirdir." : "Mürekkep kuruyor...";
            SetButtonsVisible(false);
            if (_skipButton != null) _skipButton.gameObject.SetActive(false);
            RefreshPoem();
            Completed?.Invoke(new List<GazelMood>(_choices), skipped);
        }

        private void RefreshButtons()
        {
            if (_current >= GazelData.Beyits.Length) return;

            GazelOption[] options = GazelData.Beyits[_current].Options;
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool has = i < options.Length;
                _buttons[i].gameObject.SetActive(has);
            }
            SetButtonsInteractable(true);
            RefreshHints();
        }

        /// <summary>Buton etiketleri, alt yönerge ve "Geç" etiketi — aktif aygıta göre.</summary>
        private void RefreshHints()
        {
            _lastHintGamepad = Game.Core.GameInput.UsingGamepad;

            if (_skipLabel != null)
            {
                _skipLabel.text = Game.Core.GameInput.Hint("Gazeli Geç  [G]", "Gazeli Geç  [B]");
            }

            if (!_active || _current >= GazelData.Beyits.Length) return;

            string[] padLabels = { "Yukarı", "Sağ", "Aşağı", "Sol" };
            GazelOption[] options = GazelData.Beyits[_current].Options;
            for (int i = 0; i < _buttons.Length && i < options.Length; i++)
            {
                if (_buttonLabels[i] == null) continue;
                string key = _lastHintGamepad ? padLabels[i] : (i + 1).ToString();
                _buttonLabels[i].text = "<size=72%><color=#E8C98A>" + key + "</color></size>   " + options[i].Word;
            }

            _promptText.text = "Beyit " + (_current + 1) + " / " + GazelData.Beyits.Length
                             + "  —  Boşluğa hangi kelime düşsün? "
                             + Game.Core.GameInput.Hint("[1-4] ya da tıkla", "Yön tuşları (Yukarı, Sağ, Aşağı, Sol)")
                             + "\n<size=85%>Doğru ya da yanlış yok; gönlüne göre seç. İstemezsen "
                             + Game.Core.GameInput.Hint("[G]", "[B]") + " ile geçebilirsin.</size>";
        }

        private void SetButtonsInteractable(bool interactable)
        {
            for (int i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] != null) _buttons[i].interactable = interactable;
            }
        }

        private void SetButtonsVisible(bool visible)
        {
            for (int i = 0; i < _buttons.Length; i++)
            {
                if (_buttons[i] != null) _buttons[i].gameObject.SetActive(visible);
            }
        }

        private void RefreshPoem()
        {
            if (_poemText == null) return;

            StringBuilder sb = new StringBuilder();
            GazelBeyit[] beyits = GazelData.Beyits;
            for (int i = 0; i < beyits.Length; i++)
            {
                GazelBeyit b = beyits[i];
                string blank;
                if (i < _chosenOptions.Count)
                {
                    GazelOption chosen = _chosenOptions[i];
                    blank = chosen.BreaksRhyme
                        ? "<color=" + GazelData.MoodColorHex(chosen.Mood) + "><i>" + chosen.Word + "</i></color>"
                        : "<color=" + GazelData.MoodColorHex(chosen.Mood) + "><b>" + chosen.Word + "</b></color>";
                }
                else if (i == _current && _active)
                {
                    blank = "<color=#7A2E1A><b>______</b></color>";
                }
                else
                {
                    blank = "<color=#A89C8A>______</color>";
                }

                sb.Append(b.Line1).Append('\n');
                sb.Append(b.Line2Prefix).Append(' ').Append(blank).Append(' ').Append(b.Line2Suffix);
                if (i < beyits.Length - 1)
                {
                    sb.Append("\n\n");
                }
            }

            _poemText.text = sb.ToString();
        }
    }
}
