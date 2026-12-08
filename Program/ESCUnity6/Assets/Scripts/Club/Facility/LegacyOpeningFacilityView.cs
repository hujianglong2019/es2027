using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFacilityView
    {
        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.23f, 1f);
        private static readonly Color MutedText = new(0.71f, 0.79f, 0.87f, 1f);
        private static readonly float[] ColumnX = { -410, -260, -105, 55, 312 };
        private static readonly float[] ColumnWidth = { 160, 130, 150, 165, 310 };
        private readonly GameObject root;

        internal bool IsOpen => root.activeInHierarchy;

        internal LegacyOpeningFacilityView(Transform parent, Font font, Action close)
        {
            var rooms = LegacyOpeningFacilityCatalog.LoadOpeningRooms();
            var overlay = Place("Facility Management", parent, Vector2.zero, Vector2.zero);
            root = overlay.gameObject;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            root.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.74f);

            var card = Place("Facility Details", overlay, new Vector2(1070, 648), Vector2.zero);
            card.gameObject.AddComponent<Image>().color = PanelColor;
            Label(card, font, "Facility Title", $"俱乐部建设 · 基地 {rooms[0].Level} 级", 28,
                new Vector2(450, 48), new Vector2(-270, 264));

            var closeRect = Place("Close Facility", card, new Vector2(90, 42), new Vector2(448, 264));
            var background = closeRect.gameObject.AddComponent<Image>();
            background.color = new Color(0.19f, 0.28f, 0.40f, 1f);
            var button = closeRect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => close());
            Label(closeRect, font, "Close Label", "关闭", 18, new Vector2(90, 42), Vector2.zero).alignment =
                TextAnchor.MiddleCenter;

            AddRow(card, font, "Facility Header", 197, true, "设施", "当前等级", "每月维护费", "下级费用 / 工期", "建设条件");
            for (int i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                string level = room.Level == 0 ? "未建造" : $"{room.Level} 级";
                string next = room.NextLevel == 0 ? "—" : $"{Currency(room.NextCost)} / {room.NextDays} 天";
                AddRow(card, font, "Facility Row " + i, 145 - i * 46, false,
                    room.Title, level, Currency(room.MonthlyFee), next, room.Requirement);
            }
            Label(card, font, "Facility Mode", "开局设施与建设费用预览", 18, new Vector2(500, 36),
                new Vector2(-244, -280)).color = MutedText;
            root.SetActive(false);
        }

        internal void Show()
        {
            root.transform.SetAsLastSibling();
            root.SetActive(true);
        }

        internal void Close() => root.SetActive(false);

        private static void AddRow(Transform parent, Font font, string name, float y, bool header, params string[] columns)
        {
            var row = Place(name, parent, new Vector2(1000, 42), new Vector2(0, y));
            if (header)
                row.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.22f, 0.32f, 1f);
            for (int i = 0; i < columns.Length; i++)
            {
                var label = Label(row, font, "Facility Cell", columns[i], header ? 18 : 20,
                    new Vector2(ColumnWidth[i], 40), new Vector2(ColumnX[i], 0));
                if (header)
                    label.color = MutedText;
            }
        }

        private static string Currency(long amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);

        private static RectTransform Place(string name, Transform parent, Vector2 size, Vector2 position)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Text Label(Transform parent, Font font, string name, string value, int size,
            Vector2 bounds, Vector2 position)
        {
            var label = Place(name, parent, bounds, position).gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = new Color(0.93f, 0.96f, 1f, 1f);
            label.alignment = TextAnchor.MiddleLeft;
            label.supportRichText = false;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }
    }
}
