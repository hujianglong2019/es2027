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
        internal static IEnumerator ValidateSpring2022Career()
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
            SettleControlledSeason(summer2021, summer2021.GetSummer2021Fixtures(231, july2021), 1);

            var december = new DateTime(2021, 12, 22);
            var newYear = new DateTime(2022, 1, 1);
            var first = new DateTime(2022, 2, 3);
            var last = new DateTime(2022, 5, 28);
            var close = last.AddDays(1);
            summer2021.AdvanceAiMatchesThrough(december);
            var (league, savedDay) = Reload(summer2021, december);
            Require(savedDay == december && league.Spring2022StartDate == newYear &&
                league.GetSpring2022Membership(december) is { LeagueId: 221 } entry && entry.StartsOn == newYear &&
                league.GetEnrolledLeagueId(newYear.AddDays(-1)) == 231 && league.GetSpring2022Fixtures(221, december).Count == 0,
                "The real 2021 summer champion must enter 221 on January 1 while December still uses 231.");
            ValidateSpring2022Rosters(league, newYear, first, last);
            var schedule = league.GetSpring2022Fixtures(221, newYear);
            var history = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29),
                new DateTime(2018, 11, 26), new DateTime(2019, 5, 29), new DateTime(2019, 11, 26),
                new DateTime(2020, 5, 28), new DateTime(2020, 11, 25), new DateTime(2021, 5, 29),
                new DateTime(2021, 11, 26) }.Select(league.GetStandings).ToArray();
            Require(history.All(table => table.SettledMatches == 132) &&
                league.GetNextPlayerFixture(newYear, _ => false)?.Date == first.AddHours(11) &&
                league.GetStandings(newYear).Rows.All(row => row.Points == 0),
                "The active 2022 world must retain all ten past tables and open the new season at zero points.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var show = homeType.GetMethod("Show", Internal);
                show.Invoke(home, new object[] { league, december });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                var decemberPayroll = newYear.AddDays(-1);
                var advancing = ContinueSummer2019Calendar(home, advance, decemberPayroll);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Require(league.GetEnrolledLeagueId(decemberPayroll) == 231, "Year-end payroll must belong to the old division.");
                Pay2020ValidationPayroll(home);
                advancing = ContinueSummer2019Calendar(home, advance, newYear);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                (league, savedDay) = Reload(league, newYear);
                show.Invoke(home, new object[] { league, newYear });
                var notice = CareerButton(home, "Acknowledge Winter Transfer");
                Require(savedDay == newYear && league.GetEnrolledLeagueId(newYear) == 221 && notice != null && notice.IsInteractable() &&
                    home.GetComponentsInChildren<Text>().Any(label => label.name == "Winter Window Dates" &&
                        label.text.Contains(LegacyLeaguePreviewValidation.ExpectedProfileDate(newYear)) &&
                        label.text.Contains(LegacyLeaguePreviewValidation.ExpectedProfileDate(newYear.AddDays(29)))),
                    "The January checkpoint must activate the actual promotion and keep the original 2022 winter window.");
                var sellers = ((IEnumerable<(LegacyOpeningLeague.LeagueTeam Team, LegacyOpeningConfig Division)>)typeof(LegacyOpeningLeague)
                    .GetMethod("GetTransferSellers", Internal).Invoke(league, new object[] { newYear })).ToArray();
                Require(sellers.Length == 35, "All other clubs in the three domestic divisions must be available as sellers.");
                int playerSlot = league.Teams.Single(team => team.ClubId == int.MaxValue).OriginalSlotClubId;
                foreach (int id in new[] { 211, 221, 231 })
                {
                    int level = league.LeagueOptions.Single(option => option.Id == id).Level;
                    var slots = OpeningRoundSlots(league.GetSpring2022Fixtures(id, newYear))
                        .Where(slot => slot != playerSlot);
                    Require(sellers.Where(seller => seller.Division.Level == level).Select(seller => seller.Team.OriginalSlotClubId).SequenceEqual(slots),
                        "Each seller must use its actual division and slot following the November movements.");
                }
                notice.onClick.Invoke();

                var dateButton = (Button)homeType.GetField("dateButton", Internal).GetValue(home);
                dateButton.onClick.Invoke();
                var calendar = home.transform.Find("Club Schedule/Schedule Panel");
                calendar.Find("Next Month").GetComponent<Button>().onClick.Invoke();
                Require(calendar.Find("Schedule Title").GetComponent<Text>().text == "2022 春季赛程" &&
                    calendar.Find("Days").GetComponentsInChildren<Text>().Any(label => label.text == "11:00 · 联赛第 1 轮"),
                    "The February calendar must show the first official 2022 spring fixture.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();

                var (playoff, _) = Reload(league, newYear);
                advancing = ContinueSummer2019Calendar(home, advance, new DateTime(2022, 1, 31));
                while (advancing.MoveNext())
                    yield return advancing.Current;
                Pay2020ValidationPayroll(home);
                advancing = ContinueSummer2019Calendar(home, advance, first);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                var due = league.GetDuePlayerFixture(first, _ => false);
                Require(due is { CompetitionId: 221, BestOf: 1 } && due.Date == first.AddHours(11) &&
                    league.GetStandings(first).SettledAiMatches == 5 && league.AdvanceAiMatchesThrough(first) == 0 &&
                    new[] { 211, 231 }.All(id => league.GetSpring2022Standings(id, first) is { SettledMatches: 6, SettledAiMatches: 6 }),
                    "Home must open the actual February match after settling all seventeen other domestic games.");
                StartNativeMatch(home, 20220203);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var played = league.GetMobaResult(due);
                var card = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && card?.gameObject.activeInHierarchy == true &&
                    league.GetStandings(first).SettledMatches == 6,
                    "The first 2022 native BO1 must update the table and open its match report.");
                card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
                var (restored, firstDay) = Reload(league, first);
                var score = restored.GetMobaResult(LookupSpring2020Fixture(restored, firstDay));
                Require(firstDay == first && restored.GetEnrolledLeagueId(firstDay) == 221 && score?.WinnerSide == played.WinnerSide &&
                    score.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    score.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    history.All(table => table.Rows.SequenceEqual(restored.GetStandings(table.ThroughDate).Rows)),
                    "The 2022 opening report and the ten historical league tables must survive reload.");

                foreach (var round in schedule.Select(game => game.Date.Date).Distinct().Skip(1))
                {
                    Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                        "Each 2022 round must settle exactly five active-division AI matches.");
                    PlaySpring2020ValidationMatch(restored, round, 20220203 + round.DayOfYear);
                    yield return null;
                }

                show.Invoke(home, new object[] { restored, last });
                advancing = ContinueSummer2019Calendar(home, advance, close);
                while (advancing.MoveNext())
                    yield return advancing.Current;
                var (final, finalDay) = Reload(restored, close);
                Require(finalDay == close && history.All(table => table.Rows.SequenceEqual(final.GetStandings(table.ThroughDate).Rows)),
                    "May 29 must settle the 2022 table while preserving the entire career history.");
                foreach (int id in new[] { 211, 221, 231 })
                {
                    var table = final.GetSpring2022Standings(id, finalDay);
                    Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == 221 ? 110 : 132) &&
                        table.Rows.All(row => row.Played == 22) && table.Rows.SequenceEqual(restored.GetSpring2022Standings(id, close).Rows),
                        "All three 2022 spring leagues must reload with all their results and ranking.");
                }
                dateButton.onClick.Invoke();
                Require(calendar.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2022 春季积分榜" &&
                    calendar.GetComponentsInChildren<Text>().Any(label => label.name == "Regular Season Result" && label.text.Contains("常规赛结束")),
                    "The May 29 calendar must display the settled original 2022 table.");
                calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
                Debug.Log("2022 spring passed: actual January registration and winter notice, February 3 opener, 22 native BO1s, 374 AI games, May 29 close and eleven-season restore.");

                SettleControlledSeason(playoff, playoff.GetSpring2022Fixtures(221, newYear), 11);
                var postseason = ValidateSpring2022Postseason(home, advance, playoff, close);
                while (postseason.MoveNext())
                    yield return postseason.Current;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateSpring2022Rosters(LegacyOpeningLeague league, DateTime january, DateTime first, DateTime last)
        {
            var lower = Summer2021Exchanges(league, 221, january);
            var upper = Summer2021Exchanges(league, 211, january);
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
                var previous = OpeningRoundSlots(league.GetSummer2021Fixtures(id, january));
                var schedule = league.GetSpring2022Fixtures(id, january);
                var slots = OpeningRoundSlots(schedule);
                var cupClubs = (IEnumerable<LegacyOpeningLeague.LeagueTeam>)typeof(LegacyOpeningLeague)
                    .GetMethod("GetCupDomesticTeams", Internal).Invoke(league, new object[] { id == 211 ? 4 : id == 221 ? 3 : 2, january });
                Require(cupClubs.Select(club => club.OriginalSlotClubId).SequenceEqual(slots),
                    "January cup signups must use the same exchanged slots as the spring league.");
                Require(schedule.Count == 132 && schedule[0].Date == first.AddHours(11) && schedule[^1].Date == last.AddHours(11) &&
                    schedule.All(match => match.SeasonId == 2022000000 + id && match.MatchType == 1) &&
                    slots.SequenceEqual(previous.Select(slot => bySlot.TryGetValue(slot, out int output) ? output : slot)) &&
                    slots.All(clubs.Add), "Each 2022 signed slot must inherit the real November exchanges in the original order.");
            }
            Require(clubs.Count == 36, "The complete January signup must preserve the original 36 distinct clubs.");
        }

        private static IEnumerator ValidateSpring2022Postseason(LegacyOpeningHomeView home, Button advance, LegacyOpeningLeague league, DateTime close)
        {
            var day = new DateTime(2022, 5, 31);
            var end = new DateTime(2022, 6, 30);
            int opponent = league.GetSpring2022Standings(231, close).Rows[1].TeamId;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            Require(fixture is { IsRelegationPlayoff: true, CompetitionId: 221, BestOf: 1 } &&
                fixture.Date == day.AddHours(11) && fixture.Team2Id == opponent && Spring2022Exchanges(league, 221, day).Count == 0,
                "The original May 31 playoff must pair the actual 221 rank 11 with the 231 runner-up.");
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { league, close });
            var advancing = ContinueSummer2019Calendar(home, advance, day);
            while (advancing.MoveNext())
                yield return advancing.Current;
            Require(!home.TryShowMatchDay(day, _ => false), "The May 31 payroll must pause the same-day playoff.");
            Pay2020ValidationPayroll(home);
            advance.onClick.Invoke();
            StartNativeMatch(home, 20220531);
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var result = league.GetMobaResult(fixture);
            Require(result?.Statistics != null && league.GetStandings(day).SettledMatches == 132 &&
                Spring2022Exchanges(league, 221, day).Count == (result.WinnerSide == 0 ? 1 : 2),
                "The actual May 31 BO1 must decide the two clubs without entering the regular-season table.");
            home.transform.Find("MOBA Result/Result Panel/Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            advancing = ContinueSummer2019Calendar(home, advance, end);
            while (advancing.MoveNext())
                yield return advancing.Current;
            Pay2020ValidationPayroll(home);
            var (restored, restoredDay) = Reload(league, end);
            var archived = restored.GetMobaResult(LookupSpring2020Fixture(restored, day));
            Require(restoredDay == end && restored.GetEnrolledLeagueId(end) == 221 &&
                archived?.WinnerSide == result.WinnerSide && archived.Statistics?.Player.SequenceEqual(result.Statistics.Player) == true &&
                new[] { 211, 221 }.All(id => Spring2022Exchanges(restored, id, end).SequenceEqual(Spring2022Exchanges(league, id, end))),
                "The June 30 checkpoint must retain the actual match and each exchange with the active spring registration.");
            var july = restored.Summer2022StartDate;
            advancing = ContinueSummer2019Calendar(home, advance, july);
            while (advancing.MoveNext())
                yield return advancing.Current;
            var (summer, entered) = Reload(league, july);
            Require(entered == new DateTime(2022, 7, 1) && summer.GetEnrolledLeagueId(entered) == (result.WinnerSide == 0 ? 221 : 231) &&
                summer.GetMobaResult(LookupSpring2020Fixture(summer, day))?.WinnerSide == result.WinnerSide &&
                summer.GetNextPlayerFixture(entered, _ => false)?.Date == new DateTime(2022, 8, 3, 11, 0, 0),
                "After June payroll Home must activate the July membership decided by the actual May playoff and expose the August opener.");
            Debug.Log($"2022 postseason passed: May 31 payroll and native BO1 winner {result.WinnerTeamId}, both exchanges, June 30 save and July enrollment.");
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Spring2022Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSpring2022PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });
    }
}
