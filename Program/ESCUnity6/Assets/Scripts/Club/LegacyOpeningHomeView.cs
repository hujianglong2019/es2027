using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningHomeView : MonoBehaviour
    {
        [Serializable]
        private sealed class Navigation
        {
            public string name;
            public Sprite icon;
        }

        [SerializeField] private Text date, weekday, funds, credit, cupPoints;
        [SerializeField] private string[] weekdayLabels;
        [SerializeField] private Color green, yellow, red;
        [SerializeField] private LegacyClubBadgeView clubBadge;
        [SerializeField] private LegacyOpeningHomeNav navTemplate;
        [SerializeField] private Navigation[] navigation;
        [SerializeField] private LegacyOpeningMailbox mailboxPrefab;
        [SerializeField] private LegacyOpeningMobaOverview pregamePrefab;

        private LegacyOpeningLeague league;
        private LegacyOpeningHomeNav email, pregameNav;
        private LegacyOpeningMailbox mailbox;
        private LegacyOpeningMobaOverview pregame;

        private void CreateNavigation()
        {
            foreach (var item in navigation)
            {
                var button = Instantiate(navTemplate, navTemplate.transform.parent, false);
                button.name = item.name;
                Action open = null;
                switch (item.name)
                {
                    case "email":
                        email = button;
                        open = OpenEmail;
                        break;
                    case "pergame":
                        pregameNav = button;
                        open = OpenPregame;
                        break;
                }
                button.Bind(item.icon, open);
                button.gameObject.SetActive(true);
            }
        }

        public void Show(LegacyOpeningLeague state)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying the original club home.");
            league = state;
            if (email == null)
                CreateNavigation();
            gameObject.SetActive(true);
            var openingDate = league.OpeningDate;
            date.text = openingDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            weekday.text = weekdayLabels[(int)openingDate.DayOfWeek];
            funds.text = FormattableString.Invariant($"${league.InitialFunds:N0}");
            funds.color = FundsColor(league);
            credit.text = league.InitialCredit.ToString(CultureInfo.InvariantCulture);
            cupPoints.text = LegacyOpeningLeague.InitialCupPoints.ToString(CultureInfo.InvariantCulture);
            var club = league.PlayerClub;
            clubBadge.ShowNamedBadge(club.Name, club.BadgeFigure, league.IdentityEditConfig.Colors);
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            if (pregame != null)
                pregame.Close();
            email.SetSelected(false);
            UpdateUnread();
            if (league.WelcomeMail is { IsRead: false })
                OpenEmail();
        }

        private Color FundsColor(LegacyOpeningLeague state)
        {
            float monthlyCost = 0;
            foreach (var member in state.PlayerTeam.Members)
                monthlyCost += member.Contract.MonthlySalary;
            monthlyCost += state.Coach.Value.MonthlySalary;
            monthlyCost += state.Observer.Value.MonthlySalary;
            float remainingMonths = state.InitialFunds / monthlyCost;
            return remainingMonths >= 12 ? green : remainingMonths >= 6 ? yellow : red;
        }

        private void OpenEmail()
        {
            if (mailbox == null)
                mailbox = Instantiate(mailboxPrefab, transform, false);
            if (pregame != null)
                pregame.Close();
            email.SetSelected(true);
            mailbox.Show(league, league.OpeningDate);
            UpdateUnread();
        }

        private void OpenPregame()
        {
            if (pregame == null)
            {
                pregame = Instantiate(pregamePrefab, transform, false);
                pregame.Closed += () => pregameNav.SetSelected(false);
            }
            // This HUD is scoped to the confirmed opening, before any results or day advancement exist.
            pregame.Show(league, league.GetNextPlayerFixture(league.OpeningDate, _ => false));
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            pregameNav.SetSelected(true);
        }

        private void UpdateUnread() =>
            email.SetUnreadCount(league.WelcomeMail is { IsRead: false } ? 1 : 0);
    }
}
