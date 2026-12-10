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
            internal Slot(string name, DateTime? day, DateTime modifiedAtUtc, UnityAction open) =>
                (Name, Day, ModifiedAtUtc, Open) = (name, day, modifiedAtUtc, open);
        }

        private readonly GameObject root;
        private readonly RectTransform content;
        private readonly ScrollRect scroll;
        private readonly Button prototype, confirm;
        private readonly Text preview;
        private readonly string rowName;
        private readonly List<Button> rows = new();
        private IReadOnlyList<Slot> entries = Array.Empty<Slot>();
        private int selected = -1;
        private const float RowHeight = 50f;

        internal LegacyOpeningTitleSaves(Transform parent, Font font, string title, string rowName,
            string confirmName, string cancelName, UnityAction cancel = null)
        {
            this.rowName = rowName;
            root = Instantiate("Title/saves", parent, title, font);
            root.AddComponent<Image>().color = Color.clear;
            var panel = root.transform.Find("Animation");
            panel.localScale = Vector3.one;
            panel.Find("Title/Text_Name").GetComponent<Text>().text = "\u8f7d\u5165\u6e38\u620f";
            panel.Find("Info/title").GetComponent<Text>().text = "\u5b58\u6863\u9884\u89c8";
            Bind(panel, "Buttons/Button_Cloud", "Unavailable Career Cloud Saves", null);
            panel.Find("Buttons/Button_LocalOpen").gameObject.SetActive(false);
            panel.Find("InputFieldName").gameObject.SetActive(false);
            panel.Find("Button_Save").gameObject.SetActive(false);
            panel.Find("Button_Delete").gameObject.SetActive(false);
            panel.Find("Info/cloud").gameObject.SetActive(false);
            Bind(panel, "Button_Cancel", cancelName, () => { Hide(); cancel?.Invoke(); });
            confirm = Bind(panel, "Button_Load", confirmName, () =>
            {
                if (selected < 0)
                    return;
                var open = entries[selected].Open;
                Hide();
                open?.Invoke();
            });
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
            prototype.transform.Find("BtnDelete").gameObject.SetActive(false);
            prototype.gameObject.SetActive(false);
            Hide();
        }

        internal void Show(IReadOnlyList<Slot> slots)
        {
            entries = slots;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            for (int index = 0; index < slots.Count; index++)
            {
                if (index == rows.Count)
                    AddRow(index);
                var entry = slots[index];
                var row = rows[index];
                row.interactable = entry.Open != null;
                var label = row.GetComponentInChildren<Text>(true);
                label.text = entry.Day is DateTime date ? $"{entry.Name}   {date:yyyy-MM-dd}" :
                    $"{entry.Name}   \u65e0\u6cd5\u8bfb\u53d6";
                row.gameObject.SetActive(true);
            }
            for (int index = slots.Count; index < rows.Count; index++)
                rows[index].gameObject.SetActive(false);

            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(scroll.viewport.rect.height, entries.Count * RowHeight));
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
            scroll.StopMovement();
            Select(-1);
        }

        internal void Hide() => root.SetActive(false);

        private void AddRow(int index)
        {
            var row = Object.Instantiate(prototype, content, false);
            row.name = $"{rowName} {index}";
            row.onClick.RemoveAllListeners();
            row.onClick.AddListener(() => Select(index));
            var rect = (RectTransform)row.transform;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1);
            rect.sizeDelta = new Vector2(0, RowHeight);
            rect.anchoredPosition = new Vector2(0, -index * RowHeight);
            row.targetGraphic.raycastTarget = true;
            row.GetComponentInChildren<Text>(true).supportRichText = false;
            rows.Add(row);
        }

        private void Select(int index)
        {
            if (selected >= 0 && selected < rows.Count)
                rows[selected].targetGraphic.color = prototype.targetGraphic.color;
            selected = index;
            confirm.interactable = selected >= 0 && entries[selected].Open != null;
            if (selected < 0)
            {
                preview.text = "\u9009\u62e9\u4e00\u4e2a\u5b58\u6863";
                return;
            }

            rows[selected].targetGraphic.color = new Color32(70, 124, 175, 200);
            var entry = entries[selected];
            preview.text = $"{entry.Name}\n\n\u6e38\u620f\u65e5\u671f  {entry.Day:yyyy-MM-dd}\n" +
                           $"\u4fee\u6539\u65f6\u95f4  {entry.ModifiedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
        }
    }
}
