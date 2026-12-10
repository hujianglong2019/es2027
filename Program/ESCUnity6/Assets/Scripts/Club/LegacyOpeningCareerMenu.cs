using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Entry = ESportsClub.Club.LegacyOpeningCareerLibrary.Entry;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCareerMenu
    {
        private readonly RectTransform root, slotPanel;
        private readonly Button resume, load, previous, next, confirmLoad;
        private readonly Button[] rows = new Button[6];
        private readonly Text[] details = new Text[6];
        private readonly Text notice;
        private readonly UnityAction<string> open;
        private IReadOnlyList<Entry> entries = Array.Empty<Entry>();
        private Entry selected;
        private int page;

        internal LegacyOpeningCareerMenu(Transform parent, Font font, UnityAction newGame,
            UnityAction<string> open, UnityAction playerCareer)
        {
            this.open = open;
            root = Rect("Career Menu", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(0.045f, 0.065f, 0.10f, 1f);
            var titlePanel = Rect("Career Menu Actions", root, new Vector2(0.08f, 0.15f), new Vector2(0.36f, 0.86f));
            Label("Career Title", titlePanel, font, "ES 2027", 54, new Vector2(0, 0.79f),
                new Vector2(1, 0.99f), TextAnchor.MiddleLeft);
            resume = AddButton("Continue Latest Career", titlePanel, font, "继续俱乐部生涯", new Vector2(0, 0.62f),
                new Vector2(1, 0.74f), Continue);
            AddButton("New Career", titlePanel, font, "新建俱乐部", new Vector2(0, 0.47f),
                new Vector2(1, 0.59f), newGame);
            load = AddButton("Open Career Slots", titlePanel, font, "读取俱乐部存档", new Vector2(0, 0.32f),
                new Vector2(1, 0.44f), ShowSlots);
            AddButton("Open Player Career", titlePanel, font, "选手生涯", new Vector2(0, 0.17f),
                new Vector2(1, 0.29f), playerCareer);
            AddButton("Exit Career Game", titlePanel, font, "退出游戏", new Vector2(0, 0.02f),
                new Vector2(1, 0.14f), Application.Quit);

            slotPanel = Rect("Career Save Slots", root, new Vector2(0.43f, 0.12f), new Vector2(0.92f, 0.87f));
            slotPanel.gameObject.AddComponent<Image>().color = new Color(0.09f, 0.15f, 0.23f);
            Label("Career Save Heading", slotPanel, font, "本地存档", 27, new Vector2(0.06f, 0.86f),
                new Vector2(0.95f, 0.98f), TextAnchor.MiddleLeft);
            for (int i = 0; i < rows.Length; i++)
            {
                int slot = i;
                float height = 0.83f - i * 0.117f;
                rows[i] = AddButton($"Career Save Slot {i}", slotPanel, font, "", new Vector2(0.06f, height - 0.10f),
                    new Vector2(0.94f, height), () => OpenSlot(slot));
                details[i] = rows[i].GetComponentInChildren<Text>(true);
            }
            previous = AddButton("Previous Career Slots", slotPanel, font, "上一页", new Vector2(0.06f, 0.035f),
                new Vector2(0.27f, 0.12f), () => { page--; RefreshSlots(); });
            next = AddButton("Next Career Slots", slotPanel, font, "下一页", new Vector2(0.30f, 0.035f),
                new Vector2(0.51f, 0.12f), () => { page++; RefreshSlots(); });
            confirmLoad = AddButton("Confirm Career Load", slotPanel, font, "载入所选存档", new Vector2(0.55f, 0.035f),
                new Vector2(0.94f, 0.12f), () =>
                {
                    if (selected?.Available == true)
                        open(selected.FileName);
                });
            notice = Label("Career Menu Notice", root, font, "", 20, new Vector2(0.08f, 0.045f),
                new Vector2(0.92f, 0.12f), TextAnchor.MiddleLeft);
            Hide();
        }

        internal void Show(IReadOnlyList<Entry> slots, string message = "")
        {
            entries = slots;
            selected = null;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            slotPanel.gameObject.SetActive(false);
            notice.text = message;
            resume.interactable = entries.Any(item => item.Available);
            load.interactable = entries.Count != 0;
        }

        internal void Hide() => root.gameObject.SetActive(false);

        private void Continue()
        {
            var latest = entries.FirstOrDefault(item => item.Available);
            if (latest != null)
                open(latest.FileName);
        }

        private void ShowSlots()
        {
            page = 0;
            selected = null;
            slotPanel.gameObject.SetActive(true);
            RefreshSlots();
        }

        private void OpenSlot(int index)
        {
            var item = entries.ElementAtOrDefault(page * rows.Length + index);
            if (item?.Available == true)
            {
                selected = item;
                RefreshSlots();
            }
        }

        private void RefreshSlots()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                var item = entries.ElementAtOrDefault(page * rows.Length + i);
                rows[i].gameObject.SetActive(item != null);
                if (item == null)
                    continue;
                rows[i].interactable = item.Available;
                string prefix = item == selected ? "✓ " : "";
                details[i].text = item.Day is DateTime date ? $"{prefix}{item.Club}   {date:yyyy-MM-dd}" : $"{item.Club}   无法读取";
            }
            previous.interactable = page > 0;
            next.interactable = (page + 1) * rows.Length < entries.Count;
            confirmLoad.interactable = selected?.Available == true;
        }
    }
}
