using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCupView
    {
        private void ShowTable(Transform page, Cup cup)
        {
            var setup = cup.Definition.GroupStage.Groups[group];
            // UICupRoundRobin puts the team with fewer games first on equal points.
            // The stable sort retains the cup's average-rating order when both match.
            var standings = cup.GetGroupStandings(group).OrderByDescending(row => row.Wins).ThenBy(row => row.Played)
                .Select(row => (row.Team, row.Wins, row.Losses)).ToArray();
            var matches = cup.Matches.Where(m => m.GroupIndex == group).OrderBy(m => m.Fixture.MatchId).ToArray();
            // A schedule preview must not consume draw randomness.
            var fixtures = LegacyOpeningCupGroupDefinition.Pairings(setup.Count).Select((pairing, i) =>
                i < matches.Length ? DrawFixture(matches[i]) :
                new DrawGame(cup.FirstDay.AddDays(setup.Days[pairing.Round]), setup.Format)).ToArray();
            FillTable(page, setup.Count, setup.Promotion, setup.Count - 1, standings, fixtures,
                cup.Rewards?.Prize(3) > 0 ? 3 : 2);
        }

        private void FillTable(Transform page, int count, int promotion, int gamesPerTeam,
            (Team Team, int Wins, int Losses)[] standings, DrawGame[] fixtures, int paid = 0)
        {
            SetReportHint(fixtures.Any(match => match.Report != null));
            var ranks = page.Find("Ranking");
            var games = page.Find("Record");
            var header = ranks.Find("Bg");
            string team = Localize("战队", "Team");
            ScheduleText(header, "RankText", Localize("排名", "Rank"));
            ScheduleText(header, "TeamText", team);
            ScheduleText(header, "RecordText", Localize("战绩", "W–L"));
            ScheduleText(header, "PointText", Localize("积分", "Points"));
            ScheduleText(header, "ResultText", Localize("最终成绩", "Result"));
            header = games.Find("Bg");
            ScheduleText(header, "TeamText", team);
            ScheduleText(header, "TeamText (1)", team);
            ScheduleText(header, "RecordText", Localize("比分", "Score"));
            ScheduleText(header, "SystemText", Localize("赛制", "Format"));
            ScheduleText(header, "ResultText", Localize("时间", "Date"));
            var rankContent = ResetTable(ranks, count, 50);
            bool finished = standings.Length == count && standings.All(row => row.Wins + row.Losses == gamesPerTeam);
            // An undrawn table previews the prize slots. Once drawn, UICupRoundRobinTeamItem
            // withholds final places until every fixture in this single-stage cup has ended.
            bool showPlaces = standings.Length == 0 || finished;
            for (int i = 0; i < count; i++)
            {
                int rank = i + 1;
                var row = TableRow(ranks.Find("RankingItem"), rankContent, i, $"Cup Standing {rank}");
                var entry = i < standings.Length ? standings[i] : default;
                var club = entry.Team;
                row.Find("IsPlayer").gameObject.SetActive(club?.Id == league.PlayerTeam.Id);
                ScheduleText(row, "Rank", rank.ToString());
                ShowSide(row, club, "ClubIcon", "No");
                ScheduleText(row, "Record", club == null ? "" : $"{entry.Wins}-{entry.Losses}");
                ScheduleText(row, "Point", club == null ? "" : entry.Wins.ToString());
                bool promoted = promotion == 0 ? showPlaces : rank <= promotion;
                var result = row.Find("Result").GetComponent<Text>();
                row.Find("Tag").GetComponent<Image>().color = promoted
                    ? new Color32(63, 123, 145, 255) : new Color32(130, 75, 86, 255);
                result.color = promoted ? new Color32(167, 227, 63, 255) : new Color32(244, 139, 134, 255);
                if (promotion == 0)
                    result.text = !showPlaces || rank > paid ? "" : rank == 1 ? "1st" : rank == 2 ? "2nd" : "3rd";
                else if (promoted)
                    result.text = finished ? Localize("晋级", "Qualified") : Localize("晋级区", "In contention");
                else
                    result.text = finished ? Localize("淘汰", "Eliminated") : Localize("淘汰区", "At risk");

                var link = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
                var hit = row.GetComponent<Image>() ?? row.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                link.targetGraphic = hit;
                link.onClick.RemoveAllListeners();
                link.interactable = club != null;
                if (club != null) link.onClick.AddListener(() => ShowTeamFixtures(club));
            }

            var gameContent = ResetTable(games, fixtures.Length, 48);
            games.Find("NoRecord").gameObject.SetActive(fixtures.Length == 0);
            for (int i = 0; i < fixtures.Length; i++)
            {
                var row = TableRow(games.Find("RecordItem"), gameContent, i, $"Cup Pool Match {i + 1}");
                var match = fixtures[i];
                var report = match.Report;
                ShowSide(row, match.First, "Club1Icon", "No1");
                ShowSide(row, match.Second, "Club2Icon", "No2");
                DrawScore(row, $"{match.Score.First}-{match.Score.Second}", report != null);
                ScheduleText(row, "Time", FormatDate(match.Date));
                ScheduleText(row, "System", $"BO{match.Format}");
                row.Find("Kuang").gameObject.SetActive(match.First?.Id == league.PlayerTeam.Id ||
                    match.Second?.Id == league.PlayerTeam.Id);
                var stripe = row.Find("Image").GetComponent<Image>();
                stripe.color = i % 2 == 0 ? new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
                var button = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
                stripe.raycastTarget = true;
                button.targetGraphic = stripe;
                button.onClick.RemoveAllListeners();
                button.interactable = report != null;
                if (button.interactable) button.onClick.AddListener(report);
            }
        }

        private static RectTransform ResetTable(Transform section, int count, int step)
        {
            var scroll = section.Find("ScrollView").GetComponent<ScrollRect>();
            var content = scroll.content;
            scroll.StopMovement();
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, count * step);
            content.anchoredPosition = Vector2.zero;
            HideRows(content, count);
            return content;
        }

        private static RectTransform TableRow(Transform template, RectTransform content, int index, string name)
        {
            var row = ScheduleRow(content, template, index, name);
            row.anchorMin = row.anchorMax = new Vector2(0, 1);
            row.anchoredPosition = new Vector2(row.sizeDelta.x * .5f, -(index + .5f) * row.sizeDelta.y);
            return row;
        }
    }
}
