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
        internal static IEnumerator ValidateSummer2019Career()
        {
            var opening = CreateLeague();
            SettleControlledSeason(opening, opening.RegularFixtures, 12);
            var (summer2017, july2017) = Reload(opening, opening.NextSeasonStartDate);
            SettleControlledSeason(summer2017, summer2017.GetSummerRegularFixtures(231, july2017), 12);
            var (spring2018, january2018) = Reload(summer2017, summer2017.WinterSeasonStartDate);
            SettleControlledSeason(spring2018, spring2018.GetSpring2018Fixtures(231, january2018), 12);
            var (summer2018, july2018) = Reload(spring2018, spring2018.Summer2018StartDate);

            foreach (bool defending in new[] { false, true })
            {
                var (prior, _) = Reload(summer2018, july2018);
                SettleControlledSeason(prior, prior.GetSummer2018Fixtures(231, july2018), defending ? 1 : 12);
                var (spring2019, january2019) = Reload(prior, prior.Spring2019StartDate);
                int leagueId = defending ? 221 : 231;
                Require(spring2019.GetEnrolledLeagueId(january2019) == leagueId,
                    "The 2019 May validation must start in its actual January division.");
                SettleControlledSeason(spring2019, spring2019.GetSpring2019Fixtures(leagueId, january2019), defending ? 11 : 2);
                var playoff = ValidateSpring2019Playoff(spring2019, defending);
                while (playoff.MoveNext())
                    yield return playoff.Current;
            }
        }

        private static IEnumerator ValidateSpring2019Playoff(LegacyOpeningLeague settledSpring, bool defending)
        {
            var close = new DateTime(2019, 5, 29);
            var may = close.AddDays(2);
            var july = new DateTime(2019, 7, 1);
            int current = defending ? 221 : 231;
            int opponent = settledSpring.GetSpring2019Standings(defending ? 231 : 221, close)
                .Rows[defending ? 1 : 10].TeamId;
            var fixture = settledSpring.GetDuePlayerFixture(may, _ => false);
            Require(settledSpring.Summer2019StartDate == july && fixture is { IsPromotionPlayoff: true, CompetitionId: 221, BestOf: 1 } &&
                fixture.Date == may.AddHours(11) && fixture.IsRelegationPlayoff == defending && fixture.Team2Id == opponent &&
                settledSpring.GetSummer2019Membership(may) == null && Spring2019Exchanges(settledSpring, 221, may).Count == 0,
                "The original May 31 BO1 must pair the actual 231 runner-up with 221 rank 11 and await the player.");
            var (career, restoredDay) = Reload(settledSpring, close);
            fixture = career.GetNextPlayerFixture(restoredDay, _ => false);
            Require(restoredDay == close && fixture?.Date == may.AddHours(11) && fixture.Team2Id == opponent,
                "The pending May 31 playoff must reload at the actual date and opponent.");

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
                while ((CurrentDate() != may || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                    .SingleOrDefault(button => button.name == "Confirm Payroll");
                Require(CurrentDate() == may && pay != null && pay.IsInteractable() && !home.TryShowMatchDay(may, _ => false),
                    "The May 31 payroll must pause the same-day postseason kickoff.");
                pay.onClick.Invoke();
                advance.onClick.Invoke();
                StartNativeMatch(home, defending ? 195311 : 195302);
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;

                var played = career.GetMobaResult(fixture);
                var card = home.transform.Find("MOBA Result/Result Panel");
                Require(played?.Statistics != null && card?.gameObject.activeInHierarchy == true &&
                    career.GetStandings(may).SettledMatches == 132 && Spring2019Exchanges(career, 211, may).Count is 1 or 2,
                    "The actual May playoff must open a native scorecard and leave the regular-season standings unchanged.");
                int expected = played.WinnerTeamId == fixture.Team1Id ? 221 : 231;
                var membership = career.GetSummer2019Membership(may);
                Require(career.GetEnrolledLeagueId(may) == current && membership?.LeagueId == expected &&
                    membership.Value.StartsOn == july &&
                    Spring2019Exchanges(career, 221, may).Count == ((defending ? expected == 231 : expected == 221) ? 2 : 1),
                    "The actual match winner must determine the July club rather than change the May registration.");
                card.Find("Close MOBA Result").GetComponent<Button>().onClick.Invoke();

                var (reloaded, afterGame) = Reload(career, may);
                var archiveFixture = (LegacyOpeningLeague.PlayerFixture)typeof(LegacyOpeningLeague)
                    .GetMethod("GetSpring2019Playoff", Internal).Invoke(reloaded, null);
                var archive = reloaded.GetMobaResult(archiveFixture);
                Require(afterGame == may && archive?.WinnerSide == played.WinnerSide &&
                    archive.Statistics?.Player.SequenceEqual(played.Statistics.Player) == true &&
                    archive.Statistics.Opponent.SequenceEqual(played.Statistics.Opponent) &&
                    new[] { 211, 221 }.All(id => Spring2019Exchanges(reloaded, id, may).SequenceEqual(Spring2019Exchanges(career, id, may))),
                    "Both May exchanges and the actual playoff scorecard must reload.");

                if (!defending)
                {
                    advance.onClick.Invoke();
                    var payroll = new DateTime(2019, 6, 30);
                    deadline = Time.realtimeSinceStartupAsDouble + 18;
                    while ((CurrentDate() != payroll || !advance.IsInteractable()) && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    pay = home.GetComponentInChildren<LegacyOpeningMailbox>()?.GetComponentsInChildren<Button>()
                        .SingleOrDefault(button => button.name == "Confirm Payroll");
                    Require(CurrentDate() == payroll && pay != null && pay.IsInteractable() &&
                        career.GetEnrolledLeagueId(payroll) == current, "The June calendar must retain the spring club until the July breakpoint.");
                    pay.onClick.Invoke();
                    advance.onClick.Invoke();
                    deadline = Time.realtimeSinceStartupAsDouble + 8;
                    while (CurrentDate() != july && Time.realtimeSinceStartupAsDouble < deadline)
                        yield return null;
                    Require(CurrentDate() == july && career.GetEnrolledLeagueId(july) == expected,
                        "The real May exchange must take effect on the original July 1 calendar breakpoint.");
                }
                Debug.Log($"2019 May playoff passed: division {current}, opponent {opponent}, native winner {played.WinnerTeamId}, July division {expected}.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static IReadOnlyList<LegacyOpeningLeague.PromotionExchange> Spring2019Exchanges(
            LegacyOpeningLeague league, int upper, DateTime day) =>
            (IReadOnlyList<LegacyOpeningLeague.PromotionExchange>)typeof(LegacyOpeningLeague)
                .GetMethod("GetSpring2019PromotionExchanges", Internal).Invoke(league, new object[] { upper, day });
    }
}
