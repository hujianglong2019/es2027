using System;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;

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
        private readonly Button confirm, cancel, billButton;
        private readonly Text forecast, billLabel, closeLabel, healthLabel, cancelLabel;
        private readonly Text[] headers;
        internal event Action<LegacyOpeningFacilityMaintenance.Statement> BillRequested;
        private readonly Text[][] cells;
        private readonly Button[] actions;
        private readonly Text[] actionLabels;
        private readonly Action<string> placeOrder;
        private LegacyOpeningLeague league;
        private DateTime day;
        private string selected;
        private bool planningRehab;
        private readonly Button rehab;
        private readonly Text rehabLabel;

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
                new Vector2(660, 42), new Vector2(-224, 274));
            trainingEffect = Label(card, font, "Training Room Effect", string.Empty, 17,
                new Vector2(625, 28), new Vector2(-242, 234));
            trainingEffect.color = MutedText;
            forecast = Label(card, font, "Upkeep Forecast", string.Empty, 18,
                new Vector2(480, 28), new Vector2(318, 234));
            forecast.alignment = TextAnchor.MiddleRight;
            (_, closeLabel) = CreateButton(card, font, "Close Facility", "", new Vector2(90, 40), new Vector2(513, 277), close);
            (_, healthLabel) = CreateButton(card, font, "Open Club Health", "", new Vector2(112, 40), new Vector2(403, 277), openHealth);
            (billButton, billLabel) = CreateButton(card, font, "Open Maintenance Bill", "", new Vector2(224, 40),
                new Vector2(223, 277), OpenBill);
            headers = AddRow(card, font, "Facility Header", 197, true, new string[ColumnX.Length]);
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
            notice = Label(card, font, "Facility Status", string.Empty, 18, new Vector2(830, 60),
                new Vector2(-139, -280));
            notice.color = MutedText;
            (rehab, rehabLabel) = CreateButton(card, font, "Plan Rehab Center", "", new Vector2(250, 42),
                new Vector2(425, -280), ShowRehabPlan);
            (cancel, cancelLabel) = CreateButton(card, font, "Cancel Construction Quote", "", new Vector2(100, 42),
                new Vector2(338, -280), () => Select(null));
            (confirm, confirmLabel) = CreateButton(card, font, "Confirm Construction", string.Empty,
                new Vector2(155, 42), new Vector2(480, -280), Confirm);
            root.SetActive(false);
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date;
            planningRehab = false;
            selected = null;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Refresh();
        }

        internal void Close() => root.SetActive(false);

        private void OpenBill()
        {
            if (IsOpen && league.FacilityMaintenance.LatestBill(day) is { } bill)
                BillRequested?.Invoke(bill);
        }

        internal Step[] TutorialSteps() => new[]
        {
            new Step(LegacyTitleGameSettings.Localize("最近有选手向我反映，希望能提升俱乐部的设施水平，改善训练和生活条件。",
                "Some players have asked for better facilities to improve their training and living conditions.")),
            new Step(LegacyTitleGameSettings.Localize("这就需要您来使用俱乐部建设功能了。",
                "You can make those improvements in the facilities menu.")),
            new Step(LegacyTitleGameSettings.Localize("我们可以花费一定的资金来升级或新建俱乐部设施。",
                "Spend club funds to build or upgrade facilities."),
                actions.FirstOrDefault(button => button.gameObject.activeInHierarchy)?.transform as RectTransform ?? cells[0][3].rectTransform),
            new Step(LegacyTitleGameSettings.Localize("不同的设施有着不同的功能，有些能提升选手特训效果，有些能开放新的游戏功能。",
                "Some facilities boost training results. Others unlock new activities."), trainingEffect.rectTransform),
            new Step(LegacyTitleGameSettings.Localize("房间的日常维护也要花钱。每月 15 日按已建成的房间等级计费，基地免收维护费。",
                "Room upkeep is billed on the 15th based on completed levels. The base is exempt."), cells[1][2].rectTransform)
        };

        internal void Refresh(DateTime date)
        {
            day = date;
            Refresh();
        }

        private void Refresh()
        {
            var construction = league.Construction;
            bool needsCenter = !league.Injuries.HasTreatmentRoom;
            planningRehab &= needsCenter;
            var plan = planningRehab ? construction.RehabPlan(day) : default;
            if (planningRehab)
                selected = construction.Active == null && plan.Next != null && construction.GetQuote(plan.Next).IsAvailable
                    ? plan.Next : null;
            int baseLevel = construction.GetLevel(LegacyOpeningFacilityCatalog.Home);
            title.text = Localize($"俱乐部建设 · 基地 {baseLevel} 级 · 资金 {Currency(league.Balance)}",
                $"Facilities · Base Lv. {baseLevel} · Funds {Currency(league.Balance)}");
            closeLabel.text = Localize("关闭", "Close");
            healthLabel.text = Localize("选手状态", "Health");
            cancelLabel.text = Localize("取消", "Cancel");
            headers[0].text = Localize("设施", "Facility");
            headers[1].text = Localize("当前等级", "Level");
            headers[2].text = Localize("每月维护费", "Monthly upkeep");
            headers[3].text = Localize("下级费用 / 工期", "Cost / duration");
            headers[4].text = Localize("建设条件", "Requirements and effects");
            var bill = league.FacilityMaintenance.LatestBill(day);
            billButton.gameObject.SetActive(bill != null);
            if (bill != null)
            {
                bool auto = league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMaintenanceFee);
                string action = bill.IsPaid ? Localize("已付回执 ", "Paid bill ") :
                    auto ? Localize("打开即付 ", "Open & pay ") : Localize("查看待付 ", "Bill due ");
                billLabel.text = action + Currency(bill.Amount);
            }
            int trainingLevel = construction.GetLevel(LegacyOpeningFacilityCatalog.TrainingRoom);
            var currentEffect = construction.GetTrainingEffect(trainingLevel);
            var nextEffect = construction.GetTrainingEffect(trainingLevel + 1);
            trainingEffect.text = Localize("训练房结业加成 · 当前 ", "Training bonus · Now ") + FormatEffect(currentEffect);
            if (nextEffect.Chance > 0f)
                trainingEffect.text += Localize(" · 下一级 ", " · Next ") + FormatEffect(nextEffect);
            for (int i = 0; i < cells.Length; i++)
            {
                var id = LegacyOpeningFacilityCatalog.Rooms[i].Id;
                int level = construction.GetLevel(id);
                var quote = construction.GetQuote(id);
                var project = construction.Active;
                cells[i][0].text = LegacyOpeningFacilityCatalog.DisplayName(id);
                cells[i][1].text = level == 0 ? Localize("未建造", "Not built") : Localize($"{level} 级", $"Lv. {level}");
                cells[i][2].text = LegacyOpeningFacilityMaintenance.IsBillableRoom(id)
                    ? Currency(construction.MonthlyFee(id)) : Localize("免收", "Exempt");
                cells[i][3].text = quote.Level == 0 ? "—" : $"{Currency(quote.Terms.Price)} / {Duration(quote.Terms.Days)}";
                cells[i][4].text = project?.Quote.RoomId == id ? Localize("施工中 · 剩余 ", "Time left · ") + Duration((project.CompletionDay - day.Date).Days) :
                    !quote.IsAvailable ? quote.Requirement : level > 0 ? Localize($"可升级至 {quote.Level} 级", $"Upgrade to Lv. {quote.Level}") : Localize("满足建造条件", "Ready to build");
                bool preview = level == 0 || project?.Quote.RoomId == id || (selected == id && quote.IsAvailable);
                string effect = RoomEffect(construction, id, preview ? quote.Level : level);
                if (!string.IsNullOrEmpty(effect))
                    cells[i][4].text += "\n" + (preview ? Localize("建成后", "On completion") : Localize("当前", "Now")) + " · " + effect;
                cells[i][4].fontSize = string.IsNullOrEmpty(effect) ? 20 : 17;
                actionLabels[i].text = level == 0 ? Localize("建造", "Build") : Localize("升级", "Upgrade");
                actions[i].gameObject.SetActive(quote.Level > 0);
                actions[i].interactable = quote.IsAvailable;
            }

            rehab.gameObject.SetActive(needsCenter && !planningRehab && selected == null);
            rehabLabel.text = Localize("康复中心建设计划", "Plan rehab center");
            confirm.gameObject.SetActive(false);
            cancel.gameObject.SetActive(false);
            if (selected != null)
            {
                var quote = construction.GetQuote(selected);
                if (quote.IsAvailable)
                {
                    ShowForecast(quote);
                    string name = LegacyOpeningFacilityCatalog.DisplayName(selected);
                    string price = Currency(quote.Terms.Price);
                    string balance = Currency(league.Balance - quote.Terms.Price);
                    string date = FormatDate(day.Date.AddDays(quote.Terms.Days));
                    string fee = Currency(LegacyOpeningFacilityMaintenance.RoomFee(selected, quote.Terms.MonthlyFee));
                    notice.text = Localize($"{name} {quote.Level} 级 · 立即扣款 {price} · 扣后余额 {balance}\n预计 {date} 完工 · 完工后该设施每月维护费 {fee}",
                        $"{name} Lv. {quote.Level} · Pay {price} now · Balance after payment {balance}\nCompletion {date} · Monthly upkeep for this facility {fee}");
                    if (planningRehab)
                        notice.text += "\n" + RehabEstimate(plan.Remaining, plan.Earliest);
                    confirmLabel.text = quote.Level == 1 ? Localize("确认建造", "Confirm build") : Localize("确认升级", "Confirm upgrade");
                    cancel.gameObject.SetActive(true);
                    confirm.gameObject.SetActive(true);
                    return;
                }
                selected = null;
            }
            ShowForecast(null);
            if (planningRehab)
            {
                cancel.gameObject.SetActive(true);
                if (construction.Active is { } building)
                {
                    string roomName = LegacyOpeningFacilityCatalog.DisplayName(building.Quote.RoomId);
                    string due = FormatDate(building.CompletionDay);
                    notice.text = Localize($"{roomName}施工中 · {due} 完工后再查看计划",
                        $"{roomName} under construction · Check again on {due}");
                }
                else
                {
                    var blocked = construction.GetQuote(plan.Next);
                    notice.text = LegacyOpeningFacilityCatalog.DisplayName(plan.Next) + " · " +
                        Currency(blocked.Terms.Price) + " · " + blocked.Requirement;
                }
                notice.text += "\n" + RehabEstimate(plan.Remaining, plan.Earliest);
                return;
            }
            if (construction.Active is { } active)
            {
                string room = LegacyOpeningFacilityCatalog.DisplayName(active.Quote.RoomId);
                string date = FormatDate(active.CompletionDay);
                string fee = Currency(LegacyOpeningFacilityMaintenance.RoomFee(active.Quote.RoomId, active.Quote.Terms.MonthlyFee));
                notice.text = Localize($"{room}施工中 · 预计 {date} 完工 · 完工后每月维护费 {fee}",
                    $"{room} under construction · Due {date} · Monthly upkeep on completion {fee}");
            }
            else if (construction.LastCompleted is { } completed)
                notice.text = $"{FormatDate(completed.CompletionDay)} · {LegacyOpeningFacilityCatalog.DisplayName(completed.Quote.RoomId)} " +
                    Localize($"{completed.Quote.Level} 级已完工", $"Lv. {completed.Quote.Level} completed");
            else
                notice.text = Localize("选择设施查看报价。每月 15 日按当天完工后的等级计费。", "Select a project for a quote. Upkeep includes rooms completed on the 15th.");
        }

        private void ShowForecast(LegacyOpeningConstruction.Quote? proposal)
        {
            var estimate = league.FacilityMaintenance.Forecast(day, proposal);
            forecast.text = estimate is { } next
                ? (proposal.HasValue ? Localize("下单后预计总维护费", "If ordered · Est. upkeep") : Localize("预计总维护费", "Est. upkeep")) +
                    $" · {FormatDate(next.Day)} · {Currency(next.Amount)}"
                : Localize("维护费邮件已关闭，不出新账单", "Upkeep mail off · No new bills");
        }

        private static string RoomEffect(LegacyOpeningConstruction construction, string id, int level)
        {
            if (level == 0)
                return null;
            var (chance, gain) = construction.RoomEffect(id, level);
            return id switch
            {
                "BedRoom" => Localize($"{chance:0%} 概率积累 {gain:0.#} 点耐力恢复", $"{chance:0%} chance to bank {gain:0.#} stamina"),
                "EntertainmentRoom" => Localize($"{chance:0%} 概率触发调解保护，{gain:0%} 免于生气", $"{chance:0%} trigger, then {gain:0%} to avoid anger"),
                "Gym" => Localize($"{chance:0%} 概率增加 {gain:0%} 胜场涨粉", $"{chance:0%} chance of +{gain:0%} fans on wins"),
                "DiningRoom" => Localize($"获胜时 {chance:0%} 概率增加 {gain:0.#} 点士气", $"Win: {chance:0%} chance of +{gain:0.#} morale"),
                "HealthCenter" => Localize($"耐力不高于 3 时 {chance:0%} 概率多恢复 {(int)gain} 点", $"Stamina ≤ 3: {chance:0%} chance of +{(int)gain}"),
                "PeripheralProducts" => EndorsementSlots(LegacyOpeningEndorsements.SlotLevels.Count(required => required <= level)),
                "Media" => Localize("本级无额外数值加成", "No stat bonus at this level"),
                _ => null
            };
        }

        internal void ShowRehabPlan()
        {
            if (!IsOpen || league.Injuries.HasTreatmentRoom)
                return;
            planningRehab = true;
            Refresh();
        }

        private static string RehabEstimate(long remaining, DateTime earliest)
        {
            string cost = Currency(remaining);
            string date = FormatDate(earliest);
            return Localize($"康复中心含前置 · 尚需建设费 {cost} · 连续施工最早 {date} 完工",
                $"Rehab incl. prerequisites · Build costs left {cost} · Earliest finish {date}");
        }

        private void Select(string id)
        {
            planningRehab = false;
            selected = id;
            Refresh();
        }

        private void Confirm()
        {
            if (selected == null)
                return;
            string id = selected;
            selected = null;
            planningRehab = false;
            placeOrder(id);
            Refresh();
        }

        private static string Currency(long amount) => LegacyTitleGameSettings.FormatMoney(amount);
        private static string Duration(int days) => Localize($"{days} 天", days == 1 ? "1 day" : $"{days} days");
        private static string EndorsementSlots(int count) =>
            Localize($"允许 {count} 项代言", count == 1 ? "1 endorsement slot" : $"{count} endorsement slots");
        private static string FormatEffect(LegacyOpeningFacilityCatalog.TrainingEffect effect) =>
            Localize($"{effect.Chance:0%} 概率追加 {effect.Growth:0%} 的训练增长",
                $"{effect.Chance:0%} chance of +{effect.Growth:0%} growth");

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
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Math.Min(size, 13);
            label.resizeTextMaxSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            label.text = value ?? string.Empty;
            return label;
        }
    }
}
