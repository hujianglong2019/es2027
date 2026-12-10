using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTitleSaves
    {
        internal readonly struct Slot
        {
            internal readonly string Name;
            internal readonly DateTime? Day;
            internal readonly DateTime ModifiedAtUtc;
            internal readonly UnityAction Open;
            internal readonly Func<bool> Delete, Overwrite;
            internal readonly bool Automatic;

            internal Slot(string name, DateTime? day, DateTime modifiedAtUtc, UnityAction open,
                Func<bool> delete = null, Func<bool> overwrite = null, bool automatic = false) =>
                (Name, Day, ModifiedAtUtc, Open, Delete, Overwrite, Automatic) =
                (name, day, modifiedAtUtc, open, delete, overwrite, automatic);
        }

        private const float RowHeight = 50f;
        private readonly GameObject root, dialog;
        private readonly RectTransform content;
        private readonly ScrollRect scroll;
        private readonly Button prototype, confirm, save, delete, openDirectory;
        private readonly InputField nameInput;
        private readonly Text preview, heading, dialogTitle, dialogContent;
        private readonly string rowName;
        private readonly List<(Button Row, Button Delete)> rows = new();
        private IReadOnlyList<Slot> entries = Array.Empty<Slot>();
        private Func<IReadOnlyList<Slot>> refresh;
        private Func<string, bool> create;
        private Action confirmed;
        private bool needsLoadConfirmation;
        private int selected = -1;

        internal LegacyOpeningTitleSaves(Transform parent, Font font, string title, string rowName,
            string confirmName, string cancelName, UnityAction cancel = null)
        {
            this.rowName = rowName;
            root = Instantiate("Title/saves", parent, title, font);
            root.AddComponent<Image>().color = Color.clear;
            root.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            var panel = root.transform.Find("Animation");
            panel.localScale = Vector3.one;
            heading = panel.Find("Title/Text_Name").GetComponent<Text>();
            panel.Find("Info/title").GetComponent<Text>().text = "\u5b58\u6863\u9884\u89c8";
            Bind(panel, "Buttons/Button_Cloud", "Unavailable Career Cloud Saves", null);
            openDirectory = Bind(panel, "Buttons/Button_LocalOpen", "Open Manager Local Save Folder", null);
            panel.Find("Info/cloud").gameObject.SetActive(false);
            nameInput = panel.Find("InputFieldName").GetComponent<InputField>();
            nameInput.gameObject.name = "Manager Save Name";
            nameInput.textComponent = InputLabel("Text Area/Text", Color.white);
            var placeholder = InputLabel("Text Area/Placeholder", new Color(1f, 1f, 1f, .45f));
            placeholder.text = "\u5b58\u6863\u540d\u79f0";
            nameInput.placeholder = placeholder;
            nameInput.lineType = InputField.LineType.SingleLine;
            nameInput.onValueChanged.AddListener(text => SelectByName(LegacyOpeningCareerLibrary.CleanDisplayName(text)));
            Bind(panel, "Button_Cancel", cancelName, () => { Hide(); cancel?.Invoke(); });
            confirm = Bind(panel, "Button_Load", confirmName, LoadSelected);
            save = Bind(panel, "Button_Save", "Save Manager Career As", SaveSelected);
            delete = Bind(panel, "Button_Delete", "Delete Manager Save", () => DeleteSlot(selected));

            var info = panel.Find("Info/info");
            foreach (Transform child in info)
                child.gameObject.SetActive(false);
            preview = Label("Career Save Preview", info, font, "", 22, new Vector2(.06f, .06f),
                new Vector2(.94f, .94f), TextAnchor.MiddleLeft);
            preview.supportRichText = false;
            preview.raycastTarget = false;

            scroll = panel.Find("Scroll View").GetComponent<ScrollRect>();
            scroll.horizontal = false;
            content = scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
            if (scroll.horizontalScrollbar != null)
                scroll.horizontalScrollbar.gameObject.SetActive(false);
            prototype = scroll.transform.Find("Item").GetComponent<Button>();
            prototype.transform.Find("Type").gameObject.SetActive(false);
            prototype.gameObject.SetActive(false);

            dialog = Instantiate("Title/dialog", root.transform, "Manager Save Confirmation", font);
            dialog.GetComponent<Image>().enabled = true;
            dialog.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            var confirmation = dialog.transform.Find("Animation");
            dialogTitle = confirmation.Find("title").GetComponent<Text>();
            dialogContent = confirmation.Find("content").GetComponent<Text>();
            dialogContent.supportRichText = false;
            Bind(confirmation, "btn/btnCancel", "Cancel Manager Save Confirmation", CloseConfirmation);
            Bind(confirmation, "btn/btnConfirm", "Confirm Manager Save Operation", () =>
            {
                var action = confirmed;
                CloseConfirmation();
                action?.Invoke();
            });
            Hide();

            Text InputLabel(string path, Color color)
            {
                var target = nameInput.transform.Find(path).gameObject;
                var label = target.GetComponent<Text>() ?? target.AddComponent<Text>();
                label.font = font;
                label.fontSize = 22;
                label.alignment = TextAnchor.MiddleLeft;
                label.supportRichText = false;
                label.color = color;
                label.raycastTarget = false;
                return label;
            }
        }

        internal void Show(IReadOnlyList<Slot> slots, Func<IReadOnlyList<Slot>> reload = null,
            UnityAction browse = null, bool confirmLoad = false, Func<string, bool> newSlot = null, string suggestedName = "")
        {
            refresh = reload;
            create = newSlot;
            needsLoadConfirmation = confirmLoad;
            bool saving = newSlot != null;
            heading.text = saving ? "\u4fdd\u5b58\u6e38\u620f" : "\u8f7d\u5165\u6e38\u620f";
            confirm.gameObject.SetActive(!saving);
            save.gameObject.SetActive(saving);
            nameInput.gameObject.SetActive(saving);
            nameInput.SetTextWithoutNotify(suggestedName);
            openDirectory.gameObject.SetActive(browse != null);
            openDirectory.onClick.RemoveAllListeners();
            openDirectory.interactable = browse != null;
            if (browse != null)
                openDirectory.onClick.AddListener(browse);

            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Populate(slots);
        }

        internal void Hide()
        {
            CloseConfirmation();
            root.SetActive(false);
        }

        private void Populate(IReadOnlyList<Slot> slots)
        {
            entries = slots;
            bool allowManagement = refresh != null;
            delete.gameObject.SetActive(allowManagement);
            for (int index = 0; index < slots.Count; index++)
            {
                if (index == rows.Count)
                    AddRow(index);
                var entry = slots[index];
                var (row, remove) = rows[index];
                row.interactable = create == null ? entry.Open != null : entry.Overwrite != null;
                remove.gameObject.SetActive(entry.Delete != null);
                var type = row.transform.Find("Type").GetComponent<Text>();
                type.text = "\u81ea\u52a8\u5b58\u6863";
                type.gameObject.SetActive(entry.Automatic);
                var label = row.transform.Find("Text").GetComponent<Text>();
                label.text = entry.Day is DateTime date ? $"{entry.Name}   {date:yyyy-MM-dd}" :
                    $"{entry.Name}   \u65e0\u6cd5\u8bfb\u53d6";
                row.gameObject.SetActive(true);
            }
            for (int index = slots.Count; index < rows.Count; index++)
                rows[index].Row.gameObject.SetActive(false);

            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(scroll.viewport.rect.height, entries.Count * RowHeight));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
            scroll.StopMovement();
            if (create != null)
                SelectByName(LegacyOpeningCareerLibrary.CleanDisplayName(nameInput.text));
            else
                Select(-1);
        }

        private void AddRow(int index)
        {
            var row = Object.Instantiate(prototype, content, false);
            row.name = $"{rowName} {index}";
            row.onClick.RemoveAllListeners();
            row.onClick.AddListener(() =>
            {
                nameInput.SetTextWithoutNotify(entries[index].Name);
                Select(index);
            });
            var remove = Bind(row.transform, "BtnDelete", $"{rowName} Delete {index}", () => DeleteSlot(index));
            remove.transform.Find("Text").gameObject.SetActive(false);
            var rect = (RectTransform)row.transform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(0, RowHeight);
            rect.anchoredPosition = new Vector2(0, -index * RowHeight);
            row.targetGraphic.raycastTarget = true;
            row.transform.Find("Text").GetComponent<Text>().supportRichText = false;
            rows.Add((row, remove));
        }

        private void SelectByName(string name)
        {
            for (int index = 0; index < entries.Count; index++)
            {
                if (entries[index].Overwrite != null && string.Equals(entries[index].Name, name, StringComparison.Ordinal))
                {
                    Select(index);
                    return;
                }
            }
            Select(-1);
        }

        private void Select(int index)
        {
            if (selected >= 0 && selected < rows.Count)
                rows[selected].Row.targetGraphic.color = prototype.targetGraphic.color;
            selected = index;
            confirm.interactable = selected >= 0 && entries[selected].Open != null;
            delete.interactable = selected >= 0 && entries[selected].Delete != null;
            if (selected < 0)
            {
                preview.text = "\u9009\u62e9\u4e00\u4e2a\u5b58\u6863";
                return;
            }

            rows[selected].Row.targetGraphic.color = new Color32(70, 124, 175, 200);
            var entry = entries[selected];
            preview.text = $"{entry.Name}\n\n\u6e38\u620f\u65e5\u671f  {entry.Day:yyyy-MM-dd}\n" +
                           $"\u4fee\u6539\u65f6\u95f4  {entry.ModifiedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
        }

        private void LoadSelected()
        {
            if (selected < 0 || entries[selected].Open == null)
                return;
            var entry = entries[selected];
            if (needsLoadConfirmation)
                Confirm("\u8f7d\u5165\u6e38\u620f", $"\u8f7d\u5165 {entry.Name}\uff1f", () => entry.Open());
            else
            {
                Hide();
                entry.Open();
            }
        }

        private void SaveSelected()
        {
            if (create == null)
                return;
            if (selected >= 0 && entries[selected].Overwrite != null)
            {
                var entry = entries[selected];
                Confirm("\u66ff\u6362\u5b58\u6863", $"\u66ff\u6362 {entry.Name}\uff1f", () =>
                {
                    if (entry.Overwrite())
                        Populate(refresh());
                });
                return;
            }

            string name = LegacyOpeningCareerLibrary.CleanDisplayName(nameInput.text);
            if (create(name))
            {
                nameInput.SetTextWithoutNotify(name);
                Populate(refresh());
            }
        }

        private void DeleteSlot(int index)
        {
            if (index < 0 || entries[index].Delete == null)
                return;
            var entry = entries[index];
            Confirm("\u5220\u9664\u5b58\u6863", $"\u5220\u9664 {entry.Name}\uff1f", () =>
            {
                if (entry.Delete())
                {
                    nameInput.SetTextWithoutNotify("");
                    Populate(refresh());
                }
            });
        }

        private void Confirm(string title, string detail, Action action)
        {
            confirmed = action;
            dialogTitle.text = title;
            dialogContent.text = detail;
            dialog.SetActive(true);
        }

        private void CloseConfirmation()
        {
            confirmed = null;
            dialog.SetActive(false);
        }
    }
}
