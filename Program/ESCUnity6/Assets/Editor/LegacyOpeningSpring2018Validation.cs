using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static IEnumerator ValidateSpring2018(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, DateTime newYear, bool superLeagueOpeningOnly = false)
        {
            var firstDay = new DateTime(2018, 2, 3);
            var lastDay = new DateTime(2018, 5, 28);
            var close = lastDay.AddDays(1);
            int activeLeague = superLeagueOpeningOnly ? 211 : 221;
            Require(newYear == league.WinterSeasonStartDate && league.GetEnrolledLeagueId(newYear) == activeLeague &&
                league.GetSpring2018Fixtures(activeLeague, newYear.AddDays(-1)).Count == 0,
                "The new season must open January 1 in the actual winter-assigned division.");
            ValidateSpring2018Rosters(league, newYear, firstDay, lastDay);
            var schedule = league.GetSpring2018Fixtures(activeLeague, newYear);
            var opening = league.GetStandings(newYear);
            Require(opening.SeasonId == schedule[0].SeasonId && opening.SettledMatches == 0 &&
                opening.Rows.All(row => row.Points == 0) && league.GetNextPlayerFixture(newYear, _ => false)?.Date.Date == firstDay,
                "The 2018 active calendar must begin with new standings and expose February 3 from January 1.");
            var first2017 = league.GetStandings(league.RegularSeasonEndDate);
            var summer2017 = league.GetStandings(new DateTime(2017, 11, 26));

            var homeType = typeof(LegacyOpeningHomeView);
            var date = homeType.GetProperty("CurrentDate", Internal);
            DateTime CurrentDate() => (DateTime)date.GetValue(home);
            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, newYear });
            home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
            var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
            dateButton.onClick.Invoke();
            var panel = home.transform.Find("Club Schedule/Schedule Panel");
            panel.Find("Next Month").GetComponent<Button>().onClick.Invoke();
            Require(panel.Find("Schedule Title").GetComponent<Text>().text == "2018 春季赛程" &&
                panel.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                "The January calendar must display the new 2018 spring schedule and the first round in February.");
            panel.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            advance.onClick.Invoke();
            var payrollDay = new DateTime(2018, 1, 31);
            double deadline = Time.realtimeSinceStartupAsDouble + 18;
            while ((CurrentDate() != payrollDay || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                .SingleOrDefault(button => button.name == "Confirm Payroll");
            Require(CurrentDate() == payrollDay && pay != null && pay.IsInteractable(),
                "January payroll must pause advancement as it did in 2017. " + CalendarStop(home));
            pay.onClick.Invoke();
            advance.onClick.Invoke();
            deadline = Time.realtimeSinceStartupAsDouble + 8;
            while ((CurrentDate() != firstDay || home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null) &&
                Time.realtimeSinceStartupAsDouble < deadline)
            {
                if (CurrentDate() == new DateTime(2018, 2, 1) && CareerButton(home, "Skip Cup Registration") is { } skip &&
                    skip.IsInteractable() && advance.IsInteractable())
                {
                    skip.onClick.Invoke();
                    advance.onClick.Invoke();
                }
                yield return null;
            }

            var fixture = league.GetDuePlayerFixture(firstDay, _ => false);
            Require(CurrentDate() == firstDay && fixture is { BestOf: 1 } && fixture.CompetitionId == activeLeague &&
                fixture.Date == firstDay.AddHours(11) && league.GetStandings(firstDay).SettledAiMatches == 5 &&
                league.AdvanceAiMatchesThrough(firstDay) == 0,
                "Home must open the official February 3 BO1 and settle only the five due active-division AI fixtures.");
            foreach (int other in new[] { 211, 221, 231 }.Where(id => id != activeLeague))
                Require(league.GetSpring2018Standings(other, firstDay) is { SettledMatches: 6, SettledAiMatches: 6 },
                    "Both companion spring divisions must settle their first six games.");
            if (activeLeague == 211)
            {
                var pregame = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
                var competition = (Text)typeof(LegacyOpeningMobaOverview).GetField("competition", Internal).GetValue(pregame);
                Require(competition.text == "中国区超级联赛MOBA",
                    "The pregame must show the original 211 Super League title.");
            }

            StartNativeMatch(home, 281729);
            deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var played = league.GetMobaResult(fixture);
            var scorecard = home.transform.Find("MOBA Result/Result Panel");
            Require(played?.Statistics != null && scorecard?.gameObject.activeInHierarchy == true &&
                league.GetStandings(firstDay).SettledMatches == 6,
                "The first 2018 native game must update spring points and open its match report.");
            scorecard.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

            var (restored, resumedDay) = Reload(league, firstDay);
            var restoredFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("GetScheduledPlayerFixture", Internal).Invoke(restored, new object[] { resumedDay });
            var restoredMatch = restored.GetMobaResult(restoredFixture);
            Require(resumedDay == firstDay && restoredMatch?.WinnerSide == played.WinnerSide &&
                restoredMatch.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                restoredMatch.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                league.GetStandings(firstDay).Rows.SequenceEqual(restored.GetStandings(resumedDay).Rows) &&
                restored.GetNextPlayerFixture(resumedDay, _ => false)?.Date.Date == new DateTime(2018, 2, 5) &&
                first2017.Rows.SequenceEqual(restored.GetStandings(first2017.ThroughDate).Rows) &&
                summer2017.Rows.SequenceEqual(restored.GetStandings(summer2017.ThroughDate).Rows),
                "Reload must preserve the 2018 native result, both 2017 tables and the next unplayed fixture.");

            if (superLeagueOpeningOnly)
            {
                ValidateArchivedTopStandings(home, restored, resumedDay, dateButton, panel);
                Debug.Log("2018 Super League opening passed: 231 to 221 to 211, official February 3 native BO1, scorecard and both 66-point 2017 tables restored.");
                yield break;
            }

            foreach (var round in schedule.Select(game => game.Date.Date).Distinct().Skip(1))
            {
                Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                    "Each 2018 round must settle exactly five distinct games in the active division.");
                var draft = restored.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                int seed = 281729 + draft.Fixture.RegularFixture.Value.RoundIndex;
                var random = new Random(seed);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                var input = draft.CreateMatchInput(seed);
                LegacyOpeningMobaMatchRunResult? completed = null;
                var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
                while (match.MoveNext()) { }
                Require(completed is { } finish && finish.Statistics != null &&
                    restored.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                    $"The 2018 native match on {round:yyyy-MM-dd} must settle once.");
                yield return null;
            }

            homeType.GetMethod("Show", Internal).Invoke(home, new object[] { restored, lastDay });
            var finishCalendar = ContinueToSeasonSettlement(home, advance, close);
            while (finishCalendar.MoveNext())
                yield return finishCalendar.Current;
            var (finalReload, finalDay) = Reload(restored, close);
            var nextFixture = finalReload.GetNextPlayerFixture(close, _ => false);
            Require(CurrentDate() == close && finalDay == close &&
                (nextFixture == null || nextFixture.Date.Date >= close.AddDays(2)),
                "Home must stop at the original May 29 regular-season settlement before any postseason fixture.");
            foreach (int leagueId in new[] { 211, 221, 231 })
            {
                var final = finalReload.GetSpring2018Standings(leagueId, finalDay);
                var preSave = restored.GetSpring2018Standings(leagueId, finalDay);
                var fixtures = finalReload.GetSpring2018Fixtures(leagueId, finalDay);
                Require(final.SettledMatches == 132 && final.SettledAiMatches == (leagueId == activeLeague ? 110 : 132) &&
                    final.Rows.All(row => row.Played == 22) && final.Rows.SequenceEqual(preSave.Rows) &&
                    fixtures.Where(game => restored.GetAiResult(game) != null).All(game =>
                        restored.GetAiResult(game).WinnerSide == finalReload.GetAiResult(game)?.WinnerSide),
                    "All three 2018 spring divisions must preserve their settled points and AI results after reload.");
            }
            var (transition, transitionDay) = Reload(finalReload, close.AddDays(1));
            Require(transitionDay == close.AddDays(1) && transition.GetStandings(transitionDay).SettledMatches == 132,
                "An advance past the settled spring season must retain its final table before the first postseason fixture.");
            dateButton.onClick.Invoke();
            Require(panel.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2018 春季积分榜" &&
                panel.GetComponentsInChildren<Text>().Any(label => label.name == "Regular Season Result" &&
                    label.text.Contains("常规赛结束")),
                "The final calendar must present the settled 2018 spring standings.");
            panel.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            Debug.Log("2018 spring passed: actual winter signups, January payroll, 22 native player BO1s, 374 AI fixtures, May 29 close and three-season reload.");
        }

        internal static IEnumerator ValidatePromotedSpring2018()
        {
            var spring = CreateLeague();
            SettleControlledSeason(spring, spring.RegularFixtures, 12);
            var (summer, july) = Reload(spring, spring.NextSeasonStartDate);
            SettleControlledSeason(summer, summer.GetNextSeasonFixtures(july), 1);
            var (league, day) = Reload(summer, summer.WinterSeasonStartDate);
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var advance = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Internal).GetValue(home);
                var season = ValidateSpring2018(home, advance, league, day);
                while (season.MoveNext())
                    yield return season.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        internal static IEnumerator ValidatePromotedTopSpring2018()
        {
            var state = CreateLeague();
            SettleControlledSeason(state, state.RegularFixtures, 1);
            var (promoted, july) = Reload(state, state.NextSeasonStartDate);
            Require(promoted.GetEnrolledLeagueId(july) == 221,
                "The 2017 spring champion must enter 221 from the actual summer exchanges.");
            SettleControlledSeason(promoted, promoted.GetNextSeasonFixtures(july), 1);
            var summerClose = new DateTime(2017, 11, 26);
            var newYear = promoted.WinterSeasonStartDate;
            ValidateWinterDirectEntry(promoted, summerClose, newYear, from: 221, to: 211, placement: 1, points: 66);
            var (top, day) = Reload(promoted, newYear);
            var first = top.GetStandings(top.RegularSeasonEndDate);
            var second = top.GetStandings(summerClose);
            Require(first.SeasonId == 2017000231 && second.SeasonId == 2017001221 &&
                first.Rows.Single(row => row.IsPlayer) is { Rank: 1, Points: 66 } &&
                second.Rows.Single(row => row.IsPlayer) is { Rank: 1, Points: 66 },
                "Promotion must preserve the original two completed 2017 tables before the club plays in 211.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var advance = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Internal).GetValue(home);
                var opening = ValidateSpring2018(home, advance, top, day, superLeagueOpeningOnly: true);
                while (opening.MoveNext())
                    yield return opening.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateArchivedTopStandings(LegacyOpeningHomeView home, LegacyOpeningLeague restored,
            DateTime day, Button dateButton, Transform panel)
        {
            Require(restored.GetEnrolledLeagueId(day) == 211, "The saved Super League fixture must restore the 211 entry.");
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { restored, day });
            dateButton.onClick.Invoke();
            var previous = panel.Find("Previous Month").GetComponent<Button>();
            var toggle = panel.Find("Toggle Standings").GetComponent<Button>();
            previous.onClick.Invoke();
            previous.onClick.Invoke();
            toggle.onClick.Invoke();

            var title = panel.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>();
            Require(title.text == "次季联赛积分榜" && ShowsChampion(panel.Find("League Standings"), restored),
                "The reloaded December calendar must show the 2017 summer champion's 66 points.");
            toggle.onClick.Invoke();
            for (int i = 0; i < 7; i++)
                previous.onClick.Invoke();
            toggle.onClick.Invoke();
            Require(title.text == "联赛积分榜" && ShowsChampion(panel.Find("League Standings"), restored),
                "The reloaded May calendar must show the 2017 spring champion's 66 points.");
            panel.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
        }

        private static bool ShowsChampion(Transform standings, LegacyOpeningLeague league) =>
            standings.Find("Home/TeamRank/Rank/Viewport/Content/Standing 1/clubicon/Team").GetComponent<Text>().text == league.PlayerClub.Name &&
            standings.Find("Home/TeamRank/Rank/Viewport/Content/Standing 1/Points").GetComponent<Text>().text == "66";

        private static void ValidateSpring2018Rosters(LegacyOpeningLeague league, DateTime newYear, DateTime first, DateTime last)
        {
            var lowerExchanges = WinterExchanges(league, 221, newYear);
            var upperExchanges = WinterExchanges(league, 211, newYear);
            var allClubs = new HashSet<int>();
            foreach (int leagueId in new[] { 211, 221, 231 })
            {
                var exchanges = leagueId switch
                {
                    211 => upperExchanges.Select(pair => (pair.UpperClubId, pair.LowerClubId)),
                    221 => lowerExchanges.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                        .Concat(upperExchanges.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => lowerExchanges.Select(pair => (pair.LowerClubId, pair.UpperClubId))
                };
                var bySlot = exchanges.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                var summer = league.GetSummerRegularFixtures(leagueId, newYear);
                var winter = league.GetSpring2018Fixtures(leagueId, newYear);
                var expected = OpeningRoundSlots(summer).Select(club => bySlot.TryGetValue(club, out int incoming) ? incoming : club);
                var actual = OpeningRoundSlots(winter);
                Require(winter.Count == 132 && winter[0].Date == first.AddHours(11) && winter[^1].Date == last.AddHours(11) &&
                    winter.Select(game => game.MatchId).SequenceEqual(Enumerable.Range(0, 132)) &&
                    winter.All(game => game.SeasonId == 2018000000 + leagueId && game.MatchType == 1) &&
                    actual.SequenceEqual(expected) && actual.All(allClubs.Add),
                    "Each sanctioned 2018 calendar must preserve actual summer signup slots after winter exchanges.");
            }
            Require(allClubs.Count == 36, "Exactly 36 domestic clubs must fill the three spring divisions.");
        }

        private static IEnumerable<int> OpeningRoundSlots(IReadOnlyList<LegacyRegularSchedule.Fixture> schedule) =>
            schedule.Take(6).SelectMany(game => new[] { (game.Team1Index, game.ScheduledClub1Id), (game.Team2Index, game.ScheduledClub2Id) })
                .OrderBy(slot => slot.Item1).Select(slot => slot.Item2);
    }
}
