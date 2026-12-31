using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static IEnumerator ValidateSummer2018(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, DateTime july)
        {
            var first = new DateTime(2018, 8, 3);
            var last = new DateTime(2018, 11, 25);
            var close = last.AddDays(1);
            int active = league.GetEnrolledLeagueId(july);
            Require(league.GetSummer2018Fixtures(active, july.AddDays(-1)).Count == 0,
                "The 2018 summer season must open on July 1.");
            ValidateSummer2018Rosters(league, july, first, last);
            var fixtures = league.GetSummer2018Fixtures(active, july);
            var historical = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29) }
                .Select(league.GetStandings).ToArray();
            var (controlledPlayoff, _) = Reload(league, july);
            Require(league.GetStandings(july).SeasonId == fixtures[0].SeasonId &&
                league.GetStandings(july).Rows.All(row => row.Points == 0) &&
                league.GetNextPlayerFixture(july, _ => false)?.Date.Date == first,
                "The new division must start with no previous points and expose its August 3 kickoff.");

            var homeType = typeof(LegacyOpeningHomeView);
            var date = homeType.GetProperty("CurrentDate", Internal);
            DateTime CurrentDate() => (DateTime)date.GetValue(home);
            var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
            dateButton.onClick.Invoke();
            var calendar = home.transform.Find("Club Schedule/Schedule Panel");
            calendar.Find("Next Month").GetComponent<Button>().onClick.Invoke();
            Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2018 夏季赛程" &&
                calendar.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                "July calendar navigation must show the real first August fixture in the 2018 summer season.");
            calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            advance.onClick.Invoke();
            var payroll = new DateTime(2018, 7, 31);
            double deadline = Time.realtimeSinceStartupAsDouble + 18;
            while ((CurrentDate() != payroll || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                .SingleOrDefault(button => button.name == "Confirm Payroll");
            Require(CurrentDate() == payroll && pay != null && pay.IsInteractable(),
                "July advancement must pause at the original July 31 payroll.");
            pay.onClick.Invoke();
            var opening = ContinueSummer2019Calendar(home, advance, first);
            while (opening.MoveNext())
                yield return opening.Current;
            deadline = Time.realtimeSinceStartupAsDouble + 8;
            while ((CurrentDate() != first || home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null) &&
                Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var due = league.GetDuePlayerFixture(first, _ => false);
            Require(CurrentDate() == first && due is { BestOf: 1 } && due.CompetitionId == active &&
                due.Date == first.AddHours(11) && league.GetStandings(first).SettledAiMatches == 5 &&
                league.AdvanceAiMatchesThrough(first) == 0,
                "Home must open the 2018 summer BO1 and settle the five due same-division AI fixtures.");
            StartNativeMatch(home, 188301);
            deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var game = league.GetMobaResult(due);
            var scorecard = home.transform.Find("MOBA Result/Result Panel");
            Require(game?.Statistics != null && scorecard?.gameObject.activeInHierarchy == true &&
                league.GetStandings(first).SettledMatches == 6, "The August 3 native result must update the summer standings.");
            scorecard.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

            var (restored, resumed) = Reload(league, first);
            var canonical = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2018PlayerFixture", Internal).Invoke(restored, new object[] { resumed });
            var archived = restored.GetMobaResult(canonical);
            Require(resumed == first && restored.GetEnrolledLeagueId(resumed) == active && archived?.WinnerSide == game.WinnerSide &&
                archived.Statistics?.Player.SequenceEqual(game.Statistics.Player) == true &&
                ArchivalStandingsMatch(restored) && restored.GetStandings(resumed).Rows.SequenceEqual(league.GetStandings(first).Rows),
                "The 2018 summer match, entry and all three prior tables must survive reload.");

            foreach (var round in fixtures.Select(fixture => fixture.Date.Date).Distinct().Skip(1))
            {
                Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                    "Each summer matchday must settle five active-division AI results exactly once.");
                var draft = restored.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                int seed = 188301 + draft.Fixture.RegularFixture.Value.RoundIndex;
                var random = new Random(seed);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                var input = draft.CreateMatchInput(seed);
                LegacyOpeningMobaMatchRunResult? completed = null;
                var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
                while (match.MoveNext()) { }
                Require(completed is { } finish && finish.Statistics != null &&
                    restored.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                    $"The original in-season BO1 on {round:yyyy-MM-dd} must settle and store statistics.");
                yield return null;
            }

            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { restored, last });
            var settlement = ContinueToSeasonSettlement(home, advance, close);
            while (settlement.MoveNext())
                yield return settlement.Current;
            var (final, settledDay) = Reload(restored, close);
            Require(CurrentDate() == close && settledDay == close && ArchivalStandingsMatch(final),
                $"Home must stop for the November settlement and preserve all historical seasons. {CalendarStop(home)}");
            foreach (int leagueId in new[] { 211, 221, 231 })
            {
                var table = final.GetSummer2018Standings(leagueId, settledDay);
                Require(table.SettledMatches == 132 && table.SettledAiMatches == (leagueId == active ? 110 : 132) &&
                    table.Rows.All(row => row.Played == 22) &&
                    table.Rows.SequenceEqual(restored.GetSummer2018Standings(leagueId, close).Rows) &&
                    final.GetSummer2018Fixtures(leagueId, settledDay).Where(match => restored.GetAiResult(match) != null)
                        .All(match => final.GetAiResult(match)?.WinnerSide == restored.GetAiResult(match).WinnerSide),
                    "All three summer divisions must reload the same 132 matches, ranking and match results.");
            }
            dateButton.onClick.Invoke();
            Require(calendar.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2018 夏季积分榜" &&
                calendar.GetComponentsInChildren<Text>().Any(label => label.name == "Regular Season Result" &&
                    label.text.Contains("常规赛结束")),
                "The November calendar must open the newly settled summer standings.");
            calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            Debug.Log($"2018 summer division {active} passed: July payroll, August 3 native opener, 22 native BO1s, 374 AI fixtures, November 26 close and four-season reload.");

            SettleControlledSeason(controlledPlayoff, controlledPlayoff.GetSummer2018Fixtures(active, july), 2);
            var postseason = ValidateSummer2018Postseason(home, advance, controlledPlayoff, active, close);
            while (postseason.MoveNext())
                yield return postseason.Current;

            bool ArchivalStandingsMatch(LegacyOpeningLeague state) => historical.All(table =>
                table.Rows.SequenceEqual(state.GetStandings(table.ThroughDate).Rows));
        }

        private static void ValidateSummer2018Rosters(LegacyOpeningLeague league, DateTime july, DateTime first, DateTime last)
        {
            var lower = Spring2018Exchanges(league, 221, july);
            var upper = Spring2018Exchanges(league, 211, july);
            var allClubs = new HashSet<int>();
            foreach (int id in new[] { 211, 221, 231 })
            {
                var changes = id switch
                {
                    211 => upper.Select(pair => (pair.UpperClubId, pair.LowerClubId)),
                    221 => lower.Select(pair => (pair.UpperClubId, pair.LowerClubId)).Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => lower.Select(pair => (pair.LowerClubId, pair.UpperClubId))
                };
                var bySlot = changes.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                var prior = league.GetSpring2018Fixtures(id, july);
                var schedule = league.GetSummer2018Fixtures(id, july);
                var clubs = OpeningRoundSlots(schedule);
                Require(schedule.Count == 132 && schedule[0].Date == first.AddHours(11) && schedule[^1].Date == last.AddHours(11) &&
                    schedule.All(match => match.SeasonId == 2018001000 + id && match.MatchType == 1) &&
                    clubs.SequenceEqual(OpeningRoundSlots(prior).Select(club => bySlot.TryGetValue(club, out int incoming) ? incoming : club)) &&
                    clubs.All(allClubs.Add),
                    "Summer must reuse the exact previous sign-up positions after both settled May exchanges.");
            }
            Require(allClubs.Count == 36, "Only the 36 original domestic club identities may enter the summer divisions.");
        }

        private static IEnumerator ValidateSummer2018Postseason(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, int active, DateTime close)
        {
            int upper = active == 231 ? 221 : 211;
            var day = new DateTime(2018, 11, 28);
            var end = new DateTime(2018, 12, 22);
            int opponent = league.GetSummer2018Standings(upper, close).Rows[10].TeamId;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            Require(fixture is { BestOf: 1, IsPromotionPlayoff: true, IsRelegationPlayoff: false } &&
                fixture.Date == day.AddHours(11) && fixture.CompetitionId == upper && fixture.Team2Id == opponent &&
                Summer2018Exchanges(league, upper, day).Count == 0,
                "The settled summer runner-up must get a November 28 playoff against the actual upper-division rank 11.");

            var homeType = typeof(LegacyOpeningHomeView);
            var date = homeType.GetProperty("CurrentDate", Internal);
            DateTime CurrentDate() => (DateTime)date.GetValue(home);
            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, close });
            var kickoff = ContinueSummer2019Calendar(home, advance, day);
            while (kickoff.MoveNext())
                yield return kickoff.Current;
            double deadline = Time.realtimeSinceStartupAsDouble + 8;
            while ((CurrentDate() != day || home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null) &&
                Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            Require(CurrentDate() == day, "Home must advance from the November standings to the actual postseason kickoff.");
            StartNativeMatch(home, 181128);
            deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var played = league.GetMobaResult(fixture);
            var panel = home.transform.Find("MOBA Result/Result Panel");
            Require(played?.Statistics != null && panel?.gameObject.activeInHierarchy == true &&
                league.GetStandings(day).SettledMatches == 132 &&
                Summer2018Exchanges(league, upper, day).Count == (played.WinnerTeamId == fixture.Team1Id ? 2 : 1),
                "The November BO1 must determine the actual exchange and preserve the regular-season table.");
            panel.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

            var payrollDay = new DateTime(2018, 11, 30);
            var payroll = ContinueSummer2019Calendar(home, advance, payrollDay);
            while (payroll.MoveNext())
                yield return payroll.Current;
            var pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                .SingleOrDefault(button => button.name == "Confirm Payroll");
            Require(CurrentDate() == payrollDay && pay != null && pay.IsInteractable(),
                "The November payroll must pause the December transition.");
            pay.onClick.Invoke();
            var (archived, finalDay) = Reload(league, end);
            var archivedFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2018Playoff", Internal).Invoke(archived, null);
            Require(finalDay == end && archived.GetEnrolledLeagueId(finalDay) == active &&
                archived.GetMobaResult(archivedFixture)?.WinnerSide == played.WinnerSide &&
                new[] { 211, 221 }.All(id => Summer2018Exchanges(league, id, end).SequenceEqual(Summer2018Exchanges(archived, id, end))),
                "The December checkpoint must keep the result and both exchanges until the next calendar year.");
            var followingYear = league.Spring2019StartDate;
            var (december, dayAfterFinals) = Reload(archived, end.AddDays(1));
            var (january, januaryDay) = Reload(december, followingYear);
            int expected2019 = played.WinnerTeamId == fixture.Team1Id ? upper : active;
            Require(dayAfterFinals == end.AddDays(1) && december.GetEnrolledLeagueId(dayAfterFinals) == active &&
                januaryDay == followingYear && january.GetEnrolledLeagueId(januaryDay) == expected2019 &&
                january.GetSpring2019Fixtures(expected2019, januaryDay).Count == 132,
                "The archived native November result must take effect in the real new season on January 1.");
            Debug.Log($"November 28 native playoff passed: opponent {opponent}, winner {played.WinnerTeamId}, both exchanges and December 22 checkpoint archived.");
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Summer2018Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2018PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });
    }
}
