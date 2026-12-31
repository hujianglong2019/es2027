using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateSummer2023Career()
        {
            var (career, january2023) = StartSpring2023Validation();
            SettleControlledSeason(career, career.GetSpring2023Fixtures(231, january2023), 2);

            var mayPlayoff = new DateTime(2023, 5, 31);
            var june29 = new DateTime(2023, 6, 29);
            var june30 = new DateTime(2023, 6, 30);
            var start = new DateTime(2023, 7, 1);
            var first = new DateTime(2023, 8, 3);
            var last = new DateTime(2023, 11, 25);
            var close = last.AddDays(1);
            Require(career.Summer2023StartDate == start && career.GetSummer2023Membership(june30) == null &&
                career.GetSummer2023Fixtures(231, start).Count == 0,
                "A pending May player playoff must leave the July summer entry unresolved.");
            career.AdvanceAiMatchesThrough(mayPlayoff);
            var playedMay = PlaySpring2020ValidationMatch(career, mayPlayoff, 20230531);
            int active = playedMay.WinnerSide == 0 ? 221 : 231;
            Require(playedMay.Fixture.IsPromotionPlayoff && playedMay.Fixture.Date == mayPlayoff.AddHours(11) &&
                career.GetSummer2023Membership(june30)?.LeagueId == active && career.GetEnrolledLeagueId(june30) == 231,
                "The actual May playoff must assign the summer league while retaining the spring league through June 30.");

            var (league, restoredDay) = Reload(career, june29);
            Require(restoredDay == june29 && league.GetEnrolledLeagueId(june29) == 231 &&
                league.GetSummer2023Fixtures(active, june29).Count == 0 &&
                new[] { 211, 221 }.All(id => Spring2023Exchanges(league, id, june29).SequenceEqual(Spring2023Exchanges(career, id, june29))),
                "The June checkpoint must retain the actual May exchanges and the still-effective spring division.");
            ValidateSummer2023Rosters(league, start, first, last);
            var schedule = league.GetSummer2023Fixtures(active, start);
            var history = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29),
                new DateTime(2018, 11, 26), new DateTime(2019, 5, 29), new DateTime(2019, 11, 26), new DateTime(2020, 5, 28),
                new DateTime(2020, 11, 25), new DateTime(2021, 5, 29), new DateTime(2021, 11, 26),
                new DateTime(2022, 5, 29), new DateTime(2022, 11, 26), new DateTime(2023, 5, 29) }
                .Select(league.GetStandings).ToArray();
            Require(history.All(table => table.SettledMatches == 132),
                "All thirteen earlier regular seasons must be settled before entering the 2023 summer season.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var show = homeType.GetMethod("Show", Internal);
                show.Invoke(home, new object[] { league, june29 });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                var advancing = ContinueSummer2019Calendar(home, advance, june30);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Require(league.GetEnrolledLeagueId(june30) == 231, "The June payroll date must retain spring registration.");
                Pay2020ValidationPayroll(home);
                advancing = ContinueSummer2019Calendar(home, advance, start);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Require(league.GetEnrolledLeagueId(start) == active &&
                    league.GetStandings(start).SeasonId == schedule[0].SeasonId && league.GetStandings(start).Rows.All(row => row.Points == 0) &&
                    league.GetNextPlayerFixture(start, _ => false)?.Date == first.AddHours(11),
                    "At the July 1 boundary Home must enter the actual summer division and list the original August 3 opener.");

                var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
                dateButton.onClick.Invoke();
                var calendar = home.transform.Find("Club Schedule/Schedule Panel");
                calendar.Find("Next Month").GetComponent<Button>().onClick.Invoke();
                Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2023 夏季赛程" &&
                    calendar.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                    "The calendar must present the 2023 summer season and its actual first fixture.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

                var (playoffBranch, july1) = Reload(league, start);
                Require(july1 == start && playoffBranch.GetEnrolledLeagueId(july1) == active,
                    "The July 1 transition must persist the current summer division.");
                ValidateTransferSellers(playoffBranch, july1, playoffBranch.GetSummer2023Fixtures);
                advancing = ContinueSummer2019Calendar(home, advance, new DateTime(2023, 7, 31));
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
                        .All(id => league.GetSummer2023Standings(id, first) is { SettledMatches: 6, SettledAiMatches: 6 }),
                    "The August 3 opener and all seventeen companion games must follow the signed 2023 playoff roster.");
                StartNativeMatch(home, 20230803);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var played = league.GetMobaResult(fixture);
                var card = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && card?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(first).SettledMatches == 6,
                    "The August 3 native BO1 must show its scorecard and update the actual summer table.");
                card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                var (restored, firstDay) = Reload(league, first);
                var result = restored.GetMobaResult(LookupSpring2020Fixture(restored, firstDay));
                Require(result?.WinnerSide == played.WinnerSide &&
                    result.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    result.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    history.All(table => table.Rows.SequenceEqual(restored.GetStandings(table.ThroughDate).Rows)),
                    "The new scorecard and all thirteen historical standings must survive the August checkpoint.");

                foreach (var round in schedule.Select(match => match.Date.Date).Distinct().Skip(1))
                {
                    Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                        "Each summer round must settle exactly five distinct games in the active division.");
                    PlaySpring2020ValidationMatch(restored, round, 20230803 + round.DayOfYear);
                    yield return null;
                }
                show.Invoke(home, new object[] { restored, last });
                advancing = ContinueSummer2019Calendar(home, advance, close);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                var (final, finalDay) = Reload(restored, close);
                Require(finalDay == close && history.All(table => table.Rows.SequenceEqual(final.GetStandings(table.ThroughDate).Rows)),
                    "On November 26 the original schedule must finish and retain all thirteen historical tables.");
                foreach (int id in new[] { 211, 221, 231 })
                {
                    var table = final.GetSummer2023Standings(id, finalDay);
                    Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == active ? 110 : 132) &&
                        table.Rows.All(row => row.Played == 22) && table.Rows.SequenceEqual(restored.GetSummer2023Standings(id, close).Rows),
                        "All three 2023 summer world tables must retain their whole season.");
                }
                dateButton.onClick.Invoke();
                Require(calendar.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2023 夏季积分榜" &&
                    calendar.GetComponentsInChildren<Text>().Any(label => label.name == "Regular Season Result" && label.text.Contains("常规赛结束")),
                    "The November 26 calendar must display the settled 2023 summer standings.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
                Debug.Log($"2023 summer division {active} passed: native May exchange, June payroll, July 1 signup, August 3 opener, 22 native BO1s, 374 AI games, November 26 and fourteen-season restore.");

                SettleControlledSeason(playoffBranch, playoffBranch.GetSummer2023Fixtures(active, start), 2);
                var postseason = ValidateNovember2023Playoff(home, advance, playoffBranch, active, close);
                while (postseason.MoveNext())
                    yield return postseason.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static (LegacyOpeningLeague League, DateTime Day) StartSpring2023Validation()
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
            var (spring2020, january2020) = Reload(summer2019, summer2019.Spring2020StartDate);
            SettleControlledSeason(spring2020, spring2020.GetSpring2020Fixtures(231, january2020), 12);
            var (summer2020, june2020) = Reload(spring2020, spring2020.Summer2020StartDate);
            SettleControlledSeason(summer2020, summer2020.GetSummer2020Fixtures(231, june2020), 12);
            var (spring2021, january2021) = Reload(summer2020, summer2020.Spring2021StartDate);
            SettleControlledSeason(spring2021, spring2021.GetSpring2021Fixtures(231, january2021), 12);
            var (summer2021, july2021) = Reload(spring2021, spring2021.Summer2021StartDate);
            SettleControlledSeason(summer2021, summer2021.GetSummer2021Fixtures(231, july2021), 12);
            var (spring2022, january2022) = Reload(summer2021, summer2021.Spring2022StartDate);
            SettleControlledSeason(spring2022, spring2022.GetSpring2022Fixtures(231, january2022), 12);
            var (summer2022, july2022) = Reload(spring2022, spring2022.Summer2022StartDate);
            SettleControlledSeason(summer2022, summer2022.GetSummer2022Fixtures(231, july2022), 12);
            var (spring2023, january2023) = Reload(summer2022, summer2022.Spring2023StartDate);
            return (spring2023, january2023);
        }

        private static void ValidateSummer2023Rosters(LegacyOpeningLeague league, DateTime start, DateTime first, DateTime last)
        {
            var lower = Spring2023Exchanges(league, 221, start);
            var upper = Spring2023Exchanges(league, 211, start);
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
                var spring = OpeningRoundSlots(league.GetSpring2023Fixtures(id, start));
                var summer = league.GetSummer2023Fixtures(id, start);
                var slots = OpeningRoundSlots(summer);
                var cupClubs = (IEnumerable<LegacyOpeningLeague.LeagueTeam>)typeof(LegacyOpeningLeague)
                    .GetMethod("GetCupDomesticTeams", Internal).Invoke(league, new object[] { id == 211 ? 4 : id == 221 ? 3 : 2, start });
                Require(cupClubs.Select(club => club.OriginalSlotClubId).SequenceEqual(slots),
                    "Domestic cup signups must use the same post-exchange slots as the summer league.");
                Require(summer.Count == 132 && summer[0].Date == first.AddHours(11) && summer[^1].Date == last.AddHours(11) &&
                    summer.All(match => match.SeasonId == 2023001000 + id && match.MatchType == 1) &&
                    slots.SequenceEqual(spring.Select(slot => bySlot.TryGetValue(slot, out int replacement) ? replacement : slot)) &&
                    slots.All(clubs.Add), "The original 2023 summer calendar must preserve the actual league sign-up order after the two May exchanges.");
            }
            Require(clubs.Count == 36, "All 36 domestic clubs must appear exactly once across the summer sign-ups.");
        }

        private static IEnumerator ValidateNovember2023Playoff(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, int active, DateTime close)
        {
            var date = new DateTime(2023, 11, 28);
            var end = new DateTime(2023, 12, 31);
            int upper = active == 231 ? 221 : 211;
            int opponent = league.GetSummer2023Standings(upper, close).Rows[10].TeamId;
            var fixture = league.GetDuePlayerFixture(date, _ => false);
            Require(fixture is { BestOf: 1, IsPromotionPlayoff: true, IsRelegationPlayoff: false } &&
                fixture.Date == date.AddHours(11) && fixture.CompetitionId == upper && fixture.Team2Id == opponent &&
                Summer2023Exchanges(league, upper, date).Count == 0,
                "The real summer runner-up must await its November 28 BO1 against the upper level's actual rank 11.");
            var show = typeof(LegacyOpeningHomeView).GetMethod("Show", Internal);
            show.Invoke(home, new object[] { league, close });
            var advancing = ContinueSummer2019Calendar(home, advance, date);
            while (advancing.MoveNext())
                yield return advancing.Current;
            StartNativeMatch(home, 20231128);
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var result = league.GetMobaResult(fixture);
            Require(result?.Statistics != null && league.GetStandings(date).SettledMatches == 132 &&
                Summer2023Exchanges(league, upper, date).Count == (result.WinnerSide == 0 ? 2 : 1),
                "The actual November result must decide the real exchange without changing summer points.");
            home.transform.Find("MOBA Result/Result Panel/Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            advancing = ContinueSummer2019Calendar(home, advance, new DateTime(2023, 11, 30));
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
                new[] { 211, 221 }.All(id => Summer2023Exchanges(league, id, end).SequenceEqual(Summer2023Exchanges(archived, id, end))) &&
                archived.GetNextPlayerFixture(end.AddDays(1), _ => false)?.Date == new DateTime(2024, 2, 3, 11, 0, 0),
                "The year-end checkpoint must keep the paid salary, actual postseason and first fixture in the earned 2024 division.");

            var january = end.AddDays(1);
            advancing = ContinueSummer2019Calendar(home, advance, january);
            while (advancing.MoveNext())
                yield return advancing.Current;
            var (spring, springDay) = Reload(pending, january);
            Require(springDay == january && spring.GetEnrolledLeagueId(january) == (result.WinnerSide == 0 ? upper : active) &&
                spring.GetMobaResult(LookupSpring2020Fixture(spring, date))?.WinnerSide == result.WinnerSide,
                "February's new division and the deciding November playoff must survive the January checkpoint.");
            Debug.Log($"2023 November and year-end passed: native winner {result.WinnerTeamId}, both exchanges, salary and 2024 signup.");
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Summer2023Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2023PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });
    }
}
