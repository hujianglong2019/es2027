using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFacilityView
    {
        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.23f, 1f);
        private static readonly Color MutedText = new(0.71f, 0.79f, 0.87f, 1f);
        private static readonly float[] ColumnX = { -472, -320, -165, 0, 273 };
        private static readonly float[] ColumnWidth = { 148, 126, 150, 165, 330 };

        private readonly GameObject root;
        private readonly Text title, trainingEffect, notice, confirmLabel;
        private readonly Button confirm;
        private readonly Text[][] cells;
        private readonly Button[] actions;
        private readonly Text[] actionLabels;
        private readonly Action<string> placeOrder;
        private LegacyOpeningLeague league;
        private DateTime day;
        private string selected;

        internal bool IsOpen => root.activeInHierarchy;

        internal LegacyOpeningFacilityView(Transform parent, Font font, Action close, Action<string> placeOrder, Action openHealth)
        {
            this.placeOrder = placeOrder;
            var overlay = Place("Facility Management", parent, Vector2.zero, Vector2.zero);
            root = overlay.gameObject;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            root.AddComponent<Image>().color = new Color(0.035f, 0.05f, 0.08f, 0.74f);

            var card = Place("Facility Details", overlay, new Vector2(1200, 648), Vector2.zero);
            card.gameObject.AddComponent<Image>().color = PanelColor;
            title = Label(card, font, "Facility Title", string.Empty, 28,
                new Vector2(900, 42), new Vector2(-104, 274));
            trainingEffect = Label(card, font, "Training Room Effect", string.Empty, 17,
                new Vector2(900, 25), new Vector2(-104, 234));
            trainingEffect.color = MutedText;

            CreateButton(card, font, "Close Facility", "关闭", new Vector2(90, 42), new Vector2(513, 264), close);
            CreateButton(card, font, "Open Club Health", "选手状态", new Vector2(112, 42), new Vector2(403, 264), openHealth);

            AddRow(card, font, "Facility Header", 197, true, "设施", "当前等级", "每月维护费", "下级费用 / 工期", "建设条件");
            int count = LegacyOpeningFacilityCatalog.Rooms.Length;
            cells = new Text[count][];
            actions = new Button[count];
            actionLabels = new Text[count];
            for (int i = 0; i < count; i++)
            {
                string id = LegacyOpeningFacilityCatalog.Rooms[i].Id;
                float y = 145 - i * 46;
                cells[i] = AddRow(card, font, "Facility Row " + i, y, false, new string[ColumnX.Length]);
                (actions[i], actionLabels[i]) = CreateButton(card, font, "Order " + id, string.Empty,
                    new Vector2(90, 35), new Vector2(513, y), () => Select(id));
            }
            notice = Label(card, font, "Facility Status", string.Empty, 19, new Vector2(902, 42),
                new Vector2(-98, -280));
            notice.color = MutedText;
            (confirm, confirmLabel) = CreateButton(card, font, "Confirm Construction", string.Empty,
                new Vector2(155, 42), new Vector2(480, -280), Confirm);
            root.SetActive(false);
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date;
            selected = null;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Refresh();
        }

        internal void Close() => root.SetActive(false);

        internal void Refresh(DateTime date)
        {
            day = date;
            Refresh();
        }

        private void Refresh()
        {
            var construction = league.Construction;
            int baseLevel = construction.GetLevel(LegacyOpeningFacilityCatalog.Home);
            title.text = $"俱乐部建设 · 基地 {baseLevel} 级 · 资金 {Currency(league.Balance)}";
            int trainingLevel = construction.GetLevel(LegacyOpeningFacilityCatalog.TrainingRoom);
            var currentEffect = construction.GetTrainingEffect(trainingLevel);
            var nextEffect = construction.GetTrainingEffect(trainingLevel + 1);
            trainingEffect.text = $"训练房结业加成 · 当前 {FormatEffect(currentEffect)}";
            if (nextEffect.Chance > 0f)
                trainingEffect.text += $" · 下一级 {FormatEffect(nextEffect)}";
            for (int i = 0; i < cells.Length; i++)
            {
                var (id, name) = LegacyOpeningFacilityCatalog.Rooms[i];
                int level = construction.GetLevel(id);
                var quote = construction.GetQuote(id);
                var project = construction.Active;
                cells[i][0].text = name;
                cells[i][1].text = level == 0 ? "未建造" : $"{level} 级";
                cells[i][2].text = Currency(construction.MonthlyFee(id));
                cells[i][3].text = quote.Level == 0 ? "—" : $"{Currency(quote.Terms.Price)} / {quote.Terms.Days} 天";
                cells[i][4].text = project?.Quote.RoomId == id ? $"施工中 · 剩余 {(project.CompletionDay - day.Date).Days} 天" :
                    !quote.IsAvailable ? quote.Requirement : level > 0 ? $"可升级至 {quote.Level} 级" : "满足建造条件";
                string effect = RoomEffect(construction, id, level > 0 ? level : quote.Level);
                if (!string.IsNullOrEmpty(effect))
                    cells[i][4].text += $"\n{(level > 0 ? "当前" : "建成后")} · {effect}";
                cells[i][4].fontSize = string.IsNullOrEmpty(effect) ? 20 : 17;
                actionLabels[i].text = level == 0 ? "建造" : "升级";
                actions[i].gameObject.SetActive(quote.Level > 0);
                actions[i].interactable = quote.IsAvailable;
            }

            confirm.gameObject.SetActive(false);
            if (selected != null)
            {
                var quote = construction.GetQuote(selected);
                if (quote.IsAvailable)
                {
                    string verb = quote.Level == 1 ? "建造" : "升级";
                    string name = LegacyOpeningFacilityCatalog.Name(selected);
                    notice.text = $"{verb}{name}至 {quote.Level} 级 · {Currency(quote.Terms.Price)} · {quote.Terms.Days} 天";
                    confirmLabel.text = "确认" + verb;
                    confirm.gameObject.SetActive(true);
                    return;
                }
                selected = null;
            }
            if (construction.Active is { } active)
                notice.text = $"施工中：{LegacyOpeningFacilityCatalog.Name(active.Quote.RoomId)} · 预计 {Date(active.CompletionDay)} 完工";
            else if (construction.LastCompleted is { } completed)
                notice.text = $"{Date(completed.CompletionDay)} · {LegacyOpeningFacilityCatalog.Name(completed.Quote.RoomId)} {completed.Quote.Level} 级已完工";
            else
                notice.text = "选择设施可查看并确认建设订单。";
        }

        private static string RoomEffect(LegacyOpeningConstruction construction, string id, int level)
        {
            if (level == 0)
                return null;
            var (chance, gain) = construction.RoomEffect(id, level);
            return id switch
            {
                "BedRoom" => $"{chance:0%} 概率积累 {gain:0.#} 点耐力恢复",
                "EntertainmentRoom" => $"{chance:0%} 概率触发 {gain:0%} 调解保护",
                "Gym" => $"{chance:0%} 概率增加 {gain:0%} 胜场涨粉",
                "DiningRoom" => $"{chance:0%} 概率增加 {gain:0.#} 点士气",
                "HealthCenter" => $"低耐力时 {chance:0%} 概率多恢复 {gain:0.#} 点",
                "PeripheralProducts" => $"允许 {LegacyOpeningEndorsements.SlotLevels.Count(required => required <= level)} 项代言",
                "Media" => "本级无额外数值加成",
                _ => null
            };
        }

        private void Select(string id)
        {
            selected = id;
            Refresh();
        }

        private void Confirm()
        {
            if (selected == null)
                return;
            string id = selected;
            selected = null;
            placeOrder(id);
            Refresh();
        }

        private static string Currency(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
        private static string Date(DateTime date) => date.ToString("M 月 d 日", CultureInfo.InvariantCulture);
        private static string FormatEffect(LegacyOpeningFacilityCatalog.TrainingEffect effect) =>
            $"{effect.Chance:0%} 概率追加 {effect.Growth:0%} 的训练增长";

        private static Text[] AddRow(Transform parent, Font font, string name, float y, bool header, params string[] columns)
        {
            var row = Place(name, parent, new Vector2(1130, 42), new Vector2(0, y));
            if (header)
                row.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.22f, 0.32f, 1f);
            var labels = new Text[columns.Length];
            for (int i = 0; i < columns.Length; i++)
            {
                labels[i] = Label(row, font, "Facility Cell", columns[i], header ? 18 : 20,
                    new Vector2(ColumnWidth[i], 40), new Vector2(ColumnX[i], 0));
                if (header)
                    labels[i].color = MutedText;
            }
            return labels;
        }

        private static (Button Button, Text Label) CreateButton(Transform parent, Font font, string name, string text,
            Vector2 size, Vector2 position, Action click)
        {
            var rect = Place(name, parent, size, position);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(0.19f, 0.28f, 0.40f, 1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => click());
            var label = Label(rect, font, name + " Label", text, 18, size, Vector2.zero);
            label.alignment = TextAnchor.MiddleCenter;
            return (button, label);
        }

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
            label.text = value ?? string.Empty;
            return label;
        }
    }
}
