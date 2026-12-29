using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStandingsView
    {
        private Dropdown stagePicker, roundPicker;
        private ScrollRect fixtureList;
        private RectTransform[] fixtures;
        private Fixture playoff;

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
            fixtures = new RectTransform[matches.Length];
            for (int i = 0; i < fixtures.Length; i++)
            {
                var row = fixtures[i] = Panel.Clone(template, fixtureList.content, "League Fixture " + (i + 1));
                Panel.Place(row, 4, i * 102, 996, 92);
                row.Find("Team/cpName").gameObject.SetActive(false);
                row.Find("Team2/cpName").gameObject.SetActive(false);
                Panel.Copy(row, "VS/VS").text = "VS";
            }
        }

        private void ShowSchedule()
        {
            var phases = new List<string> { Localize("常规赛阶段", "Regular season") };
            if (playoff != null)
                phases.Add(playoff.PlayoffName);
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
                : new List<string> { Localize("附加赛", "Playoff") };
            roundPicker.ClearOptions();
            roundPicker.AddOptions(options);
            roundPicker.SetValueWithoutNotify(stagePicker.value == 0 ? roundIndex : 0);
            roundPicker.interactable = options.Count > 1;
            RenderFixtures();
        }

        private void RenderFixtures()
        {
            bool extra = stagePicker.value != 0 && playoff != null;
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
                    first = league.GetMatchTeam(playoff.Team1Id);
                    second = league.GetMatchTeam(playoff.Team2Id);
                    score = date.Date <= throughDate ? LegacyOpeningScheduleView.FixtureScoreOrTime(league, playoff) : "VS";
                }
                else
                {
                    var game = games[i];
                    date = game.Date;
                    var sides = game.GetClubModeSides(league.PlayerTeam.OriginalSlotClubId);
                    first = league.ResolveFixtureClub(sides.Club1Id);
                    second = league.ResolveFixtureClub(sides.Club2Id);
                    // Reuse the as-of score, including a partial series. Never resolve a future fixture here.
                    score = roundScores[i];
                }
                string time = date.ToString("HH:mm", CultureInfo.InvariantCulture);
                Panel.Copy(row, "Time/date").text = FormatDate(date);
                Panel.Copy(row, "Time/time").text = time;
                Panel.Copy(row, "VS/score").text = score == time || score == "VS" ? "–" : score;
                var tint = first.Id == league.PlayerTeam.Id || second.Id == league.PlayerTeam.Id;
                row.GetComponent<Image>().color = tint ? new Color32(34, 116, 148, 160) : new Color32(65, 83, 104, 82);
                ShowSide(row.Find("Team"), first, "clubicon");
                ShowSide(row.Find("Team2"), second, "clubicon (1)");
            }

            void ShowSide(Transform side, Team team, string icon)
            {
                Panel.Copy(side, "teamname").text = team.Name;
                var rank = standings.Rows.FirstOrDefault(item => item.TeamId == team.Id).Rank;
                var label = Panel.Copy(side, "rank");
                label.text = rank == 0 ? "–" : RankName(rank);
                label.color = rank switch
                {
                    1 => new Color32(250, 104, 68, 255), 2 => new Color32(241, 186, 58, 255),
                    3 => new Color32(170, 223, 77, 255), _ => Color.white
                };
                LegacyClubBadgeView.BindOriginal(side.Find(icon)).ShowFigure(team.BadgeFigure, league.IdentityEditConfig.Colors);
            }
        }
    }
}
