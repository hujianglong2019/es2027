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
        private static IEnumerator ValidateSummer2019(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, DateTime july)
        {
            var first = new DateTime(2019, 8, 3);
            var last = new DateTime(2019, 11, 25);
            var close = last.AddDays(1);
            int active = league.GetEnrolledLeagueId(july);
            ValidateSummer2019Rosters(league, july, first, last);
            var fixtures = league.GetSummer2019Fixtures(active, july);
            var historical = new[] { league.RegularSeasonEndDate, new DateTime(2017, 11, 26), new DateTime(2018, 5, 29),
                new DateTime(2018, 11, 26), new DateTime(2019, 5, 29) }.Select(league.GetStandings).ToArray();
            var (playoffBranch, _) = Reload(league, july);
            Require(league.GetSummer2019Fixtures(active, july.AddDays(-1)).Count == 0 &&
                league.GetStandings(july).SeasonId == fixtures[0].SeasonId && league.GetStandings(july).Rows.All(row => row.Points == 0) &&
                league.GetNextPlayerFixture(july, _ => false)?.Date == first.AddHours(11),
                "The actual July lineup must open a new season with the original August 3 fixture and no past points.");

            var julyPayroll = new DateTime(2019, 7, 31);
            var advancing = ContinueSummer2019Calendar(home, advance, julyPayroll);
            while (advancing.MoveNext())
                yield return advancing.Current;
            var pay = CareerButton(home, "Confirm Payroll");
            Require(pay != null && pay.IsInteractable(), "July 31 payroll must stop the new season calendar.");
            pay.onClick.Invoke();
            advancing = ContinueSummer2019Calendar(home, advance, first);
            while (advancing.MoveNext())
                yield return advancing.Current;

            var fixture = league.GetDuePlayerFixture(first, _ => false);
            Require(fixture is { BestOf: 1 } && fixture.CompetitionId == active && fixture.Date == first.AddHours(11) &&
                league.GetStandings(first).SettledAiMatches == 5 && league.AdvanceAiMatchesThrough(first) == 0 &&
                new[] { 211, 221, 231 }.Where(id => id != active)
                    .All(id => league.GetSummer2019Standings(id, first) is { SettledMatches: 6, SettledAiMatches: 6 }),
                "Home must open the first BO1 and settle all 17 other games in the three domestic leagues.");
            StartNativeMatch(home, 198301);
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;

            var played = league.GetMobaResult(fixture);
            var card = home.transform.Find("MOBA Result/Result Panel");
            Require(played?.Statistics != null && card?.gameObject.activeInHierarchy == true &&
                league.GetStandings(first).SettledMatches == 6, "The native August opener must update the active table and open its scorecard.");
            card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();
            var dateButton = (Button)typeof(LegacyOpeningHomeView).GetField("dateButton", Internal).GetValue(home);
            dateButton.onClick.Invoke();
            var calendar = home.transform.Find("Club Schedule/Schedule Panel");
            var title = calendar.Find("Schedule Title").GetComponent<Text>();
            Require(title.text == "2019 夏季赛程", "The August calendar must identify the current summer season.");
            calendar.Find("Toggle Standings").GetComponent<Button>().onClick.Invoke();
            Require(calendar.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2019 夏季积分榜" &&
                calendar.Find("League Standings/Standings Coverage").GetComponent<Text>().text.Contains("6/6"),
                "The summer standings panel must show all six completed fixtures after the native opener.");
            calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            var (restored, resumedDay) = Reload(league, first);
            var canonical = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2019PlayerFixture", Internal).Invoke(restored, new object[] { resumedDay });
            var archived = restored.GetMobaResult(canonical);
            Require(resumedDay == first && restored.GetEnrolledLeagueId(resumedDay) == active &&
                archived?.WinnerSide == played.WinnerSide &&
                archived.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                archived.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                historical.All(table => table.Rows.SequenceEqual(restored.GetStandings(table.ThroughDate).Rows)),
                "The August result, ten-player scorecard and five historical standings must reload unchanged.");

            foreach (var round in fixtures.Select(game => game.Date.Date).Distinct().Skip(1))
            {
                Require(restored.AdvanceAiMatchesThrough(round) == 5 && restored.AdvanceAiMatchesThrough(round) == 0,
                    "Each 2019 summer round must settle active AI games exactly once.");
                var draft = restored.CreateDueMobaDraft(round, _ => false);
                draft.PassRemainingTurns();
                int seed = 198301 + draft.Fixture.RegularFixture.Value.RoundIndex;
                var random = new Random(seed);
                while (!draft.IsComplete)
                    draft.AdvanceAutomatic(random);
                var input = draft.CreateMatchInput(seed);
                LegacyOpeningMobaMatchRunResult? completed = null;
                var match = LegacyMobaNativeRunner.Run(input, result => completed = result);
                while (match.MoveNext()) { }
                Require(completed is { } finish && finish.Statistics != null &&
                    restored.TryRecordMobaResult(input, finish.Clock, finish.Player, finish.Opponent, finish.Statistics),
                    $"The native summer BO1 on {round:yyyy-MM-dd} must settle once.");
                yield return null;
            }
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { restored, last });
            advancing = ContinueSummer2019Calendar(home, advance, close);
            while (advancing.MoveNext())
                yield return advancing.Current;
            dateButton.onClick.Invoke();
            Require(calendar.Find("League Standings/Home/TeamRank/Season Standings Heading").GetComponent<Text>().text == "2019 夏季积分榜" &&
                calendar.Find("League Standings/Standings Coverage").GetComponent<Text>().text.Contains("132/132"),
                "The regular-season close must show the final summer standings automatically.");
            calendar.Find("Close Schedule").GetComponent<Button>().onClick.Invoke();
            var (final, day) = Reload(restored, close);
            Require(day == close && historical.All(table => table.Rows.SequenceEqual(final.GetStandings(table.ThroughDate).Rows)),
                "The calendar must settle on November 26 while retaining five historical tables.");
            foreach (int id in new[] { 211, 221, 231 })
            {
                var table = final.GetSummer2019Standings(id, close);
                Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == active ? 110 : 132) &&
                    table.Rows.All(row => row.Played == 22) && table.Rows.SequenceEqual(restored.GetSummer2019Standings(id, close).Rows) &&
                    final.GetSummer2019Fixtures(id, day).Where(game => restored.GetAiResult(game) != null)
                        .All(game => final.GetAiResult(game)?.WinnerSide == restored.GetAiResult(game).WinnerSide),
                    "Each original domestic division must reload all its 2019 summer results.");
            }
            Debug.Log($"2019 summer division {active} passed: August 3 native opener, 22 native BO1s, 374 AI fixtures, November 26 close and six-season reload.");

            SettleControlledSeason(playoffBranch, playoffBranch.GetSummer2019Fixtures(active, july), 2);
            var postseason = ValidateSummer2019Postseason(home, advance, playoffBranch, active, close);
            while (postseason.MoveNext())
                yield return postseason.Current;
        }

        private static void ValidateSummer2019Rosters(LegacyOpeningLeague league, DateTime july, DateTime first, DateTime last)
        {
            var lower = Spring2019Exchanges(league, 221, july);
            var upper = Spring2019Exchanges(league, 211, july);
            var clubs = new HashSet<int>();
            foreach (int id in new[] { 211, 221, 231 })
            {
                var swaps = id switch
                {
                    211 => upper.Select(pair => (pair.UpperClubId, pair.LowerClubId)),
                    221 => lower.Select(pair => (pair.UpperClubId, pair.LowerClubId)).Concat(upper.Select(pair => (pair.LowerClubId, pair.UpperClubId))),
                    _ => lower.Select(pair => (pair.LowerClubId, pair.UpperClubId))
                };
                var bySlot = swaps.ToDictionary(pair => pair.Item1, pair => pair.Item2);
                var previous = OpeningRoundSlots(league.GetSpring2019Fixtures(id, july));
                var schedule = league.GetSummer2019Fixtures(id, july);
                var actual = OpeningRoundSlots(schedule);
                Require(schedule.Count == 132 && schedule[0].Date == first.AddHours(11) && schedule[^1].Date == last.AddHours(11) &&
                    schedule.All(match => match.SeasonId == 2019001000 + id && match.MatchType == 1) &&
                    actual.SequenceEqual(previous.Select(club => bySlot.TryGetValue(club, out int next) ? next : club)) &&
                    actual.All(clubs.Add),
                    "Every original summer season must preserve the actual spring sign-up order after both May exchanges.");
            }
            Require(clubs.Count == 36, "All 36 domestic clubs must appear once across the three summer divisions.");
        }

        private static IEnumerator ValidateSummer2019Postseason(LegacyOpeningHomeView home, Button advance,
            LegacyOpeningLeague league, int active, DateTime close)
        {
            var date = new DateTime(2019, 11, 28);
            var end = new DateTime(2019, 12, 22);
            int upper = active == 231 ? 221 : 211;
            int opponent = league.GetSummer2019Standings(upper, close).Rows[10].TeamId;
            var fixture = league.GetDuePlayerFixture(date, _ => false);
            Require(fixture is { BestOf: 1, IsPromotionPlayoff: true, IsRelegationPlayoff: false } &&
                fixture.CompetitionId == upper && fixture.Date == date.AddHours(11) && fixture.Team2Id == opponent &&
                Summer2019Exchanges(league, upper, date).Count == 0,
                "The actual summer runner-up must await the original November 28 BO1 against the upper rank 11.");
            typeof(LegacyOpeningHomeView).GetMethod("Show", Internal).Invoke(home, new object[] { league, close });
            var advancing = ContinueSummer2019Calendar(home, advance, date);
            while (advancing.MoveNext())
                yield return advancing.Current;
            StartNativeMatch(home, 191128);
            double deadline = Time.realtimeSinceStartupAsDouble + 30;
            while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var played = league.GetMobaResult(fixture);
            var panel = home.transform.Find("MOBA Result/Result Panel");
            Require(played?.Statistics != null && panel?.gameObject.activeInHierarchy == true &&
                league.GetStandings(date).SettledMatches == 132 &&
                Summer2019Exchanges(league, upper, date).Count == (played.WinnerTeamId == fixture.Team1Id ? 2 : 1),
                "The native November BO1 must decide the exchange without changing the summer table.");
            panel.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

            var payroll = date.AddDays(2);
            advancing = ContinueSummer2019Calendar(home, advance, payroll);
            while (advancing.MoveNext())
                yield return advancing.Current;
            var pay = CareerButton(home, "Confirm Payroll");
            Require(pay != null && pay.IsInteractable(), "November payroll must pause the December calendar.");
            pay.onClick.Invoke();
            advancing = ContinueSummer2019Calendar(home, advance, end);
            while (advancing.MoveNext())
                yield return advancing.Current;
            var (archived, savedDay) = Reload(league, end);
            var archiveFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2019Playoff", Internal).Invoke(archived, null);
            var archive = archived.GetMobaResult(archiveFixture);
            Require(savedDay == end && archived.GetEnrolledLeagueId(savedDay) == active &&
                archive?.WinnerSide == played.WinnerSide && archive.FinishedTick == played.FinishedTick &&
                archive.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                new[] { 211, 221 }.All(id => Summer2019Exchanges(league, id, end).SequenceEqual(Summer2019Exchanges(archived, id, end))),
                "The November scorecard, both exchanges and the still-effective 2019 registration must survive the December checkpoint.");
            int expectedLeague = played.WinnerTeamId == fixture.Team1Id ? upper : active;
            var (newYear, january) = Reload(archived, archived.Spring2020StartDate);
            Require(january == new DateTime(2020, 1, 1) && newYear.GetEnrolledLeagueId(january) == expectedLeague &&
                newYear.GetMobaResult((LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetSummer2019Playoff", Internal).Invoke(newYear, null))?.WinnerTeamId == played.WinnerTeamId,
                "The archived November playoff must carry its true winner to the January sign-ups.");
            Debug.Log($"2019 November playoff passed: opponent {opponent}, native winner {played.WinnerTeamId}, both exchanges and December 22 reported and restored.");
        }

        private static IEnumerator ContinueSummer2019Calendar(LegacyOpeningHomeView home, Button advance, DateTime target)
        {
            var property = typeof(LegacyOpeningHomeView).GetProperty("CurrentDate", Internal);
            DateTime CurrentDate() => (DateTime)property.GetValue(home);
            double deadline = Time.realtimeSinceStartupAsDouble + 22;
            while ((CurrentDate() < target || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
            {
                if (advance.IsInteractable())
                {
                    var dismiss = CareerButton(home, "Acknowledge Summer Transfer") ?? CareerButton(home, "Acknowledge Winter Transfer") ??
                        CareerButton(home, "Skip Cup Registration") ?? CareerButton(home, "Acknowledge Player Health Mail") ??
                        CareerButton(home, "Confirm Cup Sponsor Mail") ?? CareerButton(home, "Confirm League Sponsor Mail") ??
                        CareerButton(home, "Confirm Match Analysis Mail") ?? CareerButton(home, "Confirm Match Result Mail") ??
                        CareerButton(home, "Confirm Cup Notice") ?? CareerButton(home, "Claim Sponsor Mail") ??
                        CareerButton(home, "Confirm Finance Risk Mail");
                    if (dismiss != null && dismiss.IsInteractable())
                        dismiss.onClick.Invoke();
                    else
                        advance.onClick.Invoke();
                }
                yield return null;
            }
            Require(CurrentDate() == target && advance.IsInteractable(),
                $"The regular club calendar must reach {target:yyyy-MM-dd}. {CalendarStop(home)}");
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Summer2019Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSummer2019PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });
    }
}
