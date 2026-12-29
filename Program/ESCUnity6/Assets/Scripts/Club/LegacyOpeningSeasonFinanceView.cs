using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Kind = ESportsClub.Club.LegacyOpeningFinanceLedger.Kind;
using SponsorPayment = ESportsClub.Club.LegacyOpeningLeagueSponsors.Entry;
using Award = ESportsClub.Club.LegacyOpeningCupRewards.Award;
using TeamSeason = ESportsClub.Club.LegacyOpeningLeagueResultMail.TeamSeason;
using CashEntry = ESportsClub.Club.LegacyOpeningFinanceLedger.Entry;
using Campaign = ESportsClub.Club.LegacyOpeningPublicity.Campaign;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningSeasonFinanceView
    {
        private static readonly Color PanelColor = new(0.10f, 0.15f, 0.23f);
        private static readonly Color DetailColor = new(0.072f, 0.115f, 0.18f);
        private static readonly Color ActiveColor = new(0.16f, 0.43f, 0.47f);
        private static readonly Color ButtonColor = new(0.18f, 0.27f, 0.37f);
        private static readonly Color Muted = new(0.72f, 0.81f, 0.88f);
        private static readonly Color IncomeColor = new(0.54f, 0.88f, 0.72f);
        private static readonly Color ExpenseColor = new(1f, 0.72f, 0.66f);

        private readonly RectTransform card;
        private readonly Font font;
        private readonly Text period, opening, income, expense, net, closing, cutover, empty, transactionPage;
        private readonly Button priorPeriod, nextPeriod, priorPage, nextPage, allCategories;
        private readonly Button[] categories = new Button[Enum.GetValues(typeof(Kind)).Length];
        private readonly Text[][] transactions = new Text[8][];
        private readonly RectTransform receipt;
        private readonly Text receiptHeading, receiptLines, receiptTotal;
        private readonly RectTransform statement, statementTemplate;
        private readonly Image sponsorLogo;
        private readonly Button backToReport;
        private readonly Button claimPayment, nextPayment, teamResult, archivedBonus;
        private SponsorPayment? focusedPayment;
        private SponsorPayment? highlightedPayment;
        private TeamSeason highlightedPrize;
        private Award highlightedCup;
        private Campaign highlightedCampaign;
        private LegacyOpeningEndorsements.Receipt highlightedEndorsement;
        private readonly Button repeatCampaign;
        private Kind cupCategory;
        internal event Action SponsorCollected;
        internal event Action<TeamSeason> TeamResultRequested;
        internal event Action<Campaign> RepeatRequested;
        private readonly SponsorPayment?[] paymentRows;
        private readonly TeamSeason[] prizeRows;
        private readonly (Award Award, Kind Kind)[] cupRows;
        private CupStatements cupStatements;
        private readonly LegacyOpeningFacilityMaintenance.Statement[] billRows;
        private readonly LegacyOpeningPayroll.Statement[] payrollRows;
        private readonly RectTransform payrollItems;
        private readonly Button previousPayroll, nextPayroll;
        private int payrollPage;
        private LegacyOpeningPayroll.Statement payrollBill;
        private readonly LegacyOpeningEndorsements.Receipt[] businessRows;
        private readonly RectTransform businessItems;
        private readonly Campaign[] campaignRows;

        private LegacyOpeningLeague league;
        private DateTime day;
        private DateTime[] periods;
        private int periodIndex, pageIndex;
        private Kind? category;
        private bool? incomeOnly;
        private readonly RectTransform shell, overview, tabs;
        internal RectTransform CurrentReport { get; }
        private readonly Dropdown seasonPicker;
        private readonly Button earlier, later, details, backToOverview;
        private readonly List<(Kind Kind, bool Credit, Button Button)> overviewRows = new();

        internal LegacyOpeningSeasonFinanceView(Transform parent, Font font, Action current, Action close)
        {
            this.font = font;
            paymentRows = new SponsorPayment?[transactions.Length];
            prizeRows = new TeamSeason[transactions.Length];
            cupRows = new (Award, Kind)[transactions.Length];
            billRows = new LegacyOpeningFacilityMaintenance.Statement[transactions.Length];
            payrollRows = new LegacyOpeningPayroll.Statement[transactions.Length];
            businessRows = new LegacyOpeningEndorsements.Receipt[transactions.Length];
            campaignRows = new Campaign[transactions.Length];
            shell = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/business_publicity_shell",
                parent, "Finance Center", font).transform;
            shell.Find("Time").gameObject.SetActive(false);
            LegacyOpeningCareerMenu.Bind(shell, "Btn_Close", "Close Finance", () => close());
            tabs = (RectTransform)shell.Find("TabsBg");
            for (int i = 2; i < 5; i++)
                tabs.Find($"1 ({i})").gameObject.SetActive(false);
            tabs.Find("Btn_Select").GetComponent<Image>().raycastTarget = false;
            LegacyOpeningCareerMenu.Bind(tabs, "1 (0)", "Open Current Finance", () => current());
            LegacyOpeningCareerMenu.Bind(tabs, "1 (1)", "Open Season Finance", Open);
            CurrentReport = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/current_finance",
                shell, "Current Report", font).transform;
            overview = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/season_finance",
                shell, "Season Report", font).transform;
            overview.anchoredPosition = new Vector2(0, -27);
            seasonPicker = overview.Find("Dropdown").GetComponent<Dropdown>();
            seasonPicker.onValueChanged.AddListener(SelectPeriod);
            earlier = LegacyOpeningCareerMenu.Bind(overview, "Btn_UILast", "Previous Finance Season", () => MovePeriod(-1));
            later = LegacyOpeningCareerMenu.Bind(overview, "Btn_UINext", "Next Finance Season", () => MovePeriod(1));
            details = ActionButton("Open Finance Transactions", overview, "", 0.73f, 0.94f, 0.985f, 0.99f,
                () => ShowDetails(null, null));
            foreach (var label in overview.GetComponentsInChildren<Text>(true))
            {
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = Mathf.Clamp(label.fontSize, 17, 23);
                label.raycastTarget = false;
            }
            var option = seasonPicker.template.Find("Viewport/Content/Item/Item Background").GetComponent<Image>();
            option.enabled = true;
            option.color = seasonPicker.image.color;
            // Match settlements can fall on either side of the ledger after player bonuses.
            foreach (Kind kind in Enum.GetValues(typeof(Kind)))
            {
                if (kind == Kind.MatchRevenue)
                {
                    AddOverviewRow(kind, true);
                    AddOverviewRow(kind, false);
                }
                else
                    AddOverviewRow(kind, LegacyOpeningFinanceLedger.IncomeKind(kind));
            }
            card = Panel("Season Finance", parent, PanelColor, 0.10f, 0.09f, 0.90f, 0.91f);
            Line("Season Finance Heading", card, "赛季财务", 26, 0.035f, 0.907f, 0.36f, 0.985f);
            backToOverview = ActionButton("Back To Finance Overview", card, "", 0.39f, 0.921f, 0.67f, 0.974f, ShowOverview);
            ActionButton("Open Current Finance", card, "当前财务", 0.695f, 0.921f, 0.835f, 0.974f, current);
            ActionButton("Close Finance", card, "关闭", 0.855f, 0.921f, 0.968f, 0.974f, close);

            priorPeriod = ActionButton("Previous Finance Season", card, "上赛季", 0.035f, 0.825f, 0.17f, 0.884f, () => MovePeriod(-1));
            nextPeriod = ActionButton("Next Finance Season", card, "下赛季", 0.83f, 0.825f, 0.968f, 0.884f, () => MovePeriod(1));
            period = Line("Finance Season Period", card, "", 21, 0.18f, 0.821f, 0.82f, 0.89f, TextAnchor.MiddleCenter);

            var totals = Panel("Season Finance Summary", card, DetailColor, 0.035f, 0.676f, 0.968f, 0.8f);
            opening = Metric(totals, 0, "期初资金", "Finance Opening");
            income = Metric(totals, 1, "收入", "Finance Income");
            expense = Metric(totals, 2, "支出", "Finance Expense");
            net = Metric(totals, 3, "盈亏", "Finance Net");
            closing = Metric(totals, 4, "期末资金", "Finance Closing");
            cutover = Line("Finance Legacy Adjustment", card, "", 16, 0.038f, 0.619f, 0.965f, 0.668f);
            cutover.color = Muted;

            var summary = Panel("Finance Categories", card, DetailColor, 0.035f, 0.055f, 0.302f, 0.616f);
            Line("Finance Categories Heading", summary, "收支分类", 21, 0.06f, 0.91f, 0.95f, 0.99f);
            allCategories = ActionButton("All Finance Categories", summary, "全部收支", 0.06f, 0.818f, 0.94f, 0.897f,
                () => ShowDetails(null, null));
            for (int row = 0; row < categories.Length; row++)
            {
                int index = row;
                categories[row] = ActionButton($"Finance Category {row}", summary, "", 0.06f, 0f, 0.94f, 1f, () =>
                {
                    var key = CurrentCategories()[index].Key;
                    ShowDetails(key, key == category ? incomeOnly : null);
                });
            }

            var detail = Panel("Finance Transactions", card, DetailColor, 0.319f, 0.055f, 0.968f, 0.616f);
            Line("Finance Transactions Heading", detail, "流水明细", 21, 0.04f, 0.91f, 0.96f, 0.99f);
            string[] captions = { "日期", "科目", "事项", "金额" };
            for (int column = 0; column < captions.Length; column++)
            {
                Text header = DetailCell($"Finance Transaction Heading {column}", detail, column, 0.82f, 0.90f, captions[column]);
                header.color = Muted;
            }
            for (int row = 0; row < transactions.Length; row++)
            {
                float top = 0.813f - row * 0.083f;
                transactions[row] = new Text[captions.Length];
                for (int column = 0; column < captions.Length; column++)
                    transactions[row][column] = DetailCell($"Finance Transaction {row} {column}", detail, column, top - 0.078f, top, "");
                int index = row;
                var link = transactions[row][2].gameObject.AddComponent<Button>();
                link.targetGraphic = transactions[row][2];
                link.onClick.AddListener(() => OpenReceipt(index));
            }
            empty = Line("Finance Transactions Empty", detail, "本赛季暂无入账记录", 18, 0.04f, 0.62f, 0.96f, 0.78f);
            priorPage = ActionButton("Previous Finance Transactions", detail, "上一页", 0.04f, 0.03f, 0.22f, 0.115f, () => MovePage(-1));
            nextPage = ActionButton("Next Finance Transactions", detail, "下一页", 0.78f, 0.03f, 0.96f, 0.115f, () => MovePage(1));
            transactionPage = Line("Finance Transaction Page", detail, "", 16, 0.26f, 0.03f, 0.74f, 0.115f, TextAnchor.MiddleCenter);
            receipt = Panel("League Finance Receipt", card, PanelColor, 0, 0, 1, 0.90f);
            receiptHeading = Line("League Receipt Heading", receipt, "", 23, 0.06f, 0.79f, 0.96f, 0.97f);
            receiptLines = Line("League Receipt Payments", receipt, "", 19, 0.06f, 0.25f, 0.95f, 0.78f);
            receiptTotal = Line("League Receipt Total", receipt, "", 18, 0.06f, 0.04f, 0.72f, 0.23f);
            var paper = LegacyOpeningCareerMenu.Instantiate("UI/Club/mail_content_finance_risk",
                receipt, "Finance Content_Finance", font);
            paper.SetActive(false);
            statementTemplate = (RectTransform)paper.transform.Find("Items/item");
            statement = Rect("Finance Contract Payments", receipt, new Vector2(.06f, .25f), new Vector2(.74f, .68f));
            sponsorLogo = Rect("Finance Sponsor Logo", receipt, new Vector2(.82f, .81f),
                new Vector2(.95f, .96f)).gameObject.AddComponent<Image>();
            sponsorLogo.preserveAspect = true;
            sponsorLogo.raycastTarget = false;
            var controls = LegacyOpeningCareerMenu.Instantiate("UI/Club/SponsorMail/SponsorMailControls",
                receipt, "Finance Sponsor Controls", font);
            controls.SetActive(false);
            Button PaymentButton(string name, float bottom, Action click)
            {
                var button = UnityEngine.Object.Instantiate(controls.GetComponentInChildren<Button>(true), receipt, false);
                button.name = name;
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(.75f, bottom);
                rect.anchorMax = new Vector2(.95f, bottom + .11f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                PrepareCards(rect);
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (!button.isActiveAndEnabled || !button.IsInteractable())
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    click();
                });
                return button;
            }
            payrollItems = Rect("Payroll Receipt Items", receipt, new Vector2(.06f, .24f), new Vector2(.74f, .78f));
            businessItems = Rect("Endorsement Receipt Items", receipt, new Vector2(.06f, .24f), new Vector2(.95f, .78f));
            previousPayroll = PaymentButton("Previous Payroll Receipt Page", .55f, () => ShowPayrollReceipt(payrollPage - 1));
            nextPayroll = PaymentButton("Next Payroll Receipt Page", .39f, () => ShowPayrollReceipt(payrollPage + 1));
            claimPayment = PaymentButton("Claim Finance Sponsor Payment", .47f, CollectPayment);
            nextPayment = PaymentButton("Next Finance Sponsor Payment", .31f, NextPayment);
            repeatCampaign = PaymentButton("Plan Again From Receipt", .47f, () =>
            {
                if (highlightedCampaign is { } source && league.Publicity.Active == null)
                    RepeatRequested?.Invoke(source);
            });
            teamResult = PaymentButton("Open Finance Team Result", .63f, () =>
            {
                if (focusedPayment is { } payment &&
                    league.LeagueResultMail.TeamResultForBonus(payment, day) is { } season)
                    TeamResultRequested?.Invoke(season);
            });
            archivedBonus = PaymentButton("Review Archived Season Sponsor", .47f, () =>
            {
                if (highlightedPrize is { } season && league.LeagueSponsors.SeasonBonus(season.Data.season, day) is { } bonus)
                    ShowSponsorReceipt(bonus);
            });
            backToReport = ActionButton("Back To Season Report", receipt, "", 0.75f, 0.08f, 0.95f, 0.19f,
                () => receipt.gameObject.SetActive(false));
            receipt.gameObject.SetActive(false);
            Close();
        }

        internal void SetCareer(LegacyOpeningLeague state, DateTime currentDay) => (league, day) = (state, currentDay.Date);

        internal void Open()
        {
            PreparePeriods();
            ShowOverview();
        }

        private void PreparePeriods()
        {
            highlightedPayment = focusedPayment = null;
            highlightedPrize = null;
            highlightedCup = null;
            highlightedCampaign = null;
            highlightedEndorsement = null;
            periods = league.FinanceLedger.SeasonStarts(day);
            periodIndex = periods.Length - 1;
            seasonPicker.ClearOptions();
            seasonPicker.AddOptions(periods.Select(PeriodName).ToList());
        }

        internal bool LocatePayment(SponsorPayment payment)
        {
            PreparePeriods();
            periodIndex = Array.FindLastIndex(periods, start => start <= payment.LedgerDay);
            if (periodIndex < 0 || !payment.paid)
                return false;
            highlightedPayment = payment;
            int page = SourcePage(Report().Entries.Where(entry => entry.kind == Kind.Sponsorship).ToArray());
            if (page < 0)
                return false;
            ShowDetails(Kind.Sponsorship, null, page);
            return true;
        }

        internal bool LocateTeamPrize(TeamSeason season)
        {
            if (season == null || season.Pending || season.Data.prize <= 0)
                return false;
            PreparePeriods();
            periodIndex = Array.FindLastIndex(periods, start => start.Ticks <= season.Data.claimedTicks);
            if (periodIndex < 0)
                return false;
            highlightedPrize = season;
            var entries = Report().Entries.Where(entry => entry.kind == Kind.TournamentPrize).ToArray();
            // The ledger has no season id. Never guess between matching credits.
            if (entries.Count(entry => league.LeagueResultMail.RecordedTeamPrize(entry) == season) != 1)
                return false;
            ShowDetails(Kind.TournamentPrize, null, SourcePage(entries));
            return true;
        }

        internal bool LocateCupPayment(Award award, Kind kind)
        {
            if (award?.ClaimedOn is not DateTime paid || kind is not (Kind.TournamentPrize or Kind.Sponsorship))
                return false;
            PreparePeriods();
            periodIndex = Array.FindLastIndex(periods, start => start <= paid);
            if (periodIndex < 0)
                return false;
            if (award.CombinedPayment)
                kind = Kind.Sponsorship;
            highlightedCup = award;
            cupCategory = kind;
            int page = SourcePage(Report().Entries.Where(entry => entry.kind == kind).ToArray());
            if (page < 0)
                return false;
            ShowDetails(kind, null, page);
            return true;
        }

        internal bool LocateEndorsement(LegacyOpeningEndorsements.Receipt report)
        {
            if (report == null || report.Pending || !league.Endorsements.Visible(day).Contains(report))
                return false;
            PreparePeriods();
            periodIndex = Array.FindLastIndex(periods, start => start.Ticks <= report.paid);
            if (periodIndex < 0)
                return false;
            highlightedEndorsement = report;
            int page = SourcePage(Report().Entries.Where(entry => entry.kind == Kind.ProductRevenue).ToArray());
            if (page < 0)
                return false;
            ShowDetails(Kind.ProductRevenue, null, page);
            return true;
        }

        internal bool LocateCampaign(Campaign campaign)
        {
            if (campaign == null || !league.Publicity.History.Contains(campaign))
                return false;
            PreparePeriods();
            periodIndex = Array.FindLastIndex(periods, start => start <= campaign.Start);
            if (periodIndex < 0)
                return false;
            highlightedCampaign = campaign;
            int page = SourcePage(Report().Entries.Where(entry => entry.kind == Kind.MediaExpense).ToArray());
            if (page < 0)
                return false;
            ShowDetails(Kind.MediaExpense, null, page);
            return true;
        }

        internal void ResumeTransactions()
        {
            var selected = receipt.gameObject.activeSelf ? focusedPayment : null;
            Refresh(restorePosition: true);
            if (selected is { } payment)
                ShowSponsorReceipt(payment);
        }

        private string PeriodName(DateTime start)
        {
            string split = start.DayOfYear < 182 ? Localize("春季", "Spring") : Localize("夏季", "Summer");
            int id = league.GetEnrolledLeagueId(start);
            string leagueName = league.LeagueOptions.FirstOrDefault(option => option.Id == id)?.Abbreviation;
            string title = FormattableString.Invariant($"{start:yyyy} {split}");
            return string.IsNullOrEmpty(leagueName) ? title : title + " · " + leagueName;
        }

        private void AddOverviewRow(Kind kind, bool credit)
        {
            var viewport = overview.Find(credit ? "Scroll ViewIncome/Viewport" : "Scroll ViewPay/Viewport");
            var template = (RectTransform)viewport.Find(credit ? "Item (1)" : "Item (2)");
            var row = UnityEngine.Object.Instantiate(template, viewport.Find("Content"), false);
            row.name = (credit ? "Finance Income " : "Finance Expense ") + kind;
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1);
            row.sizeDelta = new Vector2(498, 40);
            var background = row.gameObject.AddComponent<Image>();
            background.color = new Color(1, 1, 1, 0.09f);
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(() => ShowDetails(kind, kind == Kind.MatchRevenue ? credit : (bool?)null));
            overviewRows.Add((kind, credit, button));
        }

        internal void ShowCurrent() => SelectTab(false);

        private void SelectTab(bool season)
        {
            card.gameObject.SetActive(false);
            CurrentReport.gameObject.SetActive(!season);
            overview.gameObject.SetActive(season);
            shell.gameObject.SetActive(true);
            var size = shell.parent is RectTransform parent ? parent.rect.size : Vector2.zero;
            float scale = size.x > 0 && size.y > 0 ? Mathf.Min(1, size.x / 1120f, size.y / 900f) : 1;
            shell.localScale = new Vector3(scale, scale, 1);
            // UIFinance keeps the offset of the original UICenter in the 1920 x 1080 canvas.
            float margin = Mathf.Max(0, (size.x - shell.rect.width * scale) * .5f);
            shell.anchoredPosition = new Vector2(-Mathf.Min(76 * scale, margin), -8 * scale);
            shell.Find("Title/Text").GetComponent<Text>().text = Localize("财务", "Finances");
            tabs.Find("Open Current Finance/Text").GetComponent<Text>().text = Localize("资金状况", "Status");
            var currentTab = tabs.Find("Open Current Finance").GetComponent<Button>();
            var seasonTab = tabs.Find("Open Season Finance").GetComponent<Button>();
            seasonTab.transform.Find("Text").GetComponent<Text>().text = Localize("赛季财务", "Season finances");
            currentTab.interactable = season;
            seasonTab.interactable = !season;
            var selected = (RectTransform)(season ? seasonTab : currentTab).transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabs);
            var highlight = (RectTransform)tabs.Find("Btn_Select");
            highlight.anchoredPosition = selected.anchoredPosition;
            highlight.sizeDelta = selected.sizeDelta;
        }

        private void ShowOverview()
        {
            SelectTab(true);
            seasonPicker.SetValueWithoutNotify(periodIndex);
            earlier.interactable = periodIndex > 0;
            later.interactable = periodIndex + 1 < periods.Length;
            details.GetComponentInChildren<Text>().text = Localize("查看全部流水", "All transactions");
            var report = Report();
            Text Field(string path) => overview.Find(path).GetComponent<Text>();
            Field("Description").text = Localize("选择收支科目查看流水", "Select a category to view transactions") +
                (report.LegacyAdjustment == 0 ? "" : Localize(" · 旧档余额调整 ", " · Legacy balance adjustment ") +
                    Cash(report.LegacyAdjustment, true));
            Field("Original Salary").text = report.Entries.Any(entry => entry.Imported)
                ? Localize("期初资金（推算）", "Opening (est.)") : Localize("期初资金", "Opening balance");
            Field("Original Salary/Original Salary Value").text = Cash(report.Opening);
            Field("Profit or Loss").text = Localize("盈亏", "Profit or loss");
            var result = Field("Profit or Loss/Profit or Loss Value");
            result.text = Cash(report.Net, true);
            result.color = Field(report.Net < 0 ? "LossCal/Cost" : "IncomeCal/Cost").color;
            Field("Current Fund").text = Localize("期末资金", "Closing balance");
            Field("Current Fund/Current Fund Value").text = Cash(report.Closing);
            Field("Income").text = Localize("收入", "Income");
            Field("Pay").text = Localize("支出", "Expenses");
            Field("IncomeCal/Title").text = Localize("总收入", "Total income");
            Field("IncomeCal/Cost").text = Cash(report.Income);
            Field("LossCal/Title").text = Localize("总支出", "Total expenses");
            Field("LossCal/Cost").text = Cash(-report.Expense);

            var totals = report.Entries.GroupBy(entry => (entry.kind, IsCredit(entry)))
                .ToDictionary(group => group.Key, group => group.Sum(entry => entry.amount));
            int credits = 0, debits = 0;
            foreach (var (kind, credit, button) in overviewRows)
            {
                if (kind is Kind.OtherIncome or Kind.OtherExpense or Kind.ContractPenalty &&
                    !totals.ContainsKey((kind, credit)))
                {
                    button.gameObject.SetActive(false);
                    continue;
                }
                int index = credit ? credits++ : debits++;
                var row = (RectTransform)button.transform;
                row.anchoredPosition = new Vector2(0, -26 - 46 * index);
                row.gameObject.SetActive(true);
                button.interactable = totals.TryGetValue((kind, credit), out long amount);
                var title = row.Find("Title").GetComponent<Text>();
                title.text = CategoryName(kind, credit) + (button.interactable ? "  >" : "");
                title.color = button.interactable ? Color.white : Muted;
                row.Find("Cost").GetComponent<Text>().text = Cash(amount);
            }
            void FitList(string path, int count)
            {
                var scroll = overview.Find(path).GetComponent<ScrollRect>();
                scroll.content.sizeDelta = new Vector2(0, count * 46 + 6);
                scroll.content.anchoredPosition = Vector2.zero;
                scroll.StopMovement();
            }
            FitList("Scroll ViewIncome", credits);
            FitList("Scroll ViewPay", debits);
        }

        private void ShowDetails(Kind? kind, bool? credit, int page = 0)
        {
            shell.gameObject.SetActive(false);
            category = kind;
            incomeOnly = credit;
            pageIndex = page;
            card.gameObject.SetActive(true);
            backToOverview.GetComponentInChildren<Text>().text = Localize("返回赛季总览", "Back to season overview");
            Refresh();
        }

        internal void Close()
        {
            cupStatements?.Hide();
            shell.gameObject.SetActive(false);
            card.gameObject.SetActive(false);
        }

        private void MovePeriod(int offset) => SelectPeriod(periodIndex + offset);

        private void SelectPeriod(int index)
        {
            if (index < 0 || index >= periods.Length || periodIndex == index)
                return;
            periodIndex = index;
            if (shell.gameObject.activeSelf)
                ShowOverview();
            else
                ShowDetails(null, null);
        }

        private void MovePage(int offset)
        {
            pageIndex += offset;
            Refresh();
        }

        private LegacyOpeningFinanceLedger.SeasonReport Report() => league.FinanceLedger.Report(periods[periodIndex], day);

        private IGrouping<Kind, LegacyOpeningFinanceLedger.Entry>[] CurrentCategories() => Group(Report());

        private static IGrouping<Kind, LegacyOpeningFinanceLedger.Entry>[] Group(LegacyOpeningFinanceLedger.SeasonReport report) =>
            report.Entries.GroupBy(entry => entry.kind).OrderBy(group => group.Key).ToArray();

        private static int Occurrence(CashEntry[] entries, int index)
        {
            var cash = entries[index];
            return entries.Take(index).Count(other => other.dateTicks == cash.dateTicks && other.kind == cash.kind &&
                other.amount == cash.amount && other.title == cash.title);
        }

        private SponsorPayment? PaymentAt(CashEntry[] entries, int index) =>
            league.LeagueSponsors.RecordedPaymentAt(entries[index], Occurrence(entries, index));

        private Award CupAt(CashEntry[] entries, int index)
        {
            var cash = entries[index];
            var award = league.CupRewards.RecordedAward(cash);
            if (award == null)
                return null;
            // Old journals have no cup ID. Require a unique match in both directions.
            return entries.Count(other => other.kind == cash.kind && other.dateTicks == cash.dateTicks &&
                other.title == cash.title && other.amount == cash.amount) == 1 ? award : null;
        }

        private Campaign CampaignAt(CashEntry[] entries, CashEntry cash)
        {
            var campaign = league.Publicity.RecordedCampaign(cash);
            if (campaign == null)
                return null;
            // Media expense also includes investments. An ambiguous legacy debit cannot authorize a repeat.
            return entries.Count(other => other.kind == cash.kind && other.dateTicks == cash.dateTicks &&
                other.title == cash.title && other.amount == cash.amount) == 1 ? campaign : null;
        }

        // The selected statement payment may differ from the ledger row that opened it.
        private int SourcePage(CashEntry[] entries)
        {
            for (int i = 0; i < entries.Length; i++)
            {
                var cash = entries[i];
                if (highlightedEndorsement != null && cash.kind == Kind.ProductRevenue &&
                    cash.dateTicks == highlightedEndorsement.paid && league.Endorsements.RecordedReceipt(cash) == highlightedEndorsement)
                    return i / transactions.Length;
                if (highlightedCampaign != null && cash.kind == Kind.MediaExpense &&
                    cash.Day == highlightedCampaign.Start && CampaignAt(entries, cash) == highlightedCampaign)
                    return i / transactions.Length;
                if (highlightedPayment is { } origin && cash.kind == Kind.Sponsorship &&
                    cash.dateTicks == origin.LedgerDay.Ticks && PaymentAt(entries, i) is { } match && SamePayment(match, origin))
                    return i / transactions.Length;
                if (highlightedPrize != null && cash.kind == Kind.TournamentPrize &&
                    cash.dateTicks == highlightedPrize.Data.claimedTicks &&
                    league.LeagueResultMail.RecordedTeamPrize(cash) == highlightedPrize)
                    return i / transactions.Length;
                if (highlightedCup != null && cash.kind == cupCategory && cash.Day == highlightedCup.ClaimedOn &&
                    CupAt(entries, i) == highlightedCup)
                    return i / transactions.Length;
            }
            return -1;
        }

        private void Refresh(bool restorePosition = false)
        {
            receipt.gameObject.SetActive(false);
            var report = Report();
            period.text = $"{PeriodName(report.Start)} · {FormatShortDate(report.Start)}–{FormatShortDate(report.Through)}";
            priorPeriod.interactable = periodIndex > 0;
            nextPeriod.interactable = periodIndex + 1 < periods.Length;
            opening.text = Cash(report.Opening);
            income.text = Cash(report.Income);
            income.color = IncomeColor;
            expense.text = Cash(-report.Expense);
            expense.color = ExpenseColor;
            net.text = Cash(report.Net, true);
            net.color = report.Net < 0 ? ExpenseColor : IncomeColor;
            closing.text = Cash(report.Closing);
            cutover.text = report.LegacyAdjustment == 0
                ? report.Entries.Any(entry => entry.Imported)
                    ? Localize("旧档流水已计入余额，期初资金由余额和收支推算。",
                        "Imported transactions are already paid. Opening balance is calculated from the journal.") : ""
                :
                LegacyTitleGameSettings.Localize("旧档余额调整 ", "Legacy balance adjustment ") + Cash(report.LegacyAdjustment, true);

            allCategories.image.color = category == null ? ActiveColor : ButtonColor;
            var summary = Group(report);
            float step = Mathf.Min(0.085f, 0.79f / Math.Max(1, summary.Length));
            for (int index = 0; index < categories.Length; index++)
            {
                var button = categories[index];
                button.gameObject.SetActive(index < summary.Length);
                if (index >= summary.Length)
                    continue;
                var group = summary[index];
                float top = 0.807f - index * step;
                var bounds = (RectTransform)button.transform;
                bounds.anchorMin = new Vector2(0.06f, top - step * 0.91f);
                bounds.anchorMax = new Vector2(0.94f, top);
                button.image.color = group.Key == category ? ActiveColor : ButtonColor;
                bool? credit = group.Key == category ? incomeOnly : null;
                long subtotal = group.Where(entry => credit == null || (IsCredit(entry)) == credit).Sum(entry => entry.amount);
                button.GetComponentInChildren<Text>().text = $"{CategoryName(group.Key, credit)}  {Cash(subtotal, true)}";
            }

            var entries = report.Entries.Where(entry => (category == null || entry.kind == category) &&
                (incomeOnly == null || (IsCredit(entry)) == incomeOnly)).ToArray();
            // Collecting another award from the inbox can insert a row before the one we opened.
            if (restorePosition)
                pageIndex = SourcePage(entries);
            int pages = Math.Max(1, (entries.Length + transactions.Length - 1) / transactions.Length);
            pageIndex = Mathf.Clamp(pageIndex, 0, pages - 1);
            priorPage.interactable = pageIndex > 0;
            nextPage.interactable = pageIndex + 1 < pages;
            transactionPage.text = $"{pageIndex + 1}/{pages}";
            empty.gameObject.SetActive(entries.Length == 0);
            for (int index = 0; index < transactions.Length; index++)
            {
                int entry = pageIndex * transactions.Length + index;
                var row = transactions[index];
                paymentRows[index] = null;
                prizeRows[index] = null;
                cupRows[index] = default;
                billRows[index] = null;
                payrollRows[index] = null;
                businessRows[index] = null;
                campaignRows[index] = null;
                foreach (var cell in row)
                    cell.gameObject.SetActive(entry < entries.Length);
                if (entry >= entries.Length)
                    continue;
                var cash = entries[entry];
                if (cash.kind == Kind.Sponsorship)
                    paymentRows[index] = PaymentAt(entries, entry);
                if (cash.kind == Kind.TournamentPrize)
                    prizeRows[index] = league.LeagueResultMail.RecordedTeamPrize(cash);
                if (!paymentRows[index].HasValue && prizeRows[index] == null && (cash.kind is Kind.Sponsorship or Kind.TournamentPrize))
                    cupRows[index] = (CupAt(entries, entry), cash.kind);
                if (cash.kind == Kind.Construction)
                    billRows[index] = league.FacilityMaintenance.RecordedBill(cash);
                if (cash.kind == Kind.Payroll && entries.Count(item => item.kind == cash.kind &&
                    item.dateTicks == cash.dateTicks && item.title == cash.title && item.amount == cash.amount) == 1)
                    payrollRows[index] = league.Payroll.RecordedBill(cash);
                if (cash.kind == Kind.ProductRevenue)
                    businessRows[index] = league.Endorsements.RecordedReceipt(cash);
                if (cash.kind == Kind.MediaExpense)
                    campaignRows[index] = CampaignAt(entries, cash);
                bool linked = payrollRows[index] != null || paymentRows[index].HasValue || billRows[index] != null || businessRows[index] != null ||
                    campaignRows[index] != null || cupRows[index].Award != null || prizeRows[index] != null;
                row[2].GetComponent<Button>().enabled = linked;
                row[2].raycastTarget = linked;
                row[2].color = !linked ? Color.white : cash.amount < 0 ? ExpenseColor : IncomeColor;
                row[0].text = LegacyTitleGameSettings.FormatShortDate(cash.Day);
                row[1].text = CategoryName(cash.kind, IsCredit(cash));
                bool selected = highlightedPayment is { } chosen && paymentRows[index] is { } payment && SamePayment(chosen, payment) ||
                    highlightedEndorsement != null && businessRows[index] == highlightedEndorsement ||
                    highlightedCampaign != null && campaignRows[index] == highlightedCampaign ||
                    highlightedPrize != null && prizeRows[index] == highlightedPrize ||
                    highlightedCup != null && cash.kind == cupCategory && cupRows[index].Award == highlightedCup;
                string title = cash.Imported ? OriginalTransactionTitle(cash) :
                    cash.kind == Kind.MatchRevenue && cash.title == "比赛收入"
                    ? Localize("比赛净额", "Net match result")
                    : TransactionTitle(cash.kind, cash.title);
                if (businessRows[index] is { } source && entries.Any(other => other.kind == cash.kind &&
                    other.dateTicks == cash.dateTicks && other.amount == cash.amount && other.endorsementTicks != cash.endorsementTicks))
                    title = Localize("期款到期日 ", "Due date ") + FormatDate(source.Day);
                row[2].text = selected ? "> " + title : linked ? title + "  >" : title;
                row[3].text = Cash(cash.amount, true);
                row[3].color = cash.amount < 0 ? ExpenseColor : IncomeColor;
            }
        }

        private void OpenReceipt(int index)
        {
            if (!card.gameObject.activeInHierarchy || receipt.gameObject.activeSelf ||
                !transactions[index][2].GetComponent<Button>().isActiveAndEnabled)
                return;
            focusedPayment = null;
            highlightedEndorsement = null;
            highlightedCampaign = null;
            repeatCampaign.gameObject.SetActive(false);
            claimPayment.gameObject.SetActive(false);
            nextPayment.gameObject.SetActive(false);
            teamResult.gameObject.SetActive(false);
            archivedBonus.gameObject.SetActive(false);
            statement.gameObject.SetActive(false);
            payrollBill = payrollRows[index];
            payrollItems.gameObject.SetActive(payrollBill != null);
            businessItems.gameObject.SetActive(businessRows[index] != null);
            previousPayroll.gameObject.SetActive(false);
            nextPayroll.gameObject.SetActive(false);
            sponsorLogo.gameObject.SetActive(false);
            receiptHeading.rectTransform.anchorMax = new Vector2(.96f, .97f);
            receiptLines.rectTransform.anchorMin = new Vector2(.06f, .25f);
            receiptLines.rectTransform.anchorMax = new Vector2(.95f, .78f);
            if (payrollBill != null)
            {
                ShowPayrollReceipt(0);
                return;
            }
            if (prizeRows[index] is { } season)
            {
                highlightedCup = null;
                highlightedPayment = null;
                highlightedPrize = season;
                if (TeamResultRequested != null && league.LeagueResultMail.VisibleTeamSeasons(day).Contains(season))
                    TeamResultRequested(season);
                else
                    ShowPrizeReceipt(season);
                return;
            }
            if (cupRows[index].Award is { } award)
            {
                highlightedPayment = null;
                highlightedPrize = null;
                highlightedCup = award;
                cupCategory = cupRows[index].Kind;
                cupStatements ??= new CupStatements((RectTransform)card.parent, font, () =>
                {
                    cupStatements.Hide();
                    Refresh(restorePosition: true);
                    card.gameObject.SetActive(true);
                });
                card.gameObject.SetActive(false);
                cupStatements.Open(league, day, new[] { award }, 0);
                return;
            }
            if (campaignRows[index] is { } campaign)
            {
                highlightedPayment = null;
                highlightedPrize = null;
                highlightedCup = null;
                highlightedCampaign = campaign;
                receiptHeading.text = Localize("公关推广", "Publicity") + " · " +
                    LegacyOpeningPublicityView.PlatformName(campaign.Platform);
                receiptLines.rectTransform.anchorMax = new Vector2(.74f, .78f);
                receiptLines.text = LegacyOpeningPublicityView.CampaignTerms(campaign) + "\n\n" +
                    LegacyOpeningPublicityView.CampaignChanges(campaign);
                bool running = league.Publicity.Active != null;
                repeatCampaign.gameObject.SetActive(RepeatRequested != null);
                repeatCampaign.interactable = !running;
                repeatCampaign.GetComponentInChildren<Text>(true).text = Localize("再次投放", "Plan again");
                receiptTotal.text = running
                    ? Localize("当前宣传计划结算后才能再次投放。", "Wait for the active campaign to finish before booking another.")
                    : Localize("可调整原计划，确认新费用后才会扣款。", "Edit the plan first. You pay only when you confirm the new cost.");
                ShowReceipt();
                return;
            }
            if (businessRows[index] is { } report)
            {
                highlightedPayment = null;
                highlightedPrize = null;
                highlightedCup = null;
                highlightedEndorsement = report;
                var business = league.Endorsements;
                receiptHeading.text = LegacyOpeningEndorsements.Subject + "\n" + Localize("到期 ", "Due ") +
                    FormatDate(report.Day) + Localize(" · 入账 ", " · Paid ") + FormatDate(new DateTime(report.paid));
                receiptLines.text = "";
                BindEndorsementReceipt(report);
                receiptTotal.text = Localize("已入账合计 ", "Total paid ") + Cash(business.Total(report));
                ShowReceipt();
                return;
            }
            if (billRows[index] is { } bill && bill.PaidOn is { } paidOn)
            {
                receiptHeading.text = Localize("每月设施维护费", "Monthly facility upkeep") + "\n" +
                    Localize("出票 ", "Issued ") + FormatDate(bill.Day) + Localize(" · 支付 ", " · Paid ") + FormatDate(paidOn);
                receiptLines.text = string.Join("\n", bill.Lines.Select(line =>
                {
                    int level = league.Construction.LevelOn(line.RoomId, bill.Day);
                    return LegacyOpeningFacilityCatalog.DisplayName(line.RoomId) +
                        Localize($" · {level} 级    ", $" · Lv. {level}    ") + Cash(-line.Cost);
                }));
                receiptTotal.text = Localize("已支付合计 ", "Total paid ") + Cash(bill.Amount);
                ShowReceipt();
                return;
            }
            if (paymentRows[index] is not { } selected)
                return;
            highlightedCup = null;
            highlightedPrize = null;
            highlightedPayment = selected;
            ShowSponsorReceipt(selected);
        }

        private void BindEndorsementReceipt(LegacyOpeningEndorsements.Receipt report)
        {
            while (businessItems.childCount < report.lines.Length)
            {
                var row = CreateStatementRow(businessItems, "Endorsement Receipt Line ");
                ((RectTransform)row.Find("title")).anchorMin = new Vector2(.075f, 0);
                var icon = Rect("Product Icon", row, new Vector2(.005f, .07f), new Vector2(.07f, .93f))
                    .gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }
            float height = 1f / Math.Max(4, report.lines.Length);
            for (int i = 0; i < businessItems.childCount; i++)
            {
                var row = (RectTransform)businessItems.GetChild(i);
                row.gameObject.SetActive(i < report.lines.Length);
                if (i >= report.lines.Length)
                    continue;
                row.anchorMin = new Vector2(0, 1 - (i + 1) * height);
                row.anchorMax = new Vector2(1, 1 - i * height);
                row.offsetMin = row.offsetMax = Vector2.zero;
                var line = report.lines[i];
                var plan = league.Endorsements.PlanFor(line);
                row.Find("Product Icon").GetComponent<Image>().sprite = LegacyOpeningEndorsementView.ProductIcon(plan.Product);
                string source = plan.member == 0 ? Localize("投资", "Investment") : plan.nickname;
                var title = row.Find("title").GetComponent<Text>();
                title.color = Color.white;
                title.text = $"{plan.Product.DisplayName} · {source} · {line.installment}/{plan.Product.Periods}";
                LegacyOpeningMailbox.SetFinanceAmount(row.Find("value").GetComponent<Text>(), plan.Product.Installment);
            }
        }

        private void ShowPayrollReceipt(int page)
        {
            const int pageSize = 7;
            var lines = LegacyOpeningMailbox.PayrollLines(payrollBill);
            int pages = (lines.Count + pageSize - 1) / pageSize;
            if (page < 0 || page >= pages)
                return;
            payrollPage = page;
            receiptHeading.text = Localize("工资回单 · 入账 ", "Payroll receipt · Posted ") + FormatDate(payrollBill.Day) +
                $"    {page + 1}/{pages}";
            receiptLines.text = "";
            receiptTotal.text = Localize("本月已付合计 ", "Total paid for the month ") + Cash(-payrollBill.Amount);
            previousPayroll.gameObject.SetActive(pages > 1);
            nextPayroll.gameObject.SetActive(pages > 1);
            previousPayroll.interactable = page > 0;
            nextPayroll.interactable = page + 1 < pages;
            previousPayroll.GetComponentInChildren<Text>(true).text = Localize("上一页", "Previous");
            nextPayroll.GetComponentInChildren<Text>(true).text = Localize("下一页", "Next");
            while (payrollItems.childCount < pageSize)
                CreateStatementRow(payrollItems, "Payroll Receipt Line ");
            for (int i = 0; i < pageSize; i++)
            {
                int index = page * pageSize + i;
                var row = (RectTransform)payrollItems.GetChild(i);
                row.gameObject.SetActive(index < lines.Count);
                if (index >= lines.Count)
                    continue;
                row.anchorMin = new Vector2(0, 1 - (i + 1f) / pageSize);
                row.anchorMax = new Vector2(1, 1 - (float)i / pageSize);
                row.offsetMin = row.offsetMax = Vector2.zero;
                var title = row.Find("title").GetComponent<Text>();
                title.color = Color.white;
                title.text = lines[index].name;
                LegacyOpeningMailbox.SetFinanceAmount(row.Find("value").GetComponent<Text>(), -lines[index].salary);
            }
            ShowReceipt();
        }

        // Finished mail leaves the inbox after 30 days. Keep the posted prize auditable
        // without reviving the message or presenting a second claim button.
        private void ShowPrizeReceipt(TeamSeason season)
        {
            var data = season.Data;
            var division = league.LeagueOptions.Single(option => option.Id == season.CompetitionId);
            string resultDate = FormatDate(season.Day);
            string posted = FormatDate(new DateTime(data.claimedTicks));
            receiptHeading.text = Localize("联赛奖金回执", "League prize receipt") + " · " + division.DisplayName;
            receiptLines.text = Localize($"战队赛季结果 · {resultDate}\n第 {data.rank} 名 · {data.played} 场，胜 {data.wins} 场",
                $"Team results · {resultDate}\nRank {data.rank} · Played {data.played} · Won {data.wins}");
            receiptTotal.text = Localize($"联赛奖金已到账 · {posted}", $"League prize paid · {posted}") +
                "    " + Cash(data.prize);
            if (league.LeagueSponsors.SeasonBonus(data.season, day) is { } bonus)
            {
                receiptLines.rectTransform.anchorMax = new Vector2(.74f, .78f);
                string amount = Cash(league.LeagueSponsors.Amount(bonus));
                receiptLines.text += "\n\n" + (bonus.paid
                    ? Localize($"赞助奖金已到账 · {amount}", $"Sponsor bonus paid · {amount}")
                    : Localize($"赞助奖金待领取 · {amount}", $"Unclaimed sponsor bonus · {amount}"));
                archivedBonus.GetComponentInChildren<Text>(true).text = Localize("查看赞助明细", "View sponsorship");
                archivedBonus.gameObject.SetActive(true);
            }
            ShowReceipt();
        }

        private void CollectPayment()
        {
            if (focusedPayment is not { paid: false } target)
                return;
            bool collected = league.LeagueSponsors.TryClaim(target, day);
            // Rebuild the current split, even when the selected row belongs to an earlier split.
            Refresh(restorePosition: true);
            ShowSponsorReceipt(target);
            if (collected)
                SponsorCollected?.Invoke();
        }

        private void NextPayment()
        {
            if (focusedPayment is not { } current)
                return;
            var sponsors = league.LeagueSponsors;
            var contract = sponsors.ContractOn(new DateTime(current.dayTicks));
            var rows = sponsors.ContractPayments(contract.Starts, day);
            int index = Array.FindIndex(rows, row => SamePayment(row, current));
            for (int offset = 1; offset <= rows.Length; offset++)
            {
                var row = rows[(index + offset) % rows.Length];
                if (row.paid)
                    continue;
                ShowSponsorReceipt(row);
                return;
            }
        }

        private static bool SamePayment(SponsorPayment a, SponsorPayment b) => a.SamePayment(b);

        private void ShowSponsorReceipt(SponsorPayment selected)
        {
            var sponsors = league.LeagueSponsors;
            var contract = sponsors.ContractOn(new DateTime(selected.dayTicks));
            if (contract.Offer == null || contract.Offer.Key != selected.contract)
                return;
            var payments = sponsors.ContractPayments(contract.Starts, day);
            int focus = Array.FindIndex(payments, row => SamePayment(row, selected));
            if (focus < 0)
                return;
            selected = payments[focus];
            focusedPayment = selected;
            archivedBonus.gameObject.SetActive(false);
            var season = TeamResultRequested == null ? null : league.LeagueResultMail.TeamResultForBonus(selected, day);
            teamResult.gameObject.SetActive(season != null);
            if (season != null)
                teamResult.GetComponentInChildren<Text>(true).text = LegacyOpeningMailbox.TeamPrizeAction(league, season);
            bool more = payments.Any(row => !row.paid && !SamePayment(row, selected));
            claimPayment.gameObject.SetActive(!selected.paid);
            nextPayment.gameObject.SetActive(more);
            sponsorLogo.sprite = LegacyOpeningMailbox.SponsorLogo(contract.Offer.Icon);
            sponsorLogo.gameObject.SetActive(true);
            receiptHeading.rectTransform.anchorMax = new Vector2(.81f, .97f);
            receiptLines.rectTransform.anchorMin = new Vector2(.06f, .69f);
            receiptLines.rectTransform.anchorMax = new Vector2(.74f, .78f);
            nextPayment.GetComponentInChildren<Text>(true).text = Localize("下一笔待领", "Next unclaimed");
            claimPayment.GetComponentInChildren<Text>(true).text = Localize("领取此款", "Claim payment") +
                "\n" + Cash(sponsors.Amount(selected));
            receiptHeading.text = Localize("联赛赞助明细", "League sponsorship details") + " · " +
                contract.Offer.DisplayName + "\n" + FormatDate(contract.Starts) + " – " + FormatDate(contract.Ends);
            string notice = FormatDate(new DateTime(selected.dayTicks));
            receiptLines.text = "> " + sponsors.PaymentDescription(selected) + (selected.paid
                ? Localize(" · 入账 ", " · Posted ") + FormatDate(selected.LedgerDay)
                : Localize(" · 通知 ", " · Notified ") + notice);
            if (selected.paid && selected.LedgerDay.Ticks != selected.dayTicks)
                receiptLines.text += Localize(" · 通知 ", " · Notified ") + notice;
            BindStatement(payments, focus);
            string paid = Cash(payments.Where(item => item.paid).Sum(sponsors.Amount));
            long outstanding = payments.Where(item => !item.paid).Sum(sponsors.Amount);
            string pending = Cash(outstanding);
            string date = FormatDate(day);
            receiptTotal.text = Localize($"本合同截至 {date}\n已到账 {paid} · 待领取 {pending}",
                $"Contract totals as of {date}\nPaid {paid} · Unclaimed {pending}");
            if (payments.Length > 1)
                receiptTotal.text += Localize("\n点选款项查看详情，待领款需单独领取。",
                    "\nSelect a payment for details. Claim each unpaid item separately.");
            ShowReceipt();
        }

        private RectTransform CreateStatementRow(RectTransform parent, string prefix)
        {
            var row = UnityEngine.Object.Instantiate(statementTemplate, parent, false);
            row.name = prefix + row.GetSiblingIndex();
            PrepareCards(row);
            Stretch((RectTransform)row.Find("title"), .01f, .75f);
            Stretch((RectTransform)row.Find("value"), .76f, .99f);
            return row;

            static void Stretch(RectTransform rect, float left, float right)
            {
                rect.anchorMin = new Vector2(left, 0);
                rect.anchorMax = new Vector2(right, 1);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
        }

        private void BindStatement(SponsorPayment[] payments, int focus)
        {
            statement.gameObject.SetActive(true);
            while (statement.childCount < payments.Length)
            {
                var row = CreateStatementRow(statement, "Finance Contract Payment ");
                var title = row.Find("title").GetComponent<Text>();
                var value = row.Find("value").GetComponent<Text>();
                var link = row.gameObject.AddComponent<Button>();
                link.targetGraphic = title;
                title.raycastTarget = value.raycastTarget = true;
            }
            float height = Mathf.Min(.225f, 1f / payments.Length);
            for (int i = 0; i < statement.childCount; i++)
            {
                var row = (RectTransform)statement.GetChild(i);
                row.gameObject.SetActive(i < payments.Length);
                var link = row.GetComponent<Button>();
                link.onClick.RemoveAllListeners();
                if (i >= payments.Length)
                    continue;
                row.anchorMin = new Vector2(0, 1 - (i + 1) * height);
                row.anchorMax = new Vector2(1, 1 - i * height);
                row.offsetMin = row.offsetMax = Vector2.zero;
                var item = payments[i];
                var title = row.Find("title").GetComponent<Text>();
                title.color = i == focus ? IncomeColor : Color.white;
                title.text = (i == focus ? "> " : "") + FormatDate(item.LedgerDay) + " · " +
                    league.LeagueSponsors.PaymentDescription(item) +
                    (item.paid ? Localize(" · 已到账", " · Paid") : Localize(" · 待领取", " · Unclaimed"));
                LegacyOpeningMailbox.SetFinanceAmount(row.Find("value").GetComponent<Text>(), league.LeagueSponsors.Amount(item));
                link.onClick.AddListener(() =>
                {
                    if (!link.isActiveAndEnabled || focusedPayment is not { } current || SamePayment(current, item))
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    ShowSponsorReceipt(item);
                });
            }
        }

        private void ShowReceipt()
        {
            backToReport.GetComponentInChildren<Text>(true).text = Localize("返回流水", "Back to transactions");
            receipt.gameObject.SetActive(true);
        }

        private static string CategoryName(Kind kind, bool? credit) => kind == Kind.MatchRevenue
            ? credit switch
            {
                true => Localize("比赛净收入", "Net match income"),
                false => Localize("比赛净支出", "Net match costs"),
                _ => Localize("比赛收支", "Match finances")
            }
            : kind == Kind.MediaExpense
            ? Localize("宣传与投资", "Publicity & investment")
            : !LegacyTitleGameSettings.English
            ? LegacyOpeningFinanceLedger.Category(kind) : kind switch
            {
                Kind.Sponsorship => "Sponsorship", Kind.TournamentPrize => "Prize money",
                Kind.DiplomacyIncome => "Trade income", Kind.DiplomacyExpense => "Trade costs",
                Kind.Payroll => "Payroll", Kind.Construction => "Facilities",
                Kind.Transfer => "Signings", Kind.TransferIncome => "Player sales",
                Kind.ProductRevenue => "Investments & endorsements",
                Kind.Treatment => "Treatment", Kind.ContractPenalty => "Contracts & releases",
                Kind.OtherIncome => "Other income", Kind.OtherExpense => "Other expenses",
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };

        private static bool IsCredit(CashEntry entry) => entry.amount > 0 ||
            entry.amount == 0 && (entry.kind == Kind.MatchRevenue || LegacyOpeningFinanceLedger.IncomeKind(entry.kind));

        private static string OriginalTransactionTitle(CashEntry cash) => cash.title switch
        {
            "STRINGS.UI.SPONSOR.SPONSOR" => Localize("杯赛奖金与赞助", "Cup prize & sponsorship"),
            "STRINGS.UI.EMAIL.FINANCE.SPONSORNAME" => Localize("联赛赞助", "League sponsorship"),
            "STRINGS.UI.EMAIL.GAMEEND.GAMEREVENUE" => Localize("比赛净额", "Net match result"),
            "STRINGS.UI.EMAIL.LEAGUE.TOURNEMENTBONUS" => Localize("联赛奖金", "League prize"),
            "STRINGS.UI.COMMUNICATION.TRADE" => Localize("俱乐部交易", "Club trade"),
            "STRINGS.UI.FACILITY.FEEPERWEEK" => Localize("设施维护费", "Facility maintenance"),
            "STRINGS.UI.GAMEMAIN.DESC_SCOUTING" => Localize("球探考察", "Scouting"),
            "STRINGS.UI.BUSINESS.PUBLICITY" => Localize("媒体宣传", "Publicity"),
            "STRINGS.UI.STAFF.SEEKCOACH" => Localize("招聘教练", "Coach recruitment"),
            "STRINGS.UI.STAFF_DETAIL.BREAKCLAUSE" => Localize("解约金", "Release fee"),
            "STRINGS.GAME_EVENT.TEAM_EVENT.FANS_GIVE_MONEY_TO_CLUB_EVENT.TITLE" => Localize("粉丝捐赠", "Fan donation"),
            "STRINGS.GAME_EVENT.TEAM_EVENT.CHARITY_ASK_DONATION_EVENT.TITLE" => Localize("慈善捐款", "Charity donation"),
            "STRINGS.GAME_EVENT.TEAM_EVENT.DUNAI_BLESS_TEAM_EVENT.TITLE" => Localize("战队祈福", "Team blessing"),
            _ => CategoryName(cash.kind, IsCredit(cash))
        };

        // The original titles participate in ledger reconciliation. Translate only at display time.
        private static string TransactionTitle(Kind kind, string title)
        {
            if (kind == Kind.Sponsorship && title == "联赛赞助晋级奖金")
                return Localize("联赛赞助成绩奖金", "League performance bonus");
            if (kind == Kind.ProductRevenue && title == "代言产品")
                return Localize("投资与代言收入", "Investment and endorsement income");
            if (kind == Kind.MediaExpense && title == "花费资金")
                return Localize("投资成本", "Investment cost");
            if (!LegacyTitleGameSettings.English)
                return title;
            const string termination = " 终止合同赔偿违约金";
            if (kind == Kind.Transfer && title.EndsWith(termination, StringComparison.Ordinal))
                return "Termination fee · " + title.Substring(0, title.Length - termination.Length);
            if (kind == Kind.Sponsorship && title.EndsWith("赞助", StringComparison.Ordinal))
                return LegacyOpeningCupDefinition.DisplayName(title.Substring(0, title.Length - 2)) + " sponsorship";
            if (kind == Kind.Treatment && title.StartsWith("治疗 ", StringComparison.Ordinal))
                return "Treatment · " + title.Substring(3);
            const string separator = " · ";
            int split = title.IndexOf(separator, StringComparison.Ordinal);
            if (split > 0)
            {
                string prefix = title.Substring(0, split);
                string detail = title.Substring(split + separator.Length);
                if (kind == Kind.Construction && detail.EndsWith(" 级", StringComparison.Ordinal))
                {
                    string room = LegacyOpeningFacilityCatalog.LocalizedRoom(prefix);
                    return room + " Lv. " + detail.Substring(0, detail.Length - 2);
                }
                string action = (kind, prefix) switch
                {
                    (Kind.Transfer, "签约自由选手") => "Sign free agent",
                    (Kind.Transfer, "购买选手") => "Buy player",
                    (Kind.Transfer, "续约") => "Renew contract",
                    (Kind.DiplomacyIncome or Kind.DiplomacyExpense, "俱乐部交易") => "Club trade",
                    _ => null
                };
                if (action != null)
                    return action + separator + detail;
            }
            return (kind, title) switch
            {
                (Kind.Payroll, "月末工资账单") => "Monthly payroll",
                (Kind.TransferIncome, "转会费") => "Transfer fee",
                (Kind.Transfer, "招聘教练") => "Coach recruitment",
                (Kind.Transfer, "招聘分析师") => "Analyst recruitment",
                (Kind.Construction, "每月维护费") => "Monthly maintenance",
                (Kind.Sponsorship, "联赛赞助签约款") => "League sponsor signing payment",
                (Kind.Sponsorship, "联赛赞助续季款") => "New season payment",
                (Kind.TournamentPrize, "联赛奖金") => "League prize",
                (Kind.TournamentPrize, _) => LegacyOpeningCupDefinition.DisplayName(title),
                (Kind.MediaExpense, "宣传") => "Publicity",
                _ => title
            };
        }

        private Text DetailCell(string name, RectTransform detail, int column, float bottom, float top, string value)
        {
            return column switch
            {
                0 => Line(name, detail, value, 17, 0.04f, bottom, 0.16f, top),
                1 => Line(name, detail, value, 17, 0.175f, bottom, 0.39f, top),
                2 => Line(name, detail, value, 17, 0.405f, bottom, 0.75f, top),
                _ => Line(name, detail, value, 17, 0.77f, bottom, 0.96f, top, TextAnchor.MiddleRight)
            };
        }

        private Text Metric(RectTransform panel, int index, string caption, string name)
        {
            float left = 0.2f * index;
            Line(name + " Label", panel, caption, 16, left, 0.55f, left + 0.2f, 0.94f, TextAnchor.MiddleCenter).color = Muted;
            return Line(name, panel, "", 23, left, 0.08f, left + 0.2f, 0.60f, TextAnchor.MiddleCenter);
        }

        private Text Line(string name, Transform parent, string caption, int size, float left, float bottom, float right,
            float top, TextAnchor anchor = TextAnchor.MiddleLeft) =>
            Label(name, parent, font, caption, size, new Vector2(left, bottom), new Vector2(right, top), anchor);

        private Button ActionButton(string name, Transform parent, string caption, float left, float bottom, float right,
            float top, Action click) => AddButton(name, parent, font, caption,
            new Vector2(left, bottom), new Vector2(right, top), () => click());

        private static RectTransform Panel(string name, Transform parent, Color color, float left, float bottom, float right, float top)
        {
            var panel = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            panel.gameObject.AddComponent<Image>().color = color;
            return panel;
        }

        private static string Cash(long amount, bool signed = false) =>
            LegacyTitleGameSettings.FormatMoney(amount, signed);
    }
}
