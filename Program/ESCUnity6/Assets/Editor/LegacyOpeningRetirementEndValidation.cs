using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        public static void ValidateRetirementEndFlows()
        {
            ValidateFpsPostseason();
            ValidateRosterVacancy();
            Debug.Log("FPS postseason and retirement vacancy validation passed.");
        }

        private static void ValidateFpsPostseason()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = new LegacyOpeningLeague(config,
                new LegacyOpeningLeague.ClubIdentity("FPS Postseason Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 1729, 1729);
            league.SelectLeague(config.LeagueId);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Welcome, false);
            league.ConfirmTeam();

            var market = RetireProperty(league, "Recruitment");
            var available = ((IEnumerable)InvokeRetirement(market, "Market", league.OpeningDate)).Cast<object>().ToArray();
            Require(available.Length == 5 && available.All(item =>
                ((LegacyStarterRoster.Starter)item.GetType().GetField("Player", Internal).GetValue(item)).TemplateId == 1999999),
                "The FPS transfer centre must provide the five original free-agent slots.");

            var end = league.RegularSeasonEndDate;
            Require((DateTime)InvokeRetirement(league, "GetCalendarEndDate", end) == end,
                "An unsettled FPS regular season must retain its closing date.");
            SignFpsPlayoffSponsor(league, league.OpeningDate.AddMonths(2), firstSeason: true);
            SettleFpsRunnerUp(league);
            var promotion = league.GetNextPlayerFixture(end, _ => false);
            Require(promotion is { IsPromotionPlayoff: true, BestOf: 1, CompetitionId: 21 } &&
                promotion.Date.Date == league.RegularFixtures[^1].Date.Date.AddDays(3),
                "FPS runner-up must reach the original upper division BO1 on the configured day.");
            Require((DateTime)InvokeRetirement(league, "GetCalendarEndDate", end) == promotion.Date.Date.AddDays(5),
                "A settled FPS season must continue through the retirement report window.");
            var (pregame, _) = Reload(league, end);
            var restored = pregame.GetNextPlayerFixture(end, _ => false);
            Require(restored != null && restored.Team2Id == promotion.Team2Id && restored.Date == promotion.Date,
                "Reload must keep the original FPS playoff fixture.");
            var host = new GameObject("FPS Playoff Preview Test");
            try
            {
                var presentation = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsPresentation", true);
                var preview = (GameObject)presentation.GetMethod("ShowPregame", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { host.transform, pregame, restored, (Action)(() => { }), null, end, null, null });
                var phase = preview.transform.Find("content/FPS Overview/overview/competitionPhase");
                Require(phase.GetComponent<UnityEngine.UI.Text>().text == "晋级附加赛",
                    "The FPS match preparation prefab must show the promotion playoff label.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
            Require(pregame.TryRecordFpsMatch(restored, 14, 16, 13), "The original FPS playoff must accept a finished BO1.");
            var sponsors = ReadRegionalCup(pregame, "LeagueSponsors");
            var spring = InvokeRegionalCup(sponsors, "SeasonBonus", pregame.GetStandings(end).SeasonId, restored.Date.Date);
            Require(spring != null && (bool)InvokeRegionalCup(sponsors, "TryClaim", spring, restored.Date.Date),
                "Collect the first contract's promotion bonus before the summer term.");
            DateTime retiredOn = restored.Date.Date.AddDays(3);
            InvokeRetirement(pregame, "AdvancePromotionThrough", retiredOn);
            InvokeRetirement(pregame, "AdvanceRetirements", retiredOn);
            Require((bool)InvokeRetirement(pregame, "IsRetirementWindow", retiredOn, 3) &&
                pregame.GetPromotionExchanges(retiredOn).Count == 2,
                "The original FPS retirement window follows the played promotion playoff.");
            DateTime report = restored.Date.Date.AddDays(5);
            InvokeRetirement(pregame, "AdvanceRetirements", report);
            var (postseason, date) = Reload(pregame, report);
            var scheduled = postseason.GetNextPlayerFixture(end, _ => false);
            Require(date == report && scheduled == null && postseason.GetPromotionExchanges(report).Count == 2 &&
                postseason.GetNextSeasonMembership(report)?.LeagueId == 21,
                "The FPS playoff result and retirement calendar must survive a save after season close.");
            ValidateFpsSummerSales(postseason, report);
        }

        private static void SettleFpsRunnerUp(LegacyOpeningLeague league)
        {
            var end = league.RegularSeasonEndDate;
            league.AdvanceAiMatchesThrough(end);
            var rounds = league.RegularFixtures.Select(fixture => fixture.Date.Date).Distinct().ToArray();
            var leaders = league.GetStandings(end).Rows.Where(row => !row.IsPlayer).OrderByDescending(row => row.Wins).ToArray();
            int[] losses = RunnerUpLosses(leaders, rounds.Length);
            foreach (DateTime round in rounds)
            {
                var fixture = league.GetDuePlayerFixture(round, _ => false);
                int index = Array.FindIndex(leaders, item => item.TeamId == fixture.Team2Id);
                bool win = losses[index] == 0;
                if (!win)
                    losses[index]--;
                Require(league.TryRecordFpsMatch(fixture, 11, win ? 16 : 10, win ? 10 : 16),
                    "Each scheduled FPS match must settle exactly once.");
            }
            Require(league.GetStandings(end).Rows.Single(row => row.IsPlayer).Rank == 2,
                "The FPS validation must reach the promotion playoff as runner-up.");
        }

        private static void ValidateRosterVacancy()
        {
            var league = CreateLeague();
            SettleControlledRegularSeason(league, runnerUp: false);
            var closeFor = typeof(LegacyOpeningLeague).GetMethod("PromotionPlayoffDate", BindingFlags.Static | BindingFlags.NonPublic);
            DateTime close = ((DateTime)closeFor.Invoke(null, new[] { InvokeRetirement(league, "GetPromotionLeague") })).Date;
            DateTime day = close.AddDays(3);
            InvokeRetirement(league, "AdvancePromotionThrough", day);
            var retiring = RetirementLineup(league)[1];
            var expected = RetirementLineup(league).Where(member => member.Id != retiring.Id).Select(member => member.Id).ToArray();
            Require((bool)InvokeRetirement(league, "RemoveRegisteredPlayer", retiring, day),
                "An eligible departure must remove the starter when there is no reserve.");
            Type noticeType = typeof(LegacyOpeningLeague).GetNestedType("RetirementNotice", BindingFlags.NonPublic);
            var notice = Activator.CreateInstance(noticeType, Internal, null,
                new object[] { retiring, day, day.Year - retiring.Draft.PlayerIdentity.BirthDate.Year, false }, null);
            ((IList)typeof(LegacyOpeningLeague).GetField("retiredPlayers", Internal).GetValue(league)).Add(notice);
            Require((bool)RetireProperty(league, "NeedsStartingPlayers") &&
                RetirementLineup(league).Select(member => member.Id).SequenceEqual(expected),
                "The shortage must retain the other four registrations in source roster order.");
            var (saved, _) = Reload(league, day);
            Require((bool)RetireProperty(saved, "NeedsStartingPlayers") &&
                RetirementLineup(saved).Select(member => member.Id).SequenceEqual(expected),
                "An incomplete registered lineup must reopen as the same four active players.");

            var market = RetireProperty(saved, "Recruitment");
            var available = ((IEnumerable)InvokeRetirement(market, "Market", day)).Cast<object>();
            Type choiceType = market.GetType().GetNestedType("Choice", BindingFlags.NonPublic);
            var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 3, 0, 0 }, null);
            Require(available.ToArray().Any(candidate => (bool)InvokeRetirement(market, "TrySign", candidate, day, choice)),
                "A club below five players must still be allowed to sign a free agent.");
            var actual = RetirementLineup(saved).Select(member => member.Id).ToArray();
            Require(actual.Length == 5 && actual.Take(4).SequenceEqual(expected) && !(bool)RetireProperty(saved, "NeedsStartingPlayers"),
                "The signing fills the vacant first-team slot without disturbing the remaining lineup.");
            var (replenished, _) = Reload(saved, day);
            Require(RetirementLineup(replenished).Select(member => member.Id).SequenceEqual(actual),
                "A signup made after a retirement must preserve the new five-player lineup when reopened.");
        }
    }
}
