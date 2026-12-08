using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningWorldCup;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateWorldCup2018Career()
        {
            var league = CreateLeague();
            SettleControlledSeason(league, league.RegularFixtures, 1);
            var (promoted, july2017) = Reload(league, league.NextSeasonStartDate);
            SettleControlledSeason(promoted, promoted.GetNextSeasonFixtures(july2017), 1);
            var (superLeague, january) = Reload(promoted, promoted.WinterSeasonStartDate);
            league = superLeague;
            Require(league.GetEnrolledLeagueId(january) == 211, "Two actual 2017 promotions must open the Super League route.");

            var spring = league.GetSpring2018Fixtures(211, january);
            SettleControlledSeason(league, spring, 1);
            var springEnd = new DateTime(2018, 5, 29);
            int playerId = league.GetStandings(springEnd).Rows.Single(row => row.IsPlayer).TeamId;
            var payrollDay = new DateTime(2018, 5, 31);
            var juneQualification = new DateTime(2018, 6, 1);
            var groupStart = new DateTime(2018, 6, 9);
            var semifinalDate = new DateTime(2018, 6, 14);
            var finalDate = new DateTime(2018, 6, 16);
            var prizeDay = finalDate.AddDays(1);
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            Require(league.GetWorldCupStatus(MidSeason, payrollDay).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeQualification &&
                league.GetNextPlayerFixture(springEnd, _ => false) == null,
                "Before June qualification, calendar previews must not reveal or settle future player opponents.");

            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var home = Object.Instantiate(Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main"), host.transform, false);
            try
            {
                var homeType = typeof(LegacyOpeningHomeView);
                var date = homeType.GetProperty("CurrentDate", Internal);
                var advance = (Button)homeType.GetField("continueButton", Internal).GetValue(home);
                void Show(LegacyOpeningLeague club, DateTime day) =>
                    homeType.GetMethod("Show", Internal).Invoke(home, new object[] { club, day });
                DateTime CurrentDate() => (DateTime)date.GetValue(home);
                Button ButtonByName(string name) => home.GetComponentsInChildren<Button>().SingleOrDefault(button => button.name == name);
                Show(league, springEnd);
                home.SetMobaMatchRunner(LegacyMobaNativeRunner.Run);

                advance.onClick.Invoke();
                double deadline = Time.realtimeSinceStartupAsDouble + 45;
                while ((CurrentDate() != payrollDay || ButtonByName("Confirm Payroll") == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(CurrentDate() == payrollDay && ButtonByName("Confirm Payroll") is { } pay && pay.IsInteractable(),
                    "The normal May payroll must still pause before the June championship.");
                ButtonByName("Confirm Payroll").onClick.Invoke();
                advance.onClick.Invoke();
                deadline = Time.realtimeSinceStartupAsDouble + 75;
                while ((CurrentDate() != groupStart || home.GetComponentInChildren<LegacyOpeningMobaOverview>() == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                var opening = league.GetDuePlayerFixture(groupStart, _ => false);
                var entry = league.GetWorldCupStatus(MidSeason, juneQualification);
                Require(CurrentDate() == groupStart && opening is { IsWorldCup: true, CompetitionId: MidSeason, BestOf: 1 } &&
                    opening.Date == groupStart.AddHours(11) && entry.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                    entry.QualificationStandings.Count == 5 && entry.QualificationStandings[211].Rows[0].IsPlayer &&
                    entry.Groups.Single().Count == 10,
                    "The real top Super League club must enter the June draw and open its first match through Continue.");

                StartNativeMatch(home, 20180609);
                deadline = Time.realtimeSinceStartupAsDouble + 30;
                while (home.IsMobaMatchRunning && Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(league.GetMobaResult(opening)?.Statistics != null &&
                    league.GetWorldCupStatus(MidSeason, groupStart).GetGroupStandings(0)
                        .Single(row => row.TeamId == playerId).Played == 1,
                    "The native group match must add one actual match to the official World Cup table.");
                ButtonByName("Close MOBA Result").onClick.Invoke();

                int groupMatches = 1;
                for (DateTime day = groupStart; day < semifinalDate; day = day.AddDays(1))
                {
                    league.AdvanceAiMatchesThrough(day);
                    while (league.GetDuePlayerFixture(day, _ => false) is { IsWorldCup: true, BestOf: 1 })
                    {
                        PlayControlledWorldGame(league, day, true);
                        groupMatches++;
                    }
                }
                Require(groupMatches == 9 &&
                    league.GetWorldCupStatus(MidSeason, semifinalDate.AddDays(-1)).GetGroupStandings(0)
                        .Single(row => row.TeamId == playerId).Played == 9,
                    "All nine player BO1s must settle in the original group before the bracket can open.");

                league.AdvanceAiMatchesThrough(semifinalDate);
                var semifinal = league.GetDuePlayerFixture(semifinalDate, _ => false);
                Require(semifinal is { IsWorldCup: true, BestOf: 5 }, "The real group qualifiers must enter a June 14 BO5.");
                var nativeOpening = RunNativeWorldGame(league, semifinalDate, 20180614);
                PlayControlledWorldGame(league, semifinalDate, nativeOpening.WinnerSide != 0);
                Require(league.GetMobaGames(semifinal).Count == 2 && league.GetMobaResult(semifinal) == null,
                    "A semifinal at one win each must remain in progress.");
                var (resumedLeague, resumed) = Reload(league, semifinalDate);
                league = resumedLeague;
                semifinal = league.GetDuePlayerFixture(resumed, _ => false);
                var restoredGames = league.GetMobaGames(semifinal);
                Require(semifinal is { IsWorldCup: true, BestOf: 5 } && restoredGames.Count == 2 &&
                    restoredGames[0].Statistics?.Player.SequenceEqual(nativeOpening.Statistics.Player) == true &&
                    league.CreateDueMobaDraft(resumed, _ => false).GameNumber == 3,
                    "Reload must preserve the exact BO5, both games and the original native report.");
                PlayControlledWorldGame(league, resumed, true);
                Require(league.GetMobaResult(semifinal) == null, "Two wins must not resolve a BO5.");
                PlayControlledWorldGame(league, resumed, true);
                Require(league.GetMobaResult(semifinal)?.GameNumber == 4, "The third win must close the semifinal.");

                league.AdvanceAiMatchesThrough(finalDate);
                var final = league.GetDuePlayerFixture(finalDate, _ => false);
                Require(final is { IsWorldCup: true, BestOf: 5 }, "The semifinal winner must open the original June 16 BO5 final.");
                for (int i = 0; i < 3; i++)
                    PlayControlledWorldGame(league, finalDate, true);
                Require(league.GetWorldCupStatus(MidSeason, finalDate).ChampionTeamId == playerId,
                    "The third final win must make the actual club champion.");
                Show(league, finalDate);
                long cash = league.Balance;
                int points = league.CupPoints;
                advance.onClick.Invoke();
                deadline = Time.realtimeSinceStartupAsDouble + 25;
                while ((CurrentDate() != prizeDay || ButtonByName("Confirm Cup Reward") == null) &&
                    Time.realtimeSinceStartupAsDouble < deadline)
                    yield return null;
                Require(CurrentDate() == prizeDay && ButtonByName("Confirm Cup Reward") is { } prize && prize.IsInteractable(),
                    "A completed official title must send the original next-day personal prize letter.");
                ButtonByName("Confirm Cup Reward").onClick.Invoke();
                Require(league.Balance == cash + 400000 && league.CupPoints == points + 200,
                    "The original Midseason champion must receive 400,000 and 200 points exactly once.");

                (league, _) = Reload(league, prizeDay);
                Require(league.Balance == cash + 400000 && league.CupPoints == points + 200 &&
                    league.GetWorldCupStatus(MidSeason, prizeDay).ChampionTeamId == playerId,
                    "The claimed reward and 2018 title must survive reload.");
                ValidateDecemberWorldCup2018(league);
                Debug.Log("2018 world career passed: five-region qualification, native BO1 and BO5, full BO5 reload, championship reward and December player entry.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateDecemberWorldCup2018(LegacyOpeningLeague league)
        {
            var july = new DateTime(2018, 7, 1);
            (league, _) = Reload(league, july);
            SettleControlledSeason(league, league.GetSummer2018Fixtures(211, july), 1);
            int playerId = league.GetStandings(new DateTime(2018, 11, 26)).Rows.Single(row => row.IsPlayer).TeamId;
            var qualifies = new DateTime(2018, 12, 1);
            var firstMatch = new DateTime(2018, 12, 11);
            league.AdvanceAiMatchesThrough(qualifies);
            var global = league.GetWorldCupStatus(GlobalFinals, qualifies);
            Require(global.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                global.QualificationStandings.Count == 5 && global.QualificationStandings[211].Rows[0].IsPlayer &&
                global.Groups.Count == 4 && global.Groups.All(group => group.Count == 4),
                "The actual 2018 summer champion must enter the December Global Finals from the five real tables.");
            league.AdvanceAiMatchesThrough(firstMatch);
            var fixture = league.GetDuePlayerFixture(firstMatch, _ => false);
            Require(fixture is { IsWorldCup: true, CompetitionId: GlobalFinals, BestOf: 1 } &&
                RunNativeWorldGame(league, firstMatch, 20181211).Statistics != null,
                "A qualified player must be able to play a native Global Finals group fixture at the original date.");
            (league, _) = Reload(league, firstMatch);
            var standings = league.GetWorldCupStatus(GlobalFinals, firstMatch);
            int ownGroup = standings.Groups.ToList().FindIndex(group => group.Any(team => team.Id == playerId));
            Require(standings.GetGroupStandings(ownGroup).Single(row => row.TeamId == playerId).Played == 1 &&
                league.GetWorldCupStatus(MidSeason, firstMatch).ChampionTeamId == playerId &&
                league.GetWorldCupStatus(GlobalFinals, new DateTime(2017, 12, 31)).ChampionTeamId.HasValue,
                "Reload must preserve the December native result and keep both years' editions separate.");
        }

        private static LegacyOpeningMobaMatchInput DraftWorldGame(LegacyOpeningLeague league, DateTime day, int seed)
        {
            var draft = league.CreateDueMobaDraft(day, _ => false);
            draft.PassRemainingTurns();
            var random = new Random(seed);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            return draft.CreateMatchInput(seed);
        }

        private static LegacyOpeningMobaResult RunNativeWorldGame(LegacyOpeningLeague league, DateTime day, int seed)
        {
            var input = DraftWorldGame(league, day, seed);
            LegacyOpeningMobaMatchRunResult? completed = null;
            var run = LegacyMobaNativeRunner.Run(input, result => completed = result);
            while (run.MoveNext()) { }
            Require(completed is { } result && league.TryRecordMobaResult(input, result.Clock,
                result.Player, result.Opponent, result.Statistics), "The native World Cup game must settle exactly once.");
            return league.GetMobaGames(input.Fixture)[^1];
        }

        private static void PlayControlledWorldGame(LegacyOpeningLeague league, DateTime day, bool win)
        {
            var input = DraftWorldGame(league, day, 201806);
            var clock = new LegacyMobaMatchClock(false);
            clock.BeginTick(!win, win, 0, 0);
            Require(league.TryRecordMobaResult(input, clock, default, default),
                "The controlled result must settle via the real World Cup result and series path.");
        }
    }
}
