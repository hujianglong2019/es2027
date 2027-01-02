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
        // Keep the original UICenter active while drilling down from the season report.
        // The two subpages share its tabs, background, close button and 1040 x 760 content area.
        private static readonly Color ActiveColor = new(.215f, .345f, .425f, .95f);
        private static readonly Color ButtonColor = new(1, 1, 1, .055f);
        private static readonly Color Muted = new(.72f, .75f, .81f);
        private readonly Color IncomeColor, ExpenseColor;
        private readonly Button actionTemplate;
        private readonly RectTransform card, ledger;
        private readonly RectTransform sponsorCard, prizePodium;
        private Action closePrizeClub;
        private readonly Image[] transactionStripes = new Image[8];
        private readonly Font font;
        private readonly Text opening, income, expense, net, closing, cutover, empty, transactionPage;
        private readonly Button priorPeriod, nextPeriod, priorPage, nextPage, allCategories;
        private readonly ScrollRect categoryScroll;
        private readonly List<(Kind Kind, bool Credit, Button Overview, Button Journal)> categories = new();
        private readonly Text[][] transactions = new Text[8][];
        private readonly RectTransform receipt;
        private readonly Text receiptHeading, receiptLines, receiptTotal;
        private readonly RectTransform statement, statementTemplate;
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
        internal event Action<LegacyOpeningEndorsements.Receipt, int> RepeatEndorsementRequested;
        private readonly SponsorPayment?[] paymentRows;
        private readonly TeamSeason[] prizeRows;
        private readonly (Award Award, Kind Kind)[] cupRows;
        private CupStatements cupStatements;
        private readonly LegacyOpeningFacilityMaintenance.Statement[] billRows;
        private readonly LegacyOpeningPayroll.Statement[] payrollRows;
        private readonly RectTransform maintenanceItems;
        private readonly ScrollRect payrollReceipt;
        private readonly RectTransform mediaCard;
        private LegacyOpeningPayroll.Statement payrollBill;
        private LegacyOpeningFacilityMaintenance.Statement maintenanceBill;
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
        private readonly Dropdown seasonPicker, journalPicker;
        private readonly Button earlier, later, details, backToOverview;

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
            IncomeColor = overview.Find("IncomeCal/Cost").GetComponent<Text>().color;
            ExpenseColor = overview.Find("LossCal/Cost").GetComponent<Text>().color;
            actionTemplate = Resources.Load<GameObject>("UI/Club/SponsorMail/SponsorMailControls")
                .GetComponentInChildren<Button>(true);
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
            card = Rect("Season Finance", shell, overview.anchorMin, overview.anchorMax);
            card.pivot = overview.pivot;
            card.sizeDelta = overview.sizeDelta;
            card.anchoredPosition = overview.anchoredPosition;
            ledger = Rect("Finance Journal", card, Vector2.zero, Vector2.one);
            priorPeriod = PeriodArrow("Previous Finance Season", earlier, .005f, -1);
            nextPeriod = PeriodArrow("Next Finance Season", later, .607f, 1);
            journalPicker = UnityEngine.Object.Instantiate(seasonPicker, ledger, false);
            journalPicker.name = "Finance Journal Season";
            Fit((RectTransform)journalPicker.transform, .085f, .935f, .598f, .987f);
            journalPicker.captionText.name = "Finance Season Period";
            journalPicker.captionText.alignment = TextAnchor.MiddleCenter;
            journalPicker.captionText.resizeTextMaxSize = 22;
            journalPicker.onValueChanged = new Dropdown.DropdownEvent();
            journalPicker.onValueChanged.AddListener(SelectPeriod);

            var totals = Band("Season Finance Summary", ledger, "bg", .005f, .767f, .995f, .9f);
            opening = Metric(totals, 0, "期初资金", "Finance Opening");
            income = Metric(totals, 1, "收入", "Finance Income");
            expense = Metric(totals, 2, "支出", "Finance Expense");
            net = Metric(totals, 3, "盈亏", "Finance Net");
            closing = Metric(totals, 4, "期末资金", "Finance Closing");
            cutover = Line("Finance Legacy Adjustment", ledger, "", 18, .012f, .71f, .985f, .76f);
            cutover.color = Muted;
            var summary = Band("Finance Categories", ledger, "Scroll ViewIncome", .005f, .09f, .315f, .695f);
            Line("Finance Categories Heading", summary, "收支分类", 21, .045f, .91f, .97f, .99f);
            allCategories = CategoryButton("All Finance Categories", summary, "全部收支", () => ShowDetails(null, null));
            Fit((RectTransform)allCategories.transform, .015f, .818f, .985f, .9f);
            // Copy the original season viewport and scrollbar before populating either list.
            categoryScroll = UnityEngine.Object.Instantiate(overview.Find("Scroll ViewIncome").GetComponent<ScrollRect>(),
                summary, false);
            categoryScroll.name = "Finance Journal Categories";
            Fit((RectTransform)categoryScroll.transform, .015f, .01f, .974f, .807f);
            // The containing band already draws the background. The prefab's rotated copy is 515px wide.
            categoryScroll.transform.Find("bg").gameObject.SetActive(false);
            categoryScroll.verticalScrollbar.handleRect.parent.gameObject.SetActive(true);
            categoryScroll.movementType = ScrollRect.MovementType.Clamped;
            categoryScroll.scrollSensitivity = 32;
            categoryScroll.content.sizeDelta = Vector2.zero;
            categoryScroll.content.anchoredPosition = Vector2.zero;
            foreach (var kind in LegacyOpeningFinanceLedger.OriginalIncome)
                AddCategory(kind, true);
            foreach (var kind in LegacyOpeningFinanceLedger.OriginalExpense)
                AddCategory(kind, false);
            // Separate treatment and negative net match proceeds follow the original seven expense rows.
            AddCategory(Kind.Treatment, false);
            AddCategory(Kind.MatchRevenue, false);

            var detail = Band("Finance Transactions", ledger, "bg", .325f, .09f, .995f, .695f);
            Line("Finance Transactions Heading", detail, "流水明细", 21, .023f, .91f, .96f, .99f);
            string[] captions = { "日期", "科目", "事项", "金额" };
            for (int column = 0; column < captions.Length; column++)
                DetailCell($"Finance Column {column}", detail, column, .818f, .9f, captions[column]).color = Muted;
            for (int row = 0; row < transactions.Length; row++)
            {
                float top = .807f - row * .1f;
                var stripe = Rect($"Finance Entry {row}", detail, new Vector2(0, top - .096f), new Vector2(1, top));
                transactionStripes[row] = stripe.gameObject.AddComponent<Image>();
                transactionStripes[row].raycastTarget = false;
                transactions[row] = new Text[captions.Length];
                for (int column = 0; column < captions.Length; column++)
                    transactions[row][column] = DetailCell($"Finance Transaction {row} {column}", detail, column, top - .096f, top, "");
                int index = row;
                var link = transactions[row][2].gameObject.AddComponent<Button>();
                link.targetGraphic = transactions[row][2];
                link.onClick.AddListener(() => OpenReceipt(index));
            }
            empty = Line("Finance Transactions Empty", detail, "本赛季暂无入账记录", 19, .04f, .52f, .96f, .78f, TextAnchor.MiddleCenter);
            priorPage = ActionButton("Previous Finance Transactions", ledger, "上一页", .54f, .008f, .7f, .069f, () => MovePage(-1));
            nextPage = ActionButton("Next Finance Transactions", ledger, "下一页", .835f, .008f, .995f, .069f, () => MovePage(1));
            transactionPage = Line("Finance Transaction Page", ledger, "", 19, .7f, .008f, .835f, .069f, TextAnchor.MiddleCenter);

            receipt = Rect("League Finance Receipt", card, Vector2.zero, Vector2.one);
            receiptHeading = Line("League Receipt Heading", receipt, "", 24, .01f, .855f, .733f, 1);
            var paper = Resources.Load<GameObject>("UI/Club/mail_content_finance_risk").transform;
            statementTemplate = (RectTransform)paper.Find("Items/item");
            var body = Band("Receipt Paper", receipt, "bg", .005f, .31f, .995f, .835f);
            var footer = Band("Receipt Summary", receipt, "bg", .005f, .006f, .995f, .179f);
            receiptTotal = Line("League Receipt Total", footer, "", 21, .02f, .025f, .712f, .975f);
            receiptLines = Line("League Receipt Payments", body, "", 22, .035f, .035f, .965f, .965f);

            prizePodium = Rect("Archived Season Podium", body, new Vector2(.01f, .5f), new Vector2(.45f, .5f));
            prizePodium.sizeDelta = new Vector2(0, 354);
            prizePodium.gameObject.SetActive(false);

            // Use the signed quotation from the original league letter, including its term and bonus hint.
            var source = Resources.Load<GameObject>("UI/Club/SponsorMail/Content_LeagueSponsorGet");
            var sponsor = UnityEngine.Object.Instantiate(source.transform.Find("sponsors")
                .GetComponentInChildren<Button>(true), body, false);
            sponsor.enabled = false;
            sponsorCard = (RectTransform)sponsor.transform;
            sponsorCard.name = "Signed Finance Contract";
            sponsorCard.anchorMin = sponsorCard.anchorMax = new Vector2(.19f, .5f);
            sponsorCard.pivot = new Vector2(.5f, .5f);
            sponsorCard.anchoredPosition = Vector2.zero;
            sponsorCard.Find("select").gameObject.SetActive(true);
            foreach (var label in sponsorCard.GetComponentsInChildren<Text>(true))
                label.font = font;
            PrepareCards(sponsorCard);
            sponsorCard.gameObject.SetActive(false);
            statement = Rect("Finance Contract Payments", body, new Vector2(.382f, .045f), new Vector2(.984f, .747f));
            // Use the original season expense viewport for the entire posted month.
            var expenses = Resources.Load<GameObject>("UI/Club/season_finance").transform.Find("Scroll ViewPay");
            payrollReceipt = UnityEngine.Object.Instantiate(expenses.GetComponent<ScrollRect>(), body, false);
            payrollReceipt.name = "Payroll Receipt Scroll";
            Fit((RectTransform)payrollReceipt.transform, .015f, .018f, .985f, .982f);
            payrollReceipt.transform.Find("bg").gameObject.SetActive(false);
            payrollReceipt.viewport.Find("Item (2)").gameObject.SetActive(false);
            payrollReceipt.content.name = "Payroll Receipt Items";
            payrollReceipt.horizontal = false;
            payrollReceipt.vertical = true;
            payrollReceipt.movementType = ScrollRect.MovementType.Clamped;
            payrollReceipt.scrollSensitivity = 63;
            payrollReceipt.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            // The source expense list hides the sliding area and disables the track.
            var bar = payrollReceipt.verticalScrollbar;
            bar.handleRect.parent.gameObject.SetActive(true);
            bar.targetGraphic.color = Muted;
            var track = bar.GetComponent<Image>();
            track.enabled = true;
            track.color = new Color(0, 0, 0, .3f);
            track.raycastPadding = new Vector4(-8, 0, -8, 0);
            payrollReceipt.gameObject.SetActive(false);
            maintenanceItems = Rect("Maintenance Receipt Items", body, new Vector2(.015f, .018f), new Vector2(.985f, .982f));
            var channel = Resources.Load<GameObject>("UI/Club/business_publicity").transform.Find("Publicity/media/Item");
            mediaCard = (RectTransform)UnityEngine.Object.Instantiate(channel, body, false);
            mediaCard.name = "Campaign Outlet";
            mediaCard.anchorMin = mediaCard.anchorMax = new Vector2(.127f, .5f);
            mediaCard.pivot = new Vector2(.5f, .5f);
            mediaCard.anchoredPosition = Vector2.zero;
            mediaCard.GetComponent<Button>().enabled = false;
            foreach (var label in mediaCard.GetComponentsInChildren<Text>(true))
                label.font = font;
            PrepareCards(mediaCard);
            mediaCard.gameObject.SetActive(false);
            businessItems = Rect("Endorsement Receipt Items", body, new Vector2(.015f, .018f), new Vector2(.985f, .982f));

            Button PaymentButton(string name, int column, Action click)
            {
                float right = .995f - column * .333f;
                return ActionButton(name, receipt, "", right - .315f, .211f, right, .285f, click);
            }
            claimPayment = PaymentButton("Claim Finance Sponsor Payment", 0, CollectPayment);
            nextPayment = PaymentButton("Next Finance Sponsor Payment", 1, NextPayment);
            repeatCampaign = PaymentButton("Plan Again From Receipt", 0, () =>
            {
                if (highlightedCampaign is { } source && league.Publicity.Active == null)
                    RepeatRequested?.Invoke(source);
            });
            teamResult = PaymentButton("Open Finance Team Result", 2, () =>
            {
                if (focusedPayment is { } payment &&
                    league.LeagueResultMail.TeamResultForBonus(payment, day) is { } season)
                    TeamResultRequested?.Invoke(season);
            });
            archivedBonus = PaymentButton("Review Archived Season Sponsor", 0, () =>
            {
                if (highlightedPrize is { } season && league.LeagueSponsors.SeasonBonus(season.Data.season, day) is { } bonus)
                    ShowSponsorReceipt(bonus);
            });
            backToReport = ActionButton("Back To Season Report", receipt, "", .739f, .058f, .974f, .127f, () => Refresh());
            backToOverview = ActionButton("Back To Finance Overview", card, "", .739f, .932f, .995f, .989f, ShowOverview);
            receipt.gameObject.SetActive(false);
            Close();
        }

        internal void SetCareer(LegacyOpeningLeague state, DateTime currentDay) => (league, day) = (state, currentDay.Date);

        internal void Open()
        {
            PreparePeriods();
            ShowOverview();
        }

        private void ClearReceiptSelection()
        {
            payrollBill = null;
            maintenanceBill = null;
            highlightedPayment = focusedPayment = null;
            highlightedPrize = null;
            highlightedCup = null;
            highlightedCampaign = null;
            highlightedEndorsement = null;
        }

        private void PreparePeriods()
        {
            ClearReceiptSelection();
            periods = league.FinanceLedger.SeasonStarts(day);
            periodIndex = periods.Length - 1;
            seasonPicker.ClearOptions();
            seasonPicker.AddOptions(periods.Select(PeriodName).ToList());
            journalPicker.ClearOptions();
            journalPicker.AddOptions(periods.Select((start, index) =>
            {
                var through = index + 1 < periods.Length ? periods[index + 1].AddDays(-1) : day;
                return $"{seasonPicker.options[index].text} · {FormatShortDate(start)}–{FormatShortDate(through)}";
            }).ToList());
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
            var report = receipt.gameObject.activeSelf ? highlightedEndorsement : null;
            Refresh(restorePosition: true);
            if (selected is { } payment)
                ShowSponsorReceipt(payment);
            else if (report != null)
            {
                // A new plan or a renegotiation can insert a charge above the original deposit.
                int index = Array.IndexOf(businessRows, report);
                if (index >= 0) OpenReceipt(index);
            }
        }

        private string PeriodName(DateTime start)
        {
            string split = start.DayOfYear < 182 ? Localize("春季", "Spring") : Localize("夏季", "Summer");
            int id = league.GetEnrolledLeagueId(start);
            string leagueName = league.LeagueOptions.FirstOrDefault(option => option.Id == id)?.Abbreviation;
            string title = FormattableString.Invariant($"{start:yyyy} {split}");
            return string.IsNullOrEmpty(leagueName) ? title : title + " · " + leagueName;
        }

        private void AddCategory(Kind kind, bool credit)
        {
            var viewport = overview.Find(credit ? "Scroll ViewIncome/Viewport" : "Scroll ViewPay/Viewport");
            var template = (RectTransform)viewport.Find(credit ? "Item (1)" : "Item (2)");
            var row = UnityEngine.Object.Instantiate(template, viewport.Find("Content"), false);
            row.name = (credit ? "Finance Income " : "Finance Expense ") + kind;
            row.gameObject.SetActive(true);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1);
            row.sizeDelta = new Vector2(498, 40);
            var background = row.gameObject.AddComponent<Image>();
            background.color = new Color(1, 1, 1, 0.09f);
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            void Select() => ShowDetails(kind, credit);
            button.onClick.AddListener(Select);

            var content = categoryScroll.content;
            string key = kind == Kind.MatchRevenue && !credit ? "MatchExpense" : ((int)kind).ToString();
            var journal = CategoryButton("Finance Category " + key, content, "", Select, template);
            var item = (RectTransform)journal.transform;
            // UIFinance/SeasonFinance uses 30px items with a 2px gap in both UIScrollView2 lists.
            float top = categories.Count == 0 ? 0 : content.sizeDelta.y + 2;
            item.anchorMin = new Vector2(0, 1);
            item.anchorMax = new Vector2(1, 1);
            item.pivot = new Vector2(.5f, 1);
            item.sizeDelta = new Vector2(0, template.rect.height);
            item.anchoredPosition = new Vector2(0, -top);
            content.sizeDelta = new Vector2(0, top + item.rect.height);
            categories.Add((kind, credit, button, journal));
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

            var totals = Totals(report);
            int credits = 0, debits = 0;
            foreach (var (kind, credit, button, _) in categories)
            {
                int index = credit ? credits++ : debits++;
                var row = (RectTransform)button.transform;
                row.anchoredPosition = new Vector2(0, -26 - 46 * index);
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
            SelectTab(true);
            overview.gameObject.SetActive(false);
            category = kind;
            incomeOnly = credit;
            pageIndex = page;
            card.gameObject.SetActive(true);
            backToOverview.GetComponentInChildren<Text>().text = Localize("返回赛季总览", "Back to season overview");
            Refresh(revealCategory: true);
        }

        internal void ClosePrizeClub() => closePrizeClub?.Invoke();

        internal void Close()
        {
            ClosePrizeClub();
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
            if (!card.gameObject.activeSelf)
            {
                ShowOverview();
                return;
            }
            // Keep the active Dropdown alive while Unity dismisses its option list.
            category = null;
            incomeOnly = null;
            pageIndex = 0;
            Refresh(revealCategory: true);
        }

        private void MovePage(int offset)
        {
            pageIndex += offset;
            Refresh();
        }

        private LegacyOpeningFinanceLedger.SeasonReport Report() => league.FinanceLedger.Report(periods[periodIndex], day);

        private static Dictionary<(Kind, bool), long> Totals(LegacyOpeningFinanceLedger.SeasonReport report) =>
            report.Entries.GroupBy(entry => (entry.kind, IsCredit(entry)))
                .ToDictionary(group => group.Key, group => group.Sum(entry => entry.amount));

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

        private void Refresh(bool restorePosition = false, bool revealCategory = false)
        {
            receipt.gameObject.SetActive(false);
            ledger.gameObject.SetActive(true);
            var report = Report();
            journalPicker.SetValueWithoutNotify(periodIndex);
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
            allCategories.transform.Find("Title").GetComponent<Text>().text = Localize("全部收支", "All transactions");
            var totals = Totals(report);
            categoryScroll.StopMovement();
            if (revealCategory && category == null)
                categoryScroll.content.anchoredPosition = Vector2.zero;
            foreach (var (kind, credit, _, button) in categories)
            {
                bool selected = kind == category && (incomeOnly == null || incomeOnly == credit);
                button.image.color = selected ? ActiveColor : ButtonColor;
                button.interactable = totals.TryGetValue((kind, credit), out long subtotal);
                var title = button.transform.Find("Title").GetComponent<Text>();
                title.text = CategoryName(kind, credit);
                title.color = button.interactable ? Color.white : Muted;
                var amount = button.transform.Find("Cost").GetComponent<Text>();
                amount.text = Cash(subtotal, true);
                amount.color = subtotal > 0 ? IncomeColor : subtotal < 0 ? ExpenseColor : Muted;
                if (selected && revealCategory)
                {
                    var row = (RectTransform)button.transform;
                    float top = -row.anchoredPosition.y;
                    float bottom = top + row.rect.height;
                    float offset = Mathf.Clamp(categoryScroll.content.anchoredPosition.y,
                        Mathf.Max(0, bottom - categoryScroll.viewport.rect.height), top);
                    categoryScroll.content.anchoredPosition = new Vector2(0, offset);
                }
            }

            var entries = report.Entries.Where(entry => (category == null || entry.kind == category) &&
                (incomeOnly == null || (IsCredit(entry)) == incomeOnly)).ToArray();
            // Collecting another award from the inbox can insert a row before the one we opened.
            if (restorePosition)
                pageIndex = SourcePage(entries);
            int pages = Math.Max(1, (entries.Length + transactions.Length - 1) / transactions.Length);
            pageIndex = Mathf.Clamp(pageIndex, 0, pages - 1);
            priorPage.gameObject.SetActive(pages > 1);
            nextPage.gameObject.SetActive(pages > 1);
            transactionPage.gameObject.SetActive(pages > 1);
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
                transactionStripes[index].gameObject.SetActive(entry < entries.Length);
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
                if (linked)
                {
                    // Keep a single selectable and make the date, category and amount open the same receipt.
                    var cell = row[2].rectTransform;
                    float width = transactionStripes[index].rectTransform.rect.width;
                    row[2].raycastPadding = new Vector4(-width * cell.anchorMin.x, 0, -width * (1 - cell.anchorMax.x), 0);
                }
                row[2].color = !linked ? Color.white : cash.amount < 0 ? ExpenseColor : IncomeColor;
                row[0].text = LegacyTitleGameSettings.FormatShortDate(cash.Day);
                row[1].text = CategoryName(cash.kind, IsCredit(cash));
                bool selected = highlightedPayment is { } chosen && paymentRows[index] is { } payment && SamePayment(chosen, payment) ||
                    payrollBill != null && payrollRows[index] == payrollBill ||
                    maintenanceBill != null && billRows[index] == maintenanceBill ||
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
                transactionStripes[index].color = selected ? ActiveColor : index % 2 == 0
                    ? new Color(0, 0, 0, .16f) : Color.clear;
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
            ClearReceiptSelection();
            repeatCampaign.gameObject.SetActive(false);
            claimPayment.gameObject.SetActive(false);
            nextPayment.gameObject.SetActive(false);
            teamResult.gameObject.SetActive(false);
            archivedBonus.gameObject.SetActive(false);
            statement.gameObject.SetActive(false);
            payrollBill = payrollRows[index];
            maintenanceBill = billRows[index];
            payrollReceipt.gameObject.SetActive(payrollBill != null);
            maintenanceItems.gameObject.SetActive(maintenanceBill != null);
            mediaCard.gameObject.SetActive(false);
            businessItems.gameObject.SetActive(businessRows[index] != null);
            sponsorCard.gameObject.SetActive(false);
            prizePodium.gameObject.SetActive(false);
            Fit(receiptLines.rectTransform, .035f, .035f, .965f, .965f);
            receiptLines.alignment = TextAnchor.MiddleLeft;
            if (payrollBill != null)
            {
                ShowPayrollReceipt();
                return;
            }
            if (prizeRows[index] is { } season)
            {
                highlightedPrize = season;
                if (TeamResultRequested != null && league.LeagueResultMail.VisibleTeamSeasons(day).Contains(season))
                    TeamResultRequested(season);
                else
                    ShowPrizeReceipt(season);
                return;
            }
            if (cupRows[index].Award is { } award)
            {
                highlightedCup = award;
                cupCategory = cupRows[index].Kind;
                cupStatements ??= new CupStatements((RectTransform)shell.parent, font, () =>
                {
                    cupStatements.Hide();
                    Refresh(restorePosition: true);
                    shell.gameObject.SetActive(true);
                });
                shell.gameObject.SetActive(false);
                cupStatements.Open(league, day, new[] { award }, 0);
                return;
            }
            if (campaignRows[index] is { } campaign)
            {
                highlightedCampaign = campaign;
                mediaCard.gameObject.SetActive(true);
                LegacyOpeningPublicityView.Card(mediaCard, campaign.Platform);
                Fit(receiptLines.rectTransform, .256f, .025f, .982f, .975f);
                receiptHeading.text = Localize("公关推广", "Publicity") + " · " +
                    LegacyOpeningPublicityView.PlatformName(campaign.Platform);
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
            if (maintenanceBill is { } bill && bill.PaidOn is { } paidOn)
            {
                receiptHeading.text = Localize("每月设施维护费", "Monthly facility upkeep") + "\n" +
                    Localize("出票 ", "Issued ") + FormatDate(bill.Day) + Localize(" · 支付 ", " · Paid ") + FormatDate(paidOn);
                receiptLines.text = "";
                while (maintenanceItems.childCount < bill.Lines.Count)
                    CreateStatementRow(maintenanceItems, "Maintenance Receipt Line ");
                int count = bill.Lines.Count;
                for (int i = 0; i < maintenanceItems.childCount; i++)
                {
                    var row = (RectTransform)maintenanceItems.GetChild(i);
                    row.gameObject.SetActive(i < count);
                    if (i >= count)
                        continue;
                    var line = bill.Lines[i];
                    int level = league.Construction.LevelOn(line.RoomId, bill.Day);
                    string title = LegacyOpeningFacilityCatalog.DisplayName(line.RoomId) +
                        Localize($" · {level} 级", $" · Lv. {level}");
                    SetExpenseLine(row, title, line.Cost, i, Math.Max(7, count));
                }
                receiptTotal.text = Localize("已支付合计 ", "Total paid ") + Cash(bill.Amount);
                ShowReceipt();
                return;
            }
            if (paymentRows[index] is not { } selected)
                return;
            highlightedPayment = selected;
            ShowSponsorReceipt(selected);
        }

        private void BindEndorsementReceipt(LegacyOpeningEndorsements.Receipt report)
        {
            while (businessItems.childCount < report.lines.Length)
            {
                var row = CreateStatementRow(businessItems, "Endorsement Receipt Line ");
                Fit((RectTransform)row.Find("title"), .075f, 0, .635f, 1);
                Fit((RectTransform)row.Find("value"), .645f, 0, .785f, 1);
                var icon = Rect("Product Icon", row, new Vector2(.005f, .07f), new Vector2(.07f, .93f))
                    .gameObject.AddComponent<Image>();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var template = Resources.Load<GameObject>("UI/Club/mail_content_endorsement_result")
                    .transform.Find("Items/item/ProductItem/Active/Buy/BtnBuy").GetComponent<Button>();
                var repeat = UnityEngine.Object.Instantiate(template, row, false);
                int index = row.GetSiblingIndex();
                BindAction(repeat, "Repeat Receipt Plan " + index, () =>
                {
                    if (highlightedEndorsement is { Pending: false } current)
                        RepeatEndorsementRequested?.Invoke(current, index);
                });
                var rect = (RectTransform)repeat.transform;
                rect.anchorMin = new Vector2(.806f, .5f);
                rect.anchorMax = new Vector2(.982f, .5f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(0, 38);
                rect.anchoredPosition = Vector2.zero;
                var label = repeat.GetComponentInChildren<Text>(true);
                label.font = font;
                label.raycastTarget = false;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 13;
                label.resizeTextMaxSize = 19;
            }
            bool available = league.Endorsements.FreeSlot(day) >= 0;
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
                var repeat = row.Find("Repeat Receipt Plan " + i).GetComponent<Button>();
                repeat.gameObject.SetActive(RepeatEndorsementRequested != null);
                LegacyOpeningEndorsementView.SetRepeatStatus(repeat,
                    league.Endorsements.RepeatProduct(report, i, day) != null, available);
            }
        }

        private static void SetExpenseLine(RectTransform row, string name, long amount, int index, int pageSize)
        {
            Fit(row, 0, 1 - (index + 1f) / pageSize, 1, 1 - (float)index / pageSize);
            var title = row.Find("title").GetComponent<Text>();
            title.color = Color.white;
            title.text = name;
            LegacyOpeningMailbox.SetFinanceAmount(row.Find("value").GetComponent<Text>(), -amount);
        }

        private void ShowPayrollReceipt()
        {
            var lines = LegacyOpeningMailbox.PayrollLines(payrollBill);
            receiptHeading.text = Localize("工资回单 · 入账 ", "Payroll receipt · Posted ") + FormatDate(payrollBill.Day);
            receiptLines.text = "";
            receiptTotal.text = Localize("本月已付合计 ", "Total paid for the month ") + Cash(-payrollBill.Amount);

            var items = payrollReceipt.content;
            while (items.childCount < lines.Count)
                CreateStatementRow(items, "Payroll Receipt Line ");
            // Keep seven complete lines at either end, even after a window resize.
            items.anchorMin = new Vector2(0, 1f - lines.Count / 7f);
            items.anchorMax = Vector2.one;
            items.sizeDelta = Vector2.zero;
            for (int i = 0; i < items.childCount; i++)
            {
                var row = (RectTransform)items.GetChild(i);
                row.gameObject.SetActive(i < lines.Count);
                if (i < lines.Count)
                    SetExpenseLine(row, lines[i].name, lines[i].salary, i, lines.Count);
            }
            payrollReceipt.StopMovement();
            items.anchoredPosition = Vector2.zero;
            ShowReceipt();
        }

        // Finished mail leaves the inbox after 30 days. Keep the posted prize auditable
        // without reviving the message or presenting a second claim button.
        private void BindPrizeClub(Graphic name, int teamId)
        {
            // UIClubIcon links today's club by ID. The archived prizes and places stay unchanged.
            var link = name.GetComponent<Button>() ?? name.gameObject.AddComponent<Button>();
            link.targetGraphic = name;
            BindAction(link, name.name, () =>
            {
                if (closePrizeClub != null || !prizePodium.gameObject.activeInHierarchy)
                    return;
                closePrizeClub = LegacyOpeningCupView.OpenClubLink(link, shell, "Finance Prize Club",
                    league, day, teamId, null, () => closePrizeClub = null, font);
            });
        }

        private void ShowPrizeReceipt(TeamSeason season)
        {
            var data = season.Data;
            var division = league.LeagueOptions.Single(option => option.Id == season.CompetitionId);
            Resources.Load<GameObject>("UI/Club/mailbox").GetComponentInChildren<LegacyOpeningMailbox>(true)
                .BindTeamSeasonPodium(prizePodium, league, season, font, BindPrizeClub);
            prizePodium.gameObject.SetActive(true);
            Fit(receiptLines.rectTransform, .46f, .035f, .98f, .965f);
            string resultDate = FormatDate(season.Day);
            string posted = FormatDate(new DateTime(data.claimedTicks));
            receiptHeading.text = Localize("联赛奖金回执", "League prize receipt") + " · " + division.DisplayName;
            receiptLines.text = Localize($"战队赛季结果 · {resultDate}\n第 {data.rank} 名 · {data.played} 场，胜 {data.wins} 场",
                $"Team results · {resultDate}\nRank {data.rank} · Played {data.played} · Won {data.wins}");
            receiptTotal.text = Localize($"联赛奖金已到账 · {posted}", $"League prize paid · {posted}") +
                "    " + Cash(data.prize);
            if (league.LeagueSponsors.SeasonBonus(data.season, day) is { } bonus)
            {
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
            prizePodium.gameObject.SetActive(false);
            archivedBonus.gameObject.SetActive(false);
            var season = TeamResultRequested == null ? null : league.LeagueResultMail.TeamResultForBonus(selected, day);
            teamResult.gameObject.SetActive(season != null);
            if (season != null)
                teamResult.GetComponentInChildren<Text>(true).text = LegacyOpeningMailbox.TeamPrizeAction(league, season);
            bool more = payments.Any(row => !row.paid && !SamePayment(row, selected));
            claimPayment.gameObject.SetActive(!selected.paid);
            nextPayment.gameObject.SetActive(more);
            sponsorCard.gameObject.SetActive(true);
            mediaCard.gameObject.SetActive(false);
            LegacyOpeningMailbox.BindLeagueCard(sponsorCard, contract.Offer, sponsors, contract.Offer.DisplayName, contract.Starts);
            Fit(receiptLines.rectTransform, .389f, .767f, .98f, .975f);
            receiptLines.alignment = TextAnchor.MiddleLeft;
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
            var stripe = row.gameObject.AddComponent<Image>();
            stripe.raycastTarget = false;
            stripe.color = row.GetSiblingIndex() % 2 == 0 ? new Color(0, 0, 0, .18f) : Color.clear;
            foreach (var text in row.GetComponentsInChildren<Text>(true))
            {
                text.font = font;
                text.raycastTarget = false;
            }
            row.Find("value").GetComponent<Text>().alignment = TextAnchor.MiddleRight;
            row.name = prefix + row.GetSiblingIndex();
            PrepareCards(row);
            Stretch((RectTransform)row.Find("title"), .025f, .725f);
            Stretch((RectTransform)row.Find("value"), .735f, .975f);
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
                var link = row.gameObject.AddComponent<Button>();
                link.targetGraphic = row.GetComponent<Image>();
                link.targetGraphic.raycastTarget = true;
            }
            float height = Mathf.Min(.26f, 1f / payments.Length);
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
                link.image.color = i == focus ? ActiveColor : new Color(0, 0, 0, .18f);
                title.color = Color.white;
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
            ledger.gameObject.SetActive(false);
            // Payroll needs no action strip. Restore it for other receipts and contracts.
            Fit((RectTransform)payrollReceipt.transform.parent, .005f,
                payrollReceipt.gameObject.activeSelf ? .2f : .31f, .995f, .835f);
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
                0 => Line(name, detail, value, 19, .023f, bottom, .166f, top),
                1 => Line(name, detail, value, 19, .175f, bottom, .39f, top),
                2 => Line(name, detail, value, 19, .401f, bottom, .742f, top),
                _ => Line(name, detail, value, 19, .755f, bottom, .977f, top, TextAnchor.MiddleRight)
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

        private static void Fit(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private RectTransform Band(string name, Transform parent, string style, float left, float bottom, float right, float top)
        {
            var source = overview.Find(style).GetComponent<Image>();
            var rect = Rect(name, parent, new Vector2(left, bottom), new Vector2(right, top));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = source.sprite;
            image.type = source.type;
            image.color = source.color;
            image.raycastTarget = false;
            return rect;
        }

        private Button PeriodArrow(string name, Button source, float left, int offset)
        {
            var arrow = UnityEngine.Object.Instantiate(source, ledger, false);
            Fit((RectTransform)arrow.transform, left, .935f, left + .069f, .987f);
            return BindAction(arrow, name, () => MovePeriod(offset));
        }

        private static Button BindAction(Button button, string name, Action click)
        {
            button.name = name;
            button.targetGraphic.raycastTarget = true;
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

        private Button CategoryButton(string name, RectTransform parent, string caption, Action click,
            RectTransform source = null)
        {
            // Use the season report's UIClubFinanceIncomeItem columns even in the narrow journal list.
            source ??= (RectTransform)overview.Find("Scroll ViewIncome/Viewport/Item (1)");
            var item = UnityEngine.Object.Instantiate(source, parent, false);
            item.gameObject.SetActive(true);
            var button = item.gameObject.AddComponent<Button>();
            button.targetGraphic = item.gameObject.AddComponent<Image>();
            var title = item.Find("Title").GetComponent<Text>();
            var amount = item.Find("Cost").GetComponent<Text>();
            bool subtotal = caption.Length == 0;
            title.text = caption;
            title.color = Color.white;
            Fit(title.rectTransform, .025f, 0, subtotal ? .608f : .975f, 1);
            amount.gameObject.SetActive(subtotal);
            amount.alignment = TextAnchor.MiddleRight;
            Fit(amount.rectTransform, .618f, 0, .975f, 1);
            return BindAction(button, name, click);
        }

        private Button ActionButton(string name, Transform parent, string caption, float left, float bottom, float right,
            float top, Action click)
        {
            var button = UnityEngine.Object.Instantiate(actionTemplate, parent, false);
            Fit((RectTransform)button.transform, left, bottom, right, top);
            var text = button.GetComponentInChildren<Text>(true);
            Fit(text.rectTransform, .02f, .02f, .98f, .98f);
            text.font = font;
            text.text = caption;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            PrepareCards(button.transform);
            return BindAction(button, name, click);
        }

        private static string Cash(long amount, bool signed = false) =>
            LegacyTitleGameSettings.FormatMoney(amount, signed);
    }
}
