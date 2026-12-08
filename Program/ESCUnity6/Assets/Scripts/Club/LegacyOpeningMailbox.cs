using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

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
                date.text = fixture.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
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
        private LegacyOpeningMailGroup facilityGroup;
        private Text facilityReceipt;
        private LegacyOpeningLeague league;
        private DateTime currentDate;
        private int welcomeGroup;
        private bool showingFacility;

        internal event Action FacilityReportRead;
        private static string FacilitySubject(LegacyOpeningConstruction.Project report) =>
            report.Quote.Level == 1 ? "设施建造完成" : "设施升级完成";

        private void Awake()
        {
            close.onClick.AddListener(() => gameObject.SetActive(false));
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
        }

        public void Show(LegacyOpeningLeague state, DateTime date)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before opening the mailbox.");
            league = state;
            currentDate = date;
            gameObject.SetActive(true);
            ResetMailShell();
            category.SetValueWithoutNotify(0);
            message.SetActive(false);
            if (facilityReceipt != null)
                facilityReceipt.transform.parent.gameObject.SetActive(false);
            showingFacility = false;
            HidePayroll();
            Refresh();
        }

        private void Refresh()
        {
            if (league == null)
                return;
            HideCupReward();
            HideRegistration();
            HideSponsor();
            HideWinterTransfer();
            HidePlayerReports();
            HideMemberEvent();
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
                facilityGroup.Show(true, date, FacilitySubject(report), "俱乐部设施");
                facilityGroup.SetReadState(report.ReportRead, showingFacility);
            }
            else if (facilityGroup != null)
                facilityGroup.gameObject.SetActive(false);
            var payrollReport = RefreshPayrollGroups();
            var cupAward = RefreshCupRewardGroups();
            var registration = RefreshRegistrationGroups();
            var transfer = RefreshWinterTransferGroup();
            var sponsor = RefreshSponsorGroups();
            var training = RefreshTrainingGroups();
            var injury = RefreshInjuryGroups();
            var social = RefreshSocialGroups();
            var memberEvent = RefreshMemberEventGroups();
            CollectMailRows(facilityVisible ? report : null, transfer);
            noMessage.gameObject.SetActive(mailRows.Count == 0);
            LayoutGroups(true);
            list.StopMovement();
            list.verticalNormalizedPosition = 1;
            if (payrollReport != null && league.Payroll.HasPending)
                OpenPayroll(payrollReport);
            else if (transfer != null && league.HasPendingWinterTransfer)
                OpenWinterTransfer(transfer);
            else if (registration != null && league.HasPendingCupRegistration)
                OpenRegistration(registration);
            else if (cupAward != null && league.HasPendingCupRewards)
                OpenCupReward(cupAward);
            else if (training != null && !training.IsAcknowledged)
                OpenTrainingReport(training);
            else if (injury != null && !injury.IsAcknowledged)
                OpenInjuryNotice(injury);
            else if (memberEvent is { Pending: true })
                OpenMemberEvent(memberEvent);
            else if (social != null && social.Pending())
                OpenSocialMail(social);
            else if (sponsor is { Pending: true } pendingSponsor)
                OpenSponsorNotice(pendingSponsor);
            else if (mailRows.Count != 0)
                (mailRows.FirstOrDefault(entry => !entry.Group.Read) ?? mailRows[0]).Group.Open();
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
            var quote = report.Quote;
            string room = LegacyOpeningFacilityCatalog.Name(quote.RoomId);
            facilityReceipt.text = FacilitySubject(report) + "\n\n" + room + $" · {quote.Level} 级\n" +
                "完工日期：" + report.CompletionDay.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "\n" +
                FormattableString.Invariant($"建设费用：${quote.Terms.Price:N0}\n每月维护费：${quote.Terms.MonthlyFee:N0}");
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
