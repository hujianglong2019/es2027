using System;
using System.Globalization;
using System.Linq;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningStandingsValidation
    {
        internal static LegacyOpeningStandings Check(LegacyOpeningLeague league, DateTime day, LegacyOpeningMobaResult result)
        {
            var previous = league.GetStandings(day.AddDays(-1));
            int playerId = result.Fixture.Team1Id;
            var initial = league.Teams.Select(team => team.Id).OrderByDescending(id => id).ToArray();
            int playerIndex = Array.IndexOf(initial, playerId);
            (initial[0], initial[playerIndex]) = (initial[playerIndex], initial[0]);
            Require(previous.Rows.Select(row => row.TeamId).SequenceEqual(initial) &&
                previous.Rows.All(row => row.Played == 0 && row.Points == 0),
                "Before results the original ID order must swap the player with the first tied club.");

            var standings = league.GetStandings(day);
            Require(standings.ThroughDate == day && standings.Rows.Count == 12,
                "The opening table must contain all clubs and identify AI results separately.");

            if (result.Fixture.IsFriendly)
            {
                Require(standings.DueMatches == 0 && standings.SettledMatches == 0 &&
                    standings.Rows.All(row => row.Points == 0 && row.Played == 0),
                    "A real friendly result must leave regular-season standings untouched.");
                return standings;
            }

            Require(standings.DueMatches == 6 && standings.DueAiMatches == 5 && standings.SettledMatches == 6 &&
                standings.SettledAiMatches == 5 && league.AdvanceAiMatchesThrough(day) == 0,
                "The first round must include the player and all five AI fixtures exactly once.");

            foreach (var fixture in league.GetAiFixturesOn(day))
            {
                var ai = league.GetAiResult(fixture);
                var first = league.ResolveFixtureClub(fixture.ScheduledClub1Id);
                var second = league.ResolveFixtureClub(fixture.ScheduledClub2Id);
                Require(ai != null && ai.Team1Players.Select(player => player.MemberId).SequenceEqual(first.Members.Take(5).Select(member => member.Id)) &&
                    ai.Team2Players.Select(player => player.MemberId).SequenceEqual(second.Members.Take(5).Select(member => member.Id)),
                    "Every AI result must use the actual first five starters of its scheduled clubs.");
            }
            var winner = standings.Rows.Single(row => row.TeamId == result.WinnerTeamId);
            int losingId = result.WinnerSide == 0 ? result.Fixture.Team2Id : result.Fixture.Team1Id;
            var loser = standings.Rows.Single(row => row.TeamId == losingId);
            Require(winner.Rank == 1 && winner.Wins == 1 && winner.Points == 3 &&
                loser.Losses == 1 && loser.Points == 0 && standings.Rows.Sum(row => row.Played) == 12 &&
                standings.Rows.Sum(row => row.Points) == 18,
                "Each of the six settled BO1 fixtures must contribute one win, one loss and three points.");
            return standings;
        }

        internal static void CheckRestoredAiMatches(LegacyOpeningLeague original, LegacyOpeningLeague restored, DateTime day)
        {
            foreach (var fixture in original.GetAiFixturesOn(day))
            {
                var expected = original.GetAiResult(fixture);
                var actual = restored.GetAiResult(fixture);
                Require(expected != null && actual != null && actual.WinnerSide == expected.WinnerSide &&
                    actual.Team1WinType == expected.Team1WinType && actual.Team1Players.SequenceEqual(expected.Team1Players) &&
                    actual.Team2Players.SequenceEqual(expected.Team2Players),
                    "The checkpoint must restore the same AI winner, result type and all ten player statistics.");
            }
        }

        internal static void CheckView(Transform schedule, LegacyOpeningLeague league, LegacyOpeningStandings standings,
            LegacyOpeningMobaResult played)
        {
            var toggle = schedule.Find("Toggle Standings").GetComponent<Button>();
            var calendar = schedule.Find("Days");
            Click(toggle);
            var table = schedule.Find("League Standings");
            var coverage = table.Find("Standings Coverage").GetComponent<Text>();
            string expected = FormattableString.Invariant(
                $"截至 {standings.ThroughDate:dd/MM}   联赛已结算 {standings.SettledMatches}/{standings.DueMatches} 场   AI 已结算 {standings.SettledAiMatches}/{standings.DueAiMatches} 场");
            Canvas.ForceUpdateCanvases();
            Require(table.gameObject.activeInHierarchy && !calendar.gameObject.activeSelf &&
                coverage.text == expected && Renders(coverage),
                "The calendar must switch to a readable standings view with the actual result coverage.");

            foreach (var entry in standings.Rows)
            {
                var row = table.Find("Home/TeamRank/Rank/Viewport/Content/Standing " + entry.Rank);
                var points = row.Find("Points").GetComponent<Text>();
                var name = row.Find("clubicon/Team").GetComponent<Text>();
                int decided = entry.Wins + entry.Losses;
                Require(row.Find("Win Rate").GetComponent<Text>().text == $"{(decided == 0 ? 0 : 100 * entry.Wins / decided)}%" &&
                    name.text == entry.TeamName && points.text == entry.Points.ToString(CultureInfo.InvariantCulture) &&
                    Renders(name) && Renders(points),
                    "Each of the twelve ordered standings rows must display its club and earned points.");
            }

            // Calculate the first-round leaderboard directly from the six match records.
            // A friendly must not add personal statistics to the regular season.
            var totals = league.GetAiFixturesOn(standings.ThroughDate).Select(league.GetAiResult)
                .SelectMany(result => result.Team1Players.Concat(result.Team2Players))
                .Select(p => (p.Kills, p.Deaths, p.Assists)).ToList();
            if (!played.Fixture.IsFriendly)
                totals.AddRange(played.Statistics.Player.Concat(played.Statistics.Opponent)
                    .Select(p => (p.Kills, p.Deaths, p.Assists)));
            Require(totals.Count == (played.Fixture.IsFriendly ? 0 : 60), "Use the actual lineups for the first round.");
            void VerifyTop(string name, Func<(int Kills, int Deaths, int Assists), float> choose, string format)
            {
                var values = totals.Select(choose).OrderByDescending(value => value).Take(5).ToArray();
                var list = table.Find($"Home/{name}/Stats/Viewport/Content");
                for (int i = 0; i < 5; i++)
                {
                    var field = list.Find($"Top {i + 1}/value").GetComponent<Text>();
                    float target = i < values.Length ? values[i] : 0;
                    Require(field.text == target.ToString(format, CultureInfo.InvariantCulture) && Renders(field),
                        $"The overview must show the actual first-round {name} leaders.");
                }
            }
            VerifyTop("StatsMvp", line => (float)(line.Kills + line.Assists) / (line.Deaths + 1), "0.00");
            VerifyTop("StatsKill", line => line.Kills, "0");
            VerifyTop("StatsAssist", line => line.Assists, "0");
            VerifyTop("StatsDead", line => line.Deaths, "0");
            Debug.Log($"Competition overview checked all four top fives against {totals.Count} regular-season player lines.");

            Click(toggle);
            Require(!table.gameObject.activeSelf && calendar.gameObject.activeSelf,
                "Switching back must restore the existing calendar and its settled result cells.");

            var aiFixtures = league.GetAiFixturesOn(standings.ThroughDate).ToArray();
            if (aiFixtures.Length == 0)
                return;
            var day = standings.ThroughDate;
            int cellIndex = day.Day - 1 + (int)new DateTime(day.Year, day.Month, 1).DayOfWeek;
            var aiButton = calendar.GetChild(cellIndex).Find("AI Schedule").GetComponent<Button>();
            var aiBadge = aiButton.GetComponentInChildren<Text>();
            Require(aiBadge.text == "其他 5/5" && Renders(aiBadge), "The first league day must advertise all five settled AI fixtures.");
            Click(aiButton);
            var aiResults = schedule.Find("AI Match Results");
            Require(aiResults.gameObject.activeInHierarchy && !calendar.gameObject.activeSelf,
                "Opening the AI badge must show its schedule and scores.");
            for (int i = 0; i < aiFixtures.Length; i++)
            {
                var fixture = aiFixtures[i];
                var row = aiResults.GetComponent<ScrollRect>().content.Find("AI Game " + (i + 1));
                var result = league.GetAiResult(fixture);
                var score = row.Find("VS/score").GetComponent<Text>();
                int wins = fixture.MatchType / 2 + 1;
                string series = result.WinnerSide == 0 ? $"{wins}-{result.LosingWins}" : $"{result.LosingWins}-{wins}";
                Require(row.Find("Team/teamname").GetComponent<Text>().text == league.ResolveFixtureClub(fixture.ScheduledClub1Id).Name &&
                    row.Find("Team2/teamname").GetComponent<Text>().text == league.ResolveFixtureClub(fixture.ScheduledClub2Id).Name &&
                    score.text == series && Renders(score),
                    "Each AI score row must display the actual scheduled opponents and the stored result.");
            }
            Click(toggle);
            Require(!aiResults.gameObject.activeSelf && calendar.gameObject.activeSelf,
                "Closing the AI matchup view must return to the same calendar.");
        }

        private static bool Renders(Text label)
        {
            using var generator = new TextGenerator();
            return label.isActiveAndEnabled && generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)) &&
                generator.characterCountVisible >= label.text.Length;
        }

        private static void Click(Button button) =>
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                ExecuteEvents.pointerClickHandler);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
