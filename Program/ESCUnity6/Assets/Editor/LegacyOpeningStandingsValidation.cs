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
            Require(standings.ThroughDate == day && standings.Rows.Count == 12 && standings.SettledAiMatches == 0,
                "The opening table must contain all clubs and identify AI results separately.");

            if (result.Fixture.IsFriendly)
            {
                Require(standings.DueMatches == 0 && standings.SettledMatches == 0 &&
                    standings.Rows.All(row => row.Points == 0 && row.Played == 0),
                    "A real friendly result must leave regular-season standings untouched.");
                return standings;
            }

            Require(standings.DueMatches == 6 && standings.DueAiMatches == 5 && standings.SettledMatches == 1,
                "The first settled league result must leave all five AI fixtures unreported.");
            var winner = standings.Rows.Single(row => row.TeamId == result.WinnerTeamId);
            int losingId = result.WinnerSide == 0 ? result.Fixture.Team2Id : result.Fixture.Team1Id;
            var loser = standings.Rows.Single(row => row.TeamId == losingId);
            Require(winner.Rank == 1 && winner.Wins == 1 && winner.Points == 3 &&
                loser.Losses == 1 && loser.Points == 0 && standings.Rows.Sum(row => row.Played) == 2 &&
                standings.Rows.Sum(row => row.Points) == 3,
                "The real BO1 must award three points and its win and loss only to the participating clubs.");
            return standings;
        }

        internal static void CheckView(Transform schedule, LegacyOpeningStandings standings)
        {
            var toggle = schedule.Find("Toggle Standings").GetComponent<Button>();
            var calendar = schedule.Find("Days");
            Click(toggle);
            var table = schedule.Find("League Standings");
            var coverage = table.Find("Standings Coverage").GetComponent<Text>();
            string expected = FormattableString.Invariant(
                $"截至 {standings.ThroughDate:MM/dd}   联赛已结算 {standings.SettledMatches}/{standings.DueMatches} 场   AI 已结算 {standings.SettledAiMatches}/{standings.DueAiMatches} 场");
            Canvas.ForceUpdateCanvases();
            Require(table.gameObject.activeInHierarchy && !calendar.gameObject.activeSelf &&
                coverage.text == expected && Renders(coverage),
                "The calendar must switch to a readable standings view with the actual result coverage.");

            foreach (var entry in standings.Rows)
            {
                var row = table.Find("Standing " + entry.Rank);
                var points = row.Find("Points").GetComponent<Text>();
                var name = row.Find("Team").GetComponent<Text>();
                Require(name.text == entry.TeamName && points.text == entry.Points.ToString(CultureInfo.InvariantCulture) &&
                    Renders(name) && Renders(points),
                    "Each of the twelve ordered standings rows must display its club and earned points.");
            }

            Click(toggle);
            Require(!table.gameObject.activeSelf && calendar.gameObject.activeSelf,
                "Switching back must restore the existing calendar and its settled result cells.");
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
