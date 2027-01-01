using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningCareerMenu;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Product = ESportsClub.Club.LegacyOpeningEndorsements.Product;
using Payment = ESportsClub.Club.LegacyOpeningEndorsements.Payment;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningEndorsementView
    {
        private const string Path = "UI/Club/";
        private static readonly Lazy<Dictionary<int, Sprite>> Icons = new(() =>
            Resources.LoadAll<Sprite>("UI/UIPeripheralProduct/PeripheralProduct")
                .Where(sprite => int.TryParse(sprite.name, out _))
                .ToDictionary(sprite => int.Parse(sprite.name, CultureInfo.InvariantCulture)));
        private readonly Transform root, overview, overviewShell, unlock, assign, credit, creditEntry;
        private readonly ProductList unlockProducts, assignedProducts;
        private readonly Rows slots;
        private readonly Transform players;
        private readonly List<Transform> playerCards = new();
        private readonly Action changed, refreshCaptions;
        internal Text SponsorCaption { get; }
        private static string Copy(string chinese, string english) => LegacyTitleGameSettings.Localize(chinese, english);
        private static string Days(int count) => Copy($"{count}天", count == 1 ? "1 day" : $"{count} days");
        private readonly Action<Member> openPlayer;
        private readonly Button start, spend;
        private readonly Font font;
        private LegacyOpeningLeague league;
        private DateTime day;
        private Product selected, toUnlock;
        private int slot, member;
        private readonly RectTransform payments;
        private readonly Button openPayments, priorPage, nextPage, back;
        private readonly Text heading, summary, page;
        private readonly RectTransform[] paymentRows = new RectTransform[6];
        private readonly Image[] paymentIcons = new Image[6];
        private readonly Transform[] paymentOwners = new Transform[6];
        private readonly Text[] details = new Text[6];
        private Payment? reviewingPayment;
        private LegacyFormerMemberSidebar formerOwner;
        private readonly Button[] reports = new Button[6];
        private readonly Button[] repeat = new Button[6];
        private bool fromPayments, reviewingPlayer;
        private Action<bool> finishReportPlan;
        private Payment[] schedule = Array.Empty<Payment>();
        private LegacyOpeningEndorsements.Receipt focusedReport;
        private LegacyOpeningEndorsements.Plan focusedPlan;
        private int offset;
        internal event Action<Payment> ReportRequested;
        internal event Action<Member, bool> ContractRequested;

        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal RectTransform TutorialPlans => (RectTransform)overview;
        internal RectTransform TutorialUnlock => (RectTransform)overview.Find("Open Business Plan Unlock");

        internal LegacyOpeningEndorsementView(Transform parent, Font font, Action change, Action sponsors, Action publicity, Action close, Action<Member> openPlayer)
        {
            this.font = font;
            changed = change;
            this.openPlayer = openPlayer;
            var overlay = new GameObject("Original Business Endorsements", typeof(RectTransform), typeof(Image));
            root = overlay.transform;
            root.SetParent(parent, false);
            Stretch((RectTransform)root);
            overlay.GetComponent<Image>().color = Color.clear;
            Transform shell = overviewShell = Shell(root, "商务", true);
            Button sponsorTab = Bind(shell, "TabsBg/1 (0)", "Endorsement Sponsors Tab", () => sponsors());
            TextLabel(sponsorTab.transform, "Text", "赞助商");
            SponsorCaption = sponsorTab.transform.Find("Text").GetComponent<Text>();
            TextLabel(shell, "TabsBg/1 (1)/Text", "投资代言");
            Button publicityTab = Bind(shell, "TabsBg/1 (2)", "Endorsement Publicity Tab", () => publicity());
            TextLabel(publicityTab.transform, "Text", "公关推广");
            Bind(shell, "Btn_Close", "Close Business Endorsements", () => close());
            overview = Instantiate(Path + "business_endorsements", shell, "Peripheral", font).transform;
            overview.gameObject.SetActive(true);
            Button unlockButton = Bind(overview, "BtnUnLockPlan", "Open Business Plan Unlock", OpenUnlock);
            unlockButton.GetComponentInChildren<Text>(true).text = "解锁商业方案";
            var item = overview.Find("Item");
            slots = new Rows(overview, "Scroll View", "Item", 10);
            openPayments = CloneControl(unlockButton, overview, "Open Business Payments", () => ShowPayments(0));
            var shortcut = (RectTransform)openPayments.transform;
            var unlockRect = (RectTransform)unlockButton.transform;
            shortcut.sizeDelta = unlockRect.sizeDelta;
            shortcut.anchoredPosition = unlockRect.anchoredPosition - new Vector2(unlockRect.sizeDelta.x + 18, 0);

            unlock = Instantiate(Path + "business_endorsement_unlock", root, "UIFacilityPeripheralBuy", font).transform;
            Shell(unlock, "解锁商业方案", false);
            unlockProducts = new ProductList(unlock.Find("bg"), "Scroll View", RefreshUnlock);
            Button unlockBack = Bind(unlock, "bg/Btn/btnConfirm", "Close Business Plan Unlock", () => Activate(overview));
            unlockBack.GetComponentInChildren<Text>(true).text = "确认";

            assign = Instantiate(Path + "business_endorsement_assign", root, "UIFacilityPeripheralAdd", font).transform;
            Shell(assign, "商业方案", false);
            assignedProducts = new ProductList(assign.Find("bg"), "SelectPlan/Scroll View", RefreshAssign);
            players = assign.Find("bg/SelectPlan/Player/Row");
            players.GetChild(0).gameObject.SetActive(false);
            start = Bind(assign, "bg/Btn/btnConfirm", "Start Business Plan", StartPlan);
            start.GetComponentInChildren<Text>(true).text = "确认";
            var cancel = Bind(assign, "bg/Btn/btnCancel", "Cancel Business Plan", () =>
            {
                if (!assign.gameObject.activeInHierarchy)
                    return;
                if (finishReportPlan is { } resume)
                {
                    finishReportPlan = null;
                    resume(false);
                    return;
                }
                Activate(overview);
                if (fromPayments)
                    ShowPayments(offset);
            });
            cancel.GetComponentInChildren<Text>(true).text = "取消";

            credit = Instantiate(Path + "business_endorsement_credit", root, "UIFinanceExpenseCredit", font).transform;
            spend = Bind(credit, "bg/btnConfirm", "Confirm Business Plan Unlock", SpendCredit);
            var creditBack = Bind(credit, "bg/btnCancel", "Cancel Business Plan Unlock", () => credit.gameObject.SetActive(false));
            spend.GetComponentInChildren<Text>(true).text = "确认";
            var creditPanel = spend.transform.parent;
            var creditScroll = creditPanel.Find("detailMultiple/Scroll View").GetComponent<ScrollRect>();
            Stretch(creditScroll.viewport);
            creditPanel.Find("detailSingle").gameObject.SetActive(false);
            creditPanel.Find("detailDouble").gameObject.SetActive(false);
            creditPanel.Find("detailMultiple").gameObject.SetActive(true);
            var creditTemplate = creditPanel.Find("detailMultiple/detailDouble");
            creditEntry = UnityEngine.Object.Instantiate(creditTemplate, creditScroll.content, false);
            creditTemplate.gameObject.SetActive(false);
            creditEntry.gameObject.SetActive(true);
            var creditRow = (RectTransform)creditEntry;
            creditRow.anchorMin = creditRow.anchorMax = creditRow.pivot = new Vector2(0, 1);
            creditRow.anchoredPosition = Vector2.zero;
            var description = (RectTransform)creditRow.Find("name");
            description.pivot = new Vector2(0, .5f);
            description.anchoredPosition = new Vector2(11, 0);
            description.sizeDelta = new Vector2(350, 32);
            var amount = (RectTransform)creditRow.Find("cost");
            amount.pivot = new Vector2(1, .5f);
            amount.anchoredPosition = new Vector2(-6, 0);
            amount.sizeDelta = new Vector2(76, 32);
            creditScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, creditRow.rect.height);
            creditBack.GetComponentInChildren<Text>(true).text = "取消";
            payments = Rect("Business Payments", overviewShell, Vector2.zero, new Vector2(1, .93f));
            var panel = Rect("Business Payment Panel", payments, Vector2.zero, Vector2.one);
            Button PaymentButton(string name, Vector2 min, Vector2 max, UnityEngine.Events.UnityAction action)
            {
                var button = CloneControl(unlockButton, panel, name, action);
                var bounds = (RectTransform)button.transform;
                bounds.anchorMin = min;
                bounds.anchorMax = max;
                bounds.offsetMin = bounds.offsetMax = Vector2.zero;
                return button;
            }
            heading = Label("Business Payment Heading", panel, font, "", 25, new Vector2(.04f, .88f),
                new Vector2(.74f, .98f), TextAnchor.MiddleLeft);
            back = PaymentButton("Back To Business Plans", new Vector2(.76f, .89f),
                new Vector2(.96f, .97f), () => Activate(overview));
            summary = Label("Business Payment Summary", panel, font, "", 18, new Vector2(.04f, .80f),
                new Vector2(.96f, .88f), TextAnchor.MiddleLeft);
            // Reuse the product, head and action from the original plan, one row per installment.
            var paper = item.GetComponent<Image>();
            var buy = item.Find("Active/Buy/BtnBuy").GetComponent<Button>();
            for (int i = 0; i < details.Length; i++)
            {
                float top = .795f - i * .111f;
                int index = i;
                var row = paymentRows[i] = Rect($"Installment {i}", panel,
                    new Vector2(.025f, top - .105f), new Vector2(.975f, top));
                var background = row.gameObject.AddComponent<Image>();
                background.sprite = paper.sprite;
                background.color = paper.color;
                background.raycastTarget = false;
                var icon = paymentIcons[i] = UnityEngine.Object.Instantiate(
                    item.Find("Active/product/Icon").GetComponent<Image>(), row, false);
                icon.name = "Icon";
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Fit(icon.rectTransform, .01f, .105f, .075f, .895f);
                details[i] = Label($"Business Payment {i}", row, font, "", 18, new Vector2(.085f, 0),
                    new Vector2(.525f, 1), TextAnchor.MiddleLeft);
                details[i].supportRichText = false;
                details[i].resizeTextForBestFit = true;
                details[i].resizeTextMinSize = 13;
                details[i].resizeTextMaxSize = 18;
                var head = (RectTransform)UnityEngine.Object.Instantiate(item.Find("Active/head"), row, false);
                head.name = "head";
                paymentOwners[i] = head;
                head.anchorMin = head.anchorMax = new Vector2(.595f, .65f);
                head.sizeDelta = new Vector2(48, 48);
                head.anchoredPosition = Vector2.zero;
                var portrait = head.gameObject.AddComponent<Button>();
                portrait.transition = Selectable.Transition.None;
                head.Find("head").GetComponent<Image>().raycastTarget = true;
                SetClick(portrait, () => InspectPaymentOwner(index));
                Button ActionButton(string name, float left, bool report)
                {
                    var button = CloneControl(buy, row, name, () => PaymentAction(index, report));
                    Fit((RectTransform)button.transform, left, .24f, left + .153f, .76f);
                    var label = button.GetComponentInChildren<Text>(true);
                    label.font = font;
                    label.raycastTarget = false;
                    LegacyOpeningExpenseDialog.FitLine(label, 13, 18);
                    return button;
                }
                repeat[i] = ActionButton($"Repeat Business Plan {i}", .67f, false);
                reports[i] = ActionButton($"Business Report {i}", .835f, true);
            }
            priorPage = PaymentButton("Previous Business Payments", new Vector2(.04f, .04f),
                new Vector2(.24f, .12f), () => ShowPayments(offset - details.Length));
            nextPage = PaymentButton("Next Business Payments", new Vector2(.76f, .04f),
                new Vector2(.96f, .12f), () => ShowPayments(offset + details.Length));
            page = Label("Business Payment Page", panel, font, "", 18, new Vector2(.26f, .04f), new Vector2(.74f, .12f));
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root.gameObject);
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime date)
        {
            refreshCaptions();
            (league, day) = (state, date.Date);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Activate(overview);
        }

        internal void Close()
        {
            reviewingPlayer = false;
            reviewingPayment = null;
            finishReportPlan = null;
            formerOwner?.Hide();
            root.gameObject.SetActive(false);
        }

        private Transform Shell(Transform parent, string title, bool tabs)
        {
            var shell = Instantiate(Path + "business_publicity_shell", parent, "UICenter", font).transform;
            shell.SetAsFirstSibling();
            shell.gameObject.SetActive(true);
            shell.Find("Time").gameObject.SetActive(false);
            shell.Find("TabsBg").gameObject.SetActive(tabs);
            shell.Find("Btn_Close").gameObject.SetActive(tabs);
            TextLabel(shell, "Title/Text", title);
            if (tabs)
            {
                var tabBar = (RectTransform)shell.Find("TabsBg");
                tabBar.Find("1 (3)").gameObject.SetActive(false);
                tabBar.Find("1 (4)").gameObject.SetActive(false);
                AlignBusinessTab(tabBar, "1 (1)");
            }
            else
                ((RectTransform)shell).anchoredPosition = Vector2.zero;
            return shell;
        }

        private void Activate(Transform pane)
        {
            focusedReport = null;
            focusedPlan = null;
            payments.gameObject.SetActive(false);
            overview.gameObject.SetActive(pane == overview);
            overviewShell.gameObject.SetActive(pane == overview);
            unlock.gameObject.SetActive(pane == unlock);
            assign.gameObject.SetActive(pane == assign);
            credit.gameObject.SetActive(false);
            if (pane == overview)
                RefreshOverview();
        }

        private void RefreshOverview()
        {
            var business = league.Endorsements;
            schedule = business.Schedule(day);
            openPayments.gameObject.SetActive(schedule.Length != 0);
            int pending = business.Visible(day).Count(report => report.Pending);
            openPayments.GetComponentInChildren<Text>(true).text = pending == 0 ? Copy("期款明细", "Payments") :
                Copy($"期款明细 · 待领 {pending} 封", $"Payments · {pending} unclaimed");
            int unlockedCount = LegacyOpeningEndorsements.Products.Count(business.CanUnlock);
            overview.Find("Num").gameObject.SetActive(unlockedCount != 0);
            TextLabel(overview, "Num/Text", unlockedCount.ToString());
            bool ready = business.ReadyProducts.Any();
            slots.Show(LegacyOpeningEndorsements.SlotLevels.Count, (row, index) =>
            {
                var plan = business.ActiveIn(index);
                bool open = business.UnlockedSlot(index, day);
                var add = (row.Find("BtnAdd") ?? row.Find("Business Slot " + index)).GetComponent<Button>();
                add.gameObject.SetActive(open && plan == null);
                add.interactable = ready;
                add.gameObject.name = "Business Slot " + index;
                TextLabel(add.transform, "Text", Copy("暂无可用方案，请先用俱乐部信用币解锁商业方案。",
                    "No plans available. Spend club credits to unlock a plan first."));
                add.transform.Find("Text").gameObject.SetActive(!ready);
                SetClick(add, () => OpenAssign(index));
                row.Find("BtnLock").gameObject.SetActive(!open);
                TextLabel(row, "BtnLock/Text", Copy($"周边室{LegacyOpeningEndorsements.SlotLevels[index]}级解锁",
                    $"Merchandise room Lv. {LegacyOpeningEndorsements.SlotLevels[index]}"));
                row.Find("Active").gameObject.SetActive(plan != null);
                if (plan == null)
                    return;
                var card = row.Find("Active");
                PaintProduct(card, plan.Product, true);
                var cycle = card.Find("returncycle");
                var panel = cycle.Find("Panel");
                if (!panel.TryGetComponent<Button>(out var inspect))
                {
                    inspect = panel.gameObject.AddComponent<Button>();
                    inspect.targetGraphic = panel.GetComponent<Graphic>();
                }
                bool pending = schedule.Any(payment => payment.Plan == plan && payment.Report?.Pending == true);
                var action = panel.Find("Text").GetComponent<Text>();
                action.resizeTextForBestFit = true;
                action.resizeTextMinSize = 13;
                action.resizeTextMaxSize = 16;
                action.text = pending ? Copy("查看待领", "View unclaimed") : Copy("查看期款", "View payments");
                int count = plan.Product.Periods;
                TextLabel(card, "returncycle", Copy($"共 {count} 期", count == 1 ? "1 payment" : $"{count} payments"));
                SetClick(inspect, () => InspectPlan(plan));
                var progress = row.Find("Active/days/Slider");
                var fill = (RectTransform)progress.Find("sVlue");
                float elapsed = Mathf.Clamp01((day - plan.Start).Days / (float)plan.Product.Days);
                fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    ((RectTransform)progress.Find("slider (1)")).rect.width * elapsed);
                TextLabel(progress, "Text", Days(Math.Max(0, (plan.End - day).Days)));
                progress.gameObject.SetActive(true);
                row.Find("Active/days/Panel").gameObject.SetActive(false);
                var owner = league.AllPlayerMembers.FirstOrDefault(player => player.Id == plan.member);
                FillPlayer(row.Find("Active/head"), owner, font, inspect: () =>
                {
                    if (!overview.gameObject.activeInHierarchy || business.ActiveIn(index) != plan)
                        return;
                    var current = league.AllPlayerMembers.FirstOrDefault(player => player.Id == plan.member);
                    if (current != null)
                        openPlayer(current);
                });
            });
        }

        private void InspectPlan(LegacyOpeningEndorsements.Plan plan)
        {
            if (!overview.gameObject.activeInHierarchy || league.Endorsements.ActiveIn(plan.slot) != plan)
                return;
            // Schedule puts unclaimed reports before future installments. A repeated product has a new plan.
            int index = Array.FindIndex(schedule, row => row.Plan == plan);
            if (index < 0)
                return;
            focusedReport = null;
            focusedPlan = plan;
            ShowPayments(index / details.Length * details.Length);
        }

        internal void LocatePayments(LegacyOpeningEndorsements.Receipt report, Payment? original = null)
        {
            // Claiming can reorder the schedule. One report can cover multiple plans due on the same day.
            int index = original is { } payment
                ? Array.FindIndex(schedule, row => row.Report == report && row.Plan == payment.Plan && row.Number == payment.Number)
                : -1;
            focusedPlan = index >= 0 ? schedule[index].Plan : null;
            if (index < 0)
                index = Array.FindIndex(schedule, row => row.Report == report);
            if (index >= 0)
            {
                focusedReport = report;
                ShowPayments(index / details.Length * details.Length);
            }
        }

        private static void Fit(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void ShowPayments(int first)
        {
            if (first < 0 || first >= schedule.Length)
                return;
            offset = first;
            overview.gameObject.SetActive(false);
            payments.gameObject.SetActive(true);
            payments.SetAsLastSibling();
            heading.text = Copy("投资与代言 · 期款明细", "Investments and endorsements · Payments");
            back.GetComponentInChildren<Text>().text = Copy("返回方案", "Back to plans");
            bool paged = schedule.Length > details.Length;
            priorPage.gameObject.SetActive(paged);
            nextPage.gameObject.SetActive(paged);
            page.gameObject.SetActive(paged);
            priorPage.GetComponentInChildren<Text>(true).text = Copy("上一页", "Previous");
            nextPage.GetComponentInChildren<Text>(true).text = Copy("下一页", "Next");
            priorPage.interactable = offset > 0;
            nextPage.interactable = offset + details.Length < schedule.Length;
            page.text = $"{offset / details.Length + 1}/{(schedule.Length - 1) / details.Length + 1}";
            var business = league.Endorsements;
            long pending = business.Visible(day).Where(report => report.Pending).Sum(business.Total);
            bool available = business.FreeSlot(day) >= 0;
            var ready = business.ReadyProducts.ToHashSet();
            summary.text = Copy("待领合计 ", "Unclaimed ") + LegacyTitleGameSettings.FormatMoney(pending) +
                (league.Settings.IsEmailEnabled(Email.ClubEndorsementResult)
                    ? Copy(" · 同日到期的款项合并为一封报告，一次领取。", " · One report pays all installments due on the same day.")
                    : Copy(" · 报告已屏蔽，屏蔽期间到期的款项无法领取。", " · Reports disabled. Payments due while disabled cannot be claimed."));
            for (int i = 0; i < details.Length; i++)
            {
                bool visible = offset + i < schedule.Length;
                paymentRows[i].gameObject.SetActive(visible);
                if (!visible)
                    continue;
                var row = schedule[offset + i];
                var plan = row.Plan;
                var report = row.Report;
                // Keep the settlement group together. Only the originating payment gets a pointer.
                bool focused = focusedReport == null ? plan == focusedPlan : report == focusedReport;
                string marker = focused && focusedReport != null && plan == focusedPlan ? "> " : "";
                details[i].color = focused ? (Color)new Color32(166, 240, 101, 255) : Color.white;
                string owner = plan.member == 0 ? Copy("投资", "Investment") : plan.nickname;
                string status = PaymentStatus(row);
                details[i].text = $"{marker}{plan.Product.DisplayName} · {owner} · " + Copy("开始 ", "Started ") +
                    LegacyTitleGameSettings.FormatDate(plan.Start) + "\n" + Copy("到期 ", "Due ") +
                    LegacyTitleGameSettings.FormatDate(row.Due) + $" · {row.Number}/{plan.Product.Periods} · " +
                    LegacyTitleGameSettings.FormatMoney(plan.Product.Installment) + " · " + status;
                paymentIcons[i].sprite = ProductIcon(plan.Product);
                var endorser = plan.member == 0 ? null : league.FindPlayerForRecord(plan.member, day).Player;
                int index = i;
                FillPlayer(paymentOwners[i], endorser, font, inspect: () => InspectPaymentOwner(index));
                if (endorser != null)
                {
                    var name = paymentOwners[i].GetComponentsInChildren<Text>().Single(t => t.name == "name");
                    name.rectTransform.anchoredPosition = new Vector2(0, -35);
                    name.rectTransform.sizeDelta = new Vector2(128, 23);
                }
                var player = UpcomingEndorser(row);
                bool renew = player != null && league.NeedsEndorserRenewal(player.Id, row.Due);
                bool listed = player != null && league.ActiveListing(player.Id) != null;
                bool hasReportAction = report != null || renew;
                reports[i].gameObject.SetActive(hasReportAction);
                reports[i].interactable = hasReportAction;
                float left = hasReportAction ? .67f : .835f;
                Fit((RectTransform)repeat[i].transform, left, .24f, left + .153f, .76f);
                if (listed)
                {
                    SetPlanAction(repeat[i], league.OutgoingListingBlock(player, day).Length == 0,
                        Copy("撤销挂牌", "Withdraw listing"));
                }
                else
                {
                    SetRepeatStatus(repeat[i], ready.Contains(plan.Product), available);
                }
                if (!hasReportAction)
                    continue;
                reports[i].GetComponentInChildren<Text>().text = renew ? Copy("协商续约", "Negotiate") :
                    report.Pending && league.Settings.IsEmailAutoConfirmed(Email.ClubEndorsementResult)
                        ? Copy("打开即领取", "Open & collect") : Copy("查看报告", "View report");
            }
        }

        private string PaymentStatus(Payment row)
        {
            if (row.Report is { } report)
                return report.Pending ? Copy("待领取", "Unclaimed") :
                    Copy("已入账 ", "Paid ") + LegacyTitleGameSettings.FormatDate(new DateTime(report.paid));
            if (row.Cancelled)
                return Copy("离队终止", "Player left");
            if (row.Due <= day)
                return Copy("未出报告", "No report");
            var listing = league.ActiveListing(row.Plan.member);
            if (listing is { buyerId: not 0 })
                return Copy("交割后无法领取", "Sale cancels payment");
            return league.NeedsEndorserRenewal(row.Plan.member, row.Due)
                ? Copy("需先续约", "Renewal needed") : listing != null ? Copy("已挂牌", "Listed") : Copy("未到期", "Upcoming");
        }

        private Member UpcomingEndorser(Payment row) =>
            row.Report == null && row.Plan.Active && row.Due > day && row.Plan.member != 0
                ? league.AllPlayerMembers.FirstOrDefault(player => player.Id == row.Plan.member) : null;

        private void InspectPaymentOwner(int index)
        {
            if (!payments.gameObject.activeInHierarchy || offset + index >= schedule.Length)
                return;
            var row = schedule[offset + index];
            if (row.Plan.member == 0)
                return;
            var (owner, owned, _) = league.FindPlayerForRecord(row.Plan.member, day);
            if (owner == null)
                return;
            reviewingPayment = row;
            if (owned)
            {
                openPlayer(owner);
                return;
            }
            SuspendAssignment();
            formerOwner ??= new LegacyFormerMemberSidebar(root, ResumeAssignment);
            formerOwner.Show(league, day, owner);
        }

        internal void RefreshPayments()
        {
            RefreshOverview();
            ShowPayments(offset);
        }

        private void PaymentAction(int index, bool reportColumn)
        {
            if (!payments.gameObject.activeInHierarchy || offset + index >= schedule.Length)
                return;
            var row = schedule[offset + index];
            if (reportColumn && row.Report != null)
            {
                ReportRequested?.Invoke(row);
                return;
            }
            if (UpcomingEndorser(row) is { } player &&
                (reportColumn ? league.NeedsEndorserRenewal(player.Id, row.Due) : league.ActiveListing(player.Id) != null))
                ContractRequested?.Invoke(player, !reportColumn);
            else if (!reportColumn)
                RepeatPlan(index);
        }

        internal static void SetRepeatStatus(Button button, bool ready, bool available)
        {
            SetPlanAction(button, available && ready, !ready ? Copy("同款进行中", "Plan active") :
                available ? Copy("再次安排", "Plan again") : Copy("无空位", "No free slots"));
        }

        private static void SetPlanAction(Button button, bool enabled, string text)
        {
            button.interactable = enabled;
            var caption = button.GetComponentInChildren<Text>(true);
            // The original orange button darkens when disabled. Keep its explanation legible.
            caption.color = enabled ? new Color32(38, 31, 19, 255) : Color.white;
            caption.text = text;
        }

        internal bool RepeatFromReport(LegacyOpeningEndorsements.Receipt report, int index, Action<bool> finish)
        {
            int free = league.Endorsements.FreeSlot(day);
            var product = league.Endorsements.RepeatProduct(report, index, day);
            if (free < 0 || product == null)
                return false;
            OpenAssign(free, product);
            finishReportPlan = finish;
            return true;
        }

        private void RepeatPlan(int index)
        {
            if (!payments.gameObject.activeInHierarchy || offset + index >= schedule.Length)
                return;
            var product = schedule[offset + index].Plan.Product;
            int free = league.Endorsements.FreeSlot(day);
            if (free < 0 || !league.Endorsements.ReadyProducts.Contains(product))
                return;
            // The former endorser may have left. A new deal always needs an explicit player choice.
            OpenAssign(free, product);
        }

        private void OpenUnlock()
        {
            unlockProducts.Reset();
            Activate(unlock);
            RefreshUnlock();
        }

        // UIFacilityPeripheralBuy and Add enumerate the shipped Lua dictionary in this order.
        // Use it only for display. Prices, claims and saved contracts remain keyed by product ID.
        private static readonly int[] ProductOrder =
        {
            11005, 12001, 3102, 1101, 1104, 12002, 2102, 2104, 11007, 12003,
            3202, 13007, 12004, 13006, 2201, 13005, 13004, 3105, 13003, 11001,
            12005, 13002, 13001, 1103, 3101, 1203, 11006, 11002, 12006, 3103,
            3205, 3204, 3203, 2101, 2105, 11003, 12007, 3201, 2205, 2204,
            2203, 1204, 1201, 11004, 2103, 1205, 2202, 1202, 1105, 3104,
            1102
        };

        private static IEnumerable<Product> Catalog(IEnumerable<Product> products) =>
            products.OrderBy(product =>
            {
                int index = Array.IndexOf(ProductOrder, product.Id);
                return index >= 0 ? index : int.MaxValue;
            });

        private void RefreshUnlock()
        {
            unlockProducts.Show(Catalog(LegacyOpeningEndorsements.Products), (row, product) =>
            {
                var buy = row.Find("Active/Buy");
                buy.gameObject.SetActive(true);
                TextLabel(buy, "Cost/Name (4)", product.Credit.ToString());
                var button = buy.Find("BtnBuy").GetComponent<Button>();
                bool unlocked = league.Endorsements.IsUnlocked(product);
                button.interactable = league.Endorsements.CanUnlock(product);
                TextLabel(button.transform, "Text", unlocked ? Copy("已解锁", "Unlocked") : Copy("解锁", "Unlock"));
                var notice = buy.Find("NoEnough").GetComponentInChildren<Text>(true);
                if (notice != null)
                    notice.text = Copy("信用币不足", "Not enough credits");
                buy.Find("NoEnough").gameObject.SetActive(!unlocked && !button.interactable);
                row.name = $"Unlock Product {product.Id}";
                SetClick(button, () => ReviewCredit(product));
            });
        }

        private void ReviewCredit(Product product)
        {
            if (!league.Endorsements.CanUnlock(product))
                return;
            toUnlock = product;
            var pane = spend.transform.parent;
            TextLabel(creditEntry, "name", product.DisplayName);
            LegacyOpeningExpenseDialog.FitLine(creditEntry.Find("name").GetComponent<Text>(), 14, 24);
            TextLabel(creditEntry, "cost", $"-{product.Credit}");
            TextLabel(pane, "total/cost", $"-{product.Credit}");
            TextLabel(pane, "title", Copy("确认支出信用币", "Confirm credit cost"));
            TextLabel(pane, "current/finance", league.Communication.AvailableCredit.ToString());
            LegacyOpeningExpenseDialog.Show(pane, credits: true);
        }

        private void SpendCredit()
        {
            if (!credit.gameObject.activeSelf || !league.Endorsements.TryUnlock(toUnlock, day))
                return;
            credit.gameObject.SetActive(false);
            RefreshUnlock();
            changed();
        }

        private void OpenAssign(int index, Product previous = null)
        {
            reviewingPlayer = false;
            reviewingPayment = null;
            finishReportPlan = null;
            slot = index;
            fromPayments = previous != null;
            selected = previous;
            member = 0;
            assignedProducts.Reset();
            Activate(assign);
            RefreshAssign();
        }

        internal void SuspendAssignment()
        {
            if (overview.gameObject.activeInHierarchy || payments.gameObject.activeInHierarchy)
            {
                reviewingPlayer = true;
                overviewShell.gameObject.SetActive(false);
                return;
            }
            if (!assign.gameObject.activeInHierarchy)
                return;
            reviewingPlayer = true;
            assign.gameObject.SetActive(false);
        }

        internal void ResumeAssignment()
        {
            if (!reviewingPlayer || !IsOpen)
                return;
            reviewingPlayer = false;
            if (payments.gameObject.activeSelf)
            {
                overviewShell.gameObject.SetActive(true);
                RefreshOverview();
                // A departure can reorder future installments. Follow the same plan and period.
                int current = reviewingPayment is { } previous ? Array.FindIndex(schedule,
                    row => row.Plan == previous.Plan && row.Number == previous.Number) : -1;
                reviewingPayment = null;
                ShowPayments(current < 0 ? offset : current / details.Length * details.Length);
                return;
            }
            if (overview.gameObject.activeSelf)
            {
                // A player edit or departure can also change a running plan while the profile is open.
                Activate(overview);
                return;
            }
            assign.gameObject.SetActive(true);
            // The contract screen can change the lineup, listing, salary and cash before this plan starts.
            if (!league.AllPlayerMembers.Any(player => player.Id == member))
                member = 0;
            RefreshAssign();
            var card = playerCards.FirstOrDefault(row => row.gameObject.activeInHierarchy && row.Find("Bg/select").gameObject.activeSelf);
            if (card != null)
                card.GetComponent<Button>().Select();
        }

        private void RefreshAssign()
        {
            var catalog = Catalog(league.Endorsements.ReadyProducts);
            if (selected != null && (!catalog.Contains(selected) || !assignedProducts.Matches(selected)))
                selected = null;
            if (fromPayments && selected != null)
                catalog = catalog.OrderByDescending(product => product == selected);
            assignedProducts.Show(catalog, (row, product) =>
            {
                row.Find("Active/Buy").gameObject.SetActive(false);
                bool chosen = selected == product;
                row.Find("Active/select").gameObject.SetActive(chosen);
                row.GetComponent<Image>().color = chosen
                    ? new Color(.15f, .45f, .51f, .38f) : new Color(.31f, .33f, .44f, .18f);
                row.name = $"Assign Product {product.Id}";
                SetClick(row.GetComponent<Button>(), () => { selected = product; RefreshAssign(); });
            });
            players.parent.gameObject.SetActive(selected?.RequiresPlayer == true);
            if (selected?.RequiresPlayer == true)
                RefreshPlayers();
            string warning = selected == null ? "" : league.Endorsements.StartBlock(slot, selected, member, day);
            var notice = assign.Find("bg/warning").GetComponent<Text>();
            notice.raycastTarget = false;
            notice.resizeTextForBestFit = true;
            notice.resizeTextMinSize = 13;
            notice.resizeTextMaxSize = 19;
            notice.supportRichText = false;
            notice.text = selected == null || warning.Length > 0 ? warning : Quote(selected);
            notice.gameObject.SetActive(notice.text.Length > 0);
            start.GetComponentInChildren<Text>(true).text = selected == null ? Copy("确认", "Confirm") :
                selected.RequiresPlayer ? Copy("确认代言", "Start endorsement") : Copy("确认投资", "Invest now");
            start.interactable = selected != null && warning.Length == 0;
        }

        private string Quote(Product product)
        {
            string cost = product.CostType switch
            {
                LegacyOpeningEndorsements.Input.CostMoney => Copy("扣后余额 ", "Balance after cost ") +
                    LegacyTitleGameSettings.FormatMoney(league.Balance - product.Cost),
                LegacyOpeningEndorsements.Input.CostFans => Copy("扣后粉丝 ", "Fans left ") +
                    (league.Endorsements.Fans(league.AllPlayerMembers.First(player => player.Id == member), day) - product.Cost),
                LegacyOpeningEndorsements.Input.CostEndurance => Copy("扣后耐力 ", "Stamina left ") +
                    (league.AllPlayerMembers.First(player => player.Id == member).Draft.Endurance - product.Cost),
                LegacyOpeningEndorsements.Input.CostLowEmotion => Copy("可能低落 ", "Possible low mood · ") + Days(product.Cost),
                _ => Copy("士气 ", "Morale ") + $"-{product.Cost}"
            };
            string dates = string.Join(" / ", Enumerable.Range(1, product.Periods)
                .Select(n => LegacyTitleGameSettings.FormatDate(product.Due(day, n))));
            string terms = league.Settings.IsEmailEnabled(Email.ClubEndorsementResult)
                ? Copy("每期 ", "Per payment ") + LegacyTitleGameSettings.FormatMoney(product.Installment) + " · " + dates
                : Copy("报告已屏蔽，到期时若仍屏蔽将无法领取。", "Reports disabled. Enable by the due date to collect.");
            if (product.RequiresPlayer)
            {
                var listing = league.ActiveListing(member);
                if (listing is { buyerId: not 0 })
                    terms += Copy(" · 明日交割将失去期款，续约不会撤牌", " · Sale tomorrow cancels payment even if renewed");
                else
                {
                    if (listing != null)
                        terms += Copy(" · 已挂牌，离队将终止代言", " · Listed. Departure ends the deal");
                    if (league.NeedsEndorserRenewal(member, product.Due(day, product.Periods)))
                        terms += Copy(" · 不续约将失去期款，点头像协商", " · Renew to keep payment. Click the portrait to negotiate.");
                }
            }
            return $"{product.DisplayName} · {cost}\n{terms}";
        }

        private void RefreshPlayers()
        {
            var roster = league.AllPlayerMembers.ToArray();
            while (playerCards.Count < roster.Length)
                playerCards.Add(UnityEngine.Object.Instantiate(players.GetChild(0), players, false));
            for (int i = 0; i < playerCards.Count; i++)
            {
                var row = playerCards[i];
                row.gameObject.SetActive(i < roster.Length);
                if (i >= roster.Length)
                    continue;
                var player = roster[i];
                FillPlayer(row.Find("head"), player, font, compact: true);
                row.Find("Bg/select").gameObject.SetActive(member == player.Id);
                row.name = $"Endorser {player.Id}";
                SetClick(row.GetComponent<Button>(), () =>
                {
                    if (!row.gameObject.activeInHierarchy)
                        return;
                    member = player.Id;
                    RefreshAssign();
                    openPlayer(player);
                });
            }
        }

        private void StartPlan()
        {
            if (!assign.gameObject.activeInHierarchy)
                return;
            if (!league.Endorsements.TryStart(slot, selected, member, day))
            {
                RefreshAssign();
                return;
            }
            var finish = finishReportPlan;
            finishReportPlan = null;
            Activate(overview);
            changed();
            finish?.Invoke(true);
        }

        internal static Sprite ProductIcon(Product product) => Icons.Value[product.Icon];

        internal static void PaintProduct(Transform card, Product product, bool showCostHint = false)
        {
            TextLabel(card, "type", product.RequiresPlayer ? Copy("产品代言", "Endorsement") : Copy("投资", "Investment"));
            if (card.Find("type")?.GetComponent<Text>() is Text type)
            {
                type.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 30);
                LegacyOpeningExpenseDialog.FitLine(type, 14, 20);
            }
            TextLabel(card, "product", product.DisplayName);
            var productName = card.Find("product").GetComponent<Text>();
            productName.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 44);
            LegacyOpeningExpenseDialog.FitLine(productName, 14, 18);
            card.Find("product/Icon").GetComponent<Image>().sprite = ProductIcon(product);
            TextLabel(card, "level", Copy($"等级{product.Level}", $"Level {product.Level}"));
            TextLabel(card, "require", Copy("要求", "Requires"));
            TextLabel(card, "require/text", product.MinFans == 0 ? "-" : Copy($"至少 {product.MinFans:N0}\n名粉丝", $"{product.MinFans:N0}+ fans"));
            TextLabel(card, "returncycle", Copy("回报期数", "Payments"));
            TextLabel(card, "returncycle/Panel/Text", product.Periods.ToString());
            TextLabel(card, "days", product.RequiresPlayer ? Copy("代言时间", "Term") : Copy("投资时间", "Duration"));
            TextLabel(card, "days/Panel/Text", Days(product.Days));
            card.Find("days/Panel").gameObject.SetActive(true);
            TextLabel(card, "Income", Copy("总回报", "Total return"));
            TextLabel(card, "Income/CostMoney/value", LegacyTitleGameSettings.FormatMoney(product.Revenue));
            TextLabel(card, "cost", Copy("花费", "Cost"));
            var costRoot = card.Find("cost");
            string costName = product.CostType == LegacyOpeningEndorsements.Input.CostMoral
                ? "CostMorale" : product.CostType.ToString();
            foreach (Transform cost in costRoot)
                if (cost.name.StartsWith("Cost", StringComparison.Ordinal))
                    cost.gameObject.SetActive(cost.name == costName);
            var field = costRoot.Find(costName);
            if (showCostHint)
            {
                // The original empty cost button must not swallow clicks intended for the plan row.
                if (field.TryGetComponent<Button>(out var costButton))
                    costButton.enabled = false;
                if (!field.TryGetComponent<LegacySponsorSigningHint>(out var hint))
                    hint = field.gameObject.AddComponent<LegacySponsorSigningHint>();
                hint.BindCost(card, costRoot.GetComponent<Text>().font, CostHint(product));
            }
            var costText = field.Find("value")?.GetComponent<Text>();
            if (product.CostType == LegacyOpeningEndorsements.Input.CostEndurance)
            {
                ShowStaminaCost(field.Find("UISizeBar"), product.Cost);
                // Keep a readable amount below the bar even at 720p, where gaps can be subpixel.
                if (costText == null)
                    costText = Label("value", field, costRoot.GetComponent<Text>().font, "", 16,
                        new Vector2(.1f, -1f), new Vector2(.9f, 0), TextAnchor.MiddleCenter);
            }
            if (costText != null)
            {
                if (product.CostType == LegacyOpeningEndorsements.Input.CostLowEmotion)
                {
                    costText.resizeTextForBestFit = true;
                    costText.resizeTextMinSize = 13;
                    costText.resizeTextMaxSize = 18;
                }
                costText.text = product.CostType switch
                {
                    LegacyOpeningEndorsements.Input.CostMoney => LegacyTitleGameSettings.FormatMoney(product.Cost),
                    LegacyOpeningEndorsements.Input.CostEndurance => Copy($"{product.Cost} 点耐力", $"{product.Cost} stamina"),
                    LegacyOpeningEndorsements.Input.CostLowEmotion => Copy($"可能低落{product.Cost}天", $"Possible low mood · {Days(product.Cost)}"),
                    _ => product.Cost.ToString()
                };
            }
        }

        // The original product card shows one filled green segment per point (ShowBar(cost, cost)).
        private static void ShowStaminaCost(Transform bar, int cost)
        {
            var cell = bar.Find("frontItem");
            cell.gameObject.SetActive(false);
            bar.Find("bgItem").gameObject.SetActive(false);
            bar.Find("UIbarBG").gameObject.SetActive(false);
            bar.Find("shine").gameObject.SetActive(false);
            var front = (RectTransform)bar.Find("UIbarFront");
            if (front.TryGetComponent<Mask>(out var mask)) mask.enabled = false;
            if (front.TryGetComponent<Image>(out var image)) image.enabled = false;
            front.pivot = new Vector2(0, .5f);
            front.anchorMin = front.anchorMax = new Vector2(.5f, .5f);
            front.anchoredPosition = new Vector2(13, 0);
            front.sizeDelta = new Vector2(93, 16);
            var grid = front.GetComponent<GridLayoutGroup>();
            grid.childAlignment = TextAnchor.MiddleLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 1;
            grid.spacing = new Vector2(1.5f, 0);
            grid.cellSize = new Vector2(Mathf.Min(12, 94.5f / Mathf.Max(cost, 1) - 1.5f), 15);
            while (front.childCount < cost)
                UnityEngine.Object.Instantiate(cell, front, false);
            for (int i = 0; i < front.childCount; i++)
            {
                var segment = front.GetChild(i).GetComponent<Image>();
                segment.gameObject.SetActive(i < cost);
                segment.color = new Color(.65f, .94f, .40f);
                segment.raycastTarget = false;
            }
        }

        private static string CostHint(Product product)
        {
            int amount = product.Cost;
            if (product.CostType == LegacyOpeningEndorsements.Input.CostMoney)
            {
                string money = LegacyTitleGameSettings.FormatMoney(amount);
                return Copy($"开始时扣除俱乐部资金 {money}，解锁只消耗信用币。",
                    $"Starting costs the club {money}. Unlocking only uses credits.");
            }
            return product.CostType switch
            {
                LegacyOpeningEndorsements.Input.CostFans => Copy($"开始时选手失去 {amount} 名粉丝。",
                    amount == 1 ? "The player loses 1 fan at the start." : $"The player loses {amount} fans at the start."),
                LegacyOpeningEndorsements.Input.CostEndurance => Copy($"开始时消耗选手 {amount} 点耐力。",
                    $"The player spends {amount} stamina at the start."),
                LegacyOpeningEndorsements.Input.CostMoral => Copy($"开始时选手基础士气降低 {amount} 点。",
                    $"The player's base morale drops by {amount} at the start."),
                _ => Copy($"开始时选手可能陷入低落，持续 {Days(amount)}。",
                    $"The player may experience low mood for {Days(amount)} when the plan starts.")
            };
        }

        internal static void FillPlayer(Transform portrait, Member player, Font font, bool compact = false,
            Action inspect = null)
        {
            if (portrait == null)
                return;
            portrait.gameObject.SetActive(player != null);
            if (player == null)
                return;
            var person = player.Draft.PlayerIdentity;
            var bespoke = string.IsNullOrEmpty(person.CustomFigure) ? null : LegacyRosterPortraits.ResolvePlayer(person.CustomFigure);
            var face = bespoke != null ? default : LegacyRosterPortraits.ResolveFace(person.Figure);
            FillPart("head", bespoke != null ? bespoke : face.Head);
            FillPart("hair", bespoke != null ? null : face.Hair);
            FillPart("bread", bespoke != null ? null : face.Beard);
            FillPart("glass", bespoke != null ? null : face.Glasses);
            // There are two children called "name". Only the inactive legacy one still has
            // a Text component after import. Give it the position of the visible TMP caption.
            var name = portrait.GetComponentsInChildren<Text>(true).FirstOrDefault(label => label.name == "name")
                ?? portrait.Find("name").gameObject.AddComponent<Text>();
            name.gameObject.SetActive(true);
            name.rectTransform.anchoredPosition = new Vector2(0, -54);
            name.rectTransform.sizeDelta = new Vector2(compact ? 96 : 138, 30);
            name.font = font;
            name.alignment = TextAnchor.MiddleCenter;
            name.raycastTarget = inspect != null;
            name.supportRichText = false;
            name.color = inspect == null ? Color.white : new Color32(126, 224, 255, 255);
            LegacyOpeningExpenseDialog.FitLine(name, 12, 17);
            name.text = person.Nickname;
            // UITeamMemberHead._namePro is an ai_teammember link on the active plan and mail 204.
            if (inspect != null)
            {
                if (!name.TryGetComponent<Button>(out var link))
                    link = name.gameObject.AddComponent<Button>();
                link.targetGraphic = name;
                SetClick(link, () =>
                {
                    if (link.isActiveAndEnabled && link.IsInteractable())
                        inspect();
                });
            }
            void FillPart(string name, Sprite sprite)
            {
                var image = portrait.Find(name).GetComponent<Image>();
                image.sprite = sprite;
                image.enabled = sprite != null;
            }
        }

        internal static void TextLabel(Transform owner, string path, string value)
        {
            var text = owner.Find(path)?.GetComponent<Text>();
            if (text == null)
                return;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = value;
        }

        private static void SetClick(Button button, UnityEngine.Events.UnityAction action)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => { LegacyTitleSettingsView.PlayClick(); action(); });
        }

        internal static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private sealed class ProductList
        {
            private readonly Toggle[] types, levels;
            private readonly Transform empty;
            private readonly Rows rows;
            private int type, level;

            internal ProductList(Transform parent, string scroll, Action refresh)
            {
                rows = new Rows(parent, scroll, "Item");
                empty = parent.Find(scroll + "/noBussinessplan");
                TextLabel(parent, scroll + "/noBussinessplan", "无可用的商业方案");
                types = BindFilters(parent, "Type", new[] { "全部", "产品代言", "投资" }, index => type = index, refresh);
                levels = BindFilters(parent, "Level", new[] { "全部", "等级1", "等级2", "等级3" }, index => level = index, refresh);
            }

            internal bool Matches(Product product) =>
                (type == 0 || product.Type == type) && (level == 0 || product.Level == level);

            internal void Reset()
            {
                type = level = 0;
                Select(types, type);
                Select(levels, level);
                rows.ScrollToTop();
            }

            internal void Show(IEnumerable<Product> products, Action<Transform, Product> paint)
            {
                var visible = products.Where(Matches).ToArray();
                empty.gameObject.SetActive(visible.Length == 0);
                rows.Show(visible.Length, (row, index) =>
                {
                    PaintProduct(row.Find("Active"), visible[index], true);
                    paint(row, visible[index]);
                });
            }

            private static Toggle[] BindFilters(Transform parent, string prefix, string[] captions, Action<int> set, Action refresh)
            {
                var toggles = new Toggle[captions.Length];
                for (int i = 0; i < toggles.Length; i++)
                {
                    int index = i;
                    var node = parent.Find(i == 0 ? prefix + "All" : $"{prefix}_{i}");
                    var toggle = toggles[i] = node.GetComponent<Toggle>();
                    toggle.group = null;
                    node.GetComponentInChildren<Text>(true).text = captions[i];
                    toggle.onValueChanged.AddListener(_ => { Select(toggles, index); set(index); refresh(); });
                }
                return toggles;
            }

            private static void Select(Toggle[] toggles, int index)
            {
                for (int i = 0; i < toggles.Length; i++)
                    toggles[i].SetIsOnWithoutNotify(i == index);
            }
        }

        private sealed class Rows
        {
            private readonly ScrollRect scroll;
            private readonly RectTransform template;
            private readonly List<RectTransform> items = new();
            private readonly float spacing;

            internal Rows(Transform parent, string scrollPath, string itemPath, float gap = 4)
            {
                scroll = parent.Find(scrollPath).GetComponent<ScrollRect>();
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Clamped;
                Stretch(scroll.viewport);
                template = (RectTransform)(parent.Find(itemPath) ?? parent.Find("bg/" + itemPath)
                    ?? parent.parent.Find(itemPath));
                template.gameObject.SetActive(false);
                spacing = template.rect.height + gap;
                var layout = scroll.content.GetComponent<LayoutGroup>();
                if (layout != null)
                    layout.enabled = false;
                var fitter = scroll.content.GetComponent<ContentSizeFitter>();
                if (fitter != null)
                    fitter.enabled = false;
            }

            internal void ScrollToTop()
            {
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
            }

            internal void Show(int count, Action<Transform, int> paint)
            {
                var size = template.rect.size;
                while (items.Count < count)
                {
                    var row = UnityEngine.Object.Instantiate(template, scroll.content, false);
                    row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
                    row.pivot = new Vector2(0.5f, 1f);
                    row.anchoredPosition = new Vector2(0f, -items.Count * spacing);
                    row.sizeDelta = size;
                    items.Add(row);
                }
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, spacing * count);
                for (int i = 0; i < items.Count; i++)
                {
                    items[i].gameObject.SetActive(i < count);
                    if (i < count)
                        paint(items[i], i);
                }
            }
        }
    }
}
