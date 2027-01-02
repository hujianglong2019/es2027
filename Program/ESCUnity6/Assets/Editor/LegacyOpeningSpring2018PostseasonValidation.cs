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
        private static IEnumerator ValidateSpring2018Postseason()
        {
            var opening = CreateLeague();
            SettleControlledSeason(opening, opening.RegularFixtures, 12);
            var july2017 = opening.NextSeasonStartDate;
            foreach (int springDivision in new[] { 231, 221 })
            {
                bool defending = springDivision == 221;
                var (career, _) = Reload(opening, july2017);
                SettleControlledSeason(career, career.GetNextSeasonFixtures(july2017), defending ? 1 : 12);
                var (spring, january) = Reload(career, career.WinterSeasonStartDate);
                Require(spring.GetEnrolledLeagueId(january) == springDivision,
                    "The 2018 fixture must start in its actual winter-assigned division.");
                SettleControlledSeason(spring, spring.GetSpring2018Fixtures(springDivision, january), defending ? 11 : 2);
                var playoff = ValidateSpring2018Playoff(spring, defending);
                while (playoff.MoveNext())
                    yield return playoff.Current;
            }
        }

        private static IEnumerator ValidateSpring2018Playoff(LegacyOpeningLeague finishedSpring, bool defending)
        {
            var close = new DateTime(2018, 5, 29);
            var playoffDay = close.AddDays(2);
            var start = new DateTime(2018, 7, 1);
            int currentLeague = defending ? 221 : 231;
            int opponent = finishedSpring.GetSpring2018Standings(defending ? 231 : 221, close)
                .Rows[defending ? 1 : 10].TeamId;
            var fixture = finishedSpring.GetDuePlayerFixture(playoffDay, _ => false);
            Require(finishedSpring.Summer2018StartDate == start && fixture is { BestOf: 1, IsPromotionPlayoff: true, CompetitionId: 221 } &&
                fixture.IsRelegationPlayoff == defending && fixture.Date == playoffDay.AddHours(11) && fixture.Team2Id == opponent &&
                finishedSpring.GetSummer2018Membership(playoffDay) == null &&
                Spring2018Exchanges(finishedSpring, 221, playoffDay).Count == 0,
                "The original May playoff must pair the actual 231 runner-up and 221 rank 11 and await the player's result.");
            var (career, restoredDay) = Reload(finishedSpring, close);
            fixture = career.GetNextPlayerFixture(restoredDay, _ => false);
            Require(restoredDay == close && fixture?.Date == playoffDay.AddHours(11) && fixture.Team2Id == opponent,
                "The pending May playoff must restore at its original date and opponent.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var date = homeType.GetProperty("CurrentDate", Internal);
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                homeType.GetMethod("Show", Internal).Invoke(home, new object[] { career, close });
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 8;
                while ((CurrentDate() != playoffDay || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                    .SingleOrDefault(button => button.name == "Confirm Payroll");
                Require(CurrentDate() == playoffDay && pay != null && pay.IsInteractable() &&
                    !home.TryShowMatchDay(playoffDay, _ => false), "The original May payroll must pause the same-day playoff.");
                pay.onClick.Invoke();
                advance.onClick.Invoke();
                StartNativeMatch(home, defending ? 185311 : 185302);
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var played = career.GetMobaResult(fixture);
                var scorecard = home.transform.Find("MOBA Result/Result Panel");
                var otherExchanges = Spring2018Exchanges(career, 211, playoffDay);
                Require(played?.Statistics != null && scorecard?.gameObject.activeInHierarchy == true &&
                    career.GetStandings(playoffDay).SettledMatches == 132 && otherExchanges.Count is 1 or 2,
                    "The playable May playoff must archive a native scorecard without entering the regular standings.");
                int upcomingLeague = played.WinnerTeamId == fixture.Team1Id ? 221 : 231;
                var membership = career.GetSummer2018Membership(playoffDay);
                var exchanges = Spring2018Exchanges(career, 221, playoffDay);
                bool promotedLower = defending ? upcomingLeague == 231 : upcomingLeague == 221;
                Require(membership?.LeagueId == upcomingLeague && membership.Value.StartsOn == start &&
                    exchanges.Count == (promotedLower ? 2 : 1) && career.GetEnrolledLeagueId(playoffDay) == currentLeague,
                    "The actual May BO1 winner must update the July entry and preserve the current division until July.");
                scorecard.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

                var (reloaded, restoredPlayoffDay) = Reload(career, playoffDay);
                var archiveFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetSpring2018Playoff", Internal).Invoke(reloaded, null);
                var archive = reloaded.GetMobaResult(archiveFixture);
                Require(restoredPlayoffDay == playoffDay && archive?.WinnerSide == played.WinnerSide &&
                    archive.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    archive.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    exchanges.SequenceEqual(Spring2018Exchanges(reloaded, 221, playoffDay)) &&
                    otherExchanges.SequenceEqual(Spring2018Exchanges(reloaded, 211, playoffDay)),
                    "Reload must preserve both exchanges and the complete May playoff scorecard.");

                if (!defending)
                {
                    var juneInvite = new DateTime(2018, 6, 1);
                    var toInvite = ContinueSummer2019Calendar(home, advance, juneInvite);
                    while (toInvite.MoveNext())
                        yield return toInvite.Current;
                    var decline = CareerButton(home, "Skip Cup Registration");
                    Require(CurrentDate() == juneInvite && CareerButton(home, "Cup Details 37") != null &&
                        decline != null && decline.IsInteractable(), "The June edition of cup 37 requires a decision.");
                    advance.onClick.Invoke();
                    Require(CurrentDate() == juneInvite && decline.IsInteractable(),
                        "Continue cannot bypass the original June invitation.");
                    decline.onClick.Invoke();
                    var junePayroll = new DateTime(2018, 6, 30);
                    var toPayroll = ContinueSummer2019Calendar(home, advance, junePayroll);
                    while (toPayroll.MoveNext())
                        yield return toPayroll.Current;
                    pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                        .SingleOrDefault(button => button.name == "Confirm Payroll");
                    Require(CurrentDate() == junePayroll && pay != null && pay.IsInteractable(),
                        "The calendar must advance through June and pause at the original June payroll.");
                    pay.onClick.Invoke();
                    advance.onClick.Invoke();
                    deadline = Time.realtimeSinceStartupAsDouble + 8;
                    while (CurrentDate() != start && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    Require(CurrentDate() == start && career.GetEnrolledLeagueId(start) == upcomingLeague,
                        "The actual May playoff membership must take effect at the July calendar breakpoint.");
                    var skip = CareerButton(home, "Skip Cup Registration");
                    Require(skip != null && skip.IsInteractable(), "The annual July edition must have its own invitation.");
                    skip.onClick.Invoke();
                    var summer = ValidateSummer2018(home, advance, career, start);
                    while (summer.MoveNext())
                        yield return summer.Current;
                }
                Debug.Log($"2018 May playoff passed: division {currentLeague}, opponent {opponent}, engine winner {played.WinnerTeamId}, July division {upcomingLeague}.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Spring2018Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSpring2018PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });

        private static int[] RelegationPlayoffLosses(LegacyOpeningStandings.Entry[] leaders, int gameCount)
        {
            // Keep one AI club at or below the player's points and every other club strictly above.
            for (int wins = leaders[^1].Wins; wins <= leaders[0].Wins; wins++)
            {
                var losses = new int[leaders.Length];
                for (int i = 0; i < leaders.Length - 1; i++)
                    losses[i] = Math.Max(0, wins + 1 - leaders[i].Wins);
                int remaining = gameCount - wins - losses.Sum();
                if (remaining < 0 || losses.Any(loss => loss > 2))
                    continue;
                for (int i = 0; i < leaders.Length - 1; i++)
                {
                    int extra = Math.Min(remaining, 2 - losses[i]);
                    losses[i] += extra;
                    remaining -= extra;
                }
                if (remaining <= Math.Min(2, wins - leaders[^1].Wins))
                {
                    losses[^1] = remaining;
                    return losses;
                }
            }
            throw new InvalidOperationException("The tested AI results cannot produce an eleventh-place player.");
        }
    }
}
