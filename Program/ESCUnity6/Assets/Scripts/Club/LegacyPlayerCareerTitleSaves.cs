using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using Entry = ESportsClub.Club.LegacyPlayerCareerStore.Entry;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerTitleSaves
    {
        private const int OriginalSlotCount = 20;
        private const float RowStride = 155f;
        private const string LoadCaption = "\u8f7d\u5165\u6e38\u620f";
        private const string Weekdays = "\u65e5\u4e00\u4e8c\u4e09\u56db\u4e94\u516d";

        private readonly GameObject root, confirmation;
        private readonly ScrollRect scroll;
        private readonly Button prototype, confirm;
        private readonly List<Button> rows = new();
        private IReadOnlyList<Entry> entries;
        private Action<Entry> open;
        private int selected;

        internal LegacyPlayerCareerTitleSaves(Transform parent, Font font)
        {
            root = Instantiate("Title/story-saves", parent, "Player Career Title Saves", font);
            var container = (RectTransform)root.transform;
            container.anchorMin = Vector2.zero;
            container.anchorMax = Vector2.one;
            container.sizeDelta = Vector2.zero;
            container.Find("Bg/Title").GetComponent<Text>().text = LoadCaption;

            var panel = Instantiate("Title/story-save-panel", container, "Original Story Save Cards", font).transform;
            panel.Find("Pool/Title").GetComponent<Text>().text = "\u9009\u62e9\u5b58\u6863";
            panel.Find("Btn/BtnDelete").gameObject.SetActive(false);
            var cancel = Bind(panel, "Btn/BtnBack", "Cancel Player Career Title Load", Hide);
            cancel.gameObject.SetActive(true);
            cancel.transform.Find("Text")
                .GetComponent<Text>().text = "\u53d6\u6d88";
            confirm = Bind(panel, "Btn/BtnConfirm", "Confirm Player Career Title Load", ShowConfirmation);
            confirm.transform.Find("Text").GetComponent<Text>().text = "\u786e\u5b9a";

            scroll = panel.Find("Pool/Saves").GetComponent<ScrollRect>();
            foreach (var layout in scroll.content.GetComponents<LayoutGroup>())
                layout.enabled = false;
            prototype = scroll.content.Find("Item").GetComponent<Button>();
            prototype.gameObject.SetActive(false);

            confirmation = Instantiate("Title/dialog", container, "Player Career Load Confirmation", font);
            confirmation.GetComponent<Image>().enabled = true;
            confirmation.GetComponent<CanvasRenderer>().cullTransparentMesh = false;
            var dialog = confirmation.transform.Find("Animation");
            dialog.Find("title").GetComponent<Text>().text = LoadCaption;
            dialog.Find("content").GetComponent<Text>().text = "\u662f\u5426\u8f7d\u5165\u6e38\u620f\uff1f";
            Bind(dialog, "btn/btnCancel", "Cancel Player Career Save Confirmation", () => confirmation.SetActive(false));
            Bind(dialog, "btn/btnConfirm", "Load Selected Player Career", OpenSelected);
            Hide();
        }

        internal void Show(IReadOnlyList<Entry> slots, Action<Entry> openSlot)
        {
            entries = slots;
            open = openSlot;
            root.transform.SetAsLastSibling();
            confirmation.SetActive(false);
            root.SetActive(true);
            int count = Math.Max(OriginalSlotCount, entries.Count);
            int latest = -1;
            for (int index = 0; index < count; index++)
            {
                if (index == rows.Count)
                    AddRow(index);
                var entry = index < entries.Count ? entries[index] : null;
                BindRow(rows[index], entry, index);
                if (latest < 0 && entry?.Checkpoint.HasValue == true)
                    latest = index;
            }
            for (int index = count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, count * RowStride);
            scroll.content.anchoredPosition = Vector2.zero;
            scroll.StopMovement();
            selected = -1;
            Select(latest);
        }

        internal void Hide()
        {
            confirmation.SetActive(false);
            root.SetActive(false);
            open = null;
        }

        private void AddRow(int index)
        {
            var row = Object.Instantiate(prototype, scroll.content, false);
            row.name = $"Player Career Title Save Slot {index}";
            row.onClick.RemoveAllListeners();
            row.onClick.AddListener(() =>
            {
                if (selected == index)
                    ShowConfirmation();
                else
                    Select(index);
            });
            row.targetGraphic.raycastTarget = true;
            row.transform.Find("select").GetComponent<Image>().raycastTarget = false;
            var rect = (RectTransform)row.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -index * RowStride);
            rows.Add(row);
        }

        private static void BindRow(Button row, Entry entry, int index)
        {
            var data = entry?.Checkpoint;
            var card = row.transform.Find("Panel");
            card.gameObject.SetActive(data.HasValue);
            row.transform.Find("No").gameObject.SetActive(!data.HasValue);
            row.transform.Find("select").gameObject.SetActive(false);
            var number = row.transform.Find("Number/Text").GetComponent<Text>();
            number.horizontalOverflow = HorizontalWrapMode.Overflow;
            number.text = $"NO.{index + 1}";
            row.interactable = data.HasValue;
            row.gameObject.SetActive(true);
            if (data is not { } save)
            {
                row.transform.Find("No/Text").GetComponent<Text>().text =
                    entry == null ? "\u65e0\u5b58\u6863" : "\u65e0\u6cd5\u8bfb\u53d6";
                return;
            }

            DateTime day = LegacyPlayerCareer.DateFor(save.node);
            Set("Text", day.ToString("MM/dd"));
            Set("Text (1)", "\u661f\u671f" + Weekdays[(int)day.DayOfWeek]);
            Set("Text (2)", day == LegacyPlayerCareer.Original.Starts || LegacyPlayerCareer.IsEvening(save.node)
                ? "\u665a\u4e0a" : LegacyPlayerCareer.IsAfternoon(save.node) ? "\u4e2d\u5348" : "\u4e0a\u5348");
            Set("Text (3)", save.nickname);
            Set("Text (4)", $"LV {LegacyPlayerCareer.Original.roles[save.position].level}");
            Set("Text (5)/Text (6)", entry.Modified.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            card.Find("Mod").gameObject.SetActive(false);

            void Set(string path, string text)
            {
                var label = card.Find(path).GetComponent<Text>();
                label.supportRichText = false;
                label.text = text;
            }
        }

        private void Select(int index)
        {
            if (selected >= 0)
                rows[selected].transform.Find("select").gameObject.SetActive(false);
            selected = index;
            if (selected >= 0)
                rows[selected].transform.Find("select").gameObject.SetActive(true);
            confirm.gameObject.SetActive(selected >= 0);
        }

        private void ShowConfirmation()
        {
            if (selected >= 0)
                confirmation.SetActive(true);
        }

        private void OpenSelected()
        {
            if (selected < 0 || open == null)
                return;
            var callback = open;
            var entry = entries[selected];
            Hide();
            callback(entry);
        }
    }
}
