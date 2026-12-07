using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMailbox : MonoBehaviour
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
        private LegacyOpeningLeague league;
        private DateTime currentDate;
        private int welcomeGroup;

        private void Awake()
        {
            close.onClick.AddListener(() => gameObject.SetActive(false));
            category.onValueChanged.AddListener(_ => Refresh());
            groups = new LegacyOpeningMailGroup[groupLabels.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                var group = Instantiate(groupTemplate, list.content, false);
                var rect = (RectTransform)group.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                group.Initialize(groupLabels[i], OpenWelcome);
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
            category.SetValueWithoutNotify(0);
            message.SetActive(false);
            Refresh();
        }

        private void Refresh()
        {
            if (league == null)
                return;
            var letter = league.WelcomeMail;
            bool visible = letter != null && category.value == 0;
            welcomeGroup = -1;
            string dateLabel = string.Empty;
            if (visible)
            {
                var weekStart = currentDate.AddDays(-(int)currentDate.DayOfWeek);
                welcomeGroup = letter.Date > weekStart ? 0 : letter.Date > weekStart.AddDays(-7) ? 1 : 2;
                dateLabel = letter.Date.Date == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - letter.Date).Days);
            }
            for (int i = 0; i < groups.Length; i++)
                groups[i].Show(i == welcomeGroup, dateLabel);
            noMessage.gameObject.SetActive(!visible);
            LayoutGroups(true);
            list.StopMovement();
            list.verticalNormalizedPosition = 1;
            if (visible)
                OpenWelcome();
            else
                RefreshUnreadCount();
        }

        private void OpenWelcome()
        {
            var letter = league.WelcomeMail;
            if (league.FriendlyFixtures.Count != friendlies.Length)
                throw new InvalidOperationException("Welcome mail requires both scheduled friendlies.");
            for (int i = 0; i < friendlies.Length; i++)
                friendlies[i].Show(league.FriendlyFixtures[i], league, league.IdentityEditConfig.Colors);
            sender.text = addressLabel + ":" + LegacyOpeningLeague.WelcomeLetter.Sender;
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

        private void RefreshUnreadCount() =>
            unreadCount.text = league.WelcomeMail is { IsRead: false } ? "1" : "0";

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
