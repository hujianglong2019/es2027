using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        internal static IEnumerator ValidateSpring2020Career()
        {
            var opening = CreateLeague();
            SettleControlledSeason(opening, opening.RegularFixtures, 12);
            var (summer2017, july2017) = Reload(opening, opening.NextSeasonStartDate);
            SettleControlledSeason(summer2017, summer2017.GetSummerRegularFixtures(231, july2017), 12);
            var (spring2018, january2018) = Reload(summer2017, summer2017.WinterSeasonStartDate);
            SettleControlledSeason(spring2018, spring2018.GetSpring2018Fixtures(231, january2018), 12);
            var (summer2018, july2018) = Reload(spring2018, spring2018.Summer2018StartDate);
            SettleControlledSeason(summer2018, summer2018.GetSummer2018Fixtures(231, july2018), 12);
            var (spring2019, january2019) = Reload(summer2018, summer2018.Spring2019StartDate);
            InvokeRegionalCup(spring2019, "ProcessWinterTransferWindow", january2019);
            var previousNotice = InvokeRegionalCup(spring2019, "GetWinterTransferNotice", january2019);
            Require((bool)InvokeRegionalCup(previousNotice, "TryAcknowledge"),
                "The previous winter transfer notice must be acknowledged in the restored career.");
            SettleControlledSeason(spring2019, spring2019.GetSpring2019Fixtures(231, january2019), 12);
            var (summer2019, july2019) = Reload(spring2019, spring2019.Summer2019StartDate);
            ValidateNovember2019Promotion(summer2019, july2019);

            SettleControlledSeason(summer2019, summer2019.GetSummer2019Fixtures(231, july2019), 1);
            var december = new DateTime(2019, 12, 22);
            summer2019.AdvanceAiMatchesThrough(december);
            var (league, savedDay) = Reload(summer2019, december);
            var newYear = new DateTime(2020, 1, 1);
            var first = new DateTime(2020, 2, 3);
            var last = new DateTime(2020, 5, 27);
            var close = last.AddDays(1);
            Require(savedDay == december && league.Spring2020StartDate == newYear &&
                league.GetSpring2020Membership(december) is { LeagueId: 221 } entry &&
                entry.StartsOn == newYear && league.GetEnrolledLeagueId(newYear.AddDays(-1)) == 231 &&
                league.GetSpring2020Fixtures(221, december).Count == 0,
                "The December checkpoint must keep 231 until the actual 2020 January promotion.");
            ValidateSpring2020Rosters(league, newYear, first, last);
            var schedule = league.GetSpring2020Fixtures(221, newYear);
            var history = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29),
                new DateTime(2018, 11, 26), new DateTime(2019, 5, 29), new DateTime(2019, 11, 26) }.Select(league.GetStandings).ToArray();
            Require(history.All(table => table.SettledMatches == 132) && league.GetStandings(newYear).Rows.All(row => row.Points == 0) &&
                league.GetNextPlayerFixture(newYear, _ => false)?.Date == first.AddHours(11),
                "The actual 221 signup must reset the standings and expose the original first fixture.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, december });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                var decemberPayroll = new DateTime(2019, 12, 31);
                var advancing = ContinueSummer2019Calendar(home, advance, decemberPayroll);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Pay2020ValidationPayroll(home);
                advancing = ContinueSummer2019Calendar(home, advance, newYear);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                (league, savedDay) = Reload(league, newYear);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { league, newYear });
                Require(savedDay == newYear && league.GetEnrolledLeagueId(newYear) == 221 &&
                    CareerButton(home, "Acknowledge Winter Transfer") is { } notice && notice.IsInteractable() &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Winter Window Dates" &&
                        label.text.Contains("2020/01/01") && label.text.Contains("2020/01/30")),
                    "January 1 must enter the true league and restore the original winter-window mail.");
                CareerButton(home, "Acknowledge Winter Transfer").onClick.Invoke();
                InvokeRegionalCup(league, "ProcessWinterTransferWindow", newYear);
                Require(!(bool)ReadRegionalCup(league, "HasPendingWinterTransfer"),
                    "Reprocessing the new window after acknowledgement must keep the same notice read.");

                var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
                dateButton.onClick.Invoke();
                var calendar = home.transform.Find("Club Schedule/Schedule Panel");
                calendar.Find("Next Month").GetComponent<Button>().onClick.Invoke();
                Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2020 春季赛程" &&
                    calendar.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                    "The 2020 calendar must show the actual February fixture and original kickoff.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

                var (playoffBranch, _) = Reload(league, newYear);
                advancing = ContinueSummer2019Calendar(home, advance, new DateTime(2020, 1, 31));
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Pay2020ValidationPayroll(home);
                advancing = ContinueSummer2019Calendar(home, advance, first);
                while (advancing.MoveNext())
                    yield return advancing.Current;

                var fixture = league.GetDuePlayerFixture(first, _ => false);
                Require(fixture is { CompetitionId: 221, BestOf: 1 } && fixture.Date == first.AddHours(11) &&
                    league.GetStandings(first).SettledAiMatches == 5 && league.AdvanceAiMatchesThrough(first) == 0 &&
                    new[] { 211, 231 }.All(id => league.GetSpring2020Standings(id, first) is { SettledMatches: 6, SettledAiMatches: 6 }),
                    "The first 2020 matchday must have its genuine fixture and all seventeen other simulated league games.");
                StartNativeMatch(home, 20200203);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var played = league.GetMobaResult(fixture);
                var scorecard = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && scorecard?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(first).SettledMatches == 6, "The official 2020 opener must finish and show its full native scorecard.");
                scorecard.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                var (restored, firstDay) = Reload(league, first);
                var recorded = LookupSpring2020Fixture(restored, firstDay);
                var result = restored.GetMobaResult(recorded);
                Require(result?.WinnerSide == played.WinnerSide &&
                    result.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    result.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    history.All(table => table.Rows.SequenceEqual(restored.GetStandings(table.ThroughDate).Rows)),
                    "An archived 2020 opener must keep both lineups and all six historical tables.");

                foreach (var round in schedule.Select(match => match.Date.Date).Distinct().Skip(1))
                {
                    Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                        "Each 2020 round must settle its five active AI matches exactly once.");
                    PlaySpring2020ValidationMatch(restored, round, 20200203 + round.DayOfYear);
                    yield return null;
                }
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { restored, last });
                advancing = ContinueSummer2019Calendar(home, advance, close);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                var (final, finalDay) = Reload(restored, close);
                Require(finalDay == close && history.All(table => table.Rows.SequenceEqual(final.GetStandings(table.ThroughDate).Rows)),
                    "May 28 and all seven regular tables must survive the calendar and save.");
                foreach (int id in new[] { 211, 221, 231 })
                {
                    var table = final.GetSpring2020Standings(id, finalDay);
                    Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == 221 ? 110 : 132) &&
                        table.Rows.All(row => row.Played == 22) && table.Rows.SequenceEqual(restored.GetSpring2020Standings(id, close).Rows),
                        "Each of the three 2020 spring league tables must preserve its whole season.");
                }
                dateButton.onClick.Invoke();
                Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2020 春季积分榜" &&
                    calendar.GetComponentsInChildren<Text>().Any(label => label.name == "Regular Season Result" && label.text.Contains("常规赛结束")),
                    "The May 28 Home screen must display the settled 2020 table.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
                Debug.Log("2020 spring passed: actual January entry, December and January payroll, winter notice, February native opener, 22 native BO1s, 374 AI games and seven-season reload at the leap-year May 28 close.");

                SettleControlledSeason(playoffBranch, playoffBranch.GetSpring2020Fixtures(221, newYear), 11);
                var postseason = ValidateMay2020Playoff(home, advance, playoffBranch, close);
                while (postseason.MoveNext())
                    yield return postseason.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateNovember2019Promotion(LegacyOpeningLeague summer, DateTime july)
        {
            var (career, _) = Reload(summer, july);
            SettleControlledSeason(career, career.GetSummer2019Fixtures(231, july), 2);
            var november = new DateTime(2019, 11, 28);
            var newYear = new DateTime(2020, 1, 1);
            Require(career.GetSpring2020Membership(november) == null && career.GetSpring2020Fixtures(221, newYear).Count == 0,
                "Pending November player promotion must leave next year's signup unresolved.");
            career.AdvanceAiMatchesThrough(november);
            var played = PlaySpring2020ValidationMatch(career, november, 191128);
            int expected = played.WinnerSide == 0 ? 221 : 231;
            var (restored, day) = Reload(career, newYear);
            Require(day == newYear && restored.GetEnrolledLeagueId(day) == expected &&
                restored.GetSpring2020Fixtures(expected, day).Count == 132 &&
                new[] { 211, 221 }.All(id => Summer2019Exchanges(restored, id, day).SequenceEqual(Summer2019Exchanges(career, id, day))),
                "The actual November BO1 and both exchanges must determine and restore the January entry.");
            Debug.Log($"2020 entry from native November playoff passed: winner {played.WinnerTeamId}, active division {expected}.");
        }

        private static void ValidateSpring2020Rosters(LegacyOpeningLeague league, DateTime january, DateTime first, DateTime last)
        {
            var lower = Summer2019Exchanges(league, 221, january);
            var upper = Summer2019Exchanges(league, 211, january);
            var clubs = new HashSet<int>();
            foreach (int id in new[] { 211, 221, 231 })
            {
                var changes = id switch
                {
                    211 => upper.Select(pair => (pair.UpperClubId, pair.LowerClubId)),
                    221 => lower.Select(pair => (pair.UpperClubId, pair.LowerClubId)).Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => lower.Select(pair => (pair.LowerClubId, pair.UpperClubId))
                };
                var bySlot = changes.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                var previous = OpeningRoundSlots(league.GetSummer2019Fixtures(id, january));
                var fixtureList = league.GetSpring2020Fixtures(id, january);
                var actual = OpeningRoundSlots(fixtureList);
                Require(fixtureList.Count == 132 && fixtureList[0].Date == first.AddHours(11) && fixtureList[^1].Date == last.AddHours(11) &&
                    fixtureList.All(match => match.SeasonId == 2020000000 + id && match.MatchType == 1) &&
                    actual.SequenceEqual(previous.Select(club => bySlot.TryGetValue(club, out int changed) ? changed : club)) &&
                    actual.All(clubs.Add), "All 2020 signed positions must come from the actual 2019 exchanges in their original order.");
            }
            Require(clubs.Count == 36, "The three 2020 divisions must contain the original 36 clubs exactly once.");
        }

        private static IEnumerator ValidateMay2020Playoff(LegacyOpeningHomeView home, Button advance, LegacyOpeningLeague league, DateTime close)
        {
            var day = new DateTime(2020, 5, 30);
            var end = new DateTime(2020, 6, 29);
            int opponent = league.GetSpring2020Standings(231, close).Rows[1].TeamId;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            Require(fixture is { IsRelegationPlayoff: true, CompetitionId: 221, BestOf: 1 } &&
                fixture.Date == day.AddHours(11) && fixture.Team2Id == opponent && Spring2020Exchanges(league, 221, day).Count == 0,
                "The leap-year playoff must start May 30 at 11:00 with the actual runner-up from the lower league.");
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { league, close });
            var advancing = ContinueSummer2019Calendar(home, advance, day);
            while (advancing.MoveNext())
                yield return advancing.Current;
            Require(CareerButton(home, "Confirm Payroll") == null, "The leap-year playoff must land before the month-end payroll.");
            StartNativeMatch(home, 20200530);
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var result = league.GetMobaResult(fixture);
            Require(result?.Statistics != null && league.GetStandings(day).SettledMatches == 132 &&
                Spring2020Exchanges(league, 221, day).Count == (result.WinnerSide == 0 ? 1 : 2),
                "The actual May BO1 must decide the post-season exchange and preserve the regular table.");
            home.transform.Find("MOBA Result/Result Panel/Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            advancing = ContinueSummer2019Calendar(home, advance, day.AddDays(1));
            while (advancing.MoveNext())
                yield return advancing.Current;
            Pay2020ValidationPayroll(home);
            advancing = ContinueSummer2019Calendar(home, advance, end);
            while (advancing.MoveNext())
                yield return advancing.Current;
            var (restored, restoredDay) = Reload(league, end);
            var replay = restored.GetMobaResult(LookupSpring2020Fixture(restored, day));
            Require(restoredDay == end && replay?.WinnerSide == result.WinnerSide &&
                replay.Statistics?.Player.SequenceEqual(result.Statistics.Player) == true &&
                restored.GetEnrolledLeagueId(end) == 221 &&
                new[] { 211, 221 }.All(id => Spring2020Exchanges(restored, id, end).SequenceEqual(Spring2020Exchanges(league, id, end))),
                "The June 29 checkpoint must retain the May scorecard, two actual exchanges and active spring membership.");
            bool rejected = false;
            try
            {
                Reload(restored, end.AddDays(1));
            }
            catch (TargetInvocationException error) when (error.InnerException is InvalidDataException)
            {
                rejected = true;
            }
            Require(rejected, "The unsupported June 30 summer season must not be loadable.");
            Debug.Log($"2020 leap-year playoff passed: May 30 native winner {result.WinnerTeamId}, May 31 payroll and June 29 checkpoint restored.");
        }

        private static void Pay2020ValidationPayroll(LegacyOpeningHomeView home)
        {
            var pay = CareerButton(home, "Confirm Payroll");
            Require(pay != null && pay.IsInteractable(), "The official month-end payroll must be present.");
            pay.onClick.Invoke();
        }

        private static LegacyOpeningLeague.PlayerFixture LookupSpring2020Fixture(LegacyOpeningLeague league, DateTime day) =>
            (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague).GetMethod("GetScheduledPlayerFixture", Internal)
                .Invoke(league, new object[] { day });

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Spring2020Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSpring2020PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });

        private static LegacyOpeningMobaResult PlaySpring2020ValidationMatch(LegacyOpeningLeague league, DateTime day, int seed)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.PassRemainingTurns();
            var random = new Random(seed);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var input = draft.CreateMatchInput(seed);
            LegacyOpeningMobaMatchRunResult? completed = null;
            var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (match.MoveNext()) { }
            Require(completed is { } finish && finish.Statistics != null &&
                league.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                $"The native fixture on {day:yyyy-MM-dd} must finish and store its scorecard.");
            return league.GetMobaResult(draft.Fixture);
        }
    }
}
