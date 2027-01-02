using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;
using Playoff = ESportsClub.Club.LegacyOpeningLeague.TablePlayoff;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStandingsView
    {
        private Dropdown stagePicker, roundPicker;
        private ScrollRect fixtureList;
        private RectTransform[] fixtures;
        private Playoff[] playoffs;
        private Sprite unknownClub;

        private void BindSchedule()
        {
            stagePicker = root.Find("Schedule/Dropdown_phase").GetComponent<Dropdown>();
            roundPicker = root.Find("Schedule/Dropdown_round").GetComponent<Dropdown>();
            foreach (var select in new[] { stagePicker, roundPicker })
            {
                select.onValueChanged.RemoveAllListeners();
                select.template.gameObject.SetActive(false);
                // Legacy Dropdown templates retain the scroll offset from their saved editor preview.
                var scroll = select.template.GetComponent<ScrollRect>();
                scroll.content.anchoredPosition = Vector2.zero;
                scroll.horizontal = false;
                scroll.scrollSensitivity = 36;
                Panel.SetHeight(select.template, 677);
                select.targetGraphic.raycastTarget = true;
                select.captionText.alignment = select.itemText.alignment = TextAnchor.MiddleLeft;
                select.captionText.resizeTextMinSize = select.itemText.resizeTextMinSize = 14;
                // The two original backgrounds were inactive and the caption is display-only.
                // Restore the whole row as the hit area, including clear space alongside the label.
                var item = select.itemText.transform.parent.GetComponent<Toggle>();
                var face = item.transform.Find("Item Background").GetComponent<Image>();
                face.gameObject.SetActive(true);
                face.raycastTarget = true;
                item.targetGraphic = face;
                Panel.SetHeight(select.transform, 38);
            }
            stagePicker.onValueChanged.AddListener(_ => SetStage());
            roundPicker.onValueChanged.AddListener(value =>
            {
                if (stagePicker.value == 0)
                    MoveRound(value - roundIndex);
                RenderFixtures();
            });
            fixtureList = root.Find("Schedule/Scroll View").GetComponent<ScrollRect>();
            fixtureList.horizontal = false;
            fixtureList.vertical = true;
            fixtureList.scrollSensitivity = 52;
            var template = fixtureList.transform.Find("ScheduleItem");
            unknownClub = template.Find("Team/clubicon/logo").GetComponent<Image>().sprite;
            fixtures = new RectTransform[matches.Length];
            for (int i = 0; i < fixtures.Length; i++)
            {
                fixtures[i] = CloneFixtureRow(template, fixtureList.content, "League Fixture " + (i + 1), i);
            }
        }

        private void ShowSchedule()
        {
            var phases = new List<string> { Localize("常规赛阶段", "Regular season") };
            playoffs ??= league.GetTablePlayoffs(standings, competition.Id, rounds[^1][^1].Date.Date, due);
            foreach (var playoff in playoffs)
                phases.Add(playoff.Relegation ? Localize("保级赛阶段", "Relegation Stage") :
                    Localize("晋级赛阶段", "Promotion Stage"));
            stagePicker.ClearOptions();
            stagePicker.AddOptions(phases);
            stagePicker.SetValueWithoutNotify(0);
            stagePicker.interactable = phases.Count > 1;
            SetStage();
        }

        private void SetStage()
        {
            var options = stagePicker.value == 0
                ? rounds.Select(group => group[0].RoundIndex + 1).Select(number =>
                    Localize($"第 {number} 轮", $"Round {number}")).ToList()
                : new List<string> { Localize("第 1 轮", "Round 1") };
            roundPicker.ClearOptions();
            roundPicker.AddOptions(options);
            roundPicker.SetValueWithoutNotify(stagePicker.value == 0 ? roundIndex : 0);
            roundPicker.interactable = options.Count > 1;
            RenderFixtures();
        }

        private string PlayoffScore(Playoff tie)
        {
            if (tie.Date.Date > throughDate)
                return "VS";
            if (tie.PlayerMatch is { } match)
                // The original schedule puts the defending upper-division club first.
                return LeagueScoreOrTime(match, opponentFirst: !tie.Relegation);
            if (tie.Result is not { } result)
                return "VS";
            int wins = result.Fixture.MatchType / 2 + 1;
            return result.WinnerSide == 0 ? $"{wins}-{result.LosingWins}" : $"{result.LosingWins}-{wins}";
        }

        private void RenderFixtures()
        {
            var playoff = stagePicker.value == 0 ? null : playoffs[stagePicker.value - 1];
            bool extra = playoff != null;
            var games = rounds[roundIndex];
            int count = extra ? 1 : games.Length;
            Panel.SetHeight(fixtureList.content, 102 * count);
            Panel.ResetScroll(fixtureList.transform);
            for (int i = 0; i < fixtures.Length; i++)
            {
                var row = fixtures[i];
                row.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                Team first, second;
                DateTime date;
                string score;
                if (extra)
                {
                    date = playoff.Date;
                    first = playoff.Upper;
                    second = playoff.Lower;
                    score = PlayoffScore(playoff);
                }
                else
                {
                    var game = games[i];
                    date = game.Date;
                    (first, second) = FixtureSides(game);
                    // Reuse the as-of score, including a partial series. Never resolve a future fixture here.
                    score = roundScores[i];
                }
                string time = date.ToString("HH:mm", CultureInfo.InvariantCulture);
                Panel.Copy(row, "Time/date").text = FormatDate(date);
                Panel.Copy(row, "Time/time").text = time;
                Panel.Copy(row, "VS/score").text = score == time || score == "VS" ? "–" : score;
                var tint = first?.Id == league.PlayerTeam.Id || second?.Id == league.PlayerTeam.Id;
                row.GetComponent<Image>().color = tint ? new Color32(34, 116, 148, 160) : new Color32(65, 83, 104, 82);
                ShowSide(row.Find("Team"), first, "clubicon", playoff?.UpperDivision, playoff?.UpperRank);
                ShowSide(row.Find("Team2"), second, "clubicon (1)", playoff?.LowerDivision, playoff?.LowerRank);
            }

            void ShowSide(Transform side, Team team, string icon, string division, int? slot)
            {
                int rank = slot ?? (team == null || viewedDivision?.Incomplete == true ? 0 :
                    standings.Rows.FirstOrDefault(item => item.TeamId == team.Id).Rank);
                BindFixtureSide(side, team, icon, league, rank, unknownClub, extra, division);
            }
        }

        internal static RectTransform CloneFixtureRow(Transform template, Transform content, string name, int index)
        {
            var row = Panel.Clone(template, content, name);
            Panel.Place(row, 4, index * 102, 996, 92);
            var versus = Panel.Copy(row, "VS/VS");
            versus.text = "VS";
            LegacyOpeningExpenseDialog.FitLine(versus, 13, 21);
            return row;
        }

        internal static void BindFixtureSide(Transform side, Team team, string icon, LegacyOpeningLeague league,
            int rank, Sprite unknownClub, bool extra = false, string division = null)
        {
            var name = Panel.Copy(side, "teamname");
            name.supportRichText = false;
            name.text = team?.Name ?? "";
            LegacyOpeningExpenseDialog.FitLine(name, 11, 19);
            var competitionName = Panel.Copy(side, "cpName");
            competitionName.gameObject.SetActive(extra);
            competitionName.text = division ?? "";
            LegacyOpeningExpenseDialog.FitLine(competitionName, 10, 16);
            var label = Panel.Copy(side, "rank");
            label.text = rank == 0 ? "–" : extra && !English ? $"第{rank}名" : RankName(rank);
            LegacyOpeningExpenseDialog.FitLine(label, 11, 17);
            label.color = rank switch
            {
                1 => new Color32(250, 104, 68, 255), 2 => new Color32(241, 186, 58, 255),
                3 => new Color32(170, 223, 77, 255), _ => Color.white
            };
            var badge = LegacyClubBadgeView.BindOriginal(side.Find(icon));
            if (team == null)
                badge.ShowUnknownClub(unknownClub);
            else
                badge.ShowFigure(team.BadgeFigure, league.IdentityEditConfig.Colors);
        }
    }
}
