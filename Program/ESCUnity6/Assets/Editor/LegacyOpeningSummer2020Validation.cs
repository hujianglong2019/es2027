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

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateSummer2020Career()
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
            SettleControlledSeason(spring2019, spring2019.GetSpring2019Fixtures(231, january2019), 12);
            var (summer2019, july2019) = Reload(spring2019, spring2019.Summer2019StartDate);
            SettleControlledSeason(summer2019, summer2019.GetSummer2019Fixtures(231, july2019), 12);
            var (career, january2020) = Reload(summer2019, summer2019.Spring2020StartDate);
            SettleControlledSeason(career, career.GetSpring2020Fixtures(231, january2020), 2);

            var mayPlayoff = new DateTime(2020, 5, 30);
            var june29 = new DateTime(2020, 6, 29);
            var start = new DateTime(2020, 6, 30);
            var first = new DateTime(2020, 8, 2);
            var last = new DateTime(2020, 11, 24);
            var close = last.AddDays(1);
            Require(career.Summer2020StartDate == start && career.GetSummer2020Membership(june29) == null &&
                career.GetSummer2020Fixtures(231, start).Count == 0,
                "A pending May player playoff must leave the June summer entry unresolved.");
            career.AdvanceAiMatchesThrough(mayPlayoff);
            var playedMay = PlaySpring2020ValidationMatch(career, mayPlayoff, 20300530);
            int active = playedMay.WinnerSide == 0 ? 221 : 231;
            Require(playedMay.Fixture.IsPromotionPlayoff && playedMay.Fixture.Date == mayPlayoff.AddHours(11) &&
                career.GetSummer2020Membership(june29)?.LeagueId == active && career.GetEnrolledLeagueId(june29) == 231,
                "The actual May playoff must assign the summer league while retaining the spring league until June 30.");

            var (league, restoredDay) = Reload(career, june29);
            Require(restoredDay == june29 && league.GetEnrolledLeagueId(june29) == 231 &&
                league.GetSummer2020Fixtures(active, june29).Count == 0 &&
                new[] { 211, 221 }.All(id => Spring2020Exchanges(league, id, june29).SequenceEqual(Spring2020Exchanges(career, id, june29))),
                "The June checkpoint must retain the actual May exchanges and the still-effective spring division.");
            ValidateSummer2020Rosters(league, start, first, last);
            var schedule = league.GetSummer2020Fixtures(active, start);
            var history = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29),
                new DateTime(2018, 11, 26), new DateTime(2019, 5, 29), new DateTime(2019, 11, 26), new DateTime(2020, 5, 28) }
                .Select(league.GetStandings).ToArray();
            Require(history.All(table => table.SettledMatches == 132),
                "All seven historic regular seasons must already be settled before entering the 2020 summer season.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var show = homeType.GetMethod("Show", Internal);
                show.Invoke(home, new object[] { league, june29 });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                var advancing = ContinueSummer2019Calendar(home, advance, start);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Require(league.GetEnrolledLeagueId(start) == active &&
                    league.GetStandings(start).SeasonId == schedule[0].SeasonId && league.GetStandings(start).Rows.All(row => row.Points == 0) &&
                    league.GetNextPlayerFixture(start, _ => false)?.Date == first.AddHours(11),
                    "At the June 30 boundary Home must enter the actual summer division and list the original August 2 opener.");
                Pay2020ValidationPayroll(home);

                var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
                dateButton.onClick.Invoke();
                var calendar = home.transform.Find("Club Schedule/Schedule Panel");
                calendar.Find("Next Month").GetComponent<Button>().onClick.Invoke();
                calendar.Find("Next Month").GetComponent<Button>().onClick.Invoke();
                Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2020 夏季赛程" &&
                    calendar.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                    "The calendar must present the 2020 summer season and its actual first fixture.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

                var (playoffBranch, june30) = Reload(league, start);
                Require(june30 == start && playoffBranch.GetEnrolledLeagueId(june30) == active,
                    "The June 30 transition must persist the current summer division.");
                advancing = ContinueSummer2019Calendar(home, advance, new DateTime(2020, 7, 31));
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Pay2020ValidationPayroll(home);
                advancing = ContinueSummer2019Calendar(home, advance, first);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                var fixture = league.GetDuePlayerFixture(first, _ => false);
                Require(fixture is { BestOf: 1 } && fixture.CompetitionId == active && fixture.Date == first.AddHours(11) &&
                    league.GetStandings(first).SettledAiMatches == 5 && league.AdvanceAiMatchesThrough(first) == 0 &&
                    new[] { 211, 221, 231 }.Where(id => id != active)
                        .All(id => league.GetSummer2020Standings(id, first) is { SettledMatches: 6, SettledAiMatches: 6 }),
                    "The August 2 opener and all seventeen companion games must follow the signed 2020 playoff roster.");
                StartNativeMatch(home, 20200802);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var played = league.GetMobaResult(fixture);
                var card = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && card?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(first).SettledMatches == 6,
                    "The August 2 native BO1 must show its scorecard and update the actual summer table.");
                card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                var (restored, firstDay) = Reload(league, first);
                var result = restored.GetMobaResult(LookupSpring2020Fixture(restored, firstDay));
                Require(result?.WinnerSide == played.WinnerSide &&
                    result.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    result.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    history.All(table => table.Rows.SequenceEqual(restored.GetStandings(table.ThroughDate).Rows)),
                    "The new scorecard and all seven historical standings must survive the August checkpoint.");

                foreach (var round in schedule.Select(match => match.Date.Date).Distinct().Skip(1))
                {
                    Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                        "Each summer round must settle exactly five distinct games in the active division.");
                    PlaySpring2020ValidationMatch(restored, round, 20200802 + round.DayOfYear);
                    yield return null;
                }
                show.Invoke(home, new object[] { restored, last });
                advancing = ContinueSummer2019Calendar(home, advance, close);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                var (final, finalDay) = Reload(restored, close);
                Require(finalDay == close && history.All(table => table.Rows.SequenceEqual(final.GetStandings(table.ThroughDate).Rows)),
                    "On November 25 the original leap-year schedule must finish and retain all seven historical tables.");
                foreach (int id in new[] { 211, 221, 231 })
                {
                    var table = final.GetSummer2020Standings(id, finalDay);
                    Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == active ? 110 : 132) &&
                        table.Rows.All(row => row.Played == 22) && table.Rows.SequenceEqual(restored.GetSummer2020Standings(id, close).Rows),
                        "All three 2020 summer world tables must retain their whole season.");
                }
                dateButton.onClick.Invoke();
                Require(calendar.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2020 夏季积分榜" &&
                    calendar.GetComponentsInChildren<Text>().Any(label => label.name == "Regular Season Result" && label.text.Contains("常规赛结束")),
                    "The November 25 calendar must display the settled 2020 summer standings.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
                Debug.Log($"2020 summer division {active} passed: native May exchange, June 30 signup and payroll, August 2 opener, 22 native BO1s, 374 AI games, November 25 and eight-season restore.");

                SettleControlledSeason(playoffBranch, playoffBranch.GetSummer2020Fixtures(active, start), 2);
                var postseason = ValidateNovember2020Playoff(home, advance, playoffBranch, active, close);
                while (postseason.MoveNext())
                    yield return postseason.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateSummer2020Rosters(LegacyOpeningLeague league, DateTime start, DateTime first, DateTime last)
        {
            var lower = Spring2020Exchanges(league, 221, start);
            var upper = Spring2020Exchanges(league, 211, start);
            var clubs = new HashSet<int>();
            foreach (int id in new[] { 211, 221, 231 })
            {
                var exchanges = id switch
                {
                    211 => upper.Select(pair => (pair.UpperClubId, pair.LowerClubId)),
                    221 => lower.Select(pair => (pair.UpperClubId, pair.LowerClubId))
                        .Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => lower.Select(pair => (pair.LowerClubId, pair.UpperClubId))
                };
                var bySlot = exchanges.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                var spring = OpeningRoundSlots(league.GetSpring2020Fixtures(id, start));
                var summer = league.GetSummer2020Fixtures(id, start);
                var slots = OpeningRoundSlots(summer);
                Require(summer.Count == 132 && summer[0].Date == first.AddHours(11) && summer[^1].Date == last.AddHours(11) &&
                    summer.All(match => match.SeasonId == 2020001000 + id && match.MatchType == 1) &&
                    slots.SequenceEqual(spring.Select(slot => bySlot.TryGetValue(slot, out int replacement) ? replacement : slot)) &&
                    slots.All(clubs.Add), "The original 2020 summer calendar must preserve the actual league sign-up order after the two May exchanges.");
            }
            Require(clubs.Count == 36, "All 36 domestic clubs must appear exactly once across the summer sign-ups.");
        }

        private static IEnumerator ValidateNovember2020Playoff(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, int active, DateTime close)
        {
            var date = new DateTime(2020, 11, 27);
            var end = new DateTime(2020, 12, 31);
            int upper = active == 231 ? 221 : 211;
            int opponent = league.GetSummer2020Standings(upper, close).Rows[10].TeamId;
            var fixture = league.GetDuePlayerFixture(date, _ => false);
            Require(fixture is { BestOf: 1, IsPromotionPlayoff: true, IsRelegationPlayoff: false } &&
                fixture.Date == date.AddHours(11) && fixture.CompetitionId == upper && fixture.Team2Id == opponent &&
                Summer2020Exchanges(league, upper, date).Count == 0,
                "The real summer runner-up must await its November 27 BO1 against the upper level's actual rank 11.");
            var show = typeof(LegacyOpeningHomeView).GetMethod("Show", Internal);
            show.Invoke(home, new object[] { league, close });
            var advancing = ContinueSummer2019Calendar(home, advance, date);
            while (advancing.MoveNext())
                yield return advancing.Current;
            StartNativeMatch(home, 20201127);
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var result = league.GetMobaResult(fixture);
            Require(result?.Statistics != null && league.GetStandings(date).SettledMatches == 132 &&
                Summer2020Exchanges(league, upper, date).Count == (result.WinnerSide == 0 ? 2 : 1),
                "The actual November result must decide the real exchange without changing summer points.");
            home.transform.Find("MOBA Result/Result Panel/Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            advancing = ContinueSummer2019Calendar(home, advance, new DateTime(2020, 11, 30));
            while (advancing.MoveNext())
                yield return advancing.Current;
            Pay2020ValidationPayroll(home);
            advancing = ContinueSummer2019Calendar(home, advance, end);
            while (advancing.MoveNext())
                yield return advancing.Current;

            var (pending, pendingDay) = Reload(league, end);
            show.Invoke(home, new object[] { pending, end });
            var pay = CareerButton(home, "Confirm Payroll");
            long before = pending.Balance;
            long amount = (long)typeof(LegacyOpeningLeague).GetMethod("MonthlyPayrollOn", Internal)
                .Invoke(pending, new object[] { end });
            Require(pendingDay == end && pay != null && pay.IsInteractable(),
                "A December 31 checkpoint must restore the actual pending month-end payroll.");
            pay.onClick.Invoke();
            pay.onClick.Invoke();
            var (archived, archivedDay) = Reload(pending, end);
            var report = archived.GetMobaResult(LookupSpring2020Fixture(archived, date));
            Require(archivedDay == end && archived.Balance == before - amount && archived.GetEnrolledLeagueId(end) == active &&
                report?.WinnerSide == result.WinnerSide && report.Statistics?.Player.SequenceEqual(result.Statistics.Player) == true &&
                new[] { 211, 221 }.All(id => Summer2020Exchanges(league, id, end).SequenceEqual(Summer2020Exchanges(archived, id, end))) &&
                archived.GetNextPlayerFixture(end.AddDays(1), _ => false)?.Date == new DateTime(2021, 2, 3, 11, 0, 0),
                "The year-end checkpoint must keep the exact paid salary, the actual postseason and the 2020 league registration.");

            int expectedDivision = result.WinnerSide == 0 ? upper : active;
            var (newYear, january) = Reload(archived, archived.Spring2021StartDate);
            Require(january == new DateTime(2021, 1, 1) && newYear.GetEnrolledLeagueId(january) == expectedDivision &&
                newYear.GetMobaResult(LookupSpring2020Fixture(newYear, date))?.WinnerSide == result.WinnerSide,
                "January must restore the actual November result and use it for the new signed division.");
            Debug.Log($"2020 November and year-end passed: native winner {result.WinnerTeamId}, both exchanges, year-end salary and January signup restored.");
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Summer2020Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2020PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });
    }
}
