using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox : MonoBehaviour
    {
        [Serializable]
        private sealed class FriendlyCard
        {
            public Text date;
            public LegacyClubBadgeView team1, team2;

            public void Show(LegacyOpeningLeague.FriendlyFixture fixture, LegacyOpeningLeague league, Color[] palette)
            {
                var first = league.Teams.Single(team => team.Id == fixture.Team1Id);
                var second = league.Teams.Single(team => team.Id == fixture.Team2Id);
                team1.ShowNamedBadge(first.Name, first.BadgeFigure, palette);
                team2.ShowNamedBadge(second.Name, second.BadgeFigure, palette);
                date.text = LegacyTitleGameSettings.FormatDate(fixture.Date);
            }
        }

        [SerializeField] private Dropdown category;
        [SerializeField] private Text unreadCount, noMessage, sender;
        [SerializeField] private Button close;
        [SerializeField] private ScrollRect list, messageScroll;
        [SerializeField] private LegacyOpeningMailGroup groupTemplate;
        [SerializeField] private GameObject message;
        [SerializeField] private RectTransform welcomeLayout;
        [SerializeField] private FriendlyCard[] friendlies;
        [SerializeField] private string[] groupLabels;
        [SerializeField] private string addressLabel, todayLabel, daysAgoFormat;

        private LegacyOpeningMailGroup[] groups;
        private Action refreshMailCaptions;
        private LegacyOpeningMailGroup facilityGroup;
        private Text facilityReceipt;
        private LegacyOpeningLeague league;
        private DateTime currentDate;
        private int welcomeGroup;
        private bool showingFacility;

        internal event Action FacilityReportRead;
        internal event Action FacilityRequested;
        private Button openCompletedFacility;
        private static string FacilitySubject(LegacyOpeningConstruction.Project report) =>
            report.Quote.Level == 1 ? Localize("设施建造完成", "Construction complete") : Localize("设施升级完成", "Upgrade complete");

        private Action returnToSponsor;
        private RectTransform preparationShade;

        internal void SetPreparationOverlay(bool show)
        {
            if (!show)
            {
                preparationShade?.gameObject.SetActive(false);
                return;
            }
            transform.SetAsLastSibling();
            // UIEmail is anchored to the narrow inbox column. Cover the entire home so
            // clicks outside the paper cannot start a game or change the selected sponsor.
            if (preparationShade == null)
            {
                preparationShade = new GameObject("Match Report Backdrop", typeof(RectTransform), typeof(Image))
                    .GetComponent<RectTransform>();
                preparationShade.SetParent(transform, false);
                preparationShade.SetAsFirstSibling();
                preparationShade.GetComponent<Image>().color = new Color(.025f, .038f, .06f, .88f);
            }
            var home = (RectTransform)transform.parent;
            preparationShade.sizeDelta = home.rect.size;
            preparationShade.position = home.TransformPoint(home.rect.center);
            preparationShade.gameObject.SetActive(true);
        }

        private void OnDisable()
        {
            LegacyOpeningResearchForm.Dismiss(researchSpaceDialog);
            masteryHint?.Hide();
            injurySidebar?.ClosePool();
            CloseMatchParticipant();
            SetPreparationOverlay(false);
            returnToSponsor = null;
            RestoreEndorsementSource = null;
            ReturnToCupSponsors = null;
        }

        private void Awake()
        {
            close.onClick.AddListener(() =>
            {
                var resume = returnToSponsor;
                gameObject.SetActive(false);
                resume?.Invoke();
            });
            var filterTitle = category.transform.Find("title").GetComponent<Text>();
            filterTitle.resizeTextMaxSize = filterTitle.fontSize;
            filterTitle.resizeTextMinSize = 12;
            filterTitle.resizeTextForBestFit = true;
            filterTitle.raycastTarget = false;
            category.onValueChanged.AddListener(_ => Refresh());
            InitializeMailShell();
            groups = new LegacyOpeningMailGroup[groupLabels.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                var group = Instantiate(groupTemplate, list.content, false);
                var rect = (RectTransform)group.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                group.Initialize(groupLabels[i], OpenWelcome);
                group.UseAsDateHeader();
                group.gameObject.SetActive(true);
                groups[i] = group;
            }
            // Bind the original headers and welcome paper before any player or club names are populated.
            var refresh = BindCaptions(gameObject);
            string[] options = category.options.Select(option => option.text).ToArray();
            string[] translated = { "All", "Match", "Team", "Player", "Sponsor", "Transfer", "Media room",
                "Investment & Endorsement", "Finance", "Facility" };
            string address = addressLabel, today = todayLabel, ago = daysAgoFormat;
            refreshMailCaptions = () =>
            {
                refresh();
                // The third group includes mail retained across a month boundary.
                groups[2].SetCategoryLabel(Localize("更早", "Earlier"));
                addressLabel = Localize(address, "From");
                todayLabel = Localize(today, "Today");
                daysAgoFormat = Localize(ago, "{0:D}d ago");
                for (int i = 0; i < options.Length && i < translated.Length; i++)
                    category.options[i].text = Localize(options[i], translated[i]);
                filterTitle.text = Localize("邮件类型", "Mail type");
                category.RefreshShownValue();
            };
        }

        public void Show(LegacyOpeningLeague state, DateTime date) => ShowInbox(state, date, false);

        internal void ShowInbox(LegacyOpeningLeague state, DateTime date, bool preferPending,
            LegacyOpeningFacilityMaintenance.Statement bill = null, LegacyOpeningEndorsements.Receipt endorsement = null,
            bool teamOnly = false, LegacyOpeningTraining.Completion trainee = null,
            LegacyOpeningPublicity.Campaign campaign = null, LegacyOpeningCupRegistration.Mail registration = null,
            LegacyOpeningCupRewards.Award reward = null, LegacyOpeningLeagueSponsors.Notice? sponsor = null,
            Action returnToPayment = null, LegacyOpeningLeagueResultMail.TeamSeason teamResult = null,
            LegacyOpeningPayroll.Statement payroll = null, Action returnToCupSponsors = null)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before opening the mailbox.");
            league = state;
            currentDate = date;
            leagueOfferDraft = null;
            gameObject.SetActive(true);
            refreshMailCaptions();
            ResetMailShell();
            returnToSponsor = returnToPayment;
            RestoreEndorsementSource = null;
            ReturnToCupSponsors = returnToCupSponsors;
            // Avoid replacing a finance page already waiting for another report to close.
            allowCupLedger = returnToPayment == null || reward != null;
            allowEndorsementActions = returnToPayment == null || endorsement != null;
            bool financeBill = payroll != null || (bill != null && returnToPayment != null);
            category.SetValueWithoutNotify(returnToCupSponsors != null ? EndorsementCategory :
                financeBill ? FinanceCategory : sponsor.HasValue ? SponsorCategory :
                teamOnly || teamResult != null ? TeamCategory : 0);
            message.SetActive(false);
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            showingFacility = false;
            HidePayroll();
            RefreshInbox(preferPending, bill, endorsement, trainee, campaign, registration, reward,
                sponsor: sponsor, teamResult: teamResult, payroll: payroll);
        }

        private void Refresh() => RefreshInbox(false);

        private void RefreshInbox(bool preferPending, LegacyOpeningFacilityMaintenance.Statement bill = null,
            LegacyOpeningEndorsements.Receipt endorsement = null, LegacyOpeningTraining.Completion trainee = null,
            LegacyOpeningPublicity.Campaign campaign = null,
            LegacyOpeningCupRegistration.Mail registration = null, LegacyOpeningCupRewards.Award reward = null,
            LegacyOpeningMailGroup returnGroup = null, LegacyOpeningLeagueSponsors.Notice? sponsor = null,
            LegacyOpeningLeagueResultMail.TeamSeason teamResult = null, LegacyOpeningPayroll.Statement payroll = null,
            bool restoreSponsorStatement = false)
        {
            if (league == null)
                return;
            HideCupReward();
            HideRegistration();
            HideSponsor();
            HideWinterTransfer();
            HidePlayerReports();
            HideMemberEvent();
            HideRetirementMail();
            HideStaffRecruitmentPaper();
            HideStaffContractNotice();
            HideFinanceRisk();
            HideFacilityMaintenance();
            var letter = league.WelcomeMail;
            bool visible = letter != null && category.value == 0;
            welcomeGroup = -1;
            string dateLabel = string.Empty;
            if (visible)
            {
                welcomeGroup = GroupFor(letter.Date, currentDate);
                dateLabel = letter.Date.Date == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - letter.Date).Days);
            }
            for (int i = 0; i < groups.Length; i++)
                groups[i].Show(i == welcomeGroup, dateLabel);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(letter.IsRead, selected: false);
            var report = league.FacilityMail;
            bool facilityVisible = report != null && (category.value == 0 || category.value == FacilityCategory);
            if (facilityVisible)
            {
                if (facilityGroup == null)
                {
                    facilityGroup = Instantiate(groupTemplate, list.content, false);
                    var rect = (RectTransform)facilityGroup.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    facilityGroup.Initialize("建设", OpenFacilityReport);
                }
                facilityGroup.gameObject.SetActive(true);
                string date = report.CompletionDay == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - report.CompletionDay).Days);
                facilityGroup.Show(true, date, FacilitySubject(report), Localize("俱乐部设施", "Club facilities"));
                facilityGroup.SetReadState(report.ReportRead, showingFacility);
            }
            else if (facilityGroup != null)
                facilityGroup.gameObject.SetActive(false);
            RefreshFinanceRiskGroups();
            RefreshFacilityMaintenanceGroups();
            RefreshPublicityGroups();
            RefreshEndorsementGroups();
            RefreshPayrollGroups();
            RefreshCupRewardGroups();
            RefreshRegistrationGroups();
            RefreshCupNoticeGroups();
            var transfer = RefreshWinterTransferGroup();
            RefreshSponsorGroups();
            RefreshTrainingGroups();
            RefreshInjuryGroups();
            RefreshSocialGroups();
            RefreshMemberEventGroups();
            RefreshRetirementGroups();
            RefreshContractDepartureGroups();
            RefreshContractReminderGroups();
            RefreshOutgoingSaleGroups();
            RefreshStaffRecruitmentGroups();
            RefreshStaffContractGroups();
            RefreshMatchMailGroups();
            RefreshLeagueResultGroups();
            CollectMailRows(facilityVisible ? report : null, transfer);
            noMessage.gameObject.SetActive(mailRows.Count == 0);
            LayoutGroups(true);
            list.StopMovement();
            list.verticalNormalizedPosition = 1;
            if (restoreSponsorStatement)
            {
                // Returning from finance must not open or auto-confirm a different letter.
                if (sponsor is { } origin && sponsorGroups.TryGetValue(origin.Key, out var group) && group.HasMail)
                    OpenSponsorNotice(origin, restoreStatement: true);
                else
                    HideMailShell();
                return;
            }
            if (mailRows.Count != 0)
            {
                MailRow selected = returnGroup == null ? null : mailRows.FirstOrDefault(entry => entry.Group == returnGroup);
                if (teamResult != null)
                {
                    // Resolve after rebuilding the team filter. Never auto-confirm an unrelated unread message.
                    if (!visibleTeamSeasonResults.Contains(teamResult) ||
                        !leagueResultGroups.TryGetValue(teamResult.Id, out var resultGroup))
                        return;
                    selected = mailRows.FirstOrDefault(entry => entry.Group == resultGroup);
                    if (selected == null)
                        return;
                }
                if (sponsor is { } targetSponsor && sponsorGroups.TryGetValue(targetSponsor.Key, out var sponsorGroup))
                    selected = mailRows.FirstOrDefault(entry => entry.Group == sponsorGroup);
                if (registration != null && registrationGroups.TryGetValue(registration, out var invitation))
                    selected = mailRows.FirstOrDefault(entry => entry.Group == invitation);
                if (reward != null)
                {
                    if (!cupRewardGroups.TryGetValue(reward, out var settlement))
                        return;
                    selected = mailRows.FirstOrDefault(entry => entry.Group == settlement);
                    if (selected == null)
                        return;
                }
                if (payroll != null || bill != null)
                {
                    // Opening a different row can debit the wrong bill when auto-confirm is enabled.
                    LegacyOpeningMailGroup target;
                    if (payroll != null)
                        payrollGroups.TryGetValue(payroll, out target);
                    else
                        maintenanceGroups.TryGetValue(bill, out target);
                    selected = mailRows.FirstOrDefault(entry => entry.Group == target);
                    if (selected == null)
                        return;
                }
                if (endorsement != null)
                {
                    if (!endorsementGroups.TryGetValue(endorsement, out var reportGroup))
                        return;
                    selected = mailRows.FirstOrDefault(entry => entry.Group == reportGroup);
                    if (selected == null)
                        return;
                }
                if (campaign != null && publicityGroups.TryGetValue(campaign, out var campaignGroup))
                    selected = mailRows.FirstOrDefault(entry => entry.Group == campaignGroup);
                if (trainee != null && league.Training.Visible(currentDate).FirstOrDefault(item =>
                    item.Completions.Contains(trainee)) is { } trainingReport &&
                    trainingGroups.TryGetValue(trainingReport.Day, out var trainingGroup))
                    selected = mailRows.FirstOrDefault(entry => entry.Group == trainingGroup);
                if (selected == null && preferPending)
                {
                    var result = league.MatchMail.Visible(currentDate).FirstOrDefault(notice =>
                        notice.type == LegacyOpeningSettings.EmailType.MatchResult && notice.Pending && notice.Day == currentDate.Date);
                    if (result != null && matchMailGroups.TryGetValue(result.Key, out var group))
                        selected = mailRows.FirstOrDefault(entry => entry.Group == group);
                    selected ??= mailRows.FirstOrDefault(entry => entry.NeedsReply());
                }
                selected ??= mailRows.FirstOrDefault(entry => !entry.Group.Read) ??
                    mailRows.FirstOrDefault(entry => entry.NeedsReply()) ?? mailRows[0];
                selected.Group.Open();
                if (trainee != null && showingTraining != null && showingTraining.Completions.Contains(trainee))
                {
                    traineeIndex = showingTraining.Completions.TakeWhile(item => item != trainee).Count();
                    ShowTrainingPage();
                }
            }
            else
            {
                if (!message.activeSelf)
                    HideMailShell();
                RefreshUnreadCount();
            }
        }

        private void OpenWelcome()
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            var letter = league.WelcomeMail;
            if (league.FriendlyFixtures.Count != friendlies.Length)
                throw new InvalidOperationException("Welcome mail requires both scheduled friendlies.");
            for (int i = 0; i < friendlies.Length; i++)
                friendlies[i].Show(league.FriendlyFixtures[i], league, league.IdentityEditConfig.Colors);
            showingFacility = false;
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            if (facilityGroup != null && league.FacilityMail is { } report)
                facilityGroup.SetReadState(report.ReportRead, selected: false);
            groups[welcomeGroup].SetExpanded(true);
            message.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(welcomeLayout);
            messageScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, welcomeLayout.rect.height);
            messageScroll.StopMovement();
            messageScroll.content.anchoredPosition = Vector2.zero;
            letter.MarkRead();
            groups[welcomeGroup].SetReadState(letter.IsRead, selected: true);
            RefreshUnreadCount();
        }

        private void OpenFacilityReport()
        {
            var report = league.FacilityMail;
            if (report == null)
                return;
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            if (facilityReceipt == null)
            {
                var rect = CreateMailPaper("Facility Completion Report");
                openCompletedFacility = CreateFinanceMailConfirmation(rect, "Manage Completed Facility",
                    () => FacilityRequested?.Invoke());
                var content = new GameObject("Facility Completion Details", typeof(RectTransform), typeof(Text));
                var body = (RectTransform)content.transform;
                body.SetParent(rect, false);
                body.anchorMin = Vector2.zero;
                body.anchorMax = Vector2.one;
                body.offsetMin = new Vector2(28, 22);
                body.offsetMax = new Vector2(-28, -30);
                facilityReceipt = content.GetComponent<Text>();
                facilityReceipt.font = sender.font;
                facilityReceipt.fontSize = 26;
                facilityReceipt.lineSpacing = 1.4f;
                facilityReceipt.color = new Color(0.93f, 0.96f, 1f, 1f);
                facilityReceipt.raycastTarget = false;
            }
            showingFacility = true;
            message.SetActive(false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);
            facilityReceipt.transform.parent.gameObject.SetActive(true);
            openCompletedFacility.gameObject.SetActive(FacilityRequested != null);
            openCompletedFacility.transform.GetChild(0).GetComponent<Text>().text = Localize("俱乐部建设", "Facilities");
            var quote = report.Quote;
            string room = LegacyOpeningFacilityCatalog.DisplayName(quote.RoomId);
            facilityReceipt.text = FacilitySubject(report) + "\n\n" + room + Localize($" · {quote.Level} 级\n", $" · Lv. {quote.Level}\n") +
                Localize("完工日期：", "Completed  ") + FormatDate(report.CompletionDay) + "\n" +
                Localize("建设费用：", "Construction cost  ") + FormatMoney(quote.Terms.Price) + "\n" +
                Localize("每月维护费：", "Monthly upkeep  ") +
                FormatMoney(LegacyOpeningFacilityMaintenance.RoomFee(quote.RoomId, quote.Terms.MonthlyFee));
            bool changed = !report.ReportRead;
            report.ReportRead = true;
            facilityGroup.SetExpanded(true);
            facilityGroup.SetReadState(read: true, selected: true);
            RefreshUnreadCount();
            if (changed)
                FacilityReportRead?.Invoke();
        }

        private void RefreshUnreadCount()
        {
            unreadCount.text = league.UnreadMailCount.ToString(CultureInfo.InvariantCulture);
            foreach (var entry in mailRows)
                entry.Group.SetPending(entry.NeedsReply());
        }

        private void LateUpdate()
        {
            masteryHint?.Follow();
            if (league != null)
                LayoutGroups(false);
        }

        private void LayoutGroups(bool immediate)
        {
            const float gap = 10;
            float y = 0;
            foreach (var group in groups)
            {
                var rect = (RectTransform)group.transform;
                var position = new Vector2(0, -y);
                if (rect.anchoredPosition != position)
                    rect.anchoredPosition = position;
                y += group.StepLayout(immediate) + gap;
            }
            if (list.content.sizeDelta.y != y - gap)
                list.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, y - gap);
        }
    }
}
