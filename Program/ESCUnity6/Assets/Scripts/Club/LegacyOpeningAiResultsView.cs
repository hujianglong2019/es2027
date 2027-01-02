using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // The calendar links to the other fixtures on the same date. Use the league's
    // actual ScheduleItem, including the club badges, date, time, rank and score.
    internal sealed class LegacyOpeningAiResultsView
    {
        private readonly Transform panel, template;
        private readonly ScrollRect list;
        private readonly List<RectTransform> rows = new();
        private LegacyOpeningLeague league;
        private DateTime today;
        private Action closeClub;

        internal LegacyOpeningAiResultsView(Transform parent, Font font)
        {
            panel = parent;
            var source = Resources.Load<GameObject>("UI/Club/league_competition").transform.Find("Schedule/Scroll View");
            var root = Panel.Clone(source, parent, "AI Match Results");
            Panel.Place(root, 39, 110, 1022, 746);
            list = root.GetComponent<ScrollRect>();
            list.horizontal = false;
            list.vertical = true;
            list.scrollSensitivity = 52;
            template = root.Find("ScheduleItem");
            template.gameObject.SetActive(false);
            foreach (var text in template.GetComponentsInChildren<Text>(true))
            {
                text.font = font;
                text.supportRichText = false;
                text.raycastTarget = false;
            }
        }

        internal void Show(LegacyOpeningLeague state, DateTime date, DateTime currentDate)
        {
            league = state;
            today = currentDate;
            var games = league.GetAiFixturesOn(date).ToArray();
            var table = league.GetStandings(date < today ? date : today);
            list.gameObject.SetActive(true);
            Panel.SetHeight(list.content, 102 * games.Length);
            Panel.ResetScroll(list.transform);
            for (int i = 0; i < games.Length; i++)
            {
                if (rows.Count == i)
                    rows.Add(LegacyOpeningStandingsView.CloneFixtureRow(template, list.content, "AI Game " + (i + 1), i));
                var row = rows[i];
                row.gameObject.SetActive(true);
                var match = games[i];
                Panel.Copy(row, "Time/date").text = FormatDate(match.Date);
                Panel.Copy(row, "Time/time").text = match.Date.ToString("HH:mm", CultureInfo.InvariantCulture);
                var score = Panel.Copy(row, "VS/score");
                score.text = Score(league, match) ?? "–";
                LegacyOpeningExpenseDialog.FitLine(score, 13, 20);
                Bind(row.Find("Team"), league.ResolveFixtureClub(match.ScheduledClub1Id), "clubicon");
                Bind(row.Find("Team2"), league.ResolveFixtureClub(match.ScheduledClub2Id), "clubicon (1)");
            }
            for (int i = games.Length; i < rows.Count; i++)
                rows[i].gameObject.SetActive(false);

            void Bind(Transform side, Team team, string icon)
            {
                int rank = table.Rows.FirstOrDefault(item => item.TeamId == team.Id).Rank;
                LegacyOpeningStandingsView.BindFixtureSide(side, team, icon, league, rank, null);
                var name = Panel.Copy(side, "teamname");
                name.raycastTarget = true;
                if (!name.TryGetComponent(out Button link))
                    link = name.gameObject.AddComponent<Button>();
                link.targetGraphic = name;
                link.onClick.RemoveAllListeners();
                link.onClick.AddListener(() => OpenClub(link, team.Id));
            }
        }

        private void OpenClub(Button source, int teamId)
        {
            if (closeClub != null || !source.isActiveAndEnabled || !source.IsInteractable())
                return;
            LegacyTitleSettingsView.PlayClick();
            closeClub = LegacyOpeningCupView.OpenClubLink(source, panel, "Calendar League Team", league, today,
                teamId, null, () => closeClub = null);
        }

        internal void Close()
        {
            closeClub?.Invoke();
            list.gameObject.SetActive(false);
        }

        internal static string Score(LegacyOpeningLeague league, LegacyRegularSchedule.Fixture fixture)
        {
            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                if (league.GetFpsAiWinnerSide(fixture) is not int side)
                    return null;
                // FPS background matches only retain the winner.
                if (fixture.MatchType == 1)
                    return side == 0 ? "1-0" : "0-1";
                return side == 0 ? LegacyTitleGameSettings.Localize("胜 - 负", "W - L") :
                    LegacyTitleGameSettings.Localize("负 - 胜", "L - W");
            }
            var result = league.GetAiResult(fixture);
            if (result == null)
                return null;
            int wins = fixture.MatchType / 2 + 1;
            return result.WinnerSide == 0 ? $"{wins}-{result.LosingWins}" : $"{result.LosingWins}-{wins}";
        }
    }
}
