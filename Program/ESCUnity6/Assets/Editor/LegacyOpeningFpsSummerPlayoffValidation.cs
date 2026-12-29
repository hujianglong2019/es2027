using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void SignFpsPlayoffSponsor(LegacyOpeningLeague league, DateTime day, bool firstSeason)
        {
            var sponsors = ReadRegionalCup(league, "LeagueSponsors");
            // Find a suitable issue date using the same seed and rules, without replacing an issued offer.
            for (int days = 0; days < 30; days++)
            {
                var issued = day.AddDays(-days);
                var probe = Activator.CreateInstance(sponsors.GetType(), BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { league, ReadRegionalCup(league, "config"), ReadRegionalCup(league, "gameSeed") }, null);
                var quote = RegionalCupItems(InvokeRegionalCup(probe, "OffersOn", issued)).FirstOrDefault(item =>
                    (int)ReadRegionalCup(item, "PromotionBonus") > 0 && (!firstSeason || (int)ReadRegionalCup(item, "Months") == 6));
                if (quote == null)
                    continue;
                InvokeRegionalCup(sponsors, "OffersOn", issued);
                Require((bool)InvokeRegionalCup(sponsors, "TrySign", ReadRegionalCup(quote, "Key"), day),
                    "The actual offered contract must be signable on the intended date.");
                return;
            }
            throw new InvalidOperationException("No suitable FPS sponsor offer found for this split.");
        }

        private static void ValidateFpsSummerPlayoff(LegacyOpeningLeague league,
            IReadOnlyList<LegacyRegularSchedule.Fixture> schedule, DateTime regularClose, bool defending)
        {
            league.AdvanceAiMatchesThrough(regularClose);
            var rivals = league.GetStandings(regularClose).Rows.Where(row => !row.IsPlayer)
                .OrderByDescending(row => row.Wins).ToArray();
            var rounds = schedule.Select(game => game.Date.Date).Distinct().ToArray();
            int[] losses = defending ? RelegationPlayoffLosses(rivals, rounds.Length) : RunnerUpLosses(rivals, rounds.Length);
            foreach (DateTime date in rounds)
            {
                var fixture = league.GetDuePlayerFixture(date, _ => false);
                int index = Array.FindIndex(rivals, row => row.TeamId == fixture.Team2Id);
                bool win = losses[index] == 0;
                if (!win)
                    losses[index]--;
                Require(league.TryRecordFpsMatch(fixture, 421, win ? 16 : 10, win ? 10 : 16),
                    "The controlled summer result must settle in its actual FPS fixture.");
            }
            int upper = defending ? 21 : 11;
            int following = defending ? 31 : 11;
            Require(league.GetStandings(regularClose).Rows.Single(row => row.IsPlayer).Rank == (defending ? 11 : 2),
                "The fixture must land on the original summer promotion or relegation rank.");
            var playoff = league.GetNextPlayerFixture(regularClose, _ => false);
            Require(playoff is { IsPromotionPlayoff: true, BestOf: 1 } && playoff.IsRelegationPlayoff == defending &&
                playoff.CompetitionId == upper && playoff.Date.Date == regularClose.AddDays(2) &&
                league.GetWinterMembership(regularClose) == null,
                "The correct neighbouring FPS division must supply the original summer BO1 opponent.");
            var (restored, _) = Reload(league, regularClose);
            string playoffName = defending ? "保级附加赛" : "晋级附加赛";
            Require(FpsStandingSummary(restored, regularClose).Contains(playoffName),
                "The summer standings must show the pending playoff.");
            SignFpsPlayoffSponsor(restored, playoff.Date.Date, firstSeason: false);
            (restored, _) = Reload(restored, playoff.Date.Date);
            var due = restored.GetDuePlayerFixture(playoff.Date, _ => false);
            Require(due != null, "The match-day replacement contract must preserve the pending playoff.");
            var ranks = ((int Player, int Opponent))InvokeRegionalCup(restored, "GetFpsPlayoffRanks", due);
            Require(ranks == (defending ? (11, 2) : (2, 11)), "The playoff must show both divisions' qualifying ranks.");
            if (defending)
            {
                var (safe, _) = Reload(restored, playoff.Date.Date);
                Require(safe.TryRecordFpsMatch(safe.GetDuePlayerFixture(playoff.Date, _ => false), 423, 16, 13) &&
                    InvokeRegionalCup(ReadRegionalCup(safe, "LeagueSponsors"), "SeasonBonus", schedule[0].SeasonId, playoff.Date.Date) == null,
                    "Winning a relegation playoff must not pay a promotion bonus.");
            }
            Require(due?.Team2Id == playoff.Team2Id && due.IsRelegationPlayoff == defending &&
                restored.GetFpsLineups(due).Opponent.Count == 5 &&
                restored.TryRecordFpsMatch(due, 422, defending ? 13 : 16, defending ? 16 : 13),
                "The pre-match checkpoint must restore a playable FPS summer playoff with the same opponent.");
            DateTime reportDay = due.Date.Date.AddDays(5);
            InvokeRetirement(restored, "AdvanceWinterPromotionThrough", due.Date);
            Require(restored.GetWinterMembership(due.Date)?.LeagueId == following &&
                (bool)InvokeRetirement(restored, "IsRetirementWindow", due.Date.Date.AddDays(3), 3) &&
                (DateTime)InvokeRetirement(restored, "GetCalendarEndDate", reportDay) == restored.WinterSeasonStartDate,
                "The playoff result must determine winter registration and unlock the original retirement window.");
            var (again, _) = Reload(restored, reportDay);
            var sponsors = ReadRegionalCup(again, "LeagueSponsors");
            var spring = RegionalCupItems(InvokeRegionalCup(sponsors, "ContractPayments", again.OpeningDate.AddMonths(2), reportDay));
            var summer = RegionalCupItems(InvokeRegionalCup(sponsors, "ContractPayments", due.Date.Date, reportDay));
            Require(spring.Length == 2 && (bool)ReadRegionalCup(spring[1], "paid") &&
                (int)ReadRegionalCup(spring[1], "seasonId") == again.RegularFixtures[0].SeasonId &&
                summer.Length == (defending ? 1 : 2) && (defending ||
                ((int)ReadRegionalCup(summer[1], "seasonId") == schedule[0].SeasonId &&
                 (int)ReadRegionalCup(summer[1], "contract") == (int)ReadRegionalCup(summer[0], "contract") &&
                 !(bool)ReadRegionalCup(summer[1], "paid"))),
                "Keep the spring receipt on the expired contract and any new bonus on the match-day replacement.");
            var saved = (LegacyOpeningLeague.PlayerFixture)InvokeRetirement(again, "GetScheduledPlayerFixture", due.Date);
            Require(again.GetFpsMatchResult(saved)?.PlayerRounds == (defending ? 13 : 16) &&
                again.GetWinterMembership(reportDay)?.LeagueId == following,
                "The playoff score and the future registration must survive a postseason checkpoint.");
            Require(FpsStandingSummary(again, reportDay).Contains("下季"),
                "The summer standings must show the new league after the playoff.");
        }

        private static string FpsStandingSummary(LegacyOpeningLeague league, DateTime day)
        {
            var root = new GameObject("FPS schedule validation", typeof(RectTransform));
            try
            {
                var viewType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningScheduleView", true);
                var view = Activator.CreateInstance(viewType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new object[] { root.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null, null, null, null }, null);
                InvokeRetirement(view, "Show", league, day);
                var summary = root.GetComponentsInChildren<Text>().SingleOrDefault(label => label.name == "Regular Season Result");
                if (summary != null)
                    return summary.text;
                root.GetComponentsInChildren<Button>().Single(button => button.name == "Toggle Standings").onClick.Invoke();
                return root.GetComponentsInChildren<Text>().Single(label => label.name == "Regular Season Result").text;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
