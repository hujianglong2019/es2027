using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCupView
    {
        private void ShowBracket(Transform page, Cup cup)
        {
            var setup = cup.Definition;
            bool qualifiers = setup.ReseedSemifinals && group == 0;
            int start = setup.PlayoffRoundOffset + (setup.ReseedSemifinals ? group : 0);
            int stages = qualifiers ? 1 : cup.RoundCount - start;
            int pairs = qualifiers ? 4 : 1 << (stages - 1);
            var rounds = cup.Matches.Where(match => match.GroupIndex < 0)
                .OrderBy(match => match.Fixture.MatchId).ToLookup(match => match.Fixture.RoundIndex);
            FillBracket(page, start, stages, pairs, qualifiers, round =>
            {
                var name = LegacyOpeningCupDefinition.DisplayRound(cup.RoundName(round));
                return $"{name}  ·  BO{cup.SeriesFormat(round)}  ·  {FormatShortDate(cup.RoundDate(round))}";
            }, (round, slot) => rounds[round].ElementAtOrDefault(slot) is { } match ? DrawFixture(match) : default);
        }

        private void FillBracket(Transform page, int start, int stages, int pairs, bool qualifiers,
            System.Func<int, string> titleFor, System.Func<int, int, DrawGame> gameFor)
        {
            const float width = 256, step = 160;
            var scroll = page.Find("KnockOut").GetComponent<ScrollRect>();
            scroll.StopMovement();
            var content = scroll.content;
            content.anchoredPosition = Vector2.zero;
            var tree = content.Find("Container");
            var headings = content.Find("RoundTitle");
            var pieces = draw.Find("Elements");
            var advancing = new Team[pairs * 2];
            bool hasReports = false;
            // Qualifying winners are reseeded. No fixed link exists across that phase boundary.
            HideRows(tree, stages + 1);
            HideRows(headings, stages + 1);
            RectTransform Column(int index, string heading)
            {
                var title = headings.GetChild(index);
                title.gameObject.SetActive(true);
                var label = title.GetComponent<Text>();
                label.text = heading;
                label.color = new Color32(222, 191, 141, 255);
                var column = ScheduleRow(tree, pieces.Find("RoundContainer"), index, $"Cup Column {index + 1}");
                column.anchoredPosition = new Vector2(width * index, 0);
                column.sizeDelta = new Vector2(width, step * pairs);
                return column;
            }

            for (int i = 0; i < stages; i++)
            {
                int round = start + i;
                var column = Column(i, titleFor(round));
                int count = pairs >> i;
                float spacing = step * (1 << i);
                HideRows(column, count);
                for (int j = 0; j < count; j++)
                {
                    var pair = BracketRow(column, pieces.Find("Pair"), j, $"Cup Pair {round + 1} {j + 1}");
                    pair.anchoredPosition = new Vector2(0, -spacing * j);
                    pair.sizeDelta = new Vector2(width, spacing);
                    ((RectTransform)pair.Find("LineDown")).sizeDelta = new Vector2(spacing / 2 + 1, 1.9f);
                    var match = gameFor(round, j);
                    hasReports |= match.Report != null;
                    var first = match.First ?? advancing[j * 2];
                    var second = match.Second ?? advancing[j * 2 + 1];
                    ShowSeed(pair, "Team1", first, match.Score.First, -spacing / 4, i > 0, match.Report);
                    ShowSeed(pair, "Team2", second, match.Score.Second, spacing / 4, i > 0, match.Report);
                    advancing[j] = match.Winner;
                }
            }
            SetReportHint(hasReports);
            var winners = Column(stages, qualifiers ? Localize("晋级", "Qualified") : Localize("冠军", "Champion"));
            int number = qualifiers ? pairs : 1;
            HideRows(winners, number);
            for (int i = 0; i < number; i++)
            {
                var winner = BracketRow(winners, pieces.Find("Winner"), i, $"Cup Winner {i + 1}");
                winner.anchoredPosition = new Vector2(0, qualifiers ? (pairs / 2f - i - .5f) * step : 0);
                var slot = winner.Find("Team");
                ShowSide(slot, advancing[i], "ClubIcon", "No");
                slot.Find("IsPlayer").gameObject.SetActive(advancing[i]?.Id == league.PlayerTeam.Id);
            }
        }

        private static RectTransform BracketRow(RectTransform column, Transform template, int index, string name)
        {
            // Switching editions can turn a winner column into a match column.
            if (index < column.childCount && column.GetChild(index).name.StartsWith("Cup Winner ") != (template.name == "Winner"))
            {
                var previous = column.GetChild(index);
                previous.gameObject.SetActive(false);
                previous.SetParent(null, false);
                Object.Destroy(previous.gameObject);
                var row = Object.Instantiate((RectTransform)template, column, false);
                row.SetSiblingIndex(index);
            }
            return ScheduleRow(column, template, index, name);
        }

        private void ShowSeed(RectTransform pair, string path, Team team, int score, float offset, bool inbound,
            UnityEngine.Events.UnityAction report)
        {
            var row = (RectTransform)pair.Find(path);
            row.anchoredPosition = new Vector2(-12.2f, offset);
            row.Find(path == "Team1" ? "LineLeft1" : "LineLeft2").gameObject.SetActive(inbound);
            row.Find("IsPlayer").gameObject.SetActive(team?.Id == league.PlayerTeam.Id);
            ShowSide(row, team, "ClubIcon", "Text");
            DrawScore(row, score.ToString(), report != null);
            var button = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
            button.targetGraphic = row.Find("Bg").GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.RemoveAllListeners();
            button.interactable = team != null;
            if (report != null) button.onClick.AddListener(report);
            else if (team != null) button.onClick.AddListener(() => ShowTeamFixtures(team));
        }
    }
}
