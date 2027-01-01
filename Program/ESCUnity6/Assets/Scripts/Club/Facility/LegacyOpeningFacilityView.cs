using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Catalog = ESportsClub.Club.LegacyOpeningFacilityCatalog;
using Menu = ESportsClub.Club.LegacyOpeningCareerMenu;
using Step = ESportsClub.Club.LegacyManagerTutorialOverlay.Step;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFacilityView
    {
        private readonly GameObject root, confirmation;
        private readonly Transform card, expensePane, expenseRow;
        private readonly Font font;
        private readonly Text title, notice, forecast, confirmLabel, cancelLabel, quoteTitle, afterPayment;
        private readonly Button confirm, billButton, rehab;
        private readonly Text billLabel, healthLabel, rehabLabel;
        private readonly Action<string> placeOrder;
        private readonly Dictionary<string, RectTransform> navigation = new();
        private readonly Dictionary<string, Transform> pages = new();
        private readonly List<RectTransform> roster = new();
        private readonly Transform basePanel;
        private LegacyOpeningLeague league;
        private DateTime day;
        private string current, selected;
        private bool planningRehab;
        private GameObject rehabNotice;
        private long reviewedBalance;
        private int reviewedLevel;
        private DateTime reviewedDay;

        internal bool IsOpen => root.activeInHierarchy;
        internal event Action<LegacyOpeningFacilityMaintenance.Statement> BillRequested;

        internal LegacyOpeningFacilityView(Transform parent, Font font, Action close, Action<string> placeOrder, Action openHealth)
        {
            this.font = font;
            this.placeOrder = placeOrder;
            var overlay = Place("Facility Management", parent, Vector2.zero, Vector2.zero);
            root = overlay.gameObject;
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            root.AddComponent<Image>().color = Color.clear;
            LegacyOpeningHomeView.FitPageBackdrop(root.GetComponent<Image>());

            card = Menu.Instantiate("UI/Club/facility_navigation", overlay, "Facility Details", font).transform;
            card.Find("Tutorial").gameObject.SetActive(false);
            var shell = Menu.Instantiate("UI/Club/business_publicity_shell", card, "UICenter", font).transform;
            shell.SetAsFirstSibling();
            shell.localPosition = Vector3.zero;
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            shell.Find("TabsBg").gameObject.SetActive(false);
            Menu.Bind(shell, "Btn_Close", "Close Facility", () => close());
            title = Copy(shell, "Title/Text");
            InitNavigation();

            foreach (var item in Catalog.Rooms)
            {
                string id = item.Id;
                var (prefab, section) = Panel(id);
                var page = (RectTransform)Menu.Instantiate("UI/Club/facility_" + prefab, card, "Facility " + id, font).transform;
                page.anchoredPosition = new Vector2(0, -27.788f);
                foreach (var label in page.GetComponentsInChildren<Text>(true))
                    Fit(label);
                Transform body = section == null ? page : page.Find(section);
                foreach (Transform child in page)
                    if (section != null)
                        child.gameObject.SetActive(child == body);
                body.Find("Info/Desc Pro")?.gameObject.SetActive(false);
                pages.Add(id, body);
                foreach (string path in new[] { "LevelUp/BtnBuild", "LevelUp/BtnLevelUp" })
                {
                    var order = body.Find(path);
                    if (order == null)
                        continue;
                    var button = order.GetComponent<Button>();
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => Select(id));
                }
                page.gameObject.SetActive(false);
            }
            basePanel = pages[Catalog.Home];

            // Keep the advisory and billing actions in the unused portion of the center title bar.
            forecast = Label(card, font, "Upkeep Forecast", "", 17, new Vector2(337, 38), new Vector2(-124, 404));
            (billButton, billLabel) = CreateButton(card, font, "Open Maintenance Bill", "", new Vector2(162, 31),
                new Vector2(126, 404), OpenBill);
            (rehab, rehabLabel) = CreateButton(card, font, "Plan Rehab Center", "", new Vector2(150, 31),
                new Vector2(292, 404), ShowRehabPlan);
            (_, healthLabel) = CreateButton(card, font, "Open Club Health", "", new Vector2(87, 31),
                new Vector2(420, 404), openHealth);

            // UIFinanceExpense covers the entire canvas, including the room navigation outside UICenter.
            var cover = Place("Facility Quote", card, overlay.rect.size, -((RectTransform)card).anchoredPosition);
            confirmation = cover.gameObject;
            var expense = Menu.Instantiate("UI/Club/health_treatment_expense", cover, "Animation", font).transform;
            expensePane = expense.Find("Panel");
            expenseRow = expensePane.Find("detailMultiple/Scroll View/Viewport/Content/detailDouble");
            quoteTitle = Copy(expensePane, "title");
            var pane = (RectTransform)expensePane;
            var actions = Place("btn", expense, pane.sizeDelta, pane.anchoredPosition);
            var cancel = Menu.Bind(pane, "btnCancel", "Cancel Construction Quote", Cancel);
            confirm = Menu.Bind(pane, "btnConfirm", "Confirm Construction", Confirm);
            cancel.transform.SetParent(actions, false);
            confirm.transform.SetParent(actions, false);
            cancelLabel = Copy(cancel.transform, "Text");
            confirmLabel = Copy(confirm.transform, "Text");
            foreach (var label in expense.GetComponentsInChildren<Text>(true))
            {
                label.supportRichText = false;
                Fit(label);
            }
            notice = Label(expense, font, "Facility Status", "", 17, new Vector2(443, 109), new Vector2(-186, -10));
            afterPayment = Label(expensePane, font, "Construction Balance", "", 20,
                new Vector2(337, 38), new Vector2(241, -38));
            afterPayment.alignment = TextAnchor.MiddleCenter;
            expense.gameObject.SetActive(false);
            confirmation.SetActive(false);
            root.SetActive(false);
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            league = state;
            day = date;
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            OpenRoom(Catalog.Home);
        }

        private void OpenRoom(string room)
        {
            current = room;
            selected = null;
            planningRehab = false;
            foreach (var item in pages)
                Page(item.Key).gameObject.SetActive(item.Key == current);
            Refresh();
        }

        private Transform Page(string id) => Panel(id).Section == null ? pages[id] : pages[id].parent;

        internal void Close()
        {
            confirmation.SetActive(false);
            root.SetActive(false);
        }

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
                navigation["BedRoom"]),
            new Step(LegacyTitleGameSettings.Localize("不同的设施有着不同的功能，有些能提升选手特训效果，有些能开放新的游戏功能。",
                "Some facilities boost training results. Others unlock new activities."), navigation[Catalog.TrainingRoom]),
            new Step(LegacyTitleGameSettings.Localize("房间的日常维护也要花钱。每月 15 日按已建成的房间等级计费，基地免收维护费。",
                "Room upkeep is billed on the 15th based on completed levels. The base is exempt."), (RectTransform)basePanel.Find("RoomList/Bg/Text (2)"))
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
                selected = construction.Active == null && plan.Next != null && construction.GetQuote(plan.Next).CanReview
                    ? plan.Next : null;

            title.text = Catalog.DisplayName(current);
            healthLabel.text = Localize("选手状态", "Health");
            cancelLabel.text = Localize("取消", "Cancel");
            var bill = league.FacilityMaintenance.LatestBill(day);
            billButton.gameObject.SetActive(bill != null);
            if (bill != null)
            {
                bool auto = league.Settings.IsEmailAutoConfirmed(LegacyOpeningSettings.EmailType.FinanceMaintenanceFee);
                string action = bill.IsPaid ? Localize("已付回执 ", "Paid bill ") :
                    auto ? Localize("打开即付 ", "Open & pay ") : Localize("查看待付 ", "Bill due ");
                billLabel.text = action + Currency(bill.Amount);
            }
            rehab.gameObject.SetActive(needsCenter);
            rehabLabel.text = Localize("康复中心建设计划", "Rehab plan");
            RefreshNavigation(construction);
            RefreshRoom(construction);
            confirm.gameObject.SetActive(false);
            expensePane.parent.gameObject.SetActive(false);
            rehabNotice?.SetActive(false);
            confirmation.SetActive(false);
            ((RectTransform)confirmation.transform).sizeDelta = ((RectTransform)root.transform).rect.size;
            if (selected != null)
            {
                var quote = construction.GetQuote(selected);
                if (quote.CanReview)
                {
                    ShowForecast(quote);
                    reviewedBalance = league.Balance;
                    reviewedDay = day;
                    reviewedLevel = quote.Level;
                    string name = Catalog.DisplayName(selected);
                    long remaining = reviewedBalance - quote.Terms.Price;
                    string date = FormatDate(day.Date.AddDays(quote.Terms.Days));
                    string fee = Currency(LegacyOpeningFacilityMaintenance.RoomFee(selected, quote.Terms.MonthlyFee));
                    quoteTitle.text = quote.Level == 1 ? Localize($"建造{name}", $"Build {name}") :
                        Localize($"{name} · 升至 {quote.Level} 级", $"{name} · Upgrade to level {quote.Level}");
                    Copy(expenseRow, "name").text = quote.Level == 1 ? Localize($"建造{name}", $"Build {name}") :
                        Localize($"升级{name}", $"Upgrade {name}");
                    Copy(expenseRow, "cost").text = Copy(expensePane, "total/cost").text = Currency(-quote.Terms.Price);
                    Copy(expensePane, "current/finance").text = Currency(reviewedBalance);
                    afterPayment.text = quote.IsAvailable
                        ? Localize($"扣后余额 {Currency(remaining)}", $"Remaining funds {Currency(remaining)}")
                        : Localize($"资金不足，还差 {Currency(-remaining)}", $"Insufficient funds · Short by {Currency(-remaining)}");
                    afterPayment.color = quote.IsAvailable ? Color.white : new Color32(255, 172, 118, 255);
                    notice.text = Localize($"预计 {date} 完工 · 每月维护费 {fee}", $"Due {date} · Monthly upkeep {fee}") +
                        "\n" + forecast.text;
                    if (planningRehab)
                        notice.text += "\n" + RehabEstimate(plan.Remaining, plan.Earliest);
                    confirmLabel.text = quote.Level == 1 ? Localize("确认建造", "Confirm build") : Localize("确认升级", "Confirm upgrade");
                    confirm.interactable = quote.IsAvailable;
                    confirm.gameObject.SetActive(true);
                    confirmation.SetActive(true);
                    LegacyOpeningExpenseDialog.Show(expensePane);
                    return;
                }
                selected = null;
            }

            ShowForecast(null);
            if (planningRehab)
            {
                if (rehabNotice == null)
                {
                    rehabNotice = Menu.Instantiate("Title/dialog", confirmation.transform, "Rehab Construction Plan", font);
                    var shade = rehabNotice.GetComponent<Image>();
                    shade.enabled = shade.raycastTarget = true;
                    shade.color = new Color(0, 0, 0, .48f);
                    var box = rehabNotice.transform.Find("Animation");
                    box.Find("btn/btnCancel").gameObject.SetActive(false);
                    var close = Menu.Bind(box, "btn/btnConfirm", "Cancel Construction Quote", Cancel);
                    ((RectTransform)close.transform).anchoredPosition = Vector2.zero;
                    foreach (var text in rehabNotice.GetComponentsInChildren<Text>(true)) Fit(text);
                }
                var dialog = rehabNotice.transform.Find("Animation");
                Copy(dialog, "title").text = rehabLabel.text;
                Copy(dialog, "btn/Cancel Construction Quote/Text").text = Localize("关闭", "Close");
                var message = Copy(dialog, "content");
                rehabNotice.SetActive(true);
                confirmation.SetActive(true);
                if (construction.Active is { } building)
                {
                    string roomName = Catalog.DisplayName(building.Quote.RoomId);
                    string due = FormatDate(building.CompletionDay);
                    message.text = Localize($"{roomName}施工中 · {due} 完工后再查看计划",
                        $"{roomName} under construction · Check again on {due}");
                }
                else if (plan.Next != null)
                {
                    var blocked = construction.GetQuote(plan.Next);
                    message.text = Catalog.DisplayName(plan.Next) + " · " + Currency(blocked.Terms.Price) + " · " + blocked.Requirement;
                }
                else
                    message.text = string.Empty;
                message.text += "\n" + RehabEstimate(plan.Remaining, plan.Earliest);
            }
        }

        private void Cancel()
        {
            planningRehab = false;
            selected = null;
            Refresh();
        }

        private void ShowForecast(LegacyOpeningConstruction.Quote? proposal)
        {
            var estimate = league.FacilityMaintenance.Forecast(day, proposal);
            forecast.text = estimate is { } next
                ? (proposal.HasValue ? Localize("下单后预计总维护费", "If ordered · Est. upkeep") : Localize("预计总维护费", "Est. upkeep")) +
                    $" · {FormatDate(next.Day)} · {Currency(next.Amount)}"
                : Localize("维护费邮件已关闭，不出新账单", "Upkeep mail off · No new bills");
        }

        internal void ShowRehabPlan()
        {
            if (!IsOpen || league.Injuries.HasTreatmentRoom)
                return;
            OpenRoom(league.Construction.RehabPlan(day).Next ?? "HealthCenter");
            planningRehab = true;
            Refresh();
        }

        private static string RehabEstimate(long remaining, DateTime earliest)
        {
            string cost = Currency(remaining);
            string date = FormatDate(earliest);
            return Localize($"康复中心含前置 · 尚需建设费 {cost}\n连续施工最早 {date} 完工",
                $"Rehab incl. prerequisites · Build costs left {cost} · Earliest finish {date}");
        }

        private void Select(string id)
        {
            if (!IsOpen || id != current || confirmation.activeSelf || !league.Construction.GetQuote(id).CanReview)
                return;
            planningRehab = false;
            selected = id;
            Refresh();
        }

        private void Confirm()
        {
            if (!IsOpen || !confirm.isActiveAndEnabled || !confirm.IsInteractable() || selected == null)
                return;
            var quote = league.Construction.GetQuote(selected);
            if (!quote.IsAvailable || quote.Level != reviewedLevel || reviewedDay != day || reviewedBalance != league.Balance)
            {
                Refresh();
                return;
            }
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

        private static (Button Button, Text Label) CreateButton(Transform parent, Font font, string name, string text,
            Vector2 size, Vector2 position, Action click)
        {
            var rect = Place(name, parent, size, position);
            var background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(0.31f, 0.33f, 0.44f, .72f);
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
