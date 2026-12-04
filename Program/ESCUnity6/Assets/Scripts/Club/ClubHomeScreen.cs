using System;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class ClubHomeScreen : MonoBehaviour
    {
        private enum Section { Roster, Finance, Schedule }

        [SerializeField] private TMP_Text clubName;
        [SerializeField] private TMP_Text date;
        [SerializeField] private TMP_Text league;
        [SerializeField] private TMP_Text bodyTitle;
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text detail;
        [SerializeField] private TMP_Text status;
        [SerializeField] private Button rosterTab;
        [SerializeField] private Button financeTab;
        [SerializeField] private Button scheduleTab;
        [SerializeField] private Button advanceDay;

        private ClubProfile profile;
        private Section section;

        internal void Open(ClubProfile club, UnityAction continueToNextDay)
        {
            rosterTab.onClick.AddListener(() => Select(Section.Roster));
            financeTab.onClick.AddListener(() => Select(Section.Finance));
            scheduleTab.onClick.AddListener(() => Select(Section.Schedule));
            advanceDay.onClick.AddListener(continueToNextDay);
            Render(club);
            SetStatus("已载入本地存档");
            gameObject.SetActive(true);
        }

        internal void Render(ClubProfile club)
        {
            profile = club;
            clubName.text = club.clubName;
            date.text = $"{FormatDate(club.CurrentDate)}  /  第 {club.elapsedDays + 1} 天";
            league.text = club.management.leagueName;
            advanceDay.interactable = club.CurrentDate < DateTime.MaxValue.Date;
            Select(section);
        }

        internal void SetStatus(string message) => status.text = message;

        private void Select(Section selected)
        {
            section = selected;
            rosterTab.interactable = selected != Section.Roster;
            financeTab.interactable = selected != Section.Finance;
            scheduleTab.interactable = selected != Section.Schedule;

            switch (selected)
            {
                case Section.Roster:
                    ShowRoster();
                    break;
                case Section.Finance:
                    ShowFinance();
                    break;
                case Section.Schedule:
                    ShowSchedule();
                    break;
            }
        }

        private void ShowRoster()
        {
            bodyTitle.text = "首发名单";
            var rows = new StringBuilder();
            foreach (var member in profile.management.roster)
                rows.Append(member.role).Append("    ").AppendLine(member.nickname);
            body.text = rows.ToString().TrimEnd();
            detail.text = $"{profile.management.roster.Length} 名首发选手";
        }

        private void ShowFinance()
        {
            string funds = profile.initialFunds.ToString("N0", CultureInfo.InvariantCulture);
            bodyTitle.text = "俱乐部财务";
            body.text = $"当前资金    {funds}\n信用等级    {profile.management.credit}\n\n开局入账    +{funds}";
            detail.text = "本版推进日期不结算工资或比赛收入。";
        }

        private void ShowSchedule()
        {
            bodyTitle.text = "首季常规赛";
            var upcoming = new StringBuilder();
            int visible = 0;
            DateTime start = profile.management.StartDate;
            foreach (var match in profile.management.fixtures)
            {
                if (match.dayOffset < profile.elapsedDays)
                    continue;

                DateTime matchDate = start.AddDays(match.dayOffset);
                upcoming.Append(match.dayOffset == profile.elapsedDays ? "今天" : FormatDate(matchDate));
                upcoming.Append("    对阵 ").AppendLine(match.opponentName);
                if (++visible == 4)
                    break;
            }
            body.text = visible == 0 ? "本赛季没有后续常规赛。" : upcoming.ToString().TrimEnd();
            detail.text = "仅显示排程，暂不模拟对局或生成比分。";
        }

        private static string FormatDate(DateTime value) =>
            value.ToString(ClubManagement.DateFormat, CultureInfo.InvariantCulture);
    }
}
