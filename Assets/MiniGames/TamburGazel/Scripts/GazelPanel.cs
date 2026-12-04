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
    /// PERDE 2 — Gazel kâğıdı. Her beyitteki boşluk için kelime seçtirir (1-4 tuşları veya fare).
    /// Kafiyeyi bozan seçenekte WrongRhyme olayı tetiklenir ve aynı beyit yeniden seçtirilir.
    /// </summary>
    public class GazelPanel : MonoBehaviour
    {
        private const float AdvanceDelay = 0.9f;
        private const float WrongFlashDuration = 1.3f;

        private static readonly Color InkColor = new Color(0.13f, 0.09f, 0.07f, 1f);

        public event Action<GazelOption> WrongRhyme;
        public event Action<int, GazelOption> Chosen;
        public event Action<List<GazelMood>> Completed;

        private RectTransform _root;
        private Vector2 _rootBasePos;
        private TextMeshProUGUI _poemText;
        private TextMeshProUGUI _promptText;
        private readonly Button[] _buttons = new Button[4];
        private readonly TextMeshProUGUI[] _buttonLabels = new TextMeshProUGUI[4];

        private readonly List<GazelMood> _choices = new List<GazelMood>();
        private readonly List<GazelOption> _chosenOptions = new List<GazelOption>();
        private int _current;
        private bool _active;
        private float _lockTimer;
        private bool _pendingAdvance;
        private string _wrongWord;
        private float _wrongTimer;
        private float _shakeTimer;

        public bool IsActive => _active;
        public IReadOnlyList<GazelOption> ChosenOptions => _chosenOptions;

        public void Initialize(RectTransform hudRoot)
        {
            // Ahşap çerçeve
            _root = TrainingHUDBuilder.CreatePanel(
                "GazelPaperFrame",
                hudRoot,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, -14f),
                new Vector2(1060f, 800f),
                new Color(0.33f, 0.21f, 0.12f, 0.96f));
            _rootBasePos = _root.anchoredPosition;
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
                new Vector2(600f, 54f));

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
                new Vector2(960f, 480f));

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
                new Vector2(980f, 64f));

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
            _wrongWord = null;
            _wrongTimer = 0f;
            _shakeTimer = 0f;
            _active = true;
            SetVisible(true);
            RefreshButtons();
            RefreshPoem();
        }

        public void Stop()
        {
            _active = false;
        }

        private void Update()
        {
            if (_root == null) return;

            UpdateShake();

            if (_wrongTimer > 0f)
            {
                _wrongTimer -= Time.deltaTime;
                if (_wrongTimer <= 0f)
                {
                    _wrongWord = null;
                    RefreshPoem();
                }
            }

            if (!_active) return;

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

            if (Game.Locations.GameInput.OptionPressed(0)) OnOptionPressed(0);
            else if (Game.Locations.GameInput.OptionPressed(1)) OnOptionPressed(1);
            else if (Game.Locations.GameInput.OptionPressed(2)) OnOptionPressed(2);
            else if (Game.Locations.GameInput.OptionPressed(3)) OnOptionPressed(3);
        }

        private void OnOptionPressed(int index)
        {
            if (!_active || _lockTimer > 0f) return;
            if (_current < 0 || _current >= GazelData.Beyits.Length) return;

            GazelOption[] options = GazelData.Beyits[_current].Options;
            if (index < 0 || index >= options.Length) return;

            GazelOption option = options[index];
            if (option.BreaksRhyme)
            {
                _wrongWord = option.Word;
                _wrongTimer = WrongFlashDuration;
                _shakeTimer = 0.45f;
                _lockTimer = 0.6f;
                RefreshPoem();
                WrongRhyme?.Invoke(option);
                return;
            }

            _wrongWord = null;
            _wrongTimer = 0f;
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
                _active = false;
                _promptText.text = "Mürekkep kuruyor...";
                SetButtonsVisible(false);
                RefreshPoem();
                Completed?.Invoke(new List<GazelMood>(_choices));
                return;
            }

            RefreshButtons();
            RefreshPoem();
        }

        private void RefreshButtons()
        {
            if (_current >= GazelData.Beyits.Length) return;

            GazelOption[] options = GazelData.Beyits[_current].Options;
            for (int i = 0; i < _buttons.Length; i++)
            {
                bool has = i < options.Length;
                _buttons[i].gameObject.SetActive(has);
                if (has && _buttonLabels[i] != null)
                {
                    _buttonLabels[i].text = "<size=72%><color=#E8C98A>" + (i + 1) + "</color></size>   " + options[i].Word;
                }
            }
            SetButtonsInteractable(true);

            _promptText.text = "Beyit " + (_current + 1) + " / " + GazelData.Beyits.Length
                             + "  —  Boşluğa hangi kelime düşsün?  [1-4], tıkla ya da kolda yön tuşları (Yukarı, Sağ, Aşağı, Sol)\n"
                             + "<size=85%>Her kelime gönülden bir hal taşır: hüzün, özlem ya da gizli öfke.</size>";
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
                    blank = "<color=" + GazelData.MoodColorHex(chosen.Mood) + "><b>" + chosen.Word + "</b></color>";
                }
                else if (i == _current && _active)
                {
                    blank = !string.IsNullOrEmpty(_wrongWord)
                        ? "<color=#8C7F73><s>" + _wrongWord + "</s></color>"
                        : "<color=#7A2E1A><b>______</b></color>";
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

        private void UpdateShake()
        {
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float amp = 9f * Mathf.Clamp01(_shakeTimer / 0.45f);
                _root.anchoredPosition = _rootBasePos + new Vector2(Mathf.Sin(Time.time * 55f) * amp, 0f);
                if (_shakeTimer <= 0f)
                {
                    _root.anchoredPosition = _rootBasePos;
                }
            }
        }
    }
}
