using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.MainMenu
{
    /// <summary>
    /// Kayıt yuvaları listesi. İki kipte çalışır:
    ///   Load: otomatik kayıt + 3 elle kayıt; her satırda [Yükle] [Sil] (ana menüdeki "Kayıtlı Oyunlar").
    ///   Save: 3 elle kayıt; her satırda [Kaydet] [Sil] (duraklatma menüsündeki "Kaydet").
    /// </summary>
    public class SaveSlotsPanel
    {
        public enum Mode { Load, Save }

        private class Row
        {
            public int Slot;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Info;
            public TextMeshProUGUI Date;
            public MenuButton Primary;
            public MenuButton Delete;
        }

        private readonly Mode _mode;
        private readonly RectTransform _root;
        private readonly ConfirmDialog _confirm;
        private readonly List<Row> _rows = new List<Row>();
        private readonly MenuButton _back;
        private readonly TextMeshProUGUI _status;
        private readonly Func<int> _currentStep;
        private readonly Action _onBack;
        private readonly Action _onSaved;
        private readonly Action<int> _onLoad;

        public bool IsOpen => _root.gameObject.activeSelf;

        /// <param name="currentStep">Save kipinde kaydedilecek adım (yoksa -1).</param>
        /// <param name="onLoad">Load kipinde yuva seçilince çağrılır (ör. kararma + yükleme); verilmezse doğrudan yüklenir.</param>
        public SaveSlotsPanel(Transform parent, Mode mode, ConfirmDialog confirm, Action onBack,
            Func<int> currentStep = null, Action onSaved = null, Action<int> onLoad = null)
        {
            _mode = mode;
            _onLoad = onLoad;
            _confirm = confirm;
            _onBack = onBack;
            _currentStep = currentStep;
            _onSaved = onSaved;

            _root = MenuUi.Card(parent, mode == Mode.Load ? "SavedGamesPanel" : "SaveToSlotPanel", 1060f, 52, 40, 16f);

            TextMeshProUGUI title = MenuUi.Text(_root, "Title", mode == Mode.Load ? "Kayıtlı Oyunlar" : "Oyunu Kaydet",
                46f, FontStyles.Normal, MenuUi.Gold, TextAlignmentOptions.Center);
            title.characterSpacing = 6f;
            MenuUi.Ornament(_root, "Ornament", 520f);

            int first = mode == Mode.Load ? StorySave.AutoSlot : 1;
            for (int slot = first; slot <= StorySave.ManualSlotCount; slot++)
            {
                _rows.Add(BuildRow(slot));
            }

            _status = MenuUi.Text(_root, "Status", "", 22f, FontStyles.Italic, MenuUi.Muted, TextAlignmentOptions.Center);
            _status.gameObject.AddComponent<LayoutElement>().minHeight = 30f;

            RectTransform backRow = MenuUi.Rect(_root, "BackRow");
            HorizontalLayoutGroup h = backRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = false;
            h.childControlHeight = false;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            backRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
            _back = MenuUi.Button(backRow, "Back", "Geri", 300f, 60f, 26f, () => _onBack?.Invoke());

            _root.gameObject.SetActive(false);
        }

        private Row BuildRow(int slot)
        {
            Row row = new Row { Slot = slot };

            RectTransform rt = MenuUi.Rect(_root, "Slot_" + slot);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(MenuUi.InkSoft.r, MenuUi.InkSoft.g, MenuUi.InkSoft.b, 0.85f);
            bg.raycastTarget = false;
            HorizontalLayoutGroup h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(26, 18, 12, 12);
            h.spacing = 16f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            LayoutElement rle = rt.gameObject.AddComponent<LayoutElement>();
            rle.minHeight = 104f;
            rle.preferredHeight = 104f;

            RectTransform texts = MenuUi.Rect(rt, "Texts");
            VerticalLayoutGroup v = texts.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 2f;
            v.childAlignment = TextAnchor.MiddleLeft;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            LayoutElement tle = texts.gameObject.AddComponent<LayoutElement>();
            tle.flexibleWidth = 1f;
            tle.minWidth = 400f;

            row.Name = MenuUi.Text(texts, "Name", StorySave.SlotName(slot).ToUpperInvariant(), 18f, FontStyles.Bold,
                MenuUi.GoldDim, TextAlignmentOptions.Left);
            row.Name.characterSpacing = 5f;
            row.Info = MenuUi.Text(texts, "Info", "", 27f, FontStyles.Normal, MenuUi.Parchment, TextAlignmentOptions.Left);
            row.Info.textWrappingMode = TextWrappingModes.NoWrap;
            row.Info.overflowMode = TextOverflowModes.Ellipsis;
            row.Date = MenuUi.Text(texts, "Date", "", 19f, FontStyles.Italic, MenuUi.Muted, TextAlignmentOptions.Left);

            int captured = slot;
            row.Primary = MenuUi.Button(rt, "Primary", _mode == Mode.Load ? "Yükle" : "Kaydet", 190f, 58f, 25f,
                () => OnPrimary(captured));
            row.Delete = MenuUi.Button(rt, "Delete", "Sil", 120f, 58f, 25f, () => OnDelete(captured));
            return row;
        }

        public void Open()
        {
            _status.text = string.Empty;
            _root.gameObject.SetActive(true);
            Refresh();
            SelectDefault();
        }

        public void Close()
        {
            _root.gameObject.SetActive(false);
        }

        public void Tick()
        {
            if (IsOpen && (_confirm == null || !_confirm.IsOpen)) MenuUi.KeepSelection(DefaultSelectable());
        }

        public void Refresh()
        {
            // Sunum modunda kayıtlar değişmez: Kaydet ve Sil pasif (Yükle çalışır).
            bool presenting = StorySave.SavingDisabled;
            bool canSave = !presenting && _mode == Mode.Save && _currentStep != null && _currentStep() >= 0;
            if (presenting && string.IsNullOrEmpty(_status.text)) _status.text = StorySave.SavingDisabledNote;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                StorySaveData data = StorySave.Read(row.Slot);
                bool has = data != null;
                row.Info.text = has ? StorySave.Describe(data) : "Boş";
                row.Info.color = has ? MenuUi.Parchment : MenuUi.Muted;
                string date = StorySave.DateText(data);
                if (has && _mode == Mode.Load && !StorySave.CanLoad(data)) date += "   (bu adım artık yok)";
                row.Date.text = date;
                row.Date.gameObject.SetActive(!string.IsNullOrEmpty(date));

                if (_mode == Mode.Load) row.Primary.SetInteractable(StorySave.CanLoad(data));
                else row.Primary.SetInteractable(canSave);
                row.Delete.SetInteractable(has && !presenting);
            }

            List<Selectable[]> grid = new List<Selectable[]>();
            for (int i = 0; i < _rows.Count; i++)
            {
                grid.Add(new Selectable[] { _rows[i].Primary.Button, _rows[i].Delete.Button });
            }
            grid.Add(new Selectable[] { _back.Button });
            MenuUi.WireGrid(grid);
        }

        private Selectable DefaultSelectable()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (MenuUi.IsUsable(_rows[i].Primary.Button)) return _rows[i].Primary.Button;
            }
            return _back.Button;
        }

        private void SelectDefault()
        {
            MenuUi.Select(DefaultSelectable());
        }

        private void OnPrimary(int slot)
        {
            if (_mode == Mode.Load)
            {
                if (!StorySave.CanLoad(StorySave.Read(slot)))
                {
                    _status.text = "Bu kayıt yüklenemedi.";
                    Refresh();
                    return;
                }
                if (_onLoad != null) _onLoad(slot);
                else if (!StorySave.Load(slot)) _status.text = "Bu kayıt yüklenemedi.";
                return;
            }

            int step = _currentStep != null ? _currentStep() : -1;
            if (step < 0)
            {
                _status.text = "Bu sahne hikâyenin bir parçası değil; kaydedilemez.";
                return;
            }

            StorySaveData existing = StorySave.Read(slot);
            if (existing != null && _confirm != null)
            {
                _confirm.Show(StorySave.SlotName(slot) + " doludur:\n<i>" + StorySave.Describe(existing) +
                              "</i>\nÜzerine yazılsın mı?", "Üzerine Yaz", "Vazgeç", () => DoSave(slot, step));
            }
            else
            {
                DoSave(slot, step);
            }
        }

        private void DoSave(int slot, int step)
        {
            bool ok = StorySave.Write(slot, step);
            _status.text = ok ? StorySave.SlotName(slot) + " kaydedildi."
                : StorySave.SavingDisabled ? StorySave.SavingDisabledNote : "Kayıt yazılamadı.";
            Refresh();
            if (ok) _onSaved?.Invoke();
        }

        private void OnDelete(int slot)
        {
            StorySaveData existing = StorySave.Read(slot);
            if (existing == null) return;
            Action doDelete = () =>
            {
                bool ok = StorySave.Delete(slot);
                _status.text = ok ? StorySave.SlotName(slot) + " silindi."
                    : StorySave.SavingDisabled ? StorySave.SavingDisabledNote : "Kayıt silinemedi.";
                Refresh();
                SelectDefault();
            };
            if (_confirm != null)
            {
                _confirm.Show(StorySave.SlotName(slot) + " silinsin mi?\n<i>" + StorySave.Describe(existing) + "</i>",
                    "Sil", "Vazgeç", doDelete);
            }
            else
            {
                doDelete();
            }
        }
    }
}
