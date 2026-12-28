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
        private static readonly int[] CareerDivisions = { 211, 221, 231 };

        internal static IEnumerator ValidateContinuedCareer()
        {
            var (spring2023, january2023) = StartSpring2023Validation();
            SettleControlledSeason(spring2023, spring2023.GetSpring2023Fixtures(231, january2023), 12);
            var (summer2023, july2023) = Reload(spring2023, spring2023.Summer2023StartDate);
            var oldPlayoffDay = new DateTime(2023, 11, 28);
            var december = new DateTime(2023, 12, 30);
            var spring = new DateTime(2024, 1, 1);
            var springStart = new DateTime(2024, 2, 3);
            var springEnd = new DateTime(2024, 5, 28);
            var summer = new DateTime(2024, 6, 30);
            var summerStart = new DateTime(2024, 8, 2);
            var summerEnd = new DateTime(2024, 11, 25);
            var january2025 = new DateTime(2025, 1, 1);
            SettleControlledSeason(summer2023, summer2023.GetSummer2023Fixtures(231, july2023), 2);
            Require(summer2023.GetCareerSeasonFixtures(231, spring).Count == 0,
                "An unresolved 2023 player playoff must prevent the first ongoing season from drawing.");
            summer2023.AdvanceAiMatchesThrough(oldPlayoffDay);
            var oldPlayoff = PlaySpring2020ValidationMatch(summer2023, oldPlayoffDay, 20231128);
            int springDivision = oldPlayoff.WinnerSide == 0 ? 221 : 231;

            var checkpoint = InvokeRegionalCup(summer2023, "CaptureCheckpoint", december);
            checkpoint.GetType().GetField("careerPlayoffs").SetValue(checkpoint, null);
            var legacyJson = JsonUtility.ToJson(checkpoint).Replace("\"careerPlayoffs\":[],", "");
            Require(!legacyJson.Contains("\"careerPlayoffs\""), "The older JSON fixture must omit the new postseason field.");
            var legacyCheckpoint = JsonUtility.FromJson(legacyJson, checkpoint.GetType());
            var (oldSave, oldDay) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(legacyCheckpoint, "Restore");
            Require(oldDay == december && oldSave.GetEnrolledLeagueId(oldDay) == 231 &&
                oldSave.GetCareerSeasonMembership(spring)?.LeagueId == springDivision,
                "An old checkpoint must retain its league and resolve the January 2024 membership from actual exchanges.");
            var originalHistory = CareerDivisions.ToDictionary(id => id,
                id => oldSave.GetSummer2023Standings(id, oldDay).Rows);
            ValidateCareerEntry(oldSave, spring, springStart, springEnd, 0,
                id => oldSave.GetSummer2023Fixtures(id, oldDay), id => Summer2023Exchanges(oldSave, id, oldDay));

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var advance = (Button)typeof(LegacyOpeningHomeView).GetField("continueButton", Internal).GetValue(home);
                InvokeRegionalCup(home, "Show", oldSave, oldDay);
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var step = ContinueSummer2019Calendar(home, advance, december.AddDays(1));
                while (step.MoveNext())
                    yield return step.Current;
                Pay2020ValidationPayroll(home);
                step = ContinueSummer2019Calendar(home, advance, spring);
                while (step.MoveNext())
                    yield return step.Current;
                Require(oldSave.GetEnrolledLeagueId(spring) == springDivision &&
                    CareerButton(home, "Acknowledge Winter Transfer")?.IsInteractable() == true,
                    "Home must cross the year boundary and display the 2024 winter transfer notice.");
                ValidateTransferSellers(oldSave, spring, oldSave.GetCareerSeasonFixtures);

                var (springPlayoffBranch, _) = Reload(oldSave, spring);
                ValidateCareerRoundTripWithPlayoff(springPlayoffBranch, spring, springEnd, summer, 20240530);

                step = ContinueSummer2019Calendar(home, advance, new DateTime(2024, 1, 31));
                while (step.MoveNext())
                    yield return step.Current;
                Pay2020ValidationPayroll(home);
                step = ContinueSummer2019Calendar(home, advance, springStart);
                while (step.MoveNext())
                    yield return step.Current;
                var opening = oldSave.GetDuePlayerFixture(springStart, _ => false);
                Require(opening?.Date == springStart.AddHours(11) && opening.CompetitionId == springDivision &&
                    oldSave.GetStandings(springStart).SettledAiMatches == 5,
                    "February 3 must expose the original opener after its five companion league games.");
                StartNativeMatch(home, 20240203);
                double deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var first = oldSave.GetMobaResult(opening);
                var card = home.transform.Find("MOBA Result/Result Panel");
                Require(first?.Statistics != null && card?.gameObject.activeInHierarchy == true,
                    "The 2024 opener must finish in the native engine and display its scorecard.");
                card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

                var rounds = PlayRemainingCareerRounds(oldSave, spring, springEnd, 20240000, true);
                while (rounds.MoveNext())
                    yield return rounds.Current;
                CompleteEarnedCareerPlayoff(oldSave, springEnd.AddDays(2), 20240530);
                var (springArchive, springArchiveDay) = Reload(oldSave, summer.AddDays(-1));
                ValidateCareerArchive(oldSave, springArchive, springArchiveDay);
                Require(springArchive.GetMobaResult(LookupSpring2020Fixture(springArchive, springStart))
                    ?.Statistics?.Player.SequenceEqual(first.Statistics.Player) == true,
                    "The exact native February scorecard must survive spring archive replay.");

                int summerDivision = springArchive.GetCareerSeasonMembership(summer)?.LeagueId ?? 0;
                ValidateCareerEntry(springArchive, summer, summerStart, summerEnd, 1,
                    id => springArchive.GetCareerSeasonFixtures(id, springArchiveDay),
                    id => CareerExchanges(springArchive, id, springArchiveDay));
                Require(springArchive.GetWorldTopDivisionStandings(211, new DateTime(2024, 5, 31)).SeasonId == 2024000211,
                    "The June world qualifier must read the actual 2024 spring top division.");
                InvokeRegionalCup(home, "Show", springArchive, summer.AddDays(-1));
                step = ContinueSummer2019Calendar(home, advance, summer);
                while (step.MoveNext())
                    yield return step.Current;
                Require(springArchive.GetEnrolledLeagueId(summer) == summerDivision &&
                    CareerButton(home, "Confirm Payroll")?.IsInteractable() == true,
                    "June 30 must apply the original summer sign-up and retain the same-day payroll.");
                Pay2020ValidationPayroll(home);
                LogCareerSignUp(summer, summerDivision);
                ValidateTransferSellers(springArchive, summer, springArchive.GetCareerSeasonFixtures);

                var (summerPlayoffBranch, _) = Reload(springArchive, summer);
                ValidateCareerRoundTripWithPlayoff(summerPlayoffBranch, summer, summerEnd, january2025, 20241127);
                rounds = PlayRemainingCareerRounds(springArchive, summer, summerEnd, 20241000, false);
                while (rounds.MoveNext())
                    yield return rounds.Current;
                CompleteEarnedCareerPlayoff(springArchive, summerEnd.AddDays(2), 20241127);
                var end2024 = january2025.AddDays(-1);
                // Fork both checkpoints from the same November state. A restored mailbox cannot move backwards.
                var (decemberArchive, decemberDay) = Reload(springArchive, end2024.AddDays(-1));
                var (yearArchive, yearEnd) = Reload(springArchive, end2024);
                ValidateCareerArchive(springArchive, yearArchive, yearEnd);
                Require(yearArchive.GetWorldTopDivisionStandings(211, new DateTime(2024, 11, 30)).SeasonId == 2024001211 &&
                    CareerDivisions.All(id => originalHistory[id].SequenceEqual(yearArchive.GetSummer2023Standings(id, december).Rows)),
                    "The December qualifier and historical domestic tables must keep their own complete standings.");

                InvokeRegionalCup(home, "Show", decemberArchive, decemberDay);
                step = ContinueSummer2019Calendar(home, advance, end2024);
                while (step.MoveNext())
                    yield return step.Current;
                Pay2020ValidationPayroll(home);
                // December departures can leave the home screen waiting for a free-agent signing.
                CompleteRegistration(decemberArchive, end2024);
                Require(!(bool)ReadRegionalCup(decemberArchive, "NeedsStartingPlayers"),
                    "The December market must fill the five starting positions before the new season.");
                step = ContinueSummer2019Calendar(home, advance, january2025);
                while (step.MoveNext())
                    yield return step.Current;
                var (continued, continuedDay) = Reload(decemberArchive, january2025);
                Require(continuedDay == january2025 && continued.GetCareerSeasonMembership(january2025).HasValue &&
                    !(bool)ReadRegionalCup(continued, "NeedsStartingPlayers") &&
                    CareerDivisions.All(id => continued.GetCareerSeasonFixtures(id, january2025).Count == 132 &&
                        continued.GetCareerSeasonFixtures(id, new DateTime(2025, 7, 1)).Count == 0) &&
                    continued.GetNextPlayerFixture(january2025, _ => false)?.Date == new DateTime(2025, 2, 3, 11, 0, 0),
                    "The regular career must reach and restore January 2025 as the new active season from its actual prior results.");
                Debug.Log("2024 continued career passed: legacy checkpoint, 44 native regular BO1s, 748 regular AI games, May and November playoffs, two world qualification tables and January 2025.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        internal static LegacyOpeningLeague StartContinuedTopDivisionValidation()
        {
            var (spring, january) = StartSpring2023Validation();
            SettleControlledSeason(spring, spring.GetSpring2023Fixtures(231, january), 1);
            var (summer, july) = Reload(spring, spring.Summer2023StartDate);
            SettleControlledSeason(summer, summer.GetSummer2023Fixtures(221, july), 1);
            summer.AdvanceAiMatchesThrough(new DateTime(2023, 12, 31));
            var (top, _) = Reload(summer, new DateTime(2024, 1, 1));
            return top;
        }

        internal static void SettleContinuedTopDivisionValidation(LegacyOpeningLeague league, DateTime seasonStart) =>
            SettleControlledSeason(league, league.GetCareerSeasonFixtures(211, seasonStart), 1);

        private static void LogCareerSignUp(DateTime start, int division) =>
            Debug.Log($"Ongoing season sign-up {start:yyyy-MM-dd}, division {division}.");

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> CareerExchanges(
            LegacyOpeningLeague league, int upperId, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)InvokeRegionalCup(league, "GetCareerPromotionExchanges", upperId, day);

        private static void ValidateCareerEntry(LegacyOpeningLeague league, DateTime start, DateTime first, DateTime close,
            int split, Func<int, IReadOnlyList<LegacyRegularSchedule.Fixture>> prior, Func<int, IReadOnlyList<LegacyOpeningLeague.PromotionExchange>> exchanges)
        {
            var clubs = new HashSet<int>();
            foreach (int id in CareerDivisions)
            {
                var schedule = league.GetCareerSeasonFixtures(id, start);
                var replacements = new Dictionary<int, int>();
                if (id != 231)
                {
                    foreach (var pair in exchanges(id))
                        replacements.Add(pair.UpperClubId, pair.LowerClubId);
                }
                if (id != 211)
                {
                    foreach (var pair in exchanges(id - 10))
                        replacements.Add(pair.LowerClubId, pair.UpperClubId);
                }
                var slots = OpeningRoundSlots(schedule);
                Require(schedule.Count == 132 && schedule[0].Date == first.AddHours(11) &&
                    schedule[^1].Date == close.AddDays(-1).AddHours(11) &&
                    schedule.All(match => match.SeasonId == start.Year * 1000000 + split * 1000 + id) &&
                    slots.SequenceEqual(OpeningRoundSlots(prior(id)).Select(slot => replacements.TryGetValue(slot, out int replacement) ? replacement : slot)) &&
                    slots.All(clubs.Add) && league.GetCareerSeasonStandings(id, start).Rows.All(row => row.Points == 0),
                    "Each 2024 division must preserve its real exchanged signup slots and original calendar dates.");
            }
            Require(clubs.Count == 36 && (DateTime?)InvokeRegionalCup(league, "GetCareerSeasonEndDate", start) == close,
                "The original season must have 36 unique clubs and close the day after its last fixture.");
        }

        private static IEnumerator PlayRemainingCareerRounds(LegacyOpeningLeague league, DateTime start, DateTime close,
            int seed, bool skipOpening)
        {
            int active = league.GetEnrolledLeagueId(start);
            var dates = league.GetCareerSeasonFixtures(active, start).Select(fixture => fixture.Date.Date).Distinct();
            foreach (var date in dates.Skip(skipOpening ? 1 : 0))
            {
                // This branch skips management days between rounds, including the delivery day of a June 30 bid.
                InvokeRegionalCup(league, "SettleDueAiReserveDeals", date);
                Require(league.AdvanceAiMatchesThrough(date) == 5 && league.AdvanceAiMatchesThrough(date) == 0,
                    $"Only five new active-division AI games should settle on {date:yyyy-MM-dd}.");
                PlaySpring2020ValidationMatch(league, date, seed + date.DayOfYear);
                yield return null;
            }
            league.AdvanceAiMatchesThrough(close);
            Debug.Log($"Native regular season settled through {close:yyyy-MM-dd}.");
        }

        private static void CompleteEarnedCareerPlayoff(LegacyOpeningLeague league, DateTime date, int seed)
        {
            league.AdvanceAiMatchesThrough(date);
            if (InvokeRegionalCup(league, "GetCareerSeasonPlayoff", date) is LegacyOpeningLeague.PlayerFixture fixture)
            {
                Require(fixture.Date == date.AddHours(11) && fixture.BestOf == 1,
                    "An earned promotion or relegation playoff must use the original BO1 date.");
                PlaySpring2020ValidationMatch(league, date, seed);
            }
        }

        private static void ValidateCareerRoundTripWithPlayoff(LegacyOpeningLeague branch, DateTime start, DateTime close,
            DateTime followingStart, int seed)
        {
            int active = branch.GetEnrolledLeagueId(start);
            int placement = active == 211 ? 11 : 2;
            SettleControlledSeason(branch, branch.GetCareerSeasonFixtures(active, start), placement);
            var date = close.AddDays(2);
            Require(branch.GetCareerSeasonFixtures(active, followingStart).Count == 0,
                "The subsequent season must wait while the player's earned playoff is unresolved.");
            branch.AdvanceAiMatchesThrough(date);
            var played = PlaySpring2020ValidationMatch(branch, date, seed);
            int expected = placement == 11 ? (played.WinnerSide == 0 ? active : 221) :
                (played.WinnerSide == 0 ? active - 10 : active);
            var (restored, restoredDay) = Reload(branch, followingStart);
            Require(played.Fixture.Date == date.AddHours(11) && played.Fixture.BestOf == 1 &&
                (played.Fixture.IsPromotionPlayoff || played.Fixture.IsRelegationPlayoff) &&
                restoredDay == followingStart && restored.GetEnrolledLeagueId(followingStart) == expected &&
                restored.GetMobaResult(LookupSpring2020Fixture(restored, date))?.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                new[] { 211, 221 }.All(id => CareerExchanges(restored, id, date).SequenceEqual(CareerExchanges(branch, id, date))),
                "The native playoff and both actual division exchanges must restore before the following draw.");
            Debug.Log($"Native playoff {date:yyyy-MM-dd} restored: winner {played.WinnerTeamId}, following tier {expected}.");
        }

        private static void ValidateCareerArchive(LegacyOpeningLeague before, LegacyOpeningLeague after, DateTime through)
        {
            int active = before.GetEnrolledLeagueId(through);
            foreach (int id in CareerDivisions)
            {
                var table = after.GetCareerSeasonStandings(id, through);
                Require(table.SettledMatches == 132 && table.SettledAiMatches == (id == active ? 110 : 132) &&
                    table.Rows.All(row => row.Played == 22) && table.Rows.SequenceEqual(before.GetCareerSeasonStandings(id, through).Rows),
                    "The complete native and AI standings in all three divisions must survive the checkpoint.");
            }
        }
    }
}
